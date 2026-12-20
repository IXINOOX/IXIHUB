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
}
