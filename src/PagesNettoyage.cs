// Pages du groupe « Nettoyage » : disque, gros fichiers, mémoire, logiciels indésirables.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace IXIHUB
{
    // --------------------------------------------------------- Nettoyage du disque
    public class CleanPage : PageBase
    {
        readonly Hero hero;
        readonly Grid bar = new Grid { Height = 14, Margin = new Thickness(0, 14, 0, 4) };
        readonly Button clean;
        readonly Dictionary<CleanItem, CheckBox> ticks = new Dictionary<CleanItem, CheckBox>();
        readonly Dictionary<CleanItem, TextBlock> sizes = new Dictionary<CleanItem, TextBlock>();
        bool loaded;

        public CleanPage() : base("Nettoyage du disque", "De la place en plus, sans toucher à tes fichiers.")
        {
            clean = Ui.Btn("Nettoyer la sélection", "\uE74D", true, () => Host.Do(Clean));
            Body.Children.Add(hero = new Hero("Analyse du disque...", "", Do("Analyser", () => Host.Do(Measure)), clean));
            hero.Under.Children.Add(bar);
            foreach (var i in Cleaner.Items) { ticks[i] = Tick(i.Title, i.Default, Total); sizes[i] = Value("–"); }
            Body.Children.Add(Rows(Cleaner.Items.Select(i => (UIElement)TickRow(ticks[i], i.Title, i.Description, sizes[i]))));
            Body.Children.Add(Rows(Item("Optimiser le SSD", "Signale au disque la place libérée (TRIM). Windows le fait déjà de temps en temps : utile après une grosse suppression.", Do("Optimiser", "Optimiser le SSD", () => Host.Do(Trim)), Glyph("\uEDA2"))));
            Body.Children.Add(Hint("Les fichiers en cours d'utilisation restent en place. Documents, photos et téléchargements ne sont jamais touchés."));
        }

        public override async Task OnShow() { if (!loaded) { loaded = true; await Measure(); } }

        void Total()
        {
            long chosen = ticks.Where(t => t.Value.IsChecked == true).Sum(t => t.Key.Size), all = ticks.Sum(t => t.Key.Size);
            hero.Say(Ui.Size(chosen) + " à libérer", all == 0 ? "Ton disque est déjà propre." : "Dans ce que tu as coché, sur " + Ui.Size(all) + " trouvés.");
            clean.IsEnabled = chosen > 0;
            // Une part par ligne : en couleur si elle est cochée.
            bar.Children.Clear();
            bar.ColumnDefinitions.Clear();
            var parts = Cleaner.Items.Where(i => i.Size > 0).ToList();
            foreach (var i in parts)
            {
                bool on = ticks[i].IsChecked == true;
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(i.Size, all / 100.0), GridUnitType.Star) });
                var b = new Border { Background = Ui.B(on ? "Accent" : "Chip"), CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, i == parts.Last() ? 0 : 3, 0), ToolTip = i.Title + " : " + Ui.Size(i.Size) };
                Grid.SetColumn(b, bar.ColumnDefinitions.Count - 1);
                bar.Children.Add(b);
            }
            if (parts.Count == 0) bar.Children.Add(new Border { Background = Ui.B("Chip"), CornerRadius = new CornerRadius(3) });
        }

        async Task Measure()
        {
            bool pending = await Host.Busy("Analyse du disque...", () => { Cleaner.Measure(); return Cleaner.RebootPending(); });
            foreach (var i in Cleaner.Items)
            {
                Anim.Number(sizes[i], Ui.Size(i.Size));
                sizes[i].Foreground = Ui.B(i.Size == 0 ? "Soft" : "Text");
                if (i.Id == "wu") { ticks[i].IsEnabled = !pending; if (pending) ticks[i].IsChecked = false; }
            }
            Total();
        }

        async Task Clean()
        {
            var todo = ticks.Where(t => t.Value.IsChecked == true && t.Key.Size > 0).Select(t => t.Key).ToList();
            if (todo.Count == 0) { Host.Say("Rien à nettoyer dans la sélection."); return; }
            if (!Host.Ask("Supprimer définitivement ?", string.Join("\n", todo.Select(i => "•  " + i.Title + " : " + Ui.Size(i.Size))) + "\n\nCes fichiers ne passent pas par la corbeille et ne pourront pas être récupérés.", "Supprimer")) return;
            long before = todo.Sum(i => i.Size);
            int code = await Host.Busy("Nettoyage...", () =>
            {
                foreach (var i in todo.Where(i => !i.Admin)) Cleaner.Clean(i);
                var admin = todo.Where(i => i.Admin).ToList();
                return admin.Count == 0 ? 0 : Sys.RunElevated("--clean " + string.Join(",", admin.Select(i => i.Id)));
            });
            await Measure();
            Host.Say(Ui.Size(Math.Max(0, before - todo.Sum(i => i.Size))) + " libérés." + (code == 0 ? "" : " Les fichiers de Windows n'ont pas été nettoyés."));
        }

        async Task Trim()
        {
            int code = await Host.Busy("Optimisation du SSD, cela peut prendre une minute...", () => Sys.RunElevated("--trim"));
            Host.Say(Result(code, "SSD optimisé."));
        }
    }

    // --------------------------------------------------------------- Gros fichiers
    public class BigFilesPage : PageBase
    {
        readonly Hero hero;
        readonly TabBar tabs;
        readonly StackPanel content = new StackPanel();
        List<BigItem> list;

        public BigFilesPage() : base("Gros fichiers", "Ce qui prend le plus de place sur tes disques.")
        {
            Body.Children.Add(hero = new Hero("Disques pas encore analysés", "L'analyse peut prendre quelques minutes. IXIHUB ne supprime rien tout seul.", Ui.Btn("Analyser", "\uE721", true, () => Host.Do(Scan))));
            Body.Children.Add(tabs = new TabBar(Fill, "Tes fichiers", "Jeux et programmes"));
            Body.Children.Add(content);
            tabs.Visibility = Visibility.Collapsed;
        }

        IEnumerable<BigItem> Of(int tab) { return list.Where(i => i.CanDelete == (tab == 0)); }

        async Task Scan()
        {
            list = await Host.Busy("Analyse des disques...", () => BigFiles.Scan(DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name).ToList(), Host.Progress));
            Display();
        }

        void Display()
        {
            if (list.Count == 0) { tabs.Visibility = Visibility.Collapsed; content.Children.Clear(); hero.Say("Rien de gros", "Aucun fichier de plus de 100 Mo.", "Good"); return; }
            hero.Say(Ui.Size(list.Sum(i => i.Size)) + " dans " + list.Count + (list.Count > 1 ? " gros éléments" : " gros élément"), "Du plus gros au plus petit, à partir de 100 Mo.");
            tabs.Count(0, Of(0).Count());
            tabs.Count(1, Of(1).Count());
            tabs.Visibility = Visibility.Visible;
            Fill();
        }

        void Fill()
        {
            content.Children.Clear();
            if (list == null) return;
            var rows = Of(tabs.Current).Select(i => (UIElement)Line(i)).ToList();
            content.Children.Add(rows.Count > 0 ? Rows(rows) : Panel(Ui.T("Rien dans cet onglet.", 13, "Soft")));
            content.Children.Add(Hint(tabs.Current == 0 ? "La place est libérée quand tu vides la corbeille." : "À désinstaller depuis Windows, Steam ou leur propre lanceur : supprimer leurs fichiers à la main les casserait."));
        }

        Grid Line(BigItem i)
        {
            var right = Ui.Row(Ui.At(Value(Ui.Size(i.Size)), 16, 0, 6, 0), Do("Ouvrir", "Ouvrir l'emplacement de " + i.Title, () => Reveal(i)));
            right.VerticalAlignment = VerticalAlignment.Center;
            if (i.CanDelete) right.Children.Add(Do("Corbeille", "Mettre à la corbeille " + i.Title, () => Remove(i)));
            string folder = i.Folder ? i.Path : System.IO.Path.GetDirectoryName(i.Path);
            return ItemPath(i.Title, (string.IsNullOrEmpty(i.Note) ? i.Date.ToString("dd/MM/yyyy") : i.Note) + "  ·  " + folder, i.Path, right, Glyph(i.Folder ? "\uE8B7" : "\uE8A5"));
        }

        void Reveal(BigItem i)
        {
            if (!File.Exists(i.Path) && !Directory.Exists(i.Path)) { Host.Say("Cet élément n'existe plus."); return; }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + i.Path + "\"") { UseShellExecute = false });
        }

        void Remove(BigItem i)
        {
            if (!Host.Ask("Mettre à la corbeille ?", i.Path + "\n\nTaille : " + Ui.Size(i.Size) + ". La place est libérée seulement quand tu vides la corbeille.", "Mettre à la corbeille")) return;
            bool ok = BigFiles.Recycle(i, new System.Windows.Interop.WindowInteropHelper(Host).Handle);
            if (ok) { list.Remove(i); Display(); }
            Host.Say(ok ? i.Title + " est dans la corbeille." : "Le fichier n'a pas été déplacé. Il est peut-être utilisé, ou il a changé depuis l'analyse.");
        }
    }

    // -------------------------------------------------------------------- Mémoire
    public class MemoryPage : PageBase
    {
        static readonly string[] Names = { "Programmes et Windows", "En cache", "À écrire sur le disque", "Libre" };
        static readonly string[] Colors = { "Accent", "Warn", "Violet", "Empty" };
        readonly Hero hero;
        readonly TextBlock[] values = new TextBlock[4];
        readonly Grid bar = new Grid { Height = 26, Margin = new Thickness(0, 14, 0, 16) };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        MemInfo info;
        bool reading;

        public MemoryPage() : base("Mémoire", "Ce qui remplit ta mémoire vive, en direct.")
        {
            var tiles = new UIElement[4];
            for (int i = 0; i < 4; i++)
            {
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 3 ? 1 : 0, GridUnitType.Star) });      // vide tant que rien n'est lu
                var part = new Border { Background = Ui.B(Colors[i]), CornerRadius = new CornerRadius(i == 0 ? 5 : 0, i == 3 ? 5 : 0, i == 3 ? 5 : 0, i == 0 ? 5 : 0) };
                Grid.SetColumn(part, i);
                bar.Children.Add(part);
                values[i] = Big();
                var dot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = Ui.B(Colors[i]), Margin = new Thickness(0, 1, 7, 0) };
                tiles[i] = Ui.Stack(Ui.Row(dot, Ui.T(Names[i], 12, "Soft")), Ui.At(values[i], 0, 3, 0, 0));
            }
            Body.Children.Add(hero = new Hero("Lecture en cours...", ""));
            hero.Under.Children.Add(bar);
            hero.Under.Children.Add(Ui.Columns(12, tiles));
            Body.Children.Add(Rows(
                Item("Vider le cache", "Efface les fichiers que Windows garde en mémoire. Les programmes ouverts ne sont pas touchés.", Do("Vider le cache", () => Host.Do(() => Purge("cache")), true)),
                Item("Vider tout", "Retire aussi les données peu utilisées des programmes ouverts. Le PC peut ralentir quelques secondes.", Do("Vider tout", () => Host.Do(() => Purge("tout"))))));
            Body.Children.Add(Hint("Windows libère déjà le cache quand un programme a besoin de place. Le vider peut aider si un jeu saccade alors qu'il n'y a presque plus de mémoire libre."));
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        public override async Task OnShow() { timer.Start(); await Refresh(); }
        public override void OnHide() { timer.Stop(); }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            try { info = await Task.Run(() => Mem.Read()); } finally { reading = false; }
            double[] v = { info.Used, info.Cache, info.Modified, info.Free };
            double room = info.Cache + info.Free;
            bool low = info.Total > 0 && room < info.Total * 0.1;
            hero.Say(room.ToString("0.0") + " Go disponibles sur " + info.Total.ToString("0.0"), low ? "Presque plein : ferme un programme, ou vide la mémoire." : "Tout va bien : tes programmes ont de la place.", low ? "Warn" : "Good");
            for (int i = 0; i < 4; i++) { Anim.Number(values[i], v[i].ToString("0.0") + " Go"); bar.ColumnDefinitions[i].Width = new GridLength(Math.Max(0, v[i]), GridUnitType.Star); }
        }

        async Task Purge(string mode)
        {
            await Refresh();
            double before = info.Free;
            int code = await Host.Busy("Vidage de la mémoire...", () => { int c = Sys.RunElevated("--ram " + mode); System.Threading.Thread.Sleep(500); return c; });
            await Refresh();
            Host.Say(code == 2 ? "Le vidage a échoué." : Result(code, "Mémoire libre passée de " + before.ToString("0.0") + " à " + info.Free.ToString("0.0") + " Go."));
        }
    }

    // ------------------------------------------------------ Logiciels indésirables
    public class AppsPage : PageBase
    {
        readonly Hero hero;
        readonly StackPanel content = new StackPanel();
        bool loaded;

        public AppsPage() : base("Logiciels indésirables", "Les applis installées avec Windows dont on peut se passer.")
        {
            Body.Children.Add(hero = new Hero("Recherche des applis...", "", Do("Actualiser", () => Host.Do(Load))));
            Body.Children.Add(content);
        }

        public override async Task OnShow() { if (!loaded) { loaded = true; await Load(); } }

        async Task Load()
        {
            var apps = await Host.Busy("Recherche des applis...", () => Apps.List());
            content.Children.Clear();
            if (apps.Count == 0) { hero.Say("Rien à enlever", "Aucune appli préinstallée inutile sur ce PC.", "Good"); return; }
            hero.Say(apps.Count + (apps.Count > 1 ? " applis dont tu peux te passer" : " appli dont tu peux te passer"), "Elles restent disponibles dans le Microsoft Store si tu changes d'avis.");
            content.Children.Add(Rows(apps.Select(a => (UIElement)Item(a.Title, a.Description, Do("Désinstaller", "Désinstaller " + a.Title, () => Host.Do(() => Remove(a))), Programs.Badge(null, a.Title)))));
        }

        async Task Remove(AppEntry a)
        {
            if (!Host.Ask("Désinstaller " + a.Title, "L'appli et ses données locales seront supprimées de ton compte. Tu pourras la réinstaller depuis le Microsoft Store.", "Désinstaller")) return;
            bool ok = await Host.Busy("Désinstallation de " + a.Title + "...", () => Apps.Remove(a));
            await Load();
            Host.Say(ok ? a.Title + " est désinstallé." : "Windows n'a pas pu désinstaller " + a.Title + ".");
        }
    }
}
