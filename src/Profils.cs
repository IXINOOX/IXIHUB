// Profils par jeu : jeux installés, et pour chacun ses applis à fermer et la fréquence des écrans.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace IXIHUB
{
    public class GameInfo { public string Name, Title, Folder; public bool Added; }      // Name : le nom reconnu par la session automatique

    public class GameProfile
    {
        public string Game;
        public List<string[]> Apps = new List<string[]>();                  // nom du programme, titre affiché
        public Dictionary<string, int> Hz = new Dictionary<string, int>();  // écran -> fréquence ; absent = ne pas changer

        static string Root { get { return GameWatch.Store + @"\Profils"; } }
        static string KeyOf(string game) { return Root + @"\" + game.Replace('\\', ' '); }

        // null : ce jeu suit les réglages communs.
        public static GameProfile Load(string game)
        {
            if (string.IsNullOrEmpty(game)) return null;
            using (var k = Registry.CurrentUser.OpenSubKey(KeyOf(game)))
            {
                if (k == null) return null;
                var p = new GameProfile { Game = game };
                p.Apps = (k.GetValue("Applis") as string[] ?? new string[0]).Select(l => l.Split('|')).Where(l => l.Length == 2).ToList();
                foreach (var l in k.GetValue("Ecrans") as string[] ?? new string[0])
                {
                    var s = l.Split('|');
                    int hz;
                    if (s.Length == 2 && int.TryParse(s[1], out hz) && hz > 0) p.Hz[s[0]] = hz;
                }
                return p;
            }
        }

        public void Save()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(KeyOf(Game)))
            {
                k.SetValue("Applis", Apps.Select(a => a[0] + "|" + a[1].Replace("|", " ")).ToArray());
                k.SetValue("Ecrans", Hz.Select(h => h.Key + "|" + h.Value).ToArray());
            }
        }

        public static void Delete(string game) { Registry.CurrentUser.DeleteSubKeyTree(KeyOf(game), false); }

        public string Summary(List<ScreenInfo> screens)
        {
            var l = new List<string> { Apps.Count == 0 ? "Ne ferme rien" : "Ferme " + (Apps.Count <= 2 ? string.Join(" et ", Apps.Select(a => a[1])) : Apps.Count + " applis") };
            foreach (var s in screens.Where(s => Hz.ContainsKey(s.Device))) l.Add(s.Name + " à " + Hz[s.Device] + " Hz");
            return string.Join("  ·  ", l);
        }
    }

    // Jeux installés, lus dans les fichiers des lanceurs. Rien n'est lancé ni modifié.
    public static class GameLibrary
    {
        // Le nom du magasin plutôt que celui du dossier : « Counter-Strike 2 » s'installe encore dans « Counter-Strike Global Offensive ».
        public static string TitleOf(string name)
        {
            var g = List().FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            return g == null ? name : g.Title;
        }

        public static List<GameInfo> List()
        {
            var l = new List<GameInfo>();
            var none = new string[0];
            Action<string, string> add = (folder, title) =>
            {
                try
                {
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                    string name = GameWatch.NameOf(folder.Replace('/', '\\').TrimEnd('\\') + @"\jeu.exe", none);
                    if (name != null && !l.Any(g => g.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) l.Add(new GameInfo { Name = name, Title = string.IsNullOrWhiteSpace(title) ? name : title, Folder = folder });
                }
                catch (ArgumentException) { }      // chemin illisible dans un fichier abîmé
            };
            Safe(() => Steam(add));
            Safe(() => Epic(add));
            foreach (var d in DriveInfo.GetDrives())
                foreach (var root in new[] { "Riot Games", "XboxGames" })
                    Safe(() =>
                    {
                        if (d.DriveType != DriveType.Fixed || !d.IsReady) return;
                        string dir = Path.Combine(d.RootDirectory.FullName, root);
                        if (Directory.Exists(dir)) foreach (var g in Directory.GetDirectories(dir)) add(g, null);
                    });
            foreach (var exe in GameWatch.Added())
                if (!l.Any(g => g.Name.Equals(exe, StringComparison.OrdinalIgnoreCase))) l.Add(new GameInfo { Name = exe, Title = exe, Added = true });
            return l.OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static void Safe(Action a) { try { a(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { } }

        static void Steam(Action<string, string> add)
        {
            string root;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) root = k == null ? null : k.GetValue("SteamPath") as string;
            if (root == null) return;
            var folders = new List<string> { root };
            string list = Path.Combine(root, @"steamapps\libraryfolders.vdf");
            if (File.Exists(list)) folders.AddRange(Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
            foreach (var f in folders.Select(f => Path.GetFullPath(f)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string apps = Path.Combine(f, "steamapps");
                if (!Directory.Exists(apps)) continue;
                foreach (var file in Directory.GetFiles(apps, "appmanifest_*.acf"))
                    Safe(() =>
                    {
                        string text = File.ReadAllText(file);
                        var dir = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"");
                        var name = Regex.Match(text, "\"name\"\\s+\"([^\"]+)\"");
                        if (dir.Success) add(Path.Combine(apps, "common", dir.Groups[1].Value), Regex.IsMatch(name.Groups[1].Value, @"^appid_\d+$") ? null : name.Groups[1].Value);
                    });
            }
        }

        static void Epic(Action<string, string> add)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.GetFiles(dir, "*.item"))
                Safe(() =>
                {
                    string text = File.ReadAllText(file);
                    var at = Regex.Match(text, "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"");
                    var name = Regex.Match(text, "\"DisplayName\"\\s*:\\s*\"([^\"]+)\"");
                    if (at.Success) add(at.Groups[1].Value.Replace(@"\\", @"\"), name.Groups[1].Value);
                });
        }
    }
}
