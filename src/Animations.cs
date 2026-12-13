// Animations de l'interface. Toutes s'arrêtent d'elles-mêmes et respectent le réglage « Effets d'animation » de Windows.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace IXIHUB
{
    public static class Anim
    {
        public static bool On { get { return SystemParameters.ClientAreaAnimation; } }
        static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        // À appeler une fois, avant de créer la fenêtre.
        public static void Init()
        {
            EventManager.RegisterClassHandler(typeof(Button), UIElement.MouseEnterEvent, new MouseEventHandler((s, e) => React((Button)s, false)));
            EventManager.RegisterClassHandler(typeof(Button), UIElement.MouseLeaveEvent, new MouseEventHandler((s, e) => React((Button)s, false)));
            EventManager.RegisterClassHandler(typeof(Button), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((s, e) => React((Button)s, true)));
            EventManager.RegisterClassHandler(typeof(Button), UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((s, e) => React((Button)s, false)));
            EventManager.RegisterClassHandler(typeof(CheckBox), ToggleButton.CheckedEvent, new RoutedEventHandler((s, e) => Slide((CheckBox)s, -19)));
            EventManager.RegisterClassHandler(typeof(CheckBox), ToggleButton.UncheckedEvent, new RoutedEventHandler((s, e) => Slide((CheckBox)s, 19)));
        }

        static DoubleAnimation To(double value, int ms) { return new DoubleAnimation(value, TimeSpan.FromMilliseconds(On ? ms : 0)) { EasingFunction = Ease }; }

        static TranslateTransform Move(UIElement e)
        {
            var t = e.RenderTransform as TranslateTransform;
            if (t == null || t.IsFrozen) e.RenderTransform = t = new TranslateTransform();
            return t;
        }

        // ---- Boutons : grossissent au survol, s'enfoncent au clic. Les raccourcis de l'accueil se soulèvent comme les cartes.
        static void React(Button b, bool pressed)
        {
            if (b.Style == Ui.S("BtnTitle") || b.Template == null) return;
            var part = b.Template.FindName("B", b) as Border;
            if (part == null) return;
            if (b.Style == Ui.S("BtnCard")) { Move(part).BeginAnimation(TranslateTransform.YProperty, To(On && b.IsMouseOver && !pressed ? -3 : 0, 160)); return; }
            var t = part.RenderTransform as ScaleTransform;
            if (t == null || t.IsFrozen) { part.RenderTransformOrigin = new Point(0.5, 0.5); part.RenderTransform = t = new ScaleTransform(); }
            double size = !On ? 1 : pressed ? 0.95 : b.IsMouseOver ? 1.04 : 1;
            t.BeginAnimation(ScaleTransform.ScaleXProperty, To(size, 110));
            t.BeginAnimation(ScaleTransform.ScaleYProperty, To(size, 110));
        }

        // ---- Interrupteurs : le rond part de son ancienne place et glisse vers la nouvelle.
        static void Slide(CheckBox c, double from)
        {
            if (!On || !c.IsVisible || c.Style != Ui.S("Switch") || c.Template == null) return;
            var knob = c.Template.FindName("K", c) as UIElement;
            if (knob != null) Move(knob).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = Ease });
        }

        // ---- Cartes : "area" reste immobile et reçoit la souris, "card" se soulève. Sinon la carte fuirait la souris sur son bord bas.
        public static void Lift(Border area, Border card)
        {
            Color rest = ((SolidColorBrush)Ui.B("Card")).Color, hover = ((SolidColorBrush)Ui.B("CardHover")).Color;
            var brush = new SolidColorBrush(rest);
            card.Background = brush;
            MouseEventHandler go = (s, e) =>
            {
                bool up = On && area.IsMouseOver;
                Move(card).BeginAnimation(TranslateTransform.YProperty, To(up ? -3 : 0, 160));
                brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(up ? hover : rest, TimeSpan.FromMilliseconds(On ? 160 : 0)));
            };
            area.MouseEnter += go;
            area.MouseLeave += go;
        }

        // ---- Arrivée des pages : les cartes entrent une par une, seulement quand on change de page.
        static int arrived;
        static bool arriving;
        static DateTime introEnd = DateTime.MinValue;
        static int page;

        public static int BeginPage() { arrived = 0; arriving = On; return ++page; }
        public static void EndPage(int id) { if (id == page) arriving = false; }

        public static void Arrives(FrameworkElement e)
        {
            e.Loaded += (s, a) =>
            {
                if (!arriving) return;
                double wait = Math.Max(0, (introEnd - DateTime.Now).TotalMilliseconds) + Math.Min(arrived++, 8) * 45;
                Move(e).BeginAnimation(TranslateTransform.YProperty, Late(12, 0, wait, 240));
                e.BeginAnimation(UIElement.OpacityProperty, Late(0, 1, wait, 240));
            };
        }

        // Garde la valeur de départ pendant l'attente, puis rend la main à la valeur normale.
        static DoubleAnimationUsingKeyFrames Late(double from, double to, double wait, double ms)
        {
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop, Duration = TimeSpan.FromMilliseconds(wait + ms) };
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, TimeSpan.Zero));
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, TimeSpan.FromMilliseconds(wait)));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(to, TimeSpan.FromMilliseconds(wait + ms), Ease));
            return a;
        }

        // ---- Menu : le trait vert glisse depuis l'ancienne page, l'icône avance un peu au survol.
        public static void Glide(RadioButton from, RadioButton to)
        {
            if (!On || from == null || from == to || !from.IsVisible || !to.IsVisible) return;
            var bar = to.Template.FindName("Bar", to) as UIElement;
            if (bar == null) return;
            double gap = from.TranslatePoint(new Point(), to).Y;
            Move(bar).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(gap, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = Ease });
        }

        public static void Nudge(Control owner, UIElement icon)
        {
            MouseEventHandler go = (s, e) => Move(icon).BeginAnimation(TranslateTransform.XProperty, To(On && owner.IsMouseOver ? 3 : 0, 180));
            owner.MouseEnter += go;
            owner.MouseLeave += go;
        }

        // ---- Chiffres : défilent de l'ancienne valeur à la nouvelle, et finissent toujours sur le texte exact.
        class Count { public string Text, Format, Suffix; public double From, To; }
        static readonly DependencyProperty CountProperty = DependencyProperty.RegisterAttached("Count", typeof(Count), typeof(Anim));
        static readonly DependencyProperty ProgressProperty = DependencyProperty.RegisterAttached("Progress", typeof(double), typeof(Anim), new PropertyMetadata(1.0, (d, e) => Draw((TextBlock)d, (double)e.NewValue)));

        static void Draw(TextBlock t, double p)
        {
            var c = (Count)t.GetValue(CountProperty);
            if (c != null) t.Text = p >= 1 ? c.Text : (c.From + (c.To - c.From) * p).ToString(c.Format) + c.Suffix;
        }

        public static void Number(TextBlock t, string text)
        {
            var old = (Count)t.GetValue(CountProperty);
            if (old != null && old.Text == text) return;
            var m = Regex.Match(text, @"^(\d+(?:[.,](\d+))?)(.*)$");
            double value;
            if (!On || !t.IsVisible || !m.Success || !double.TryParse(m.Groups[1].Value, out value))
            {
                t.SetValue(CountProperty, null);
                t.BeginAnimation(ProgressProperty, null);
                t.Text = text;
                return;
            }
            string suffix = m.Groups[3].Value;
            t.SetValue(CountProperty, new Count { Text = text, To = value, From = old != null && old.Suffix == suffix ? old.To : 0, Suffix = suffix, Format = m.Groups[2].Length > 0 ? "0." + new string('0', m.Groups[2].Length) : "0" });
            t.BeginAnimation(ProgressProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(600)) { EasingFunction = Ease });
        }

        // ---- Potion : remue quand la souris passe dessus.
        public static void Shake(UIElement e)
        {
            if (!On) return;
            var r = e.RenderTransform as RotateTransform;
            if (r == null || r.IsFrozen) { e.RenderTransformOrigin = new Point(0.5, 0.5); e.RenderTransform = r = new RotateTransform(); }
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            double[] angles = { 0, -14, 12, -8, 5, 0 };
            for (int i = 0; i < angles.Length; i++) a.KeyFrames.Add(new LinearDoubleKeyFrame(angles[i], TimeSpan.FromMilliseconds(i * 100)));
            r.BeginAnimation(RotateTransform.AngleProperty, a);
        }

        // ---- Ouverture : la potion détourée vole par-dessus le bureau, et l'appli apparaît quand elle éclate.
        // L'appli est déjà ouverte et charge pendant ce temps : Windows la garde seulement invisible.
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        static void Hide(Window w, bool on)
        {
            int value = on ? 1 : 0;
            DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 13, ref value, 4);
        }

        public static void PrepareIntro(Window main) { if (On) main.SourceInitialized += (s, e) => Hide(main, true); }

        public static void Intro(Window main)
        {
            if (!On) { Hide(main, false); return; }
            const double total = Splash.Impact + 1.35, around = 120;
            introEnd = DateTime.Now.AddSeconds(Splash.Impact + 0.15);
            Action reveal = () => Hide(main, false);

            // Sécurité : quoi qu'il arrive à l'animation, l'appli devient visible.
            var rescue = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            rescue.Tick += (s, e) => { rescue.Stop(); reveal(); };
            rescue.Start();

            // Les sons se calculent à part ; s'ils ne sont pas prêts à temps, l'intro continue sans eux.
            bool sound = Prefs.Sound;
            var air = Task.Run(() => sound ? Sounds.Fix(Sounds.Throw()) : IntPtr.Zero);
            var smash = Task.Run(() => sound ? Sounds.Fix(Sounds.Smash()) : IntPtr.Zero);
            Action<Task<IntPtr>> play = s => { if (sound && s.Status == TaskStatus.RanToCompletion) Sounds.Play(s.Result); };
            bool thrown = false;
            var splash = new Splash { OnImpact = () => { play(smash); reveal(); } };
            splash.OnFrame = () => { if (!thrown && air.IsCompleted) { thrown = true; play(air); } };
            var sky = new Window
            {
                Title = "IXIHUB", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = null,
                Topmost = true, ShowActivated = false, ShowInTaskbar = false, IsHitTestVisible = false, Content = splash,
                Left = main.Left - around, Top = main.Top - around, Width = main.ActualWidth + around * 2, Height = main.ActualHeight + around * 2
            };
            main.Closed += (s, e) => sky.Close();
            sky.Show();
            var fly = new DoubleAnimation(0, total, TimeSpan.FromSeconds(total));
            fly.Completed += (s, e) => sky.Close();
            splash.BeginAnimation(Splash.TimeProperty, fly);
        }
    }

    // Potion jetable façon Minecraft : elle vole face à l'écran, se brise en éclats, puis des spirales rouges s'étalent et montent.
    public class Splash : FrameworkElement
    {
        public const double Impact = 0.6;      // secondes de vol avant l'éclatement
        const double Cell = 9;
        public Action OnImpact, OnFrame;
        public static readonly DependencyProperty TimeProperty = DependencyProperty.Register("Time", typeof(double), typeof(Splash), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        class Bit { public double X, Y, Vx, Vy, Size, Life; public Brush Color; public bool Swirl; }
        readonly List<Bit> bits = new List<Bit>();
        readonly BitmapSource whole = Ui.Logo().Decoder.Frames.First(f => f.PixelWidth == 16);

        // Une spirale rétrécit en quatre dessins de 8 x 8 pixels.
        static readonly Geometry[] Swirls = new[]
        {
            "..####.. .#....#. #..##..# #.#..#.# #.#.##.# #..#..#. .#...... ..####..",
            "........ ..###... .#...#.. .#.#.#.. .#.##... .#...... ..###... ........",
            "........ ........ ..##.... .#..#... .#.#.... ..#..... ........ ........",
            "........ ........ ........ ...#.... ..#..... ........ ........ ........"
        }.Select(Draw).ToArray();

        static Geometry Draw(string rows)
        {
            var g = new GeometryGroup { FillRule = FillRule.Nonzero };
            var r = rows.Split(' ');
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) if (r[y][x] == '#') g.Children.Add(new RectangleGeometry(new Rect(x - 4, y - 4, 1.02, 1.02)));
            g.Freeze();
            return g;
        }

        public Splash()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            var source = new FormatConvertedBitmap(whole, PixelFormats.Bgra32, null, 0);
            var px = new byte[16 * 16 * 4];
            source.CopyPixels(px, 64, 0);
            var rnd = new Random();
            for (int i = 0; i < 256; i++)
            {
                if (px[i * 4 + 3] < 20) continue;
                double x = (i % 16 - 7.5) * Cell, y = (i / 16 - 7.5) * Cell;
                bits.Add(new Bit { X = x, Y = y, Vx = x * 4 + (rnd.NextDouble() - 0.5) * 420, Vy = -120 - rnd.NextDouble() * 420, Size = Cell, Life = 0.5 + rnd.NextDouble() * 0.5, Color = Solid(px[i * 4 + 2], px[i * 4 + 1], px[i * 4], 1) });
            }
            for (int i = 0; i < 80; i++)
            {
                double angle = rnd.NextDouble() * Math.PI * 2, speed = 120 + rnd.NextDouble() * 1150;
                bits.Add(new Bit { Swirl = true, Vx = Math.Cos(angle) * speed, Vy = Math.Sin(angle) * speed * 0.5, Size = 3 + rnd.Next(3), Life = 0.65 + rnd.NextDouble() * 0.65, Color = Solid(248, 36, 35, 0.7 + rnd.NextDouble() * 0.3) });
            }
        }

        static Brush Solid(byte r, byte g, byte b, double light) { var s = new SolidColorBrush(Color.FromRgb((byte)(r * light), (byte)(g * light), (byte)(b * light))); s.Freeze(); return s; }

        protected override void OnRender(DrawingContext g)
        {
            double t = (double)GetValue(TimeProperty), cx = ActualWidth / 2, cy = ActualHeight / 2;
            if (t < Impact)
            {
                if (t > 0 && t < 0.2 && OnFrame != null) OnFrame();
                double p = t / Impact, left = 1 - p, x = cx - left * ActualWidth * 0.36, y = cy + left * ActualHeight * 0.42 - p * left * ActualHeight * 1.15;
                g.DrawImage(whole, new Rect(x - 8 * Cell, y - 8 * Cell, 16 * Cell, 16 * Cell));
                return;
            }
            if (OnImpact != null) { var now = OnImpact; OnImpact = null; Dispatcher.BeginInvoke(now); }
            double d = t - Impact, slow = (1 - Math.Exp(-4 * d)) / 4;     // freinage de l'air
            foreach (var b in bits)
            {
                double age = d / b.Life;
                if (age >= 1) continue;
                if (b.Swirl)
                {
                    g.PushTransform(new MatrixTransform(b.Size, 0, 0, b.Size, cx + b.Vx * slow, cy + b.Vy * slow - 70 * d * d));
                    g.DrawGeometry(b.Color, null, Swirls[Math.Min(3, (int)(age * 4))]);
                    g.Pop();
                }
                else
                {
                    double size = b.Size * (1 - 0.5 * age);
                    g.DrawRectangle(b.Color, null, new Rect(cx + b.X + b.Vx * d - size / 2, cy + b.Y + b.Vy * d + 900 * d * d - size / 2, size, size));
                }
            }
        }
    }
}
