// Fenêtre principale : barre de titre, menu latéral, message du bas, éléments communs aux pages.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace IXIHUB
{
    // Petits constructeurs d'éléments, pour garder des pages lisibles.
    public static class Ui
    {
        public static readonly ResourceDictionary Theme = LoadTheme();
        static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        static ResourceDictionary LoadTheme()
        {
            ResourceDictionary d;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")) d = (ResourceDictionary)XamlReader.Load(s);
            Palette.Apply(d, Prefs.Color);
            return d;
        }

        // Logo en pixels : aucun lissage, pour garder des bords nets.
        public static Image Pixels(BitmapSource source, double size)
        {
            var i = new Image { Source = source, Width = size, Height = size, Margin = new Thickness(12, 0, 6, 0), SnapsToDevicePixels = true };
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.NearestNeighbor);
            return i;
        }

        public static BitmapFrame Logo()
        {
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("IXIHUB.ico");
            var b = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            return b;
        }

        public static Brush B(string key) { return (Brush)Theme[key]; }
        public static Style S(string key) { return (Style)Theme[key]; }

        public static TextBlock T(string text, double size = 13, string color = "Text", bool bold = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }

        public static TextBlock Icon(string glyph, double size = 16, string color = "Text")
        {
            return new TextBlock { Text = glyph, FontFamily = Icons, FontSize = size, Foreground = B(color), VerticalAlignment = VerticalAlignment.Center };
        }

        public static T2 At<T2>(T2 e, double left, double top, double right, double bottom) where T2 : FrameworkElement { e.Margin = new Thickness(left, top, right, bottom); return e; }

        public static StackPanel Stack(params UIElement[] items) { var p = new StackPanel(); foreach (var i in items) p.Children.Add(i); return p; }
        public static StackPanel Row(params UIElement[] items) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var i in items) p.Children.Add(i); return p; }

        public static Button Btn(string text, string glyph, bool primary, Action click)
        {
            string color = primary ? "OnAccent" : "Text";
            var row = Row();
            if (glyph != null) row.Children.Add(At(Icon(glyph, 14, color), 0, 0, 8, 0));
            row.Children.Add(T(text, 13, color));
            var b = new Button { Content = row, Style = S(primary ? "BtnPrimary" : "Btn"), Margin = new Thickness(8, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(b, text);
            b.Click += (s, e) => click();
            return b;
        }

        public static Border Chip(string text, string color = "Text")
        {
            return new Border { Background = B("Chip"), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 6, 4), Child = T(text, 11.5, color) };
        }

        // Icône à gauche, contenu au centre, commande à droite.
        public static Grid Line(UIElement left, UIElement middle, UIElement right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var parts = new[] { left, middle, right };
            for (int i = 0; i < 3; i++) if (parts[i] != null) { Grid.SetColumn(parts[i], i); g.Children.Add(parts[i]); }
            return g;
        }

        public static Grid Columns(double gap, params UIElement[] items)
        {
            var g = new Grid();
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetColumn(items[i], i * 2);
                g.Children.Add(items[i]);
            }
            return g;
        }

        public static CheckBox Switch(string name, bool on)
        {
            var c = new CheckBox { Style = S("Switch"), IsChecked = on, Margin = new Thickness(16, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(c, name);
            return c;
        }

        public static string Size(long bytes)
        {
            double mo = bytes / 1048576.0;
            return mo >= 1024 ? (mo / 1024).ToString("0.0") + " Go" : mo >= 1 ? mo.ToString("0") + " Mo" : bytes > 0 ? "moins de 1 Mo" : "0 Mo";
        }
    }

    public abstract partial class PageBase : StackPanel
    {
        public MainWindow Host;
        protected readonly StackPanel Body = new StackPanel();

        protected PageBase(string title, string intro)
        {
            Margin = new Thickness(36, 28, 36, 28);
            var head = Ui.Stack(Ui.T(title, 26, "Text", true));
            if (intro != null) head.Children.Add(Ui.At(Ui.T(intro, 13, "Soft"), 0, 4, 24, 0));
            Children.Add(Ui.At(head, 0, 0, 0, 20));
            Children.Add(Body);
        }

        public virtual Task OnShow() { return Task.FromResult(0); }
        public virtual void OnHide() { }

        protected static string Result(int code, string done)
        {
            return code == 0 ? done : code == 1 ? "Autorisation refusée : rien n'a été modifié." : "Le changement n'a pas pu être fait entièrement.";
        }
    }

    public class MainWindow : Window
    {
        readonly Dictionary<string, PageBase> pages = new Dictionary<string, PageBase>();
        readonly Dictionary<string, RadioButton> nav = new Dictionary<string, RadioButton>();
        readonly List<TextBlock> navTexts = new List<TextBlock>();
        readonly ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        readonly Border toast = new Border { Visibility = Visibility.Collapsed };
        readonly TextBlock toastText = Ui.T("", 13);
        readonly ProgressBar busyBar = new ProgressBar { Height = 3, Visibility = Visibility.Hidden };
        readonly DispatcherTimer toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        readonly ColumnDefinition sideColumn = new ColumnDefinition { Width = new GridLength(226) };
        readonly Grid frame = new Grid();
        PageBase current;
        RadioButton selected;
        bool busy;

        public MainWindow()
        {
            // Les "await" doivent revenir sur ce fil, même avant le lancement de la boucle de messages.
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
            Title = "IXIHUB";
            Icon = Ui.Logo();
            Resources.MergedDictionaries.Add(Ui.Theme);
            Width = 1240; Height = 880; MinWidth = 980; MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            Background = Ui.B("Side");
            Foreground = Ui.B("Text");
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 40, GlassFrameThickness = new Thickness(0, 1, 0, 0), ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });

            frame.RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
            frame.RowDefinitions.Add(new RowDefinition());
            frame.Background = Ui.B("Side");
            frame.Children.Add(TitleBar());

            var main = new Grid();
            main.ColumnDefinitions.Add(sideColumn);
            main.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(main, 1);
            frame.Children.Add(main);
            main.Children.Add(Side());

            toast.Background = Ui.B("Chip");
            toast.CornerRadius = new CornerRadius(6);
            toast.Padding = new Thickness(16, 11, 16, 11);
            toast.Margin = new Thickness(36, 0, 36, 16);
            toast.HorizontalAlignment = HorizontalAlignment.Center;
            toast.VerticalAlignment = VerticalAlignment.Bottom;
            toast.BorderBrush = Ui.B("Soft");
            toast.BorderThickness = new Thickness(1);
            toast.Child = toastText;
            System.Windows.Automation.AutomationProperties.SetLiveSetting(toastText, AutomationLive);
            toastTimer.Tick += (s, e) => { toastTimer.Stop(); if (!busy) toast.Visibility = Visibility.Collapsed; };
            busyBar.VerticalAlignment = VerticalAlignment.Top;

            var content = new Grid();
            var column = new DockPanel();
            var bar = UpdateBar();
            DockPanel.SetDock(bar, Dock.Top);
            column.Children.Add(bar);
            column.Children.Add(scroll);
            content.Children.Add(column);
            content.Children.Add(busyBar);
            content.Children.Add(toast);
            var area = new Border { Background = Ui.B("Page"), CornerRadius = new CornerRadius(8, 0, 0, 0), Child = content };
            Grid.SetColumn(area, 1);
            main.Children.Add(area);
            Content = frame;

            StateChanged += (s, e) => frame.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
            SizeChanged += (s, e) => { if (ActualWidth < 1080) Collapse(true); };
            Loaded += (s, e) => { if (current != null) return; Anim.Intro(this); Show("accueil"); AfterOpen(); };
            Anim.PrepareIntro(this);
        }

        const System.Windows.Automation.AutomationLiveSetting AutomationLive = System.Windows.Automation.AutomationLiveSetting.Polite;

        UIElement TitleBar()
        {
            var potion = Ui.Pixels(Ui.Logo().Decoder.Frames.First(f => f.PixelWidth == 32), 32);
            var logo = new Border { Background = Brushes.Transparent, Child = potion };
            WindowChrome.SetIsHitTestVisibleInChrome(logo, true);
            logo.MouseEnter += (s, e) => Anim.Shake(potion);
            var name = Ui.Row(logo, Ui.T("IXIHUB", 13, "Text", true), Ui.At(Ui.T("[v" + Updater.Mine.ToString(3) + "]", 12, "Soft"), 8, 0, 0, 0));
            foreach (FrameworkElement c in name.Children) c.VerticalAlignment = VerticalAlignment.Center;
            var buttons = Ui.Row(
                Caption("", "Réduire", () => WindowState = WindowState.Minimized),
                Caption("", "Agrandir", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized),
                Caption("", "Fermer", Close));
            return Ui.Line(null, name, buttons);
        }

        static Button Caption(string glyph, string label, Action click)
        {
            var b = new Button { Style = Ui.S("BtnTitle"), Content = Ui.Icon(glyph, 10), ToolTip = label };
            System.Windows.Automation.AutomationProperties.SetName(b, label);
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            b.Click += (s, e) => click();
            return b;
        }

        UIElement Side()
        {
            var top = new StackPanel();
            var menu = new Button { Style = Ui.S("Btn"), Background = Brushes.Transparent, Content = Ui.Icon(""), Width = 40, Height = 36, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6, 2, 0, 6), ToolTip = "Réduire ou agrandir le menu" };
            System.Windows.Automation.AutomationProperties.SetName(menu, "Réduire ou agrandir le menu");
            menu.Click += (s, e) => Collapse(sideColumn.Width.Value > 100);
            top.Children.Add(menu);
            Nav(top, "accueil", "", "Tableau de bord", () => new HomePage());
            Heading(top, "Jeux");
            Nav(top, "jeu", "\uE7FC", "Session de jeu", () => new GamePage());
            Nav(top, "fps", "\uE9D2", "Test de FPS", () => new FpsPage());
            Nav(top, "latence", "", "Latence", () => new LatencyPage());
            Nav(top, "ecran", "\uE7F4", "Écran et carte graphique", () => new ScreenPage());
            Nav(top, "discord", "\uE8BD", "Discord", () => new DiscordPage());
            Nav(top, "overlay", "\uE7B3", "Overlay Discord", () => new OverlayPage());
            Heading(top, "Windows");
            Nav(top, "optimiser", "", "Optimiser", () => new TweakPage("opt"));
            Nav(top, "perso", "", "Personnaliser", () => new TweakPage("perso"));
            Nav(top, "fonds", "\uE91B", "Fonds d'écran", () => new Fonds.WallPage());
            Nav(top, "demarrage", "", "Démarrage", () => new StartupPage());
            Nav(top, "taches", "", "Tâches planifiées", () => new TasksPage());
            Nav(top, "sante", "\uE95E", "Santé du PC", () => new HealthPage());
            Heading(top, "Internet");
            Nav(top, "connexion", "", "Connexion", () => new NetPage());
            Nav(top, "surveillance", "\uE9D9", "Surveillance", () => new WatchPage());
            Heading(top, "Nettoyage");
            Nav(top, "nettoyage", "", "Nettoyage du disque", () => new CleanPage());
            Nav(top, "gros", "\uE8A5", "Gros fichiers", () => new BigFilesPage());
            Nav(top, "memoire", "", "Mémoire", () => new MemoryPage());
            Nav(top, "applis", "", "Logiciels indésirables", () => new AppsPage());
            var bottom = new StackPanel();
            Rule(bottom);
            Nav(bottom, "securite", "", "Sécurité", () => new SecurityPage());
            Nav(bottom, "parametres", "", "Paramètres", () => new SettingsPage());
            Nav(bottom, "credits", "\uE946", "Crédits et updates", () => new CreditsPage());
            bottom.Margin = new Thickness(0, 0, 0, 10);
            var dock = new DockPanel();
            DockPanel.SetDock(bottom, Dock.Bottom);
            dock.Children.Add(bottom);
            dock.Children.Add(new ScrollViewer { Content = top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            sideTop = top; sideBottom = bottom; side = dock;
            dock.SizeChanged += (s, e) => { if (e.HeightChanged) FitMenu(); };
            return dock;
        }

        // Serre les lignes pour que tout le menu tienne dans la fenêtre. Trop petite : il défile.
        StackPanel sideTop, sideBottom;
        DockPanel side;
        void FitMenu()
        {
            if (side == null || side.ActualHeight <= 0) return;
            double rest = side.ActualHeight - sideBottom.Margin.Top - sideBottom.Margin.Bottom;
            foreach (var p in new[] { sideTop, sideBottom })
                foreach (UIElement c in p.Children)
                    if (!(c is RadioButton)) { c.Measure(new Size(200, double.PositiveInfinity)); rest -= c.DesiredSize.Height; }
            double row = Math.Max(28, Math.Min(38, Math.Floor(rest / nav.Count)));
            foreach (var r in nav.Values) r.Height = row;
        }

        static void Rule(Panel p) { p.Children.Add(new Border { Height = 1, Background = Ui.B("Line"), Margin = new Thickness(0, 6, 0, 6) }); }

        // Titre d'un groupe. Menu réduit : un simple trait le remplace.
        readonly List<Border> navLines = new List<Border>();
        void Heading(Panel p, string text)
        {
            var label = Ui.At(Ui.T(text, 11.5, "Soft", true), 16, 10, 0, 2);
            var line = new Border { Height = 1, Background = Ui.B("Line"), Margin = new Thickness(0, 6, 0, 6), Visibility = Visibility.Collapsed };
            navTexts.Add(label);
            navLines.Add(line);
            p.Children.Add(label);
            p.Children.Add(line);
        }

        readonly Dictionary<string, Func<PageBase>> makers = new Dictionary<string, Func<PageBase>>();

        void Nav(Panel p, string id, string glyph, string text, Func<PageBase> make)
        {
            makers[id] = make;
            var label = Ui.T(text);
            label.TextWrapping = TextWrapping.NoWrap;
            label.VerticalAlignment = VerticalAlignment.Center;
            navTexts.Add(label);
            var icon = Ui.Icon(glyph, 16);
            icon.Width = 28;
            var r = new RadioButton { Style = Ui.S("Nav"), GroupName = "nav", Content = Ui.Row(icon, label), ToolTip = text };
            System.Windows.Automation.AutomationProperties.SetName(r, text);
            Anim.Nudge(r, icon);
            r.Checked += (s, e) => { Anim.Glide(selected, r); selected = r; Open(id); };
            nav[id] = r;
            p.Children.Add(r);
        }

        void Collapse(bool small)
        {
            sideColumn.Width = new GridLength(small ? 52 : 226);
            foreach (var t in navTexts) t.Visibility = small ? Visibility.Collapsed : Visibility.Visible;
            foreach (var l in navLines) l.Visibility = small ? Visibility.Visible : Visibility.Collapsed;
            FitMenu();
        }

        public void Show(string id) { nav[id].IsChecked = true; nav[id].BringIntoView(); }

        void Open(string id)
        {
            PageBase p;
            if (!pages.TryGetValue(id, out p)) { p = makers[id](); p.Host = this; pages[id] = p; }
            if (current != null) current.OnHide();
            current = p;
            int arrival = Anim.BeginPage();
            scroll.Content = p;
            scroll.ScrollToTop();
            Do(async () =>
            {
                try { await p.OnShow(); await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle); } finally { Anim.EndPage(arrival); }
            });
        }

        public void Say(string text)
        {
            toastText.Text = text;
            toast.Visibility = Visibility.Visible;
            toastTimer.Stop();
            toastTimer.Start();
        }

        // Exécute une action asynchrone et affiche toute erreur au lieu de fermer l'appli.
        public async void Do(Func<Task> work)
        {
            string error = null;
            try { await work(); }
            catch (UpdateError e) { error = e.Message; }
            catch (Exception e) { error = "Une erreur est survenue : " + e.GetBaseException().Message; }
            if (error != null) { SetBusy(false); Say(error); }
        }

        void SetBusy(bool on)
        {
            busy = on;
            busyBar.IsIndeterminate = on;
            busyBar.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            scroll.IsEnabled = !on;
        }

        public async Task<R> Busy<R>(string text, Func<R> work)
        {
            SetBusy(true);
            Say(text);
            try { return await Task.Run(work); } finally { SetBusy(false); toast.Visibility = Visibility.Collapsed; }
        }

        public void Progress(string text) { Dispatcher.BeginInvoke((Action)(() => Say(text))); }

        // Demande un texte court. null : annulé ou vide.
        public string AskText(string title, string text, string ok, string initial, int max)
        {
            var d = new Window { Owner = this, Title = title, Width = 440, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = Ui.B("Page"), FontFamily = FontFamily, BorderBrush = Ui.B("Soft"), BorderThickness = new Thickness(1) };
            d.Resources.MergedDictionaries.Add(Ui.Theme);
            var box = new TextBox { Text = initial ?? "", MaxLength = max, FontSize = 14, Padding = new Thickness(8, 7, 8, 7), Background = Ui.B("Card"), Foreground = Ui.B("Text"), CaretBrush = Ui.B("Text"), BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(1) };
            System.Windows.Automation.AutomationProperties.SetName(box, title);
            var cancel = Ui.Btn("Annuler", null, false, () => d.DialogResult = false);
            cancel.IsCancel = true;
            var yes = Ui.Btn(ok, null, true, () => d.DialogResult = true);
            yes.IsDefault = true;
            var row = Ui.Row(cancel, yes);
            row.HorizontalAlignment = HorizontalAlignment.Right;
            d.Content = Ui.At(Ui.Stack(Ui.T(title, 18, "Text", true), Ui.At(Ui.T(text, 13, "Soft"), 0, 8, 0, 12), box, Ui.At(row, 0, 18, 0, 0)), 24, 22, 24, 20);
            d.Loaded += (s, e) => { box.Focus(); box.SelectAll(); };
            return d.ShowDialog() == true && box.Text.Trim() != "" ? box.Text.Trim() : null;
        }

        // seconds > 0 : sans réponse dans ce délai, c'est « Annuler ».
        public bool Ask(string title, string text, string ok, int seconds = 0)
        {
            var d = new Window { Owner = this, Title = title, Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = Ui.B("Page"), FontFamily = FontFamily, BorderBrush = Ui.B("Soft"), BorderThickness = new Thickness(1) };
            d.Resources.MergedDictionaries.Add(Ui.Theme);
            var cancel = Ui.Btn("Annuler", null, false, () => d.DialogResult = false);
            cancel.IsCancel = true;
            var yes = Ui.Btn(ok, null, true, () => d.DialogResult = true);
            var row = Ui.Row(cancel, yes);
            row.HorizontalAlignment = HorizontalAlignment.Right;
            d.Content = Ui.At(Ui.Stack(Ui.T(title, 18, "Text", true), new ScrollViewer { MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 10, 0, 20), Content = Ui.T(text, 13, "Soft") }, row), 24, 22, 24, 20);
            d.Loaded += (s, e) => cancel.Focus();
            if (seconds > 0)
            {
                var left = Ui.T("", 13, "Soft");
                left.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Insert(0, left);
                Action show = () => left.Text = "Annulation dans " + seconds + " s";
                show();
                var count = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                count.Tick += (s, e) => { if (--seconds <= 0) { count.Stop(); d.Close(); } else show(); };
                d.Closed += (s, e) => count.Stop();
                count.Start();
            }
            return d.ShowDialog() == true;
        }

        // ------------------------------------------------ Mises à jour et nouveautés
        readonly Border updateBar = new Border { Visibility = Visibility.Collapsed };
        readonly TextBlock updateText = Ui.T("", 13.5, "Text", true);
        Release found;

        FrameworkElement UpdateBar()
        {
            updateBar.Background = Ui.B("Card");
            updateBar.CornerRadius = new CornerRadius(6);
            updateBar.Padding = new Thickness(16, 10, 10, 10);
            updateBar.Margin = new Thickness(36, 16, 36, 0);
            var close = new Button { Style = Ui.S("BtnTitle"), Width = 36, Height = 34, Content = Ui.Icon("", 10), ToolTip = "Plus tard", Margin = new Thickness(6, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(close, "Plus tard");
            close.Click += (s, e) => updateBar.Visibility = Visibility.Collapsed;
            var right = Ui.Row(Ui.Btn("Nouveautés", null, false, ReleaseNotes), Ui.Btn("Mettre à jour", "", true, () => Do(Update)), close);
            right.VerticalAlignment = VerticalAlignment.Center;
            updateText.VerticalAlignment = VerticalAlignment.Center;
            updateBar.Child = Ui.Line(Ui.At(Ui.Icon("", 18, "Accent"), 2, 0, 14, 0), updateText, right);
            return updateBar;
        }

        // Après l'ouverture : nouveautés si la version a changé, ménage, puis recherche discrète d'une mise à jour.
        async void AfterOpen()
        {
            try
            {
                var clean = Task.Delay(3000).ContinueWith(t => Updater.CleanOld());      // l'ancienne version a eu le temps de se fermer
                if (Updater.FirstRunOfVersion())
                {
                    await Task.Run(() => Updater.RestartJobs());
                    await Task.Delay(900);
                    ShowNews();
                }
                await clean;
                if (Prefs.UpdateCheck) await CheckUpdate(false);
            }
            catch (Exception) { }       // rien de tout ça ne doit gêner l'ouverture
        }

        public async Task CheckUpdate(bool manual)
        {
            var r = manual ? await Busy("Recherche d'une nouvelle version...", () => Updater.Latest()) : await Task.Run(() => Updater.Latest());
            if (r == null) { if (manual) Say("GitHub ne répond pas. Vérifie ta connexion et réessaie."); return; }
            if (!Updater.Newer(r)) { if (manual) Say("Tu as déjà la dernière version (" + Updater.Mine.ToString(3) + ")."); return; }
            found = r;
            updateText.Text = "IXIHUB " + r.Version.ToString(3) + " est disponible.";
            updateBar.Visibility = Visibility.Visible;
            if (manual) Say("Une nouvelle version est disponible : clique sur « Mettre à jour » en haut.");
        }

        void ReleaseNotes()
        {
            if (found != null && Ask("IXIHUB " + found.Version.ToString(3), Updater.Readable(found.Notes), "Mettre à jour")) Do(Update);
        }

        async Task Update()
        {
            var r = found;
            if (r == null || !Ask("Installer IXIHUB " + r.Version.ToString(3) + " ?", "IXIHUB va se fermer, puis se rouvrir tout seul dans la nouvelle version. Tes réglages sont gardés.", "Installer")) return;
            string file = await Busy("Téléchargement...", () => Updater.Download(r, p => Progress("Téléchargement : " + p + " %")));
            await Busy("Installation...", () => { Updater.Install(file, Updater.Exe); return 0; });
            Process.Start(new ProcessStartInfo(Updater.Exe) { UseShellExecute = false });
            Application.Current.Shutdown();
        }

        public void ShowNews()
        {
            var d = new Window { Owner = this, Title = "Nouveautés", Width = 520, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = Ui.B("Page"), FontFamily = FontFamily, BorderBrush = Ui.B("Soft"), BorderThickness = new Thickness(1) };
            d.Resources.MergedDictionaries.Add(Ui.Theme);
            var list = new StackPanel();
            foreach (var n in News.Items)
            {
                var icon = Ui.At(Ui.Icon(n[0], 18, "Accent"), 0, 2, 14, 0);
                icon.VerticalAlignment = VerticalAlignment.Top;
                list.Children.Add(Ui.At(Ui.Line(icon, Ui.Stack(Ui.T(n[1], 14, "Text", true), Ui.T(n[2], 12.5, "Soft")), null), 0, 0, 0, 12));
            }
            var ok = Ui.Btn("Super !", null, true, () => d.DialogResult = true);
            ok.IsDefault = true;
            ok.IsCancel = true;
            var row = Ui.Row(ok);
            row.HorizontalAlignment = HorizontalAlignment.Right;
            d.Content = Ui.At(Ui.Stack(Ui.T("Nouveautés d'IXIHUB " + Updater.Mine.ToString(2), 18, "Text", true), Ui.At(list, 0, 16, 0, 8), row), 24, 22, 24, 20);
            d.Loaded += (s, e) => ok.Focus();
            d.ShowDialog();
        }

        public void Launch(string file)
        {
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); }
            catch (Exception) { Say("Windows n'a pas pu ouvrir cette fenêtre."); }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (busy && !Ask("Une action est en cours", "Fermer maintenant peut la laisser incomplète.", "Fermer quand même")) e.Cancel = true;
            base.OnClosing(e);
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--timer") return WinTimer.Hold(args[1]);
            if (args.Length == 1 && args[0] == "--watch") return NetWatch.Run();
            if (args.Length == 1 && args[0] == "--games") return GameWatch.Run();
            if (args.Length == 1 && args[0] == "--tray") return Tray.Run();
            if (args.Length == 1 && args[0] == "--overlay") return OverlaySettings.Run();
            if (args.Length == 1 && args[0] == "--fonds") return Fonds.Wall.Run();
            if (Elevation.Handles(args)) return Elevation.Run(args);
            // Windows note le code utile à l'ouverture et le prépare sur plusieurs cœurs la fois suivante.
            try
            {
                Directory.CreateDirectory(NetWatch.Dir);
                System.Runtime.ProfileOptimization.SetProfileRoot(NetWatch.Dir);
                System.Runtime.ProfileOptimization.StartProfile("demarrage.profil");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Open();
        }

        // À part : les processus d'arrière-plan ne chargent pas l'interface.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Open()
        {
            Anim.Init();
            new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }.Run(new MainWindow());
            return 0;
        }
    }
}
