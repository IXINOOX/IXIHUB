// Page Latence : précision du minuteur de Windows (équivalent de SetTimerResolution et MeasureSleep).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace IXIHUB
{
    public class SleepStats { public double Average, Worst; public uint Units; }

    public static class WinTimer
    {
        public const string RunName = "IXIHUB Minuteur";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string MutexName = @"Local\IXIHUB.Minuteur", StopName = @"Local\IXIHUB.Minuteur.Stop";
        public static readonly uint[] Choices = { 5000, 5100, 10000 };      // en unités de 100 ns

        [StructLayout(LayoutKind.Sequential)] struct Throttling { public uint Version, ControlMask, StateMask; }
        [DllImport("ntdll.dll")] static extern int NtQueryTimerResolution(out uint coarsest, out uint finest, out uint current);
        [DllImport("ntdll.dll")] static extern int NtSetTimerResolution(uint wanted, bool set, out uint current);
        [DllImport("kernel32.dll")] static extern void Sleep(uint ms);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr process, int infoClass, ref Throttling info, int size);

        public static uint Current() { uint a, b, c; NtQueryTimerResolution(out a, out b, out c); return c; }
        public static string Ms(uint units) { return (units / 10000.0).ToString("0.00#") + " ms"; }

        // Windows 11 peut ignorer la demande d'un programme sans fenêtre visible : on refuse cette économie d'énergie.
        static void KeepPrecision()
        {
            var t = new Throttling { Version = 1, ControlMask = 4, StateMask = 0 };
            try { SetProcessInformation(GetCurrentProcess(), 4, ref t, Marshal.SizeOf(typeof(Throttling))); } catch (EntryPointNotFoundException) { }
        }

        // Processus d'arrière-plan : garde la précision demandée jusqu'au signal d'arrêt.
        public static int Hold(string value)
        {
            uint units, got;
            if (!uint.TryParse(value, out units) || !Choices.Contains(units)) return 2;
            using (var stop = new EventWaitHandle(false, EventResetMode.AutoReset, StopName))
            using (var mutex = new Mutex(false, MutexName))
            {
                bool mine;
                try { mine = mutex.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
                if (!mine)
                {
                    stop.Set();     // une autre valeur était active : elle laisse la place
                    try { mine = mutex.WaitOne(5000); } catch (AbandonedMutexException) { mine = true; }
                    if (!mine) return 2;
                }
                stop.Reset();
                KeepPrecision();
                NtSetTimerResolution(units, true, out got);
                stop.WaitOne();
                NtSetTimerResolution(units, false, out got);
                mutex.ReleaseMutex();
            }
            return 0;
        }

        public static bool Holding()
        {
            Mutex m;
            if (!Mutex.TryOpenExisting(MutexName, out m)) return false;
            m.Dispose();
            return true;
        }

        public static uint Saved()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string cmd = k == null ? null : k.GetValue(RunName) as string;
                uint u;
                return cmd != null && uint.TryParse(cmd.Split(' ').Last(), out u) ? u : 0;
            }
        }

        public static void Start(uint units)
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(RunName, "\"" + exe + "\" --timer " + units);
            Startup.Write(0, RunName, true);
            Launch(units);
        }

        // Seulement pour maintenant : rien n'est ajouté au démarrage de Windows.
        public static void Launch(uint units)
        {
            Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--timer " + units) { UseShellExecute = false });
            for (int i = 0; i < 30 && !Holding(); i++) Thread.Sleep(100);
            Thread.Sleep(300);
        }

        public static void Stop()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(RunName, false);
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true)) if (k != null) k.DeleteValue(RunName, false);
            EventWaitHandle stop;
            if (EventWaitHandle.TryOpenExisting(StopName, out stop)) using (stop) stop.Set();
            for (int i = 0; i < 30 && Holding(); i++) Thread.Sleep(100);
        }

        // Demande 1 ms d'attente à Windows et mesure le temps réellement écoulé. units = 0 : sans rien demander.
        public static SleepStats Measure(uint units, int count)
        {
            var r = new SleepStats();
            var th = new Thread(() =>
            {
                uint got;
                KeepPrecision();
                if (units > 0) { NtSetTimerResolution(units, true, out got); Sleep(50); }
                r.Units = Current();
                var sw = new Stopwatch();
                double sum = 0;
                Sleep(1);
                for (int i = 0; i < count; i++)
                {
                    sw.Restart();
                    Sleep(1);
                    double ms = sw.Elapsed.TotalMilliseconds;
                    sum += ms;
                    if (ms > r.Worst) r.Worst = ms;
                }
                r.Average = sum / count;
                if (units > 0) NtSetTimerResolution(units, false, out got);
            }) { Priority = ThreadPriority.Highest, IsBackground = true };
            th.Start();
            th.Join();
            return r;
        }
    }

    public class LatencyPage : PageBase
    {
        readonly TextBlock now = Ui.T("–", 20, "Text", true), average = Ui.T("–", 20, "Text", true), worst = Ui.T("–", 20, "Text", true);
        readonly CheckBox global = Ui.Switch("Autoriser la précision pour tout Windows", false), hold = Ui.Switch("Garder le minuteur précis", false);
        readonly Dictionary<uint, RadioButton> choices = new Dictionary<uint, RadioButton>();
        readonly StackPanel notice = new StackPanel(), results = new StackPanel();
        readonly DispatcherTimer refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        static Tweak Global { get { return Tweaks.All.Single(t => t.Id == "minuteur"); } }

        public LatencyPage() : base("Latence", "Rend le minuteur de Windows plus précis. Certains jeux peuvent devenir plus réguliers, mais le gain est petit et dépend du jeu.")
        {
            Actions.Children.Add(Ui.Btn("Comparer les valeurs", null, false, () => Host.Do(Compare)));
            Actions.Children.Add(Ui.Btn("Mesurer", "", true, () => Host.Do(Measure)));
            Body.Children.Add(Ui.At(Ui.Columns(10, Tile("Précision actuelle", now), Tile("Attente de 1 ms, en réalité", average), Tile("Pire attente mesurée", worst)), 0, 0, 0, 12));
            Body.Children.Add(notice);

            var title = new WrapPanel();
            title.Children.Add(Ui.At(Ui.T("Garder le minuteur précis", 14, "Text", true), 0, 0, 10, 2));
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (var u in WinTimer.Choices)
            {
                uint units = u;
                var r = new RadioButton { Style = Ui.S("Nav"), GroupName = "minuteur", Content = Ui.At(Ui.T(WinTimer.Ms(u)), 4, 0, 8, 0), Background = Ui.B("Chip"), Margin = new Thickness(0, 0, 4, 0), IsChecked = u == 5100 };
                r.Click += (s, e) => { if (hold.IsChecked == true) Host.Do(() => Hold(true)); };
                choices[units] = r;
                row.Children.Add(r);
            }
            hold.Click += (s, e) => Host.Do(() => Hold(hold.IsChecked == true));
            Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(title, Ui.T("IXIHUB reste en arrière-plan, sans fenêtre, et se relance avec Windows. Le PC consomme un peu plus.", 12.5, "Soft"), row), hold), 14));

            var head = new WrapPanel();
            head.Children.Add(Ui.At(Ui.T(Global.Title, 14, "Text", true), 0, 0, 10, 2));
            head.Children.Add(Ui.Chip("Redémarrage nécessaire", "Soft"));
            global.Click += (s, e) => Host.Do(SetGlobal);
            Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(head, Ui.T(Global.Description, 12.5, "Soft")), global), 14));
            Body.Children.Add(results);
            refresh.Tick += (s, e) => now.Text = WinTimer.Ms(WinTimer.Current());
        }

        static Border Tile(string name, TextBlock value) { return Ui.Card(Ui.Stack(Ui.T(name, 12, "Soft"), Ui.At(value, 0, 4, 0, 0))); }

        public override Task OnShow() { refresh.Start(); Sync(); return Task.FromResult(0); }
        public override void OnHide() { refresh.Stop(); }

        void Sync()
        {
            now.Text = WinTimer.Ms(WinTimer.Current());
            global.IsChecked = Tweaks.IsOn(Global);
            hold.IsChecked = WinTimer.Holding();
            uint saved = WinTimer.Saved();
            if (choices.ContainsKey(saved)) choices[saved].IsChecked = true;
            notice.Children.Clear();
            if (Process.GetProcessesByName("SetTimerResolution").Length > 0)
                notice.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("", 18, "Warn"), 2, 0, 16, 0), Ui.Stack(Ui.T("SetTimerResolution.exe tourne déjà", 14, "Text", true),
                    Ui.T("Il fait la même chose : garder les deux n'apporte rien. Pour utiliser IXIHUB à la place, active l'interrupteur ci-dessous, puis coupe SetTimerResolution au démarrage.", 12.5, "Soft")),
                    Ui.Btn("Voir le démarrage", null, false, () => Host.Show("demarrage"))), 14));
        }

        async Task Hold(bool on)
        {
            uint units = choices.Single(c => c.Value.IsChecked == true).Key;
            await Host.Busy(on ? "Activation du minuteur précis..." : "Arrêt du minuteur précis...", () => { if (on) WinTimer.Start(units); else WinTimer.Stop(); return 0; });
            Sync();
            Host.Say(WinTimer.Holding() == on ? (on ? "Minuteur précis actif à " + WinTimer.Ms(units) + "." : "Minuteur précis arrêté.") : "Le changement n'a pas pu être fait.");
        }

        async Task SetGlobal()
        {
            bool on = global.IsChecked == true;
            int code = await Host.Busy("Application du réglage...", () => Tweaks.Apply(new[] { Global }, on));
            Sync();
            Host.Say(Result(code, (on ? "Réglage activé." : "Réglage annulé.") + " Redémarre le PC pour terminer."));
        }

        async Task Measure()
        {
            var r = await Host.Busy("Mesure en cours...", () => WinTimer.Measure(0, 1000));
            Anim.Number(average, r.Average.ToString("0.000") + " ms");
            Anim.Number(worst, r.Worst.ToString("0.000") + " ms");
        }

        async Task Compare()
        {
            var list = await Host.Busy("Comparaison des valeurs, environ 10 secondes...", () => new uint[] { 5000, 5050, 5100, 5150, 5200, 10000 }.Select(u => new { Asked = u, Stats = WinTimer.Measure(u, 1000) }).ToList());
            // Windows applique la demande la plus précise de tous les programmes : une valeur masquée par un autre n'est pas comparable.
            var valid = list.Where(x => Math.Abs((int)x.Stats.Units - (int)x.Asked) <= 20).ToList();
            var best = valid.OrderBy(x => x.Stats.Average).FirstOrDefault();
            // D'une mesure à l'autre, la moyenne bouge d'environ 0,03 ms : sous 0,05 ms d'écart, aucune valeur n'est mise en avant.
            if (valid.Count < 2 || valid.Max(x => x.Stats.Average) - best.Stats.Average < 0.05) best = null;
            results.Children.Clear();
            results.Children.Add(Ui.At(Ui.T("Comparaison", 15, "Text", true), 0, 14, 0, 10));
            foreach (var x in list)
            {
                bool ok = valid.Contains(x);
                var right = Ui.T(ok ? x.Stats.Average.ToString("0.000") + " ms en moyenne" : "non mesurable", 13, ok ? (x == best ? "Good" : "Text") : "Soft", x == best);
                right.VerticalAlignment = VerticalAlignment.Center;
                results.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(Ui.T(WinTimer.Ms(x.Asked), 14, "Text", true),
                    Ui.T(ok ? "Pire attente : " + x.Stats.Worst.ToString("0.000") + " ms" : "Un autre programme impose déjà " + WinTimer.Ms(x.Stats.Units) + ".", 12.5, "Soft")), right), 14));
            }
            results.Children.Add(Ui.At(Ui.T((best == null ? "Pas de vraie différence entre les valeurs mesurées. " : "Plus la moyenne est proche de 1 ms, mieux c'est. ") + "Ces mesures portent sur le minuteur, pas sur le délai entre ta souris et l'écran.", 12.5, "Soft"), 0, 4, 0, 0));
        }
    }
}
