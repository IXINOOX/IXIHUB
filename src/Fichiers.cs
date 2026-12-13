// Page Gros fichiers : ce qui prend le plus de place. Seuls tes propres fichiers peuvent aller à la corbeille.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace IXIHUB
{
    public class BigItem { public string Path, Title, Note; public long Size; public bool Folder, CanDelete; public DateTime Date; }

    public static class BigFiles
    {
        const long Minimum = 100L * 1048576;
        static string Folder(Environment.SpecialFolder f) { return Environment.GetFolderPath(f).TrimEnd('\\') + "\\"; }

        // Un jeu ou un programme compte pour une seule ligne : supprimer un de ses fichiers le casserait.
        static readonly Regex[] Groups = new[]
        {
            @"^.+?\\steamapps\\(?:common|workshop\\content)\\[^\\]+", @"^.+?\\Epic Games\\[^\\]+", @"^.+?\\(?:Riot Games|XboxGames|GOG Games|Ubisoft Game Launcher\\games)\\[^\\]+",
            @"^[A-Z]:\\(?:Program Files(?: \(x86\))?|ProgramData)\\[^\\]+", @"^[A-Z]:\\Users\\[^\\]+\\AppData\\(?:Local|LocalLow|Roaming)\\(?:(?:Packages|Programs)\\)?[^\\]+"
        }.Select(x => new Regex(x, RegexOptions.IgnoreCase)).ToArray();

        public static string GroupOf(string path)
        {
            foreach (var g in Groups)
            {
                var m = g.Match(path);
                if (m.Success && m.Length < path.Length && path[m.Length] == '\\') return m.Value;
            }
            return null;
        }

        // Dans ton dossier personnel (hors AppData) ou sur un autre disque que celui de Windows, et jamais dans un programme.
        public static bool CanDelete(string path)
        {
            if (GroupOf(path) != null || path.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            string full = System.IO.Path.GetFullPath(path);
            if (full.StartsWith(Folder(Environment.SpecialFolder.UserProfile), StringComparison.OrdinalIgnoreCase)) return true;
            string system = System.IO.Path.GetPathRoot(Environment.SystemDirectory);
            return !full.StartsWith(system, StringComparison.OrdinalIgnoreCase) && full.IndexOf(@"\Windows\", StringComparison.OrdinalIgnoreCase) < 0;
        }

        static bool IsLink(FileAttributes a) { return (a & FileAttributes.ReparsePoint) != 0; }

        public static List<BigItem> Scan(IEnumerable<string> roots, Action<string> progress)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var files = new List<BigItem>();
            var groups = new Dictionary<string, BigItem>(StringComparer.OrdinalIgnoreCase);
            var todo = new Stack<DirectoryInfo>(roots.Select(r => new DirectoryInfo(r)));
            long seen = 0;
            while (todo.Count > 0)
            {
                var dir = todo.Pop();
                string group = GroupOf(dir.FullName + "\\.");
                try
                {
                    foreach (var e in dir.EnumerateFileSystemInfos())
                    {
                        if (IsLink(e.Attributes)) continue;       // raccourci vers un autre dossier : déjà compté ailleurs
                        var sub = e as DirectoryInfo;
                        if (sub != null)
                        {
                            if (!string.Equals(sub.FullName, windows, StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(sub.Name, @"^(\$Recycle\.Bin|System Volume Information)$", RegexOptions.IgnoreCase)) todo.Push(sub);
                            continue;
                        }
                        var f = (FileInfo)e;
                        if (++seen % 50000 == 0) progress(seen.ToString("N0") + " fichiers vérifiés...");
                        if ((f.Attributes & FileAttributes.Offline) != 0) continue;     // fichier resté dans le cloud
                        if (group != null)
                        {
                            BigItem g;
                            if (!groups.TryGetValue(group, out g)) groups[group] = g = new BigItem { Path = group, Folder = true, Title = System.IO.Path.GetFileName(group), Note = group.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) >= 0 ? "Jeu Steam : désinstalle-le depuis Steam." : group.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0 || group.IndexOf(@"\ProgramData\", StringComparison.OrdinalIgnoreCase) >= 0 ? "Données d'un programme : à gérer depuis ce programme." : "Programme ou jeu : désinstalle-le depuis son lanceur ou Windows." };
                            g.Size += f.Length;
                        }
                        else if (f.Length >= Minimum && (f.Attributes & FileAttributes.System) == 0)
                            files.Add(new BigItem { Path = f.FullName, Title = f.Name, Size = f.Length, Date = f.LastWriteTime, CanDelete = CanDelete(f.FullName) });
                    }
                }
                catch (UnauthorizedAccessException) { }      // dossier réservé à Windows ou à un autre compte
                catch (IOException) { }
            }
            return files.Concat(groups.Values.Where(g => g.Size >= Minimum)).OrderByDescending(i => i.Size).Take(60).ToList();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Operation
        {
            public IntPtr Window;
            public uint Action;
            [MarshalAs(UnmanagedType.LPWStr)] public string From;
            [MarshalAs(UnmanagedType.LPWStr)] public string To;
            public ushort Flags;
            public int Aborted;
            public IntPtr Names;
            [MarshalAs(UnmanagedType.LPWStr)] public string Title;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref Operation o);

        // Corbeille de Windows. S'il n'y a pas la place, Windows demande avant de supprimer pour de bon.
        public static bool Recycle(BigItem i, IntPtr window)
        {
            var f = new FileInfo(i.Path);
            if (!Environment.Is64BitProcess || i.Folder || !CanDelete(i.Path) || !f.Exists || f.Length != i.Size || IsLink(f.Attributes)) return false;
            var o = new Operation { Window = window, Action = 3, From = f.FullName + "\0\0", Flags = 0x40 | 0x10 | 0x4000 };
            return SHFileOperationW(ref o) == 0 && o.Aborted == 0 && !File.Exists(i.Path);
        }
    }

    public class BigFilesPage : PageBase
    {
        readonly StackPanel result = new StackPanel();

        public BigFilesPage() : base("Gros fichiers", "Montre ce qui prend le plus de place sur tes disques. IXIHUB ne supprime rien tout seul.")
        {
            Actions.Children.Add(Ui.Btn("Analyser", "", true, () => Host.Do(Scan)));
            Body.Children.Add(result);
            result.Children.Add(Ui.Card(Ui.T("Lance l'analyse pour voir tes plus gros fichiers, jeux et programmes. Elle peut prendre quelques minutes.", 13, "Soft")));
        }

        async Task Scan()
        {
            var list = await Host.Busy("Analyse des disques...", () => BigFiles.Scan(DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name).ToList(), Host.Progress));
            result.Children.Clear();
            if (list.Count == 0) { result.Children.Add(Ui.Card(Ui.T("Aucun fichier de plus de 100 Mo."))); return; }
            result.Children.Add(Ui.At(Ui.T(list.Count + " éléments, du plus gros au plus petit. Seuls tes fichiers personnels ont le bouton Corbeille.", 13, "Soft"), 0, 0, 0, 10));
            foreach (var i in list) result.Children.Add(Item(i));
        }

        Border Item(BigItem i)
        {
            var size = Ui.At(Ui.T(Ui.Size(i.Size), 14, "Text", true), 16, 0, 4, 0);
            size.VerticalAlignment = VerticalAlignment.Center;
            var right = Ui.Row(size, Ui.Btn("Ouvrir", "", false, () => Reveal(i)));
            var path = Ui.T(i.Path, 12, "Soft");
            path.TextWrapping = TextWrapping.NoWrap;
            path.TextTrimming = TextTrimming.CharacterEllipsis;
            path.ToolTip = i.Path;
            Border card = null;
            if (i.CanDelete) right.Children.Add(Ui.Btn("Corbeille", "", false, () => Host.Do(() => Remove(i, card))));
            card = Ui.Card(Ui.Line(Ui.At(Ui.Icon(i.Folder ? "" : "", 18), 2, 0, 16, 0), Ui.Stack(Ui.T(i.Title, 14, "Text", true), path, Ui.T(i.Note ?? "Modifié le " + i.Date.ToString("dd/MM/yyyy"), 12, "Soft")), right), 14);
            return card;
        }

        void Reveal(BigItem i)
        {
            if (!File.Exists(i.Path) && !Directory.Exists(i.Path)) { Host.Say("Cet élément n'existe plus."); return; }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + i.Path + "\"") { UseShellExecute = false });
        }

        Task Remove(BigItem i, Border card)
        {
            if (Host.Ask("Mettre à la corbeille ?", i.Path + "\n\nTaille : " + Ui.Size(i.Size) + ". La place est libérée seulement quand tu vides la corbeille.", "Mettre à la corbeille"))
            {
                bool ok = BigFiles.Recycle(i, new System.Windows.Interop.WindowInteropHelper(Host).Handle);
                if (ok) result.Children.Remove(card);
                Host.Say(ok ? i.Title + " est dans la corbeille." : "Le fichier n'a pas été déplacé. Il est peut-être utilisé, ou il a changé depuis l'analyse.");
            }
            return Task.FromResult(0);
        }
    }
}
