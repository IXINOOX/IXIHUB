// Page « Fonds d'écran » : l'interrupteur, un grand aperçu qui bouge, puis la galerie.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace IXIHUB.Fonds
{
    // Dessine l'aperçu en dehors de l'écran, seulement quand la page est ouverte.
    class Previewer
    {
        public const int W = 960, H = 340;
        public readonly WriteableBitmap Image = new WriteableBitmap(W, H, 96, 96, PixelFormats.Bgr32, null);
        public volatile Wallpaper Current;
        public volatile bool Active;
        public volatile float HandX, HandY; public volatile bool Over;     // la souris sur l'aperçu (0..1, depuis le haut)
        public Action<string> Failed;       // appelée sur le fil de la page
        readonly Dispatcher ui;
        Thread thread;

        public Previewer(Dispatcher d) { ui = d; }

        public void Start()
        {
            Active = true;
            if (thread != null && thread.IsAlive) return;
            thread = new Thread(Run) { IsBackground = true, Name = "aperçu des fonds" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        void Run()
        {
            var win = new SurfaceWindow(new System.Drawing.Rectangle(0, 0, 16, 16), false);
            IntPtr dc = Win.GetDC(win.Handle), rc = IntPtr.Zero;
            Scene scene = null;
            try
            {
                rc = GL.CreateContext(dc);
                var post = new Post();
                var small = new Target(false);
                var buffer = new byte[W * H * 4];
                var sw = Stopwatch.StartNew();
                double last = 0;
                Wallpaper bad = null;
                float stir = 0, near = 0, lhx = .5f, lhy = .5f;
                while (Active)
                {
                    System.Windows.Forms.Application.DoEvents();
                    var w = Current;
                    if (w == null || w == bad) { Thread.Sleep(50); continue; }
                    double now = sw.Elapsed.TotalSeconds;
                    var f = new Frame { Dt = Math.Min(.1, now - last), Mx = .5f, My = .5f };
                    last = now;
                    float hx = HandX, hy = 1 - HandY, dt = (float)f.Dt; bool over = Over && Wallpaper.Mouse;
                    float moved = (float)Math.Sqrt((hx - lhx) * (hx - lhx) * W * W / (float)(H * H) + (hy - lhy) * (hy - lhy)) / Math.Max(.001f, dt);
                    lhx = hx; lhy = hy;
                    float want = over ? Math.Min(1, moved / 1.2f) : 0;
                    stir = want > stir ? stir + (want - stir) * Math.Min(1, dt * 8) : stir * (float)Math.Exp(-dt * 1.3);
                    near += ((over ? 1 : 0) - near) * Math.Min(1, dt * 3);
                    f.Hx = hx; f.Hy = hy; f.Stir = stir < .002f ? 0 : stir; f.Near = near; f.T = now;
                    try
                    {
                        if (scene == null || scene.W != w || scene.Dance != (Wallpaper.Music && !scene.UsesAudio)) { if (scene != null) scene.Dispose(); scene = null; scene = new Scene(w, 20); }
                        Paint(scene, post, small, W, H, buffer, f);
                    }
                    catch (Exception e)     // fichier illisible ou carte graphique trop ancienne : dit dans la page
                    {
                        bad = w;
                        string m = e.Message;
                        ui.BeginInvoke((Action)(() => { if (Failed != null && Current == w) Failed(m); }));
                        continue;
                    }
                    try { ui.Invoke((Action)(() => { if (Current == w) Image.WritePixels(new Int32Rect(0, 0, W, H), buffer, W * 4, 0); }), TimeSpan.FromSeconds(1), DispatcherPriority.Render); }
                    catch (TimeoutException) { }
                    catch (TaskCanceledException) { return; }       // IXIHUB se ferme
                    int rest = (int)((.033 - (sw.Elapsed.TotalSeconds - now)) * 1000);
                    if (rest > 0) Thread.Sleep(rest);
                }
                small.Dispose();
            }
            catch (Exception e)
            {
                string m = e.Message;
                ui.BeginInvoke((Action)(() => { if (Failed != null) Failed(m); }));
            }
            finally
            {
                if (scene != null) scene.Dispose();
                GL.wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
                if (rc != IntPtr.Zero) GL.wglDeleteContext(rc);
                Win.ReleaseDC(win.Handle, dc);
                win.DestroyHandle();
            }
        }

        // Rendu au double de la taille puis réduction, pour des bords nets.
        public static void Paint(Scene s, Post post, Target o, int w, int h, byte[] buffer, Frame f)
        {
            var t = s.Render(w * 2, h * 2, f);
            o.Bind(w, h);
            post.Draw(t, null, 1, o.Fbo, w, h, 1, true, f, s.Dance ? Audio.Beat : 0);
            GL.glPixelStorei(0x0D05, 4);
            GL.glReadPixels(0, 0, w, h, 0x80E1, 0x1401, buffer);
        }
    }

    public class WallPage : PageBase
    {
        readonly CheckBox on = Ui.Switch("Fonds animés", false);
        readonly Hero hero;
        readonly StackPanel screens = new StackPanel(), choices = new StackPanel(), actions = Ui.Row();
        readonly TextBlock title = Ui.T("", 18, "Text", true), credit = Ui.T("", 12.5, "Text");
        readonly TabBar tabs;
        readonly Previewer view;
        List<Wallpaper> all = new List<Wallpaper>();
        readonly Dictionary<string, ImageSource> thumbs = new Dictionary<string, ImageSource>();
        Wallpaper chosen, daylight;
        string device = "*";

        public WallPage() : base("Fonds d'écran", "Des photos 4K et des animations qui bougent, derrière tes icônes.")
        {
            Body.Children.Add(hero = new Hero("Fonds animés", "", on));
            hero.Under.Children.Add(screens);
            on.Click += (s, e) => Host.Do(SetOn);

            view = new Previewer(Dispatcher);
            view.Failed = m => { credit.Text = "Aperçu impossible : " + (m.Length > 160 ? m.Substring(0, 160) + "..." : m); };
            var picture = new Border { CornerRadius = new CornerRadius(8), Height = 320, Background = new ImageBrush(view.Image) { Stretch = Stretch.UniformToFill } };
            var shade = new Border { CornerRadius = new CornerRadius(0, 0, 8, 8), VerticalAlignment = VerticalAlignment.Bottom, Padding = new Thickness(18, 30, 14, 14), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(215, 0, 0, 0), 90) };
            actions.VerticalAlignment = VerticalAlignment.Bottom;
            credit.TextTrimming = TextTrimming.CharacterEllipsis;
            credit.MaxHeight = 36;
            shade.Child = Ui.Line(null, Ui.Stack(title, Ui.At(credit, 0, 2, 0, 0)), actions);
            var frame = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            frame.Children.Add(picture);
            frame.Children.Add(shade);
            // La souris sur l'aperçu : pour essayer les remous sans aller sur le bureau.
            frame.MouseMove += (s, e) => { var p = e.GetPosition(frame); view.HandX = (float)(p.X / Math.Max(1, frame.ActualWidth)); view.HandY = (float)(p.Y / Math.Max(1, frame.ActualHeight)); view.Over = true; };
            frame.MouseLeave += (s, e) => view.Over = false;
            Anim.Arrives(frame);
            Body.Children.Add(frame);

            Body.Children.Add(tabs = new TabBar(Build, "Photos 4K", "Animations", "Mes fichiers", "Réglages"));
            Body.Children.Add(choices);
        }

        public override async Task OnShow()
        {
            if (all.Count == 0) all = await Task.Run(() => Library.Builtin());
            all = all.Where(w => !w.Mine).Concat(Library.Added()).ToList();
            Wallpaper.Music = Wall.Music; Wallpaper.Mouse = Wall.MouseOn;
            // « Selon l'heure » : la carte prend la photo du moment, sans repartir de zéro si elle n'a pas changé.
            var card = Daylight.Card(all);
            if (daylight == null || card == null || daylight.Now != card.Now) { daylight = card; thumbs.Remove(Daylight.Id); }
            if (chosen != null && chosen.Id == Daylight.Id && daylight != null) chosen = daylight;
            if (chosen == null || Get(chosen.Id) == null)
            {
                string id;
                var d = Wall.Choices();
                chosen = (d.TryGetValue("*", out id) || (id = d.Values.FirstOrDefault()) != null ? Get(id) : null) ?? all[0];
                tabs.Select(chosen.Mine ? 2 : chosen.IsPhoto ? 0 : 1);
            }
            Look(chosen);
            Build();
            view.Start();
            await LoadThumbs();
        }
        public override void OnHide() { view.Active = false; }

        // ----- État -----

        void Sync()
        {
            bool running = Wall.Job.Running;
            on.IsChecked = running;
            string error = running ? Prefs.Text("FondsErreur") ?? "" : "", rival = Rival();
            if (error != "") hero.Say(null, error.Length > 180 ? error.Substring(0, 180) + "..." : error, "Warn");
            else if (rival != null) hero.Say(null, rival + " est ouvert : ferme-le, sinon les deux se mélangent.", "Warn");
            else hero.Say(null, running ? "Allumé. Il démarre avec Windows et s'arrête pendant tes jeux." : "Éteint. Ton fond d'écran Windows est toujours là.");

            screens.Children.Clear();
            var list = Screens.List();
            if (list.Count < 2) { device = "*"; return; }
            if (device != "*" && !list.Any(s => s.Device == device)) device = "*";
            var row = new WrapPanel();
            row.Children.Add(Small("Tous", "Écran : Tous", device == "*", () => { device = "*"; Refresh(); }));
            foreach (var s in list) { var one = s; row.Children.Add(Small(s.Name, "Écran : " + s.Name, device == s.Device, () => { device = one.Device; Refresh(); })); }
            screens.Children.Add(new Border { Height = 1, Background = Ui.B("Line"), Margin = new Thickness(0, 12, 0, 8) });
            screens.Children.Add(Named("Pour l'écran", row));
        }

        static string Rival()
        {
            foreach (var n in new[] { "wallpaper64", "wallpaper32" })
                foreach (var p in Process.GetProcessesByName(n)) { p.Dispose(); return "Wallpaper Engine"; }
            Mutex m;
            if (Mutex.TryOpenExisting("Mirage.Instance", out m)) { m.Dispose(); return "Mirage"; }
            return null;
        }

        // Le fond en place sur l'écran choisi.
        string Placed()
        {
            string id;
            var d = Wall.Choices();
            return d.TryGetValue(device, out id) || d.TryGetValue("*", out id) ? id : null;
        }

        void Refresh() { Look(chosen); Build(); }

        Wallpaper Get(string id) { return id == Daylight.Id ? daylight : Library.Find(all, id); }

        void Look(Wallpaper w)
        {
            chosen = w;
            view.Current = w;
            title.Text = w.Title;
            credit.Text = w.Id == Daylight.Id ? "Change tout seul : aube, journée, soir et nuit. En ce moment, " + Daylight.Names[Daylight.Period(DateTime.Now)] + " : " + w.Now.Title + "."
                : w.IsPhoto ? "Photo : " + w.Credit + " (" + w.License + ")" : w.Mine ? w.Path : "Animation calculée en direct, nette sur tous les écrans";
            actions.Children.Clear();
            if (w.IsPhoto) actions.Children.Add(Do("Voir l'original", () => Host.Launch(w.Page)));
            if (w.Mine) actions.Children.Add(Do("Retirer", "Retirer " + w.Title, () => Host.Do(() => Remove(w))));
            bool here = Wall.Job.Running && Placed() == w.Id;
            var put = Do(here ? "En place" : "Mettre ce fond", "Mettre ce fond", () => Host.Do(() => Put(w)), true);
            put.IsEnabled = !here;
            actions.Children.Add(put);
        }

        // ----- Actions -----

        async Task SetOn()
        {
            if (on.IsChecked == true)
            {
                string id = Placed();
                var w = id == null ? null : Get(id);
                await Put(w ?? chosen);
            }
            else
            {
                await Host.Busy("Arrêt...", () => { Wall.Job.Stop(); return 0; });
                Refresh();
                Host.Say("Fonds animés éteints. Ton fond d'écran Windows est revenu.");
            }
        }

        async Task Put(Wallpaper w)
        {
            try
            {
                Wall.Choose(device, w.Id);
                if (Wall.Job.Running) Wall.Reload(); else await Host.Busy("Démarrage...", () => { Wall.Job.Start(); return 0; });
            }
            finally { Refresh(); }
            Host.Say(Wall.Job.Running ? "« " + w.Title + " » est en place." : "Les fonds animés n'ont pas pu démarrer.");
            await Task.Delay(1500);
            Sync();     // une erreur de la carte graphique arrive juste après
        }

        async Task Remove(Wallpaper w)
        {
            Library.SaveAdded(Library.Added().Where(x => x.Id != w.Id).Select(x => x.Path));
            Wall.Forget(w.Id);
            if (Wall.Job.Running)
            {
                if (Wall.Choices().Count == 0) await Host.Busy("Arrêt...", () => { Wall.Job.Stop(); return 0; });
                else Wall.Reload();
            }
            all.Remove(w);
            Look(all[0]);
            Build();
            Host.Say("Retiré de la liste. Ton fichier n'est pas supprimé.");
        }

        async Task AddFile()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Choisir une image ou une vidéo", Filter = Wallpaper.Filter, Multiselect = true };
            if (d.ShowDialog(Host) != true) return;
            var good = d.FileNames.Select(Wallpaper.FromFile).Where(w => w != null).ToList();
            if (good.Count == 0) { Host.Say("Ce type de fichier n'est pas pris en charge."); return; }
            Library.SaveAdded(Library.Added().Select(w => w.Path).Concat(good.Select(w => w.Path)));
            all = all.Where(w => !w.Mine).Concat(Library.Added()).ToList();
            Look(Library.Find(all, good[0].Id) ?? chosen);
            Build();
            await LoadThumbs();
        }

        void Set(string pref, int value) { Prefs.SetInt(pref, value); Wallpaper.Speed = Wall.Speed / 100f; Wallpaper.Bright = Wall.Bright / 100f; Wallpaper.Music = Wall.Music; Wallpaper.Mouse = Wall.MouseOn; Wall.Reload(); Build(); }

        // ----- Contenu des onglets -----

        void Build()
        {
            Sync();
            choices.Children.Clear();
            tabs.Action();
            switch (tabs.Current)
            {
                case 0:
                    Gallery((daylight != null ? new[] { daylight } : new Wallpaper[0]).Concat(all.Where(w => w.IsPhoto)));
                    choices.Children.Add(Hint("Photos libres de droits, trouvées sur Wikimedia Commons. Elles sont rangées dans IXIHUB : pas besoin d'Internet."));
                    break;
                case 1: Gallery(all.Where(w => !w.IsPhoto && !w.Mine)); break;
                case 2:
                    tabs.Action(Do("Ajouter un fichier", () => Host.Do(AddFile)));
                    var mine = all.Where(w => w.Mine).ToList();
                    if (mine.Count > 0) Gallery(mine);
                    else choices.Children.Add(Rows(Item("Rien pour l'instant", "Ajoute une image, un GIF ou une vidéo de ton PC. Une image bouge un tout petit peu toute seule.", null, Glyph("\uE8B9"))));
                    break;
                default: Options(); break;
            }
        }

        void Gallery(IEnumerable<Wallpaper> list)
        {
            string placed = Wall.Job.Running ? Placed() : null;
            var g = new UniformGrid { Columns = 4, Margin = new Thickness(-5, 0, -5, 6) };
            foreach (var w in list) g.Children.Add(Card(w, w.Id == placed));
            choices.Children.Add(g);
        }

        UIElement Card(Wallpaper w, bool placed)
        {
            ImageSource src;
            thumbs.TryGetValue(w.Id, out src);
            var pic = new Border { Height = 118, CornerRadius = new CornerRadius(6, 6, 0, 0), Background = src != null ? (Brush)new ImageBrush(src) { Stretch = Stretch.UniformToFill } : Ui.B("Chip") };
            if (src == null) pic.Child = new TextBlock { Text = w.Kind == Kind.Video ? "\uE714" : "\uE91B", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 22, Foreground = Ui.B("Soft"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (w.Id == Daylight.Id)
                pic.Child = new Border { CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), Padding = new Thickness(9, 4, 10, 4), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                    Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = "\uE823", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) }, new TextBlock { Text = "Change avec l'heure", FontSize = 11.5, Foreground = Brushes.White } } } };
            var name = Ui.T(w.Title, 12.5);
            name.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.ToolTip = w.Title;
            UIElement mark = placed ? Ui.Icon("\uE73E", 12, "Accent") : null;
            var card = Ui.Stack(pic, Ui.At(Ui.Line(null, name, mark), 10, 7, 10, 8));
            bool selected = chosen != null && w.Id == chosen.Id;
            var b = new Button { Style = Ui.S("Btn"), Height = double.NaN, Padding = new Thickness(0), Margin = new Thickness(5), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, Background = Ui.B("Card") };
            b.Content = new Border { BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(7), BorderBrush = selected ? Ui.B("Accent") : Brushes.Transparent, Child = card };
            AutomationProperties.SetName(b, "Fond : " + w.Title);
            AutomationProperties.SetItemStatus(b, placed ? "En place" : selected ? "Choisi" : "");
            b.Click += (s, e) => { Look(w); Build(); };
            return b;
        }

        void Options()
        {
            choices.Children.Add(Rows(
                Pick("Mouvement", new[] { "Calme", "Normal", "Rapide" }, Array.IndexOf(Wall.Speeds, Wall.Speed), i => Set("FondsVitesse", Wall.Speeds[i])),
                Pick("Lumière", new[] { "Sombre", "Douce", "Normale" }, Array.IndexOf(Wall.Brights, Wall.Bright), i => Set("FondsLumiere", Wall.Brights[i])),
                Pick("Fluidité", new[] { "30 images/s", "60 images/s" }, Wall.Fps == 30 ? 0 : 1, i => Set("FondsIps", i == 0 ? 30 : 60))));
            var rows = new List<UIElement> { Toggle("Pause pendant un jeu", "Quand un jeu ou une vidéo est en plein écran, tous les fonds s'arrêtent.", "FondsPauseJeu", Wall.InGame) };
            if (System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)
                rows.Add(Toggle("Pause sur batterie", "Pour garder de l'autonomie.", "FondsPauseBatterie", Wall.Battery));
            choices.Children.Add(Rows(rows));
            choices.Children.Add(Rows(
                Toggle("Danse sur la musique", "Les lumières et les particules battent au rythme du son de ton PC : musique, vidéo ou jeu. Rien n'est enregistré.", "FondsMusique", Wall.Music),
                Toggle("Réagit à la souris", "Sur le bureau, l'image ondule comme de l'eau derrière ta souris, et les particules s'écartent.", "FondsSouris", Wall.MouseOn)));
            choices.Children.Add(Hint("Le fond s'arrête aussi quand une fenêtre le cache entièrement. Si ta carte graphique peine, les animations baissent leur définition tout seuls."));
        }

        Grid Pick(string name, string[] labels, int current, Action<int> set)
        {
            var row = new WrapPanel();
            for (int i = 0; i < labels.Length; i++) { int n = i; row.Children.Add(Small(labels[i], name + " : " + labels[i], i == current, () => set(n))); }
            return Named(name, row);
        }

        Grid Toggle(string name, string text, string pref, bool value)
        {
            var sw = Ui.Switch(name, value);
            sw.Click += (s, e) => Set(pref, sw.IsChecked == true ? 1 : 0);
            return Item(name, text, sw);
        }

        // Les vignettes sont lues en arrière-plan, puis affichées d'un coup.
        async Task LoadThumbs()
        {
            var todo = all.Where(w => !thumbs.ContainsKey(w.Id)).ToList();
            if (daylight != null && !thumbs.ContainsKey(Daylight.Id)) todo.Add(daylight);
            if (todo.Count == 0) return;
            var found = await Task.Run(() => todo.Select(w => new { w.Id, Image = Thumb(w) }).ToList());
            foreach (var f in found) thumbs[f.Id] = f.Image;
            Build();
        }

        static ImageSource Thumb(Wallpaper w)
        {
            if (w.Mine && w.Kind != Kind.Image && w.Kind != Kind.Gif) return null;
            try
            {
                using (var s = w.Mine ? w.Open() : System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream((w.Now ?? w).Id + "-mini.jpg"))
                {
                    if (s == null) return null;
                    var b = new BitmapImage();
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.DecodePixelWidth = 420;
                    b.StreamSource = s;
                    b.EndInit();
                    b.Freeze();
                    return b;
                }
            }
            catch (Exception) { return null; }      // image illisible : une icône à la place
        }
    }
}
