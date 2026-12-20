// Session de jeu automatique : repère le lancement et la fermeture des jeux. Le jeu lui-même n'est jamais touché.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace IXIHUB
{
    // Processus d'arrière-plan d'IXIHUB : un seul à la fois, relancé avec Windows, arrêté proprement.
    public class Background
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly string verb, runName, mutexName, stopName;

        public Background(string verb, string name)
        {
            this.verb = verb;
            runName = "IXIHUB " + name;
            mutexName = @"Local\IXIHUB." + name;
            stopName = mutexName + ".Stop";
        }

        public bool Running
        {
            get
            {
                Mutex m;
                if (!Mutex.TryOpenExisting(mutexName, out m)) return false;
                m.Dispose();
                return true;
            }
        }

        public void Start()
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(runName, "\"" + exe + "\" " + verb);
            Startup.Write(0, runName, true);
            Process.Start(new ProcessStartInfo(exe, verb) { UseShellExecute = false });
            for (int i = 0; i < 30 && !Running; i++) Thread.Sleep(100);
        }

        public void Stop()
        {
            Forget();
            EventWaitHandle stop;
            if (EventWaitHandle.TryOpenExisting(stopName, out stop)) using (stop) stop.Set();
            for (int i = 0; i < 150 && Running; i++) Thread.Sleep(100);
        }

        // Ne se relance plus avec Windows.
        public void Forget()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(runName, false);
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true)) if (k != null) k.DeleteValue(runName, false);
        }

        public bool PointsTo(string exe) { return Updater.RunPointsTo(runName, exe); }

        // Garde la place pendant tout body : un second exemplaire s'arrête aussitôt.
        public int Own(Func<EventWaitHandle, int> body)
        {
            using (var stop = new EventWaitHandle(false, EventResetMode.AutoReset, stopName))
            using (var mutex = new Mutex(false, mutexName))
            {
                bool mine;
                try { mine = mutex.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
                if (!mine) return 0;
                stop.Reset();
                int r = body(stop);
                mutex.ReleaseMutex();
                return r;
            }
        }

        public int Loop(int ms, Action begin, Action turn, Action end)
        {
            return Own(stop =>
            {
                begin();
                do turn(); while (!stop.WaitOne(ms));
                end();
                return 0;
            });
        }
    }

    public enum Act { None, Start, Stop }

    // Décide quand démarrer et terminer. Séparé de Windows pour pouvoir être testé.
    public class AutoDecider
    {
        public const int Wait = 30;      // secondes sans jeu avant de terminer : un jeu qui se relance ne coupe pas la session
        bool playing;
        DateTime last;

        // Une session automatique restée ouverte (PC éteint en plein jeu) sera terminée si aucun jeu ne tourne.
        public AutoDecider(DateTime now, bool leftover) { playing = leftover; last = now; }

        public Act Step(DateTime now, bool game, bool active, bool auto)
        {
            if (game)
            {
                bool first = !playing;
                playing = true;
                last = now;
                return first && !active ? Act.Start : Act.None;      // une seule fois par jeu : si tu termines la session à la main, elle ne revient pas
            }
            if (!playing || (now - last).TotalSeconds < Wait) return Act.None;
            playing = false;
            return active && auto ? Act.Stop : Act.None;             // une session démarrée à la main reste à toi
        }
    }

    public static class GameWatch
    {
        public static readonly Background Job = new Background("--games", "Jeux");
        public static string Store = @"Software\IXIHUB\Jeux";        // modifiable pour les tests
        const string Value = "Ajoutes";

        static readonly Regex Folders = new Regex(@"\\(?:steamapps\\common|Epic Games|Riot Games|XboxGames|GOG Games|GOG Galaxy\\Games|Ubisoft Game Launcher\\games)\\([^\\]+)\\", RegexOptions.IgnoreCase);
        static readonly Regex NotGames = new Regex(@"^(?:Riot Client|Launcher|Epic Online Services|DirectXRedist|UE_.*|GameSave|wallpaper_engine|Steamworks Shared|Steam Controller Configs|SteamVR|Proton.*|Soundpad|OBS Studio|Lossless Scaling|Blender|VTube Studio|Borderless Gaming)$", RegexOptions.IgnoreCase);
        static readonly Regex Helpers = new Regex(@"crash|anti.?cheat|\beac\b|battleye|^BEService|setup|install|redist|launcher|updater", RegexOptions.IgnoreCase);

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder name, ref uint size);

        // Même information que l'onglet Détails du Gestionnaire des tâches, avec l'accès le plus limité.
        public static string PathOf(int id)
        {
            IntPtr h = OpenProcess(0x1000, false, id);
            if (h == IntPtr.Zero) return "";
            try { var s = new StringBuilder(1024); uint n = 1024; return QueryFullProcessImageNameW(h, 0, s, ref n) ? s.ToString() : ""; }
            finally { CloseHandle(h); }
        }

        // Nom du jeu, ou null si ce programme n'en est pas un.
        public static string NameOf(string path, IList<string> added)
        {
            if (path == "") return null;
            string exe = Path.GetFileNameWithoutExtension(path);
            if (added.Contains(exe, StringComparer.OrdinalIgnoreCase)) return exe;
            var m = Folders.Match(path);
            return m.Success && !NotGames.IsMatch(m.Groups[1].Value) && !Helpers.IsMatch(exe) ? m.Groups[1].Value : null;
        }

        public static List<string> Added() { using (var k = Registry.CurrentUser.OpenSubKey(Store)) return ((k == null ? null : k.GetValue(Value) as string[]) ?? new string[0]).ToList(); }
        static void SaveAdded(IEnumerable<string> l) { using (var k = Registry.CurrentUser.CreateSubKey(Store)) k.SetValue(Value, l.ToArray()); }
        public static void Remove(string exe) { SaveAdded(Added().Where(x => x != exe)); }

        // Faux pour un programme de Windows : il tournerait tout le temps.
        public static bool Add(string path)
        {
            if (path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase)) return false;
            string exe = Path.GetFileNameWithoutExtension(path);
            SaveAdded(Added().Where(x => !string.Equals(x, exe, StringComparison.OrdinalIgnoreCase)).Concat(new[] { exe }));
            return true;
        }

        // Le chemin n'est lu qu'une fois par programme ; un jeu compte dès qu'il a affiché une fenêtre, jusqu'à sa fermeture.
        static Dictionary<string, string> paths = new Dictionary<string, string>();
        static HashSet<string> shown = new HashSet<string>();

        public static string Current()
        {
            var added = Added();
            int session = Process.GetCurrentProcess().SessionId;
            var now = new Dictionary<string, string>();
            string game = null;
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    if (p.SessionId != session) continue;
                    string key = p.Id + "|" + p.ProcessName, path;
                    if (!paths.TryGetValue(key, out path)) path = PathOf(p.Id);
                    now[key] = path;
                    string name = NameOf(path, added);
                    if (name == null) continue;
                    try { if (!shown.Contains(key) && p.MainWindowHandle == IntPtr.Zero) continue; } catch (InvalidOperationException) { continue; }
                    shown.Add(key);
                    game = name;
                }
            paths = now;
            shown.IntersectWith(now.Keys);
            return game;
        }

        // Processus d'arrière-plan, sans fenêtre.
        public static int Run()
        {
            AutoDecider d = null;
            return Job.Loop(4000,
                () => d = new AutoDecider(DateTime.Now, GameSession.Active && GameSession.Auto),
                () =>
                {
                    string game = Current();
                    var act = d.Step(DateTime.Now, game != null, GameSession.Active, GameSession.Auto);
                    if (act == Act.Start) GameSession.Start(true, game);
                    if (act == Act.Stop) GameSession.Stop();
                },
                () => { });
        }
    }
}
