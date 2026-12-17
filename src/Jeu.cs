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

    public class GameApp { public string Name, Title; public bool Open, Chosen; }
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
                list[p.ProcessName] = new GameApp { Name = p.ProcessName, Title = (string.IsNullOrWhiteSpace(title) ? p.ProcessName : title).Replace("|", " "), Open = true };
            }
            foreach (var s in saved)
            {
                if (!list.ContainsKey(s[0])) list[s[0]] = new GameApp { Name = s[0], Title = s[1] };
                list[s[0]].Chosen = true;
            }
            return list.Values.OrderByDescending(a => a.Chosen).ThenBy(a => a.Title).ToList();
        }

        public static void Choose(IEnumerable<GameApp> apps) { Put("Applis", apps.Where(a => a.Chosen).Select(a => a.Name + "|" + a.Title).ToArray()); }

        public static GameStart Start(bool auto)
        {
            var r = new GameStart();
            if (Active) return r;
            foreach (var n in new[] { "Alimentation", "Minuteur", "Fermees", "Auto" }) Drop(n);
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

            // Fermeture polie, comme la croix de la fenêtre : jamais de force, pour ne perdre aucun travail.
            var asked = new Dictionary<string, string>();
            var titles = new Dictionary<string, string>();
            foreach (var s in Saved())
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
            foreach (var f in reopen ? Get("Fermees") as string[] ?? new string[0] : new string[0])
            {
                if (Mine(Path.GetFileNameWithoutExtension(f)).Count > 0) continue;
                try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(f) }); }
                catch (Exception) { failed.Add(Path.GetFileNameWithoutExtension(f)); }
            }
            foreach (var n in new[] { "Alimentation", "Minuteur", "Fermees", "Active", "Auto", "Debut" }) Drop(n);
            return failed;
        }
    }

    public class GamePage : PageBase
    {
        readonly TextBlock state = Ui.T("–", 20, "Text", true), power = Ui.T("–", 20, "Text", true), timer = Ui.T("–", 20, "Text", true);
        readonly StackPanel apps = new StackPanel(), games = new StackPanel();
        readonly CheckBox auto = Ui.Switch("Session automatique", false);
        readonly System.Windows.Threading.DispatcherTimer watch = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        bool shownActive;
        readonly Button start, stop;
        List<GameApp> list = new List<GameApp>();

        public GamePage() : base("Session de jeu", "Un clic avant de jouer, un clic après : IXIHUB prépare le PC, puis remet tout comme avant.")
        {
            Actions.Children.Add(stop = Ui.Btn("Terminer la session", "\uE71A", true, () => Host.Do(Stop)));
            Actions.Children.Add(start = Ui.Btn("Démarrer la session", "\uE768", true, () => Host.Do(Start)));
            Body.Children.Add(Ui.At(Ui.Columns(10, Tile("Session", state), Tile("Alimentation", power), Tile("Minuteur de Windows", timer)), 0, 0, 0, 12));
            auto.Click += (s, e) => Host.Do(SetAuto);
            Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("\uE7FC", 18), 2, 0, 16, 0), Ui.Stack(Ui.T("Session automatique", 14, "Text", true),
                Ui.T("Démarre quand tu lances un jeu et se termine 30 secondes après sa fermeture. Les applis cochées se ferment sans te demander. IXIHUB reste en arrière-plan, sans fenêtre, et se relance avec Windows.", 12.5, "Soft")), auto), 14));
            Card("\uE945", "Performances élevées", "Le processeur reste prêt au lieu de ralentir pour économiser l'énergie. Le PC consomme un peu plus pendant la session.");
            Card("\uE916", "Minuteur précis", "Même réglage que la page Latence, seulement le temps de la session.");
            Body.Children.Add(Ui.At(Ui.Line(null, Ui.Stack(Ui.T("Applis à fermer", 15, "Text", true), Ui.T("Coche celles qui te gênent en jeu. Elles seront rouvertes à la fin de la session.", 12.5, "Soft")), Ui.Btn("Actualiser", "\uE72C", false, () => Host.Do(Sync))), 0, 14, 0, 10));
            Body.Children.Add(apps);
            Body.Children.Add(Ui.At(Ui.Line(null, Ui.Stack(Ui.T("Jeux reconnus", 15, "Text", true), Ui.T("Les jeux installés avec Steam, Epic, Riot, Xbox, Ubisoft et GOG sont reconnus tout seuls. Ajoute les autres ici, comme Minecraft ou Roblox.", 12.5, "Soft")), Ui.Btn("Ajouter un jeu", "\uE710", false, AddGame)), 0, 14, 0, 10));
            Body.Children.Add(games);
            watch.Tick += (s, e) => { if (GameSession.Active != shownActive) Host.Do(Sync); };
        }

        void ShowGames()
        {
            games.Children.Clear();
            foreach (var g in GameWatch.Added())
            {
                string exe = g;
                games.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("\uE7FC", 18), 2, 0, 16, 0), Ui.At(Ui.T(exe, 14, "Text", true), 0, 6, 0, 0), Ui.Btn("Retirer", null, false, () => { GameWatch.Remove(exe); ShowGames(); })), 14));
            }
        }

        void AddGame()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Choisis le programme du jeu", Filter = "Programmes|*.exe" };
            if (d.ShowDialog(Host) != true) return;
            bool ok = GameWatch.Add(d.FileName);
            ShowGames();
            Host.Say(ok ? Path.GetFileNameWithoutExtension(d.FileName) + " est ajouté à tes jeux." : "C'est un programme de Windows, pas un jeu.");
        }

        async Task SetAuto()
        {
            bool want = auto.IsChecked == true;
            await Host.Busy(want ? "Activation..." : "Arrêt...", () => { if (want) GameWatch.Job.Start(); else GameWatch.Job.Stop(); return 0; });
            await Sync();
            Host.Say(GameWatch.Job.Running == want ? (want ? "Session automatique active. Tu peux fermer IXIHUB et lancer ton jeu." : "Session automatique coupée." + (GameSession.Active ? " Une session est encore en cours : clique sur « Terminer la session »." : "")) : "Le changement n'a pas pu être fait.");
        }

        static Border Tile(string name, TextBlock value) { return Ui.Card(Ui.Stack(Ui.T(name, 12, "Soft"), Ui.At(value, 0, 4, 0, 0))); }
        void Card(string glyph, string title, string text) { Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon(glyph, 18), 2, 0, 16, 0), Ui.Stack(Ui.T(title, 14, "Text", true), Ui.T(text, 12.5, "Soft")), null), 14)); }

        public override Task OnShow() { watch.Start(); ShowGames(); return Sync(); }
        public override void OnHide() { watch.Stop(); }

        async Task Sync()
        {
            bool on = shownActive = GameSession.Active;
            auto.IsChecked = GameWatch.Job.Running;
            state.Text = !on ? "Arrêtée" : GameSession.Auto ? "En cours (auto)" : "En cours";
            state.Foreground = Ui.B(on ? "Good" : "Text");
            power.Text = GameSession.HighPower ? "Élevée" : "Normale";
            timer.Text = WinTimer.Ms(WinTimer.Current());
            start.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            stop.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            list = await Task.Run(() => GameSession.Apps());
            apps.Children.Clear();
            if (list.Count == 0) apps.Children.Add(Ui.Card(Ui.T("Aucune appli ouverte pour l'instant. Ouvre celles que tu veux ajouter, puis clique sur Actualiser.", 13, "Soft"), 14));
            foreach (var a in list)
            {
                var app = a;
                var tick = new CheckBox { Style = Ui.S("Tick"), IsChecked = a.Chosen, IsEnabled = !on, Margin = new Thickness(2, 0, 16, 0) };
                System.Windows.Automation.AutomationProperties.SetName(tick, a.Title);
                tick.Click += (s, e) => { app.Chosen = tick.IsChecked == true; GameSession.Choose(list); };
                apps.Children.Add(Ui.Card(Ui.Line(tick, Ui.Stack(Ui.T(a.Title, 14, "Text", true), Ui.T(a.Open ? "Ouverte" : "Fermée", 12.5, "Soft")), null), 14));
            }
        }

        async Task Start()
        {
            await Sync();
            var close = list.Where(a => a.Chosen && a.Open).ToList();
            if (close.Count > 0 && !Host.Ask("Démarrer la session ?", "Ces applis vont se fermer :\n\n" + string.Join("\n", close.Select(a => "•  " + a.Title)) + "\n\nEnregistre ton travail avant. Une appli qui te pose une question reste ouverte.", "Démarrer")) return;
            var r = await Host.Busy("Préparation du PC...", () => GameSession.Start(false));
            await Sync();
            Host.Say("Session démarrée. Bon jeu !" + (r.Closed.Count > 0 ? " Fermé : " + string.Join(", ", r.Closed) + "." : "") + (r.StillOpen.Count > 0 ? " Encore ouvert, peut-être près de l'horloge : " + string.Join(", ", r.StillOpen) + "." : ""));
        }

        async Task Stop()
        {
            var failed = await Host.Busy("Retour à la normale...", () => GameSession.Stop());
            await Sync();
            Host.Say("Session terminée, tout est comme avant." + (failed.Count > 0 ? " À rouvrir toi-même : " + string.Join(", ", failed) + "." : ""));
        }
    }
}
