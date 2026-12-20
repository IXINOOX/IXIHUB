// Page Session de jeu : ferme les applis choisies, alimentation élevée et minuteur précis, puis remet tout comme avant.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace IXIHUB
{
    // Préférences de l'appli elle-même.
    public static class Prefs
    {
        public static string Key = @"Software\IXIHUB";      // modifiable pour les tests
        public static bool Sound { get { return Flag("Son", true); } set { SetFlag("Son", value); } }
        public static bool UpdateCheck { get { return Flag("MajAuto", true); } set { SetFlag("MajAuto", value); } }
        public static bool Hotkey { get { return Flag("Raccourci", true); } set { SetFlag("Raccourci", value); } }
        public static int Color { get { return Math.Max(0, Math.Min(Palette.Names.Length - 1, Int("Couleur", 0))); } set { SetInt("Couleur", value); } }

        public static bool Exists { get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k != null; } }
        public static int Int(string name, int def) { using (var k = Registry.CurrentUser.OpenSubKey(Key)) { try { return k == null ? def : Convert.ToInt32(k.GetValue(name, def)); } catch (FormatException) { return def; } } }
        public static void SetInt(string name, int value) { using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, value); }
        public static string Text(string name) { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k == null ? null : k.GetValue(name) as string; }
        public static void SetText(string name, string value) { using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, value); }
        static bool Flag(string name, bool def) { return Int(name, def ? 1 : 0) != 0; }
        static void SetFlag(string name, bool on) { SetInt(name, on ? 1 : 0); }
    }

    public class GameApp { public string Name, Title, File; public bool Open, Chosen; }
    public class GameStart { public List<string> Closed = new List<string>(), StillOpen = new List<string>(); public bool Plan, Timer; }

    public static class GameSession
    {
        public static string Store = @"Software\IXIHUB\Session";      // modifiable pour les tests
        static readonly Guid HighPerformance = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);

        static object Get(string name) { using (var k = Registry.CurrentUser.OpenSubKey(Store)) return k == null ? null : k.GetValue(name); }
        static void Put(string name, object value) { using (var k = Registry.CurrentUser.CreateSubKey(Store)) k.SetValue(name, value); }
        static void Drop(string name) { using (var k = Registry.CurrentUser.OpenSubKey(Store, true)) if (k != null) k.DeleteValue(name, false); }

        public static bool Active { get { return Convert.ToInt32(Get("Active") ?? 0) == 1; } }
        public static bool Auto { get { return Convert.ToInt32(Get("Auto") ?? 0) == 1; } }
        public static bool HighPower { get { return Sys.ActiveScheme() == HighPerformance; } }

        // Une seule ligne par appli : "nom du programme|titre affiché".
        // Un jeu qui a son profil utilise sa propre liste.
        static List<string[]> Saved(GameProfile p) { return p == null ? Saved() : p.Apps; }
        public static string Game { get { return Get("Jeu") as string ?? ""; } }
        static List<string[]> Saved() { return (Get("Applis") as string[] ?? new string[0]).Select(l => l.Split('|')).Where(p => p.Length == 2).ToList(); }

        // Chemin du programme, ou null s'il appartient à Windows, au Store ou à un administrateur : on n'y touche pas.
        static string PathOf(Process p)
        {
            try
            {
                string f = p.MainModule.FileName;
                return f.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) || f.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0 ? null : f;
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        static List<Process> Mine(string name)
        {
            int session = Process.GetCurrentProcess().SessionId;
            return (name == null ? Process.GetProcesses() : Process.GetProcessesByName(name)).Where(p => p.SessionId == session).ToList();
        }

        public static List<GameApp> Apps()
        {
            var saved = Saved();
            var list = new Dictionary<string, GameApp>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Mine(null).Where(p => p.MainWindowHandle != IntPtr.Zero && p.ProcessName != "IXIHUB"))
            {
                string path = PathOf(p);
                if (path == null || list.ContainsKey(p.ProcessName)) continue;
                string title = null;
                try { title = FileVersionInfo.GetVersionInfo(path).FileDescription; } catch (IOException) { }
                list[p.ProcessName] = new GameApp { Name = p.ProcessName, Title = (string.IsNullOrWhiteSpace(title) ? p.ProcessName : title).Replace("|", " "), File = path, Open = true };
            }
            foreach (var s in saved)
            {
                if (!list.ContainsKey(s[0])) list[s[0]] = new GameApp { Name = s[0], Title = s[1] };
                list[s[0]].Chosen = true;
            }
            return list.Values.OrderByDescending(a => a.Chosen).ThenBy(a => a.Title).ToList();
        }

        public static void Choose(IEnumerable<GameApp> apps) { Put("Applis", apps.Where(a => a.Chosen).Select(a => a.Name + "|" + a.Title).ToArray()); }

        public static GameStart Start(bool auto, string game = null)
        {
            var profile = GameProfile.Load(game);
            var r = new GameStart();
            if (Active) return r;
            foreach (var n in new[] { "Alimentation", "Minuteur", "Fermees", "Auto", "Ecrans", "Jeu" }) Drop(n);
            if (profile != null) Put("Jeu", game);
            if (auto) Put("Auto", 1);
            Put("Debut", DateTime.Now.ToString("s"));
            Put("Active", 1);       // chaque étape est notée avant la suivante : « Terminer » marche même après un plantage

            var plan = Sys.ActiveScheme();
            if (plan != Guid.Empty && plan != HighPerformance)
            {
                Put("Alimentation", plan.ToString());
                Guid high = HighPerformance;
                r.Plan = PowerSetActiveScheme(IntPtr.Zero, ref high) == 0;
                if (!r.Plan) Drop("Alimentation");      // ce PC n'a pas ce mode
            }
            if (!WinTimer.Holding() && WinTimer.Current() > 5200)
            {
                Put("Minuteur", 1);
                WinTimer.Launch(5000);
                r.Timer = WinTimer.Holding();
            }

            // Fréquences du profil : un essai que Windows oublie au redémarrage, remis en place à la fin.
            if (profile != null)
            {
                var change = Screens.List().Where(s => profile.Hz.ContainsKey(s.Device) && Math.Abs(profile.Hz[s.Device] - s.Hz) > 1).ToList();
                if (change.Count > 0) Put("Ecrans", change.Select(s => s.Device + "|" + s.Hz + "|" + profile.Hz[s.Device]).ToArray());
                foreach (var s in change) Screens.SetHz(s.Device, profile.Hz[s.Device], false);
            }

            // Fermeture polie, comme la croix de la fenêtre : jamais de force, pour ne perdre aucun travail.
            var asked = new Dictionary<string, string>();
            var titles = new Dictionary<string, string>();
            foreach (var s in Saved(profile))
                foreach (var p in Mine(s[0]))
                {
                    string path = PathOf(p);
                    if (path == null || p.MainWindowHandle == IntPtr.Zero) continue;
                    if (p.CloseMainWindow()) { asked[s[0]] = path; titles[s[0]] = s[1]; }
                }
            for (int i = 0; i < 16 && asked.Keys.Any(n => Mine(n).Count > 0); i++) Thread.Sleep(500);
            foreach (var a in asked) (Mine(a.Key).Count == 0 ? r.Closed : r.StillOpen).Add(titles[a.Key]);
            Put("Fermees", asked.Where(a => Mine(a.Key).Count == 0).Select(a => a.Value).ToArray());
            return r;
        }

        // Renvoie les applis qui n'ont pas pu être rouvertes.
        public static List<string> Stop()
        {
            var failed = new List<string>();
            // PC redémarré en plein jeu : Windows est reparti à neuf, on ne rouvre pas tout par surprise.
            DateTime began;
            var boot = DateTime.Now.AddSeconds(-(double)Stopwatch.GetTimestamp() / Stopwatch.Frequency);
            bool reopen = !Auto || !DateTime.TryParse(Get("Debut") as string, out began) || began > boot;
            Guid old;
            if (Guid.TryParse(Get("Alimentation") as string, out old) && HighPower) PowerSetActiveScheme(IntPtr.Zero, ref old);
            if (Convert.ToInt32(Get("Minuteur") ?? 0) == 1 && WinTimer.Saved() == 0) WinTimer.Stop();     // gardé si tu l'as rendu permanent entre-temps
            // Seulement si la fréquence est encore celle du profil : un changement fait par toi entre-temps est gardé.
            foreach (var line in Get("Ecrans") as string[] ?? new string[0])
            {
                var s = line.Split('|');
                int before, set;
                if (s.Length != 3 || !int.TryParse(s[1], out before) || !int.TryParse(s[2], out set)) continue;
                if (Screens.List().Any(x => x.Device == s[0] && Math.Abs(x.Hz - set) <= 1)) Screens.SetHz(s[0], before, false);
            }
            foreach (var f in reopen ? Get("Fermees") as string[] ?? new string[0] : new string[0])
            {
                if (Mine(Path.GetFileNameWithoutExtension(f)).Count > 0) continue;
                try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(f) }); }
                catch (Exception) { failed.Add(Path.GetFileNameWithoutExtension(f)); }
            }
            foreach (var n in new[] { "Alimentation", "Minuteur", "Fermees", "Active", "Auto", "Debut", "Ecrans", "Jeu" }) Drop(n);
            return failed;
        }
    }
}
