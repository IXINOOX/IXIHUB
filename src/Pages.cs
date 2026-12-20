// Tableau de bord, sécurité, paramètres et crédits. Les autres pages sont dans PagesJeux, PagesWindows, PagesInternet et PagesNettoyage.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace IXIHUB
{
    // ------------------------------------------------------------ Tableau de bord
    public class HomePage : PageBase
    {
        readonly Hero hero;
        readonly Button again;
        readonly StackPanel points = new StackPanel();
        readonly ContentControl info = new ContentControl { Focusable = false };
        List<Point2Fix> all = new List<Point2Fix>();
        string security = "";
        bool loaded, checking;

        public HomePage() : base("Tableau de bord", "L'état de ton PC en un coup d'œil.")
        {
            again = Do("Réafficher", () => { Bilan.ShowAll(); ShowBilan(); });
            again.Visibility = Visibility.Collapsed;
            Body.Children.Add(hero = new Hero("Vérification en cours...", "Sécurité, écran, réseau, disque et réglages.", again, Do("Actualiser", () => Host.Do(Load))));
            hero.Glyph("\uE9D9", "Soft");
            Body.Children.Add(points);
            var go = new WrapPanel();
            foreach (var l in new[] { "Sécurité|securite", "Optimiser Windows|optimiser", "Nettoyer le disque|nettoyage", "Session de jeu|jeu" })
            {
                var p = l.Split('|');
                go.Children.Add(Small(p[0], "Raccourci : " + p[0], false, () => Host.Show(p[1])));
            }
            go.Children.Add(Small("Gestionnaire des tâches", "Raccourci : Gestionnaire des tâches", false, () => Host.Launch("taskmgr.exe")));
            Body.Children.Add(Panel(Named("Raccourcis", go)));
            Body.Children.Add(info);
        }

        public override async Task OnShow() { if (!loaded) { loaded = true; await Load(); } else await Verify(); }

        // Refait à chaque passage sur l'accueil : un point réglé disparaît.
        async Task Verify()
        {
            if (checking) return;
            checking = true;
            try
            {
                var checks = await Task.Run(() => Security.Run());
                int bad = checks.Count(c => c.Level == 2), warn = checks.Count(c => c.Level == 1);
                security = bad > 0 ? bad + (bad > 1 ? " dangers à régler" : " danger à régler") : warn > 0 ? warn + (warn > 1 ? " points à vérifier" : " point à vérifier") : "aucun problème trouvé";
                all = await Task.Run(() => Bilan.Run(checks));
                ShowBilan();
            }
            finally { checking = false; }
        }

        void ShowBilan()
        {
            var ignored = Bilan.Ignored();
            var list = all.Where(p => p.Level == 2 || !ignored.Contains(p.Id)).ToList();      // un danger ne peut pas être masqué
            int hidden = all.Count - list.Count;
            bool danger = list.Any(p => p.Level == 2);
            hero.Glyph(list.Count == 0 ? "\uE73E" : "\uE7BA", list.Count == 0 ? "Good" : danger ? "Bad" : "Warn");
            hero.Say(list.Count == 0 ? "Ton PC est en ordre" : list.Count + (list.Count > 1 ? " points à régler" : " point à régler"), "Sécurité : " + security + "." + (hidden == 0 ? "" : " " + hidden + (hidden > 1 ? " points ignorés" : " point ignoré") + " par toi."));
            again.Visibility = hidden == 0 ? Visibility.Collapsed : Visibility.Visible;
            points.Children.Clear();
            if (list.Count == 0) return;
            points.Children.Add(Rows(list.Select(p =>
            {
                var right = Ui.Row();
                right.VerticalAlignment = VerticalAlignment.Center;
                if (p.Level < 2) right.Children.Add(Do("Ignorer", "Ignorer : " + p.Title, () => { Bilan.Ignore(p.Id); ShowBilan(); }));
                right.Children.Add(Do("Voir", "Voir : " + p.Title, () => Host.Show(p.Page), true));
                return (UIElement)Item(p.Title, p.Detail, right, Glyph(p.Glyph, p.Level == 2 ? "Bad" : "Warn"));
            })));
        }

        // Nom à gauche, valeur et détails à droite.
        static Grid Fact(string name, string value, string detail, string tags, UIElement extra = null)
        {
            var parts = new[] { detail }.Concat((tags ?? "").Split('|')).Where(x => !string.IsNullOrWhiteSpace(x));
            var s = Ui.Stack(Ui.T(value, 13.5, "Text", true), Ui.At(Ui.T(string.Join("  ·  ", parts), 12.5, "Soft"), 0, 1, 0, 0));
            if (extra != null) s.Children.Add(extra);
            return Named(name, s);
        }

        async Task Load()
        {
            var verify = Verify();
            var i = await Task.Run(() => Info.Load());
            double used = i.RamTotal - i.RamAvailable;
            var p = Ui.Stack(Label("Ton PC"), Rows(
                Fact("Windows", i.Os, i.OsDetail, i.OsTags),
                Fact("Processeur", i.Cpu, i.CpuDetail, i.CpuTags),
                Fact("Carte graphique", i.Gpu, i.GpuDetail, i.GpuTags),
                Fact("Mémoire vive", i.RamTotal.ToString("0.0") + " Go", used.ToString("0.0") + " Go utilisés", i.RamTags, Gauge(i.RamTotal > 0 ? used / i.RamTotal : 0)),
                Fact("Carte mère", i.Board, null, i.BoardTags)));
            if (i.Disks.Count > 0)
            {
                p.Children.Add(Label(i.Disks.Count > 1 ? "Disques" : "Disque"));
                p.Children.Add(Rows(i.Disks.Select(d => (UIElement)Fact("(" + d.Letter + ") " + d.Label, d.Free.ToString("0.0") + " Go libres sur " + d.Total.ToString("0.0"), d.Model, d.Bus + "|" + d.Format, Gauge((d.Total - d.Free) / d.Total)))));
            }
            info.Content = p;
            await verify;
        }
    }

    // ------------------------------------------------------------------- Sécurité
    public class SecurityPage : PageBase
    {
        readonly Hero hero;
        readonly StackPanel content = new StackPanel();

        public SecurityPage() : base("Sécurité", "Les protections de Windows et les traces d'infection les plus courantes.")
        {
            Body.Children.Add(hero = new Hero("Vérification en cours...", "", Ui.Btn("Vérifier", "\uE72C", true, () => Host.Do(OnShow))));
            hero.Glyph("\uEA18", "Soft");
            Body.Children.Add(content);
            Body.Children.Add(Rows(
                Item("Analyse hors ligne", "Microsoft Defender analyse le disque avant l'ouverture de Windows. Le PC redémarre.", Do("Lancer", "Lancer l'analyse hors ligne", () => Host.Do(Offline))),
                Item("Sécurité Windows", "L'antivirus et le pare-feu de Windows.", Do("Ouvrir", "Ouvrir Sécurité Windows", () => Host.Launch("windowsdefender:")))));
            Body.Children.Add(Hint("Cette page ne remplace pas une analyse antivirus."));
        }

        public override async Task OnShow()
        {
            var checks = await Host.Busy("Vérification des protections...", () => Security.Run());
            int bad = checks.Count(c => c.Level == 2), warn = checks.Count(c => c.Level == 1), good = checks.Count - bad - warn;
            string color = bad > 0 ? "Bad" : warn > 0 ? "Warn" : "Good";
            hero.Glyph("\uEA18", color);
            hero.Say(bad > 0 ? bad + (bad > 1 ? " dangers à régler" : " danger à régler") : warn > 0 ? warn + (warn > 1 ? " points à vérifier" : " point à vérifier") : "Ton PC est bien protégé", good + (good > 1 ? " protections en ordre" : " protection en ordre") + " sur " + checks.Count + ".");
            content.Children.Clear();
            content.Children.Add(Rows(checks.OrderByDescending(c => c.Level).Select(Line)));
        }

        UIElement Line(Check c)
        {
            string color = c.Level == 0 ? "Good" : c.Level == 1 ? "Warn" : "Bad";
            UIElement right = Value(c.Level == 0 ? "Bon" : c.Level == 1 ? "À vérifier" : "Danger", color);
            if (c.Title.Contains("UAC") && c.Level == 2) right = Do("Activer", "Activer l'UAC", () => Host.Do(async () =>
            {
                var uac = Tweaks.All.Single(t => t.Id == "uac");
                int code = await Host.Busy("Activation...", () => Tweaks.Apply(new[] { uac }, true));
                await OnShow();
                Host.Say(Result(code, "UAC activé. Redémarre le PC pour terminer."));
            }), true);
            return Item(c.Title, c.Detail, right, Glyph(c.Level == 0 ? "\uE73E" : "\uE7BA", color));
        }

        async Task Offline()
        {
            if (!Host.Ask("Analyse Microsoft Defender hors ligne", "Le PC va redémarrer tout de suite, puis analyser le disque avant d'ouvrir Windows. Compte environ 15 minutes.\n\nEnregistre ton travail et ferme tes applis avant de continuer.", "Redémarrer et analyser")) return;
            int code = await Host.Busy("Préparation de l'analyse...", () => Sys.RunElevated("--offline"));
            Host.Say(code == 2 ? "L'analyse n'a pas pu démarrer. Lance-la depuis Sécurité Windows, dans les options d'analyse." : Result(code, "Le PC va redémarrer."));
        }
    }

    // ----------------------------------------------------------------- Paramètres
    public class SettingsPage : PageBase
    {
        readonly WrapPanel colors = new WrapPanel();
        readonly CheckBox tray = Ui.Switch("Icône près de l'horloge", false), hotkey = Ui.Switch("Raccourci Ctrl+Alt+J", true), check = Ui.Switch("Rechercher les mises à jour", true);
        readonly TextBlock hotkeyText = Ui.At(Ui.T("", 12.5, "Soft"), 0, 1, 0, 0);

        public SettingsPage() : base("Paramètres", "Les réglages d'IXIHUB lui-même.")
        {
            Body.Children.Add(new Hero("IXIHUB " + Updater.Mine.ToString(3), "IXIHUB demande toujours avant d'installer une mise à jour.", Ui.Btn("Rechercher une mise à jour", "\uE72C", true, () => Host.Do(() => Host.CheckUpdate(true)))));

            Body.Children.Add(Label("Apparence"));
            var sound = Ui.Switch("Son à l'ouverture", Prefs.Sound);
            sound.Click += (s, e) => { Prefs.Sound = sound.IsChecked == true; Host.Say(Prefs.Sound ? "Le son jouera à la prochaine ouverture." : "IXIHUB s'ouvrira sans son."); };
            Body.Children.Add(Rows(Named("Couleur", colors), Item("Son à l'ouverture", "Le bruit de la potion quand IXIHUB s'ouvre.", sound)));

            Body.Children.Add(Label("Près de l'horloge"));
            tray.Click += (s, e) => Host.Do(SetTray);
            hotkey.Click += (s, e) => Host.Do(SetHotkey);
            var keys = Ui.Stack(Ui.T("Raccourci Ctrl+Alt+J", 13.5), hotkeyText);
            keys.VerticalAlignment = VerticalAlignment.Center;
            Body.Children.Add(Rows(
                Item("Icône près de l'horloge", "Température de la carte graphique, état d'Internet et session de jeu en un clic. Elle se lance avec Windows et utilise très peu de mémoire.", tray),
                Ui.Line(null, keys, hotkey)));

            Body.Children.Add(Label("Mises à jour"));
            check.IsChecked = Prefs.UpdateCheck;
            check.Click += (s, e) => { Prefs.UpdateCheck = check.IsChecked == true; Host.Say(Prefs.UpdateCheck ? "IXIHUB regardera s'il existe une nouvelle version à chaque ouverture." : "IXIHUB ne cherchera plus de nouvelle version tout seul."); };
            Body.Children.Add(Rows(Item("Rechercher à l'ouverture", "IXIHUB te prévient quand une nouvelle version existe.", check)));
            ShowColors();
        }

        void ShowColors()
        {
            colors.Children.Clear();
            for (int i = 0; i < Palette.Names.Length; i++)
            {
                int n = i;
                bool on = Prefs.Color == i;
                var b = Small(Palette.Names[i], "Couleur " + Palette.Names[i], on, () => { Prefs.Color = n; Palette.Apply(Ui.Theme, n); ShowColors(); Host.Say("Couleur « " + Palette.Names[n] + " » choisie."); });
                // Pastille de la couleur, sauf sur le bouton choisi qui la porte déjà.
                if (!on)
                {
                    var label = (UIElement)b.Content;
                    b.Content = null;
                    b.Content = Ui.Row(new Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(Palette.Swatch(i)), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }, label);
                }
                colors.Children.Add(b);
            }
        }

        public override Task OnShow() { Sync(); return Task.FromResult(0); }

        void Sync()
        {
            bool running = Tray.Job.Running;
            tray.IsChecked = running;
            hotkey.IsChecked = Prefs.Hotkey;
            bool taken = running && Prefs.Hotkey && Prefs.Int("RaccourciPris", 0) == 1;
            hotkeyText.Text = !running ? "Démarre ou termine la session de jeu, même en plein jeu. Marche quand l'icône près de l'horloge est active."
                : taken ? "Un autre programme utilise déjà Ctrl+Alt+J : le raccourci ne peut pas marcher."
                : "Démarre ou termine la session de jeu, même en plein jeu. Les applis cochées dans Session de jeu se ferment sans te demander.";
            hotkeyText.Foreground = Ui.B(taken ? "Warn" : "Soft");
        }

        async Task SetTray()
        {
            bool want = tray.IsChecked == true;
            await Host.Busy(want ? "Ajout de l'icône..." : "Retrait de l'icône...", () => { if (want) Tray.Job.Start(); else Tray.Job.Stop(); return 0; });
            Sync();
            Host.Say(Tray.Job.Running == want ? (want ? "L'icône est près de l'horloge. Si tu ne la vois pas, clique sur la petite flèche ^." : "Icône retirée.") : "Le changement n'a pas pu être fait.");
        }

        async Task SetHotkey()
        {
            Prefs.Hotkey = hotkey.IsChecked == true;
            if (Tray.Job.Running) await Host.Busy("Mise à jour du raccourci...", () => { Tray.Job.Stop(); Tray.Job.Start(); System.Threading.Thread.Sleep(500); return 0; });
            Sync();
            Host.Say(Prefs.Hotkey ? (Tray.Job.Running ? "Raccourci actif : Ctrl+Alt+J." : "Active aussi l'icône près de l'horloge pour que le raccourci marche.") : "Raccourci coupé.");
        }
    }

    // -------------------------------------------------------- Crédits et updates
    public class CreditsPage : PageBase
    {
        static string License()
        {
            using (var r = new System.IO.StreamReader(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("PresentMon-LICENCE.txt"))) return r.ReadToEnd();
        }

        readonly TabBar tabs;
        readonly StackPanel content = new StackPanel();

        public CreditsPage() : base("Crédits et updates", "Qui a fait IXIHUB, et ce qui est nouveau.")
        {
            var logo = Ui.Pixels(Ui.Logo().Decoder.Frames.First(f => f.PixelWidth == 48 || f.PixelWidth == 32), 48);
            logo.Margin = new Thickness(0, 0, 16, 0);
            var text = Ui.Stack(Ui.T("IXIHUB " + Updater.Mine.ToString(3), 17, "Text", true), Ui.At(Ui.T("Me contacter sur Discord : ixi9545", 12.5, "Soft"), 0, 3, 0, 0));
            text.VerticalAlignment = VerticalAlignment.Center;
            Body.Children.Add(Panel(Ui.Line(logo, text, null)));
            Body.Children.Add(tabs = new TabBar(Fill, "Nouveautés", "Crédits", "Inspirations"));
            Body.Children.Add(content);
            Fill();
        }

        void Fill()
        {
            content.Children.Clear();
            if (tabs.Current == 0) content.Children.Add(Rows(News.Items.Select(n => (UIElement)Item(n[1], n[2], null, Glyph(n[0], "Accent")))));
            else if (tabs.Current == 1) content.Children.Add(Rows(
                Item("Lucas A.", "Idée et direction : le nom, le logo, le style et le choix des fonctions.", null, Glyph("\uE77B", "Accent")),
                Item("Réalisé à 30 % par Lucas A. et à 70 % avec l'IA", "Lucas A. : les idées, le style et les choix. Claude (Anthropic) : l'écriture du code.", null, Glyph("\uE943", "Accent")),
                Item("PresentMon, d'Intel", "L'outil libre qui lit les images pour le Test de FPS. Il est inclus tel quel dans IXIHUB, avec sa licence MIT.", Do("Lire la licence", () => Host.Ask("Licence de PresentMon", License(), "Fermer")), Glyph("\uE9D2", "Accent")),
                Item("Photos des fonds d'écran", "Libres de droits (CC0 ou domaine public), trouvées sur Wikimedia Commons. Merci à ceux qui les ont prises.", Do("Voir les auteurs", () => Host.Ask("Auteurs des photos", string.Join("\n", Fonds.Library.Builtin().Where(w => w.IsPhoto).Select(w => w.Title + " : " + w.Credit)), "Fermer")), Glyph("\uE91B", "Accent")),
                Item("WebView2, de Microsoft", "Le moteur qui affiche l'overlay Discord.", null, Glyph("\uE774", "Accent"))));
            else content.Children.Add(Rows(
                Item("optimizerDuck", "L'idée de réunir les réglages de Windows au même endroit, et le style des débuts.", null, Glyph("\uE790", "Accent")),
                Item("RAMMap, de Microsoft Sysinternals", "La page Mémoire, pour vider le cache de la mémoire vive.", null, Glyph("\uE950", "Accent")),
                Item("SetTimerResolution et MeasureSleep", "La page Latence, pour régler et mesurer le minuteur de Windows.", null, Glyph("\uE916", "Accent"))));
        }
    }
}
