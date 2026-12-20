// Page Discord : mémoire en direct, relance, cache et accélération matérielle. Discord lui-même n'est jamais modifié.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace IXIHUB
{
    public class DiscordState { public int Count; public long Memory; public DateTime Since; }

    public static class DiscordApp
    {
        // Modifiables pour les tests.
        public static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
        public static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "discord");
        static string Settings { get { return Path.Combine(Data, "settings.json"); } }
        static string Updater { get { return Path.Combine(Root, "Update.exe"); } }

        [StructLayout(LayoutKind.Sequential)]
        struct Counters
        {
            public uint Size, Faults;
            public UIntPtr PeakWorkingSet, WorkingSet, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile, Private, PrivateWorkingSet;
            public ulong Shared;
        }
        [DllImport("psapi.dll", SetLastError = true)] static extern bool GetProcessMemoryInfo(IntPtr process, ref Counters c, uint size);

        public static bool Installed { get { return File.Exists(Updater); } }

        // Seulement les processus lancés depuis le dossier de Discord, dans cette session Windows.
        static List<Process> Running()
        {
            int session = Process.GetCurrentProcess().SessionId;
            string root = Root.TrimEnd('\\') + "\\";
            return Process.GetProcessesByName("Discord").Where(p =>
            {
                try { return p.SessionId == session && p.MainModule.FileName.StartsWith(root, StringComparison.OrdinalIgnoreCase); }
                catch (System.ComponentModel.Win32Exception) { return false; }
                catch (InvalidOperationException) { return false; }
            }).ToList();
        }

        // Mémoire occupée par Discord seul, sans les parties de Windows partagées avec d'autres programmes.
        static long Memory(Process p)
        {
            var c = new Counters();
            c.Size = (uint)Marshal.SizeOf(typeof(Counters));
            if (GetProcessMemoryInfo(p.Handle, ref c, c.Size)) return (long)c.PrivateWorkingSet.ToUInt64();
            return p.PrivateMemorySize64;     // Windows plus ancien
        }

        public static DiscordState Read()
        {
            var s = new DiscordState { Since = DateTime.MaxValue };
            foreach (var p in Running())
            {
                try { s.Memory += Memory(p); if (p.StartTime < s.Since) s.Since = p.StartTime; s.Count++; }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                p.Dispose();
            }
            return s;
        }

        static CleanItem Cache { get { return new CleanItem { Id = "discord", Paths = new[] { "Cache", "Code Cache", "GPUCache" }.Select(n => Path.Combine(Data, n)).ToArray() }; } }
        public static long CacheSize() { return Cleaner.Process(Cache, false); }

        // Ferme Discord, fait le travail demandé, puis le rouvre s'il était ouvert. Faux si Discord ne s'est pas fermé ou rouvert.
        public static bool WhileClosed(Action work)
        {
            bool wasOpen = Running().Count > 0;
            if (!Close()) return false;
            try { if (work != null) work(); }
            finally { if (wasOpen) Process.Start(new ProcessStartInfo(Updater, "--processStart Discord.exe") { UseShellExecute = false, WorkingDirectory = Root }); }
            for (int i = 0; wasOpen && i < 60; i++) { if (Running().Count > 0) return true; Thread.Sleep(500); }
            return !wasOpen;
        }

        static bool Close()
        {
            for (int turn = 0; turn < 10; turn++)
            {
                var list = Running();
                if (list.Count == 0) return true;
                foreach (var p in list)
                {
                    try { p.Kill(); p.WaitForExit(3000); }
                    catch (InvalidOperationException) { }                      // déjà fermé
                    catch (System.ComponentModel.Win32Exception) { }
                }
                Thread.Sleep(300);
            }
            return Running().Count == 0;
        }

        public static bool ClearCache() { return WhileClosed(() => Cleaner.Process(Cache, true)); }

        static readonly Regex Acceleration = new Regex("(\"enableHardwareAcceleration\"\\s*:\\s*)(true|false)");

        public static bool Accelerated()
        {
            if (!File.Exists(Settings)) return true;
            var m = Acceleration.Match(File.ReadAllText(Settings));
            return !m.Success || m.Groups[2].Value == "true";     // Discord l'active par défaut
        }

        public static bool SetAccelerated(bool on)
        {
            return WhileClosed(() =>
            {
                string old = File.ReadAllText(Settings), value = on ? "true" : "false";
                string text = Acceleration.IsMatch(old) ? Acceleration.Replace(old, "${1}" + value, 1) : new Regex("\\{").Replace(old, "{\n  \"enableHardwareAcceleration\": " + value + (Regex.IsMatch(old, "^\\s*\\{\\s*\\}\\s*$") ? "" : ","), 1);
                string temp = Settings + ".ixihub";
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                File.Replace(temp, Settings, null);     // remplacement en une fois : jamais de fichier à moitié écrit
            }) && Accelerated() == on;
        }
    }
}
