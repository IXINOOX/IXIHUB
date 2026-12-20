// Test de FPS : PresentMon (Intel) lit les images affichées, signalées par Windows. Le jeu n'est jamais touché ni modifié.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;

namespace IXIHUB
{
    public class FpsTest
    {
        public DateTime When;
        public string Game = "", Setup = "";          // Setup : réglages actifs pendant le test, pour dire ce qui a changé
        public int Frames, Stutters;
        public double Seconds, Average, Low1, Worst, Gpu = -1;      // Gpu : part du temps où la carte graphique travaille
        public double[] Points = new double[0];
    }

    public static class Fps
    {
        public const int PointCount = 160;

        // ms : durée de chaque image. gpu : temps de travail de la carte graphique pour chaque image (ou vide).
        public static FpsTest Compute(IList<double> ms, IList<double> gpu)
        {
            var t = new FpsTest { When = DateTime.Now, Frames = ms.Count };
            if (ms.Count < 2) return t;
            double total = ms.Sum();
            t.Seconds = total / 1000;
            t.Average = 1000 * ms.Count / total;
            var slow = ms.OrderByDescending(x => x).ToList();
            t.Worst = slow[0];
            t.Low1 = 1000 / slow.Take(Math.Max(1, (int)Math.Ceiling(ms.Count * 0.01))).Average();
            if (gpu.Count > 0) t.Gpu = Math.Min(1, gpu.Sum() / total);

            // Saccade : image bien plus longue que les 30 d'avant. Deux à moins de 0,25 s n'en font qu'une.
            double clock = 0, last = -1000;
            for (int i = 0; i < ms.Count; i++)
            {
                clock += ms[i];
                if (i < 10) continue;
                int from = Math.Max(0, i - 30);
                var before = new double[i - from];
                for (int k = from; k < i; k++) before[k - from] = ms[k];
                Array.Sort(before);
                double usual = before[before.Length / 2];
                if (ms[i] <= usual * 2.5 || ms[i] - usual <= 10) continue;
                if (clock - last > 250) t.Stutters++;
                last = clock;
            }

            // Courbe : FPS par tranche de temps.
            int n = Math.Min(PointCount, Math.Max(2, ms.Count / 4));
            var time = new double[n]; var count = new double[n];
            clock = 0;
            foreach (var m in ms)
            {
                int k = Math.Min(n - 1, (int)(clock / total * n));
                time[k] += m; count[k]++;
                clock += m;
            }
            t.Points = new double[n];
            for (int i = 0; i < n; i++) t.Points[i] = time[i] > 0 ? 1000 * count[i] / time[i] : i > 0 ? t.Points[i - 1] : 0;      // rien d'affiché : l'image précédente dure encore
            return t;
        }

        // Lit les lignes de PresentMon. Un programme peut avoir plusieurs surfaces : on garde celle du jeu, la plus active.
        public static FpsTest Read(IEnumerable<string> lines)
        {
            int swap = -1, between = -1, busy = -1;
            var all = new Dictionary<string, KeyValuePair<List<double>, List<double>>>();
            foreach (var line in lines)
            {
                var p = line.Split(',');
                if (swap < 0)
                {
                    swap = Array.IndexOf(p, "SwapChainAddress"); between = Array.IndexOf(p, "MsBetweenPresents"); busy = Array.IndexOf(p, "MsGPUBusy");
                    if (swap >= 0 && between < 0) throw new InvalidDataException("colonnes inconnues");
                    continue;
                }
                double ms, g;
                if (p.Length <= Math.Max(swap, Math.Max(between, busy)) || !Number(p[between], out ms) || ms <= 0) continue;
                KeyValuePair<List<double>, List<double>> s;
                if (!all.TryGetValue(p[swap], out s)) all[p[swap]] = s = new KeyValuePair<List<double>, List<double>>(new List<double>(), new List<double>());
                s.Key.Add(ms);
                if (busy >= 0 && Number(p[busy], out g)) s.Value.Add(g);
            }
            if (all.Count == 0) return new FpsTest();
            var best = all.Values.OrderByDescending(v => v.Key.Count).First();
            return Compute(best.Key, best.Value.Count > best.Key.Count / 2 ? best.Value : new List<double>());
        }

        static bool Number(string s, out double v) { return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v); }

        // ----- Historique -----

        static string FileName { get { return Path.Combine(NetWatch.Dir, "fps.txt"); } }
        static string F(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string Clean(string s) { return (s ?? "").Replace("|", " ").Replace("\r", " ").Replace("\n", " "); }

        public static string Line(FpsTest t)
        {
            return string.Join("|", t.When.ToString("s"), Clean(t.Game), t.Frames, F(t.Seconds), F(t.Average), F(t.Low1), F(t.Worst), t.Stutters, F(t.Gpu), Clean(t.Setup), string.Join(" ", t.Points.Select(F)));
        }

        public static FpsTest Parse(string line)
        {
            var p = line.Split('|');
            if (p.Length != 11) return null;
            try
            {
                Func<string, double> d = s => double.Parse(s, CultureInfo.InvariantCulture);
                return new FpsTest { When = DateTime.Parse(p[0], CultureInfo.InvariantCulture), Game = p[1], Frames = int.Parse(p[2]), Seconds = d(p[3]), Average = d(p[4]), Low1 = d(p[5]), Worst = d(p[6]), Stutters = int.Parse(p[7]), Gpu = d(p[8]), Setup = p[9], Points = p[10] == "" ? new double[0] : p[10].Split(' ').Select(d).ToArray() };
            }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
        }

        // Du plus récent au plus ancien.
        public static List<FpsTest> History()
        {
            try { return File.Exists(FileName) ? File.ReadAllLines(FileName).Select(Parse).Where(t => t != null).OrderByDescending(t => t.When).ToList() : new List<FpsTest>(); }
            catch (IOException) { return new List<FpsTest>(); }
        }

        public static void Save(IEnumerable<FpsTest> l)
        {
            Directory.CreateDirectory(NetWatch.Dir);
            File.WriteAllLines(FileName, l.OrderByDescending(t => t.When).Take(100).Select(Line));
        }

        // ----- Comparaison -----

        // D'un test à l'autre, un jeu varie tout seul : sous 5 % (8 % pour les pires moments), ce n'est pas un vrai changement.
        public static int Verdict(FpsTest old, FpsTest now)
        {
            double a = Change(old.Average, now.Average), l = Change(old.Low1, now.Low1);
            bool up = a >= 5 || l >= 8, down = a <= -5 || l <= -8;
            return up && down ? 2 : up ? 1 : down ? -1 : 0;
        }
        public static double Change(double old, double now) { return old <= 0 ? 0 : (now - old) / old * 100; }

        public static string Setup()
        {
            var l = Tweaks.All.Where(t => (t.Page == "opt" && t.Category != "Confidentialité" || t.Page == "lat") && Tweaks.IsOn(t)).Select(t => t.Id).ToList();
            if (GameSession.Active) l.Add("session");
            foreach (var s in Screens.List()) l.Add("hz" + s.Name.Replace("Écran ", "") + "=" + s.Hz);
            foreach (var o in new[] { "SwapEffectUpgradeEnable", "VRROptimizeEnable" }) if (DxOptions.IsOn(o)) l.Add(o);
            return string.Join(",", l);
        }

        public static List<string> Changes(string old, string now)
        {
            var a = old.Split(',').Where(x => x != "").ToList(); var b = now.Split(',').Where(x => x != "").ToList();
            var r = new List<string>();
            foreach (var x in b.Except(a)) if (x.StartsWith("hz")) r.Add("écran " + x.Substring(2).Replace("=", " à ") + " Hz"); else r.Add(Name(x) + " (activé)");
            foreach (var x in a.Except(b)) if (!x.StartsWith("hz")) r.Add(Name(x) + " (coupé)");
            return r;
        }

        static string Name(string id)
        {
            if (id == "session") return "Session de jeu";
            if (id == "SwapEffectUpgradeEnable") return "Optimiser les jeux en fenêtre";
            if (id == "VRROptimizeEnable") return "Fréquence variable pour les anciens jeux";
            var t = Tweaks.All.FirstOrDefault(x => x.Id == id);
            return t == null ? id : t.Title;
        }
    }

    // Le jeu affiché devant, ou la raison de ne pas mesurer.
    public static class FpsTarget
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }

        static readonly Regex NotGames = new Regex(@"^(?:IXIHUB|explorer|chrome|msedge|firefox|brave|opera|opera_gx|vivaldi|Discord.*|steam|steamwebhelper|obs64|vlc|Spotify|LockApp|SearchHost|StartMenuExperienceHost|ShellExperienceHost|ApplicationFrameHost|wallpaper\d*|powershell|WindowsTerminal|Code|claude)$", RegexOptions.IgnoreCase);
        // Vanguard, l'anti-triche de Riot, est très strict : aucune mesure quand un de ses jeux est ouvert.
        static readonly string[] Riot = { "VALORANT-Win64-Shipping", "VALORANT", "League of Legends", "LeagueClient" };

        public static bool RiotOpen() { return Riot.Any(n => { var l = Process.GetProcessesByName(n); foreach (var p in l) p.Dispose(); return l.Length > 0; }); }

        // Nom du jeu et numéro de processus, ou null.
        public static string Front(out int pid)
        {
            uint id;
            IntPtr h = GetForegroundWindow();
            GetWindowThreadProcessId(h, out id);
            pid = (int)id;
            if (pid == 0) return null;
            string path = GameWatch.PathOf(pid);
            if (path == "") return null;
            string exe = Path.GetFileNameWithoutExtension(path), name = GameWatch.NameOf(path, GameWatch.Added());
            if (name != null) return name;
            return NotGames.IsMatch(exe) || path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) || !FullScreen(h) ? null : exe;
        }

        static bool FullScreen(IntPtr h)
        {
            Rect r;
            if (!GetWindowRect(h, out r)) return false;
            var s = System.Windows.Forms.Screen.FromHandle(h).Bounds;
            return r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom;
        }
    }

    // Zone de mémoire partagée entre la page et le processus de mesure (qui peut être administrateur).
    public class FpsLink : IDisposable
    {
        public const int Waiting = 1, Recording = 2, Done = 3, Nothing = 4, Failed = 5;
        const int Size = 4096, PidAt = 0, CancelAt = 4, PhaseAt = 8, FramesAt = 12, NumbersAt = 16, CountAt = 80, PointsAt = 88;
        readonly MemoryMappedFile map;
        readonly MemoryMappedViewAccessor view;

        static string NameOf(string id) { return @"Local\IXIHUB.Fps." + new Guid(id).ToString("N"); }

        FpsLink(MemoryMappedFile m) { map = m; view = m.CreateViewAccessor(0, Size); }

        public static FpsLink Create(string id)
        {
            var s = new MemoryMappedFileSecurity();
            s.AddAccessRule(new AccessRule<MemoryMappedFileRights>(WindowsIdentity.GetCurrent().User, MemoryMappedFileRights.FullControl, AccessControlType.Allow));
            s.AddAccessRule(new AccessRule<MemoryMappedFileRights>(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), MemoryMappedFileRights.ReadWrite, AccessControlType.Allow));
            return new FpsLink(MemoryMappedFile.CreateNew(NameOf(id), Size, MemoryMappedFileAccess.ReadWrite, MemoryMappedFileOptions.None, s, HandleInheritability.None));
        }
        public static FpsLink Open(string id) { return new FpsLink(MemoryMappedFile.OpenExisting(NameOf(id), MemoryMappedFileRights.ReadWrite)); }

        public int Pid { get { return view.ReadInt32(PidAt); } set { view.Write(PidAt, value); } }
        public bool Cancel { get { return view.ReadInt32(CancelAt) != 0; } set { view.Write(CancelAt, value ? 1 : 0); } }
        public int Phase { get { return view.ReadInt32(PhaseAt); } set { view.Write(PhaseAt, value); } }

        public void Put(FpsTest t)
        {
            view.Write(FramesAt, t.Frames);
            var n = new[] { t.Seconds, t.Average, t.Low1, t.Worst, t.Stutters, t.Gpu };
            for (int i = 0; i < n.Length; i++) view.Write(NumbersAt + 8 * i, n[i]);
            int count = Math.Min(Fps.PointCount, t.Points.Length);
            view.Write(CountAt, count);
            for (int i = 0; i < count; i++) view.Write(PointsAt + 8 * i, t.Points[i]);
        }

        public FpsTest Get()
        {
            Func<int, double> n = i => { double v = view.ReadDouble(NumbersAt + 8 * i); return double.IsNaN(v) || double.IsInfinity(v) ? 0 : v; };
            int count = Math.Max(0, Math.Min(Fps.PointCount, view.ReadInt32(CountAt)));
            return new FpsTest { When = DateTime.Now, Frames = view.ReadInt32(FramesAt), Seconds = n(0), Average = n(1), Low1 = n(2), Worst = n(3), Stutters = (int)n(4), Gpu = n(5), Points = Enumerable.Range(0, count).Select(i => view.ReadDouble(PointsAt + 8 * i)).ToArray() };
        }

        public void Dispose() { view.Dispose(); map.Dispose(); }
    }

    // Processus « --fps » : attend le jeu choisi par la page, mesure, rend les chiffres et s'arrête.
    public static class FpsWorker
    {
        const string Session = "IXIHUB_FPS";
        public static string ToolOverride;       // tests : remplace PresentMon

        // Windows autorise la mesure aux administrateurs et au groupe « Utilisateurs du journal de performances ».
        public static bool Allowed
        {
            get
            {
                var me = WindowsIdentity.GetCurrent();
                var p = new WindowsPrincipal(me);
                return p.IsInRole(WindowsBuiltInRole.Administrator) || p.IsInRole(new SecurityIdentifier(WellKnownSidType.BuiltinPerformanceLoggingUsersSid, null));
            }
        }

        // 0 = terminé, 1 = refusé, 2 = échec
        public static int Launch(string id, int seconds)
        {
            string args = "--fps " + id + " " + seconds + " " + Process.GetCurrentProcess().Id;
            if (!Allowed) return Sys.RunElevated(args);
            using (var p = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, args) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(); return p.ExitCode; }
        }

        public static int Run(string[] a)
        {
            int seconds = int.Parse(a[2]), parent = int.Parse(a[3]);
            if (seconds < 5 || seconds > 300) return 2;
            using (var link = FpsLink.Open(a[1]))
            {
                string dir = null;
                try
                {
                    string tool = ToolOverride ?? Extract(out dir);
                    link.Phase = FpsLink.Waiting;
                    var limit = DateTime.Now.AddMinutes(10);
                    while (link.Pid == 0)
                    {
                        if (link.Cancel || DateTime.Now > limit || !Alive(parent)) return 0;
                        Thread.Sleep(200);
                    }
                    link.Phase = FpsLink.Recording;
                    var lines = Record(tool, link.Pid, seconds, () => link.Cancel || !Alive(parent));
                    if (lines == null) return 0;
                    var t = Fps.Read(lines);
                    link.Put(t);
                    link.Phase = t.Frames < 30 ? FpsLink.Nothing : FpsLink.Done;
                    return 0;
                }
                catch (Exception) { link.Phase = FpsLink.Failed; return 2; }
                finally { if (dir != null) try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            }
        }

        static bool Alive(int pid) { try { using (var p = Process.GetProcessById(pid)) return !p.HasExited; } catch (ArgumentException) { return false; } }

        static List<string> Record(string tool, int pid, int seconds, Func<bool> cancelled)
        {
            var lines = new List<string>();
            string args = "--process_id " + pid + " --output_stdout --no_console_stats --no_track_input --timed " + seconds + " --terminate_after_timed --session_name " + Session + " --stop_existing_session";
            using (var p = new Process { StartInfo = new ProcessStartInfo(tool, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true } })
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (lines) lines.Add(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                var limit = DateTime.Now.AddSeconds(seconds + 20);
                while (!p.WaitForExit(200))
                {
                    if (!cancelled() && DateTime.Now < limit) continue;
                    bool late = DateTime.Now >= limit;
                    // Demande à PresentMon de fermer proprement sa session de mesure.
                    using (var q = Process.Start(new ProcessStartInfo(tool, "--terminate_existing_session --session_name " + Session) { UseShellExecute = false, CreateNoWindow = true })) q.WaitForExit(5000);
                    if (!p.WaitForExit(3000)) p.Kill();
                    if (late) throw new TimeoutException();
                    return null;
                }
                p.WaitForExit();      // attend la fin de la lecture
                if (p.ExitCode != 0) throw new InvalidOperationException("PresentMon : " + p.ExitCode);
            }
            lock (lines) return lines;
        }

        // PresentMon est rangé dans l'exe. En administrateur, il est posé dans un dossier où aucun autre programme ne peut écrire, puis effacé.
        static string Extract(out string temporary)
        {
            temporary = null;
            byte[] want;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PresentMon.exe"))
            using (var m = new MemoryStream()) { s.CopyTo(m); want = m.ToArray(); }
            string dir, file;
            if (new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", "IXIHUB-" + Guid.NewGuid().ToString("N"));
                var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                var acl = new DirectorySecurity();
                acl.SetAccessRuleProtection(true, false);
                acl.SetOwner(admins);
                acl.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                if (Directory.Exists(dir)) throw new IOException("dossier déjà présent");
                Directory.CreateDirectory(dir, acl);
                if (!admins.Equals(Directory.GetAccessControl(dir).GetOwner(typeof(SecurityIdentifier)))) throw new IOException("dossier non protégé");
                temporary = dir;
            }
            else Directory.CreateDirectory(dir = Path.Combine(NetWatch.Dir, "presentmon"));
            file = Path.Combine(dir, "PresentMon.exe");
            if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(want)) File.WriteAllBytes(file, want);
            return file;
        }
    }
}
