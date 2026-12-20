// Briques communes à toutes les pages : panneau d'état, chiffres, onglets, lignes groupées, petits boutons.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.Windows.Shapes.Path;

namespace IXIHUB
{
    // Le panneau du haut : l'état de la page, l'action principale à droite, et au besoin un visuel dessous.
    public class Hero : Border
    {
        public readonly TextBlock Title = Ui.T("", 17, "Text", true), Status = Ui.T("", 12.5, "Soft");
        public readonly StackPanel Right = Ui.Row(), Under = new StackPanel();
        readonly ContentControl left = new ContentControl { Focusable = false };

        public Hero(string title, string status, params UIElement[] right)
        {
            Background = Ui.B("Card"); CornerRadius = new CornerRadius(8); Padding = new Thickness(18, 14, 18, 14); Margin = new Thickness(0, 0, 0, 12);
            Right.VerticalAlignment = VerticalAlignment.Center;
            foreach (var r in right) Right.Children.Add(r);
            var text = Ui.Stack(Title, Ui.At(Status, 0, 3, 0, 0));
            text.VerticalAlignment = VerticalAlignment.Center;
            Child = Ui.Stack(Ui.Line(left, text, Right), Under);
            Say(title, status);
            Anim.Arrives(this);
        }

        public void Say(string title, string status, string color = "Soft")
        {
            if (title != null) Anim.Number(Title, title);
            Status.Text = status;
            Status.Foreground = Ui.B(color);
        }

        public void Glyph(string glyph, string color) { left.Content = Ui.At(Ui.Icon(glyph, 26, color), 2, 0, 16, 0); }

        // Ajoute une partie sous un trait fin.
        public Hero Add(UIElement e)
        {
            Under.Children.Add(new Border { Height = 1, Background = Ui.B("Line"), Margin = new Thickness(0, 12, 0, 10) });
            Under.Children.Add(e);
            return this;
        }
    }

    // Onglets soulignés. La place à droite (Extra) reçoit le bouton propre à l'onglet ouvert.
    public class TabBar : Grid
    {
        class Tab { public Button Button; public TextBlock Text, Count; public Border Line; }
        readonly List<Tab> tabs = new List<Tab>();
        public readonly StackPanel Extra = Ui.Row();
        public int Current { get; private set; }

        public TabBar(Action changed, params string[] names)
        {
            Margin = new Thickness(0, 6, 0, 10);
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var row = new WrapPanel();
            for (int i = 0; i < names.Length; i++)
            {
                int n = i;
                var t = new Tab { Text = Ui.T(names[i], 14), Count = Ui.T("", 12, "Soft"), Line = new Border { Height = 2, CornerRadius = new CornerRadius(1), Margin = new Thickness(0, 4, 0, 0) } };
                t.Button = new Button { Style = Ui.S("Btn"), Background = Brushes.Transparent, Height = 38, Padding = new Thickness(14, 0, 14, 0), Content = Ui.Stack(Ui.Row(t.Text, t.Count), t.Line) };
                AutomationProperties.SetName(t.Button, "Onglet " + names[i]);
                t.Button.Click += (s, e) => { if (Current == n) return; Current = n; Draw(); changed(); };
                tabs.Add(t);
                row.Children.Add(t.Button);
            }
            Children.Add(row);
            Extra.VerticalAlignment = VerticalAlignment.Center;
            SetColumn(Extra, 1);
            Children.Add(Extra);
            Draw();
            Anim.Arrives(this);
        }

        public void Select(int n) { Current = n; Draw(); }
        public void Count(int tab, int? n, string color = "Soft") { tabs[tab].Count.Foreground = Ui.B(color); tabs[tab].Count.Text = n.HasValue ? n.Value.ToString() : ""; tabs[tab].Count.Margin = new Thickness(n.HasValue ? 6 : 0, 1.5, 0, 0); }

        public void Action(params UIElement[] buttons) { Extra.Children.Clear(); foreach (var b in buttons) Extra.Children.Add(b); }

        void Draw()
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                bool on = i == Current;
                tabs[i].Text.Foreground = Ui.B(on ? "Text" : "Soft");
                tabs[i].Text.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
                tabs[i].Line.Background = on ? Ui.B("Accent") : Brushes.Transparent;
                AutomationProperties.SetItemStatus(tabs[i].Button, on ? "Choisi" : "");
            }
        }
    }

    public abstract partial class PageBase
    {
        protected static Border Panel(UIElement child)
        {
            var p = new Border { Background = Ui.B("Card"), CornerRadius = new CornerRadius(8), Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(0, 0, 0, 12), Child = child };
            Anim.Arrives(p);
            return p;
        }

        // Plusieurs lignes dans un seul panneau, séparées par un trait fin.
        protected static Border Rows(params UIElement[] rows) { return Rows((IEnumerable<UIElement>)rows); }
        protected static Border Rows(IEnumerable<UIElement> rows)
        {
            var p = new StackPanel();
            foreach (var r in rows.Where(r => r != null))
            {
                if (p.Children.Count > 0) p.Children.Add(new Border { Height = 1, Background = Ui.B("Line"), Margin = new Thickness(0, 8, 0, 8) });
                p.Children.Add(r);
            }
            return Panel(p);
        }

        protected static Button Small(string text, string name, bool selected, Action click)
        {
            var b = new Button { Style = Ui.S(selected ? "BtnPrimary" : "Btn"), Height = 30, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 3, 6, 3), Content = Ui.T(text, 12.5, selected ? "OnAccent" : "Text") };
            if (!selected) b.Background = Ui.B("Chip");
            AutomationProperties.SetName(b, name);
            if (selected) AutomationProperties.SetItemStatus(b, "Choisi");
            b.Click += (s, e) => click();
            return b;
        }

        // Petit bouton posé à droite d'une ligne.
        protected static Button Do(string text, string name, Action click, bool primary = false)
        {
            var b = Small(text, name, primary, click);
            b.Margin = new Thickness(8, 0, 0, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetItemStatus(b, "");
            return b;
        }
        protected static Button Do(string text, Action click, bool primary = false) { return Do(text, text, click, primary); }

        // Nom du réglage à gauche, choix à droite.
        protected static Grid Named(string title, UIElement right)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var t = Ui.T(title, 13.5);
            t.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(t);
            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            return g;
        }

        // Une ligne : titre, explication courte, et une commande ou une valeur à droite.
        protected static Grid Item(string title, string text, UIElement right, UIElement left = null)
        {
            var stack = Ui.Stack(Ui.T(title, 13.5));
            if (!string.IsNullOrEmpty(text)) stack.Children.Add(Ui.At(Ui.T(text, 12.5, "Soft"), 0, 1, 0, 0));
            stack.VerticalAlignment = VerticalAlignment.Center;
            return Wrap(Ui.Line(left, stack, right));
        }

        // Même ligne, avec un texte long (chemin, commande) coupé par « ... » et montré en entier au survol.
        protected static Grid ItemPath(string title, string path, string tip, UIElement right, UIElement left)
        {
            var name = OneLine(Ui.T(title, 13.5));
            var p = OneLine(Ui.At(Ui.T(path, 12.5, "Soft"), 0, 1, 0, 0));
            var stack = Ui.Stack(name, p);
            stack.VerticalAlignment = VerticalAlignment.Center;
            stack.ToolTip = tip;
            return Wrap(Ui.Line(left, stack, right));
        }

        static Grid Wrap(Grid line) { line.MinHeight = 36; return line; }
        static TextBlock OneLine(TextBlock t) { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; return t; }

        protected static TextBlock Glyph(string glyph, string color = "Soft", double size = 18) { return Ui.At(Ui.Icon(glyph, size, color), 2, 0, 16, 0); }

        // Valeur affichée à droite d'une ligne.
        protected static TextBlock Value(string text, string color = "Text", bool bold = true)
        {
            var t = Ui.At(Ui.T(text, 13.5, color, bold), 16, 0, 0, 0);
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        protected static TextBlock Hint(string text) { return Ui.At(Ui.T(text, 12.5, "Soft"), 4, 0, 4, 12); }
        protected static TextBlock Label(string text) { return Ui.At(Ui.T(text, 14, "Text", true), 4, 8, 4, 10); }

        protected static TextBlock Big() { return Ui.T("–", 20, "Text", true); }

        // Les chiffres de la page dans un seul panneau : nom, valeur, nom, valeur...
        protected static Border Stats(params object[] pairs)
        {
            var g = new Grid();
            for (int i = 0; i < pairs.Length; i += 2)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var cell = new Border { Padding = new Thickness(i == 0 ? 0 : 18, 0, 8, 0), BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(i == 0 ? 0 : 1, 0, 0, 0), Child = Ui.Stack(Ui.T((string)pairs[i], 12, "Soft"), Ui.At((TextBlock)pairs[i + 1], 0, 3, 0, 0)) };
                Grid.SetColumn(cell, i / 2);
                g.Children.Add(cell);
            }
            return Panel(g);
        }

        protected static CheckBox Tick(string name, bool on, Action click)
        {
            var c = new CheckBox { Style = Ui.S("Tick"), IsChecked = on, Margin = new Thickness(2, 0, 16, 0) };
            AutomationProperties.SetName(c, name);
            c.Click += (s, e) => click();
            return c;
        }

        // Cliquer sur le texte d'une ligne à cocher coche aussi la case.
        protected static Grid TickRow(CheckBox tick, string title, string text, UIElement right, UIElement icon = null)
        {
            var g = Item(title, text, right, icon == null ? (UIElement)tick : Ui.Row(tick, icon));
            g.Background = Brushes.Transparent;
            g.MouseLeftButtonUp += (s, e) =>
            {
                if (e.Handled || !tick.IsEnabled) return;
                tick.IsChecked = tick.IsChecked != true;
                tick.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            };
            return g;
        }

        protected static ProgressBar Gauge(double used)
        {
            return new ProgressBar { Maximum = 1, Value = used, Margin = new Thickness(0, 8, 0, 0), Foreground = Ui.B(used > 0.9 ? "Bad" : used > 0.8 ? "Warn" : "Good") };
        }

        // Décor de jeu tout simple, derrière l'aperçu de l'overlay et les écrans.
        protected static Grid Scenery(double radius)
        {
            var g = new Grid { ClipToBounds = true };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(radius), Background = new LinearGradientBrush(Color.FromRgb(38, 56, 84), Color.FromRgb(84, 74, 92), 90) });
            return g;
        }
        protected static Path Mountains(double height)
        {
            return new Path { Data = Geometry.Parse("M0,60 L22,28 L38,48 L60,14 L80,44 L92,30 L120,62 L120,100 L0,100 Z"), Fill = new SolidColorBrush(Color.FromArgb(120, 24, 34, 46)), Stretch = Stretch.Fill, Height = height, VerticalAlignment = VerticalAlignment.Bottom };
        }
    }

    // Vraie icône d'un programme, à partir de sa commande ou de son raccourci. Appelable hors du fil de l'interface.
    public static class Programs
    {
        static readonly Dictionary<string, ImageSource> known = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public static string FileOf(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;
            string c = Environment.ExpandEnvironmentVariables(command.Trim());
            if (c.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(c)) return Target(c) ?? c;
            var m = Regex.Match(c, "^\"([^\"]+)\"");
            if (!m.Success) m = Regex.Match(c, @"^(.+?\.exe)(\s|$)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : c;
        }

        static string Target(string link)
        {
            object shell = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                string t = ((dynamic)shell).CreateShortcut(link).TargetPath;
                return string.IsNullOrEmpty(t) ? null : t;
            }
            catch (Exception) { return null; }      // raccourci cassé : on garde son icône à lui
            finally { if (shell != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(shell); }
        }

        public static ImageSource IconOf(string command)
        {
            string file = FileOf(command);
            if (file == null) return null;
            // Discord et d'autres passent par un lanceur sans icône : on prend celle du vrai programme.
            var real = Regex.Match(command, @"--processStart\s+""?([^\s""]+\.exe)", RegexOptions.IgnoreCase);
            if (real.Success)
                try
                {
                    var found = Directory.GetDirectories(System.IO.Path.GetDirectoryName(file), "app-*").Select(d => System.IO.Path.Combine(d, real.Groups[1].Value)).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
                    if (found != null) file = found;
                }
                catch (Exception) { }     // dossier illisible : l'icône du lanceur suffit
            lock (known)
            {
                ImageSource s;
                if (known.TryGetValue(file, out s)) return s;
                try
                {
                    if (File.Exists(file) && !file.StartsWith(@"\\"))
                        using (var i = System.Drawing.Icon.ExtractAssociatedIcon(file))
                        {
                            s = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            s.Freeze();
                        }
                }
                catch (Exception) { s = null; }     // pas d'icône lisible : l'initiale la remplace
                return known[file] = s;
            }
        }

        // L'icône, ou l'initiale du programme dans un rond.
        public static FrameworkElement Badge(ImageSource icon, string name)
        {
            if (icon != null)
            {
                var i = new Image { Source = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                return i;
            }
            var t = Ui.T(name.Length > 0 ? name.Substring(0, 1).ToUpper() : "?", 12, "Soft", true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.VerticalAlignment = VerticalAlignment.Center;
            return new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Ui.B("Chip"), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Child = t };
        }

        // Nom lisible : sans « .lnk », identifiant ou préfixe technique.
        public static string Nice(string name)
        {
            string n = Regex.Replace(name, @"[-_ ]?\{[0-9A-Fa-f-]{36}\}", "");
            n = Regex.Replace(n, @"\.(lnk|exe|url)$", "", RegexOptions.IgnoreCase);
            n = Regex.Replace(n, @" - (Raccourci|Shortcut)$", "", RegexOptions.IgnoreCase);
            n = Regex.Replace(n, @"\.exe$", "", RegexOptions.IgnoreCase);
            n = Regex.Replace(n, @"^electron\.app\.", "");
            if (Regex.IsMatch(n, "^GoogleChromeAutoLaunch_")) n = "Google Chrome";
            if (Regex.IsMatch(n, "^MicrosoftEdgeAutoLaunch_")) n = "Microsoft Edge";
            n = n.Trim(' ', '_', '-');
            return n == "" ? name : n;
        }
    }
}
