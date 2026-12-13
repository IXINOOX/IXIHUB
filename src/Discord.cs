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

    public class DiscordPage : PageBase
    {
        const string Warning = "Discord se ferme puis se rouvre tout seul. Un appel, un stream ou un envoi de fichier en cours sera coupé.";
        readonly TextBlock memory = Ui.T("–", 20, "Text", true), share = Ui.T("–", 20, "Text", true), since = Ui.T("–", 20, "Text", true), cache = Ui.At(Ui.T("–", 14, "Text", true), 16, 0, 4, 0);
        readonly CheckBox acceleration = Ui.Switch("Accélération matérielle", false);
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        bool reading, installed;

        public DiscordPage() : base("Discord", "Suis la mémoire de Discord et relance-le quand il gonfle. Tes messages et ta connexion ne sont pas touchés.")
        {
            installed = DiscordApp.Installed;
            if (!installed) { Body.Children.Add(Ui.Card(Ui.T("Discord n'est pas installé sur ce PC."))); return; }
            Actions.Children.Add(Ui.Btn("Relancer Discord", "", true, () => Host.Do(Restart)));
            Body.Children.Add(Ui.At(Ui.Columns(10, Tile("Mémoire utilisée", memory), Tile("Part de ta mémoire vive", share), Tile("Ouvert depuis", since)), 0, 0, 0, 12));

            Card("", "Relancer Discord", "C'est ce qui libère vraiment de la mémoire quand il est ouvert depuis des heures. Inutile si ton PC a encore de la mémoire libre.", null);
            cache.VerticalAlignment = VerticalAlignment.Center;
            Card("", "Vider le cache de Discord", "Libère de la place sur le disque, pas de la mémoire. Les images se rechargeront au besoin.", Ui.Row(cache, Ui.Btn("Vider", null, false, () => Host.Do(ClearCache))));
            acceleration.Click += (s, e) => Host.Do(Accelerate);
            Card("", "Accélération matérielle", "La carte graphique affiche Discord à la place du processeur. Coupe-la si Discord gêne tes jeux ou tes streams.", acceleration);

            Body.Children.Add(Ui.At(Ui.T("Alléger l'interface", 15, "Text", true), 0, 14, 0, 10));
            Card("", "Mode compact", "Dans Discord : Paramètres, Apparence, puis l'affichage compact des messages.", Ui.Btn("Ouvrir", "\uE8A7", false, () => Host.Launch("discord://-/settings/appearance")));
            Card("", "Moins d'animations", "Dans Discord : Paramètres, Accessibilité, puis coupe la lecture automatique des GIF et des emojis animés.", Ui.Btn("Ouvrir", "\uE8A7", false, () => Host.Launch("discord://-/settings/accessibility")));
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        static Border Tile(string name, TextBlock value) { return Ui.Card(Ui.Stack(Ui.T(name, 12, "Soft"), Ui.At(value, 0, 4, 0, 0))); }
        void Card(string glyph, string title, string text, UIElement right) { Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon(glyph, 18), 2, 0, 16, 0), Ui.Stack(Ui.T(title, 14, "Text", true), Ui.T(text, 12.5, "Soft")), right), 14)); }

        public override async Task OnShow()
        {
            if (!installed) return;
            timer.Start();
            acceleration.IsChecked = DiscordApp.Accelerated();
            await Refresh();
            await ShowCache();
        }
        public override void OnHide() { timer.Stop(); }

        async Task ShowCache() { Anim.Number(cache, Ui.Size(await Task.Run(() => DiscordApp.CacheSize()))); }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            DiscordState d;
            MemInfo m;
            try { d = await Task.Run(() => DiscordApp.Read()); m = await Task.Run(() => Mem.Read()); } finally { reading = false; }
            bool open = d.Count > 0;
            double total = m.Total * 1073741824.0;
            Anim.Number(memory, open ? Ui.Size(d.Memory) : "Fermé");
            Anim.Number(share, open && total > 0 ? (d.Memory * 100 / total).ToString("0.0") + " %" : "–");
            var t = open ? DateTime.Now - d.Since : TimeSpan.Zero;
            since.Text = !open ? "–" : t.TotalHours >= 1 ? (int)t.TotalHours + " h " + t.Minutes.ToString("00") : Math.Max(0, t.Minutes) + " min";
        }

        async Task Restart()
        {
            long before = (await Task.Run(() => DiscordApp.Read())).Memory;
            if (before == 0) { Host.Say("Discord est fermé : il n'utilise pas de mémoire."); return; }
            if (!Host.Ask("Relancer Discord ?", Warning, "Relancer")) return;
            bool ok = await Host.Busy("Relance de Discord...", () => DiscordApp.WhileClosed(null));
            await Refresh();
            Host.Say(ok ? "Discord est relancé. Il utilisait " + Ui.Size(before) + " avant ; attends une minute pour comparer." : "Discord n'a pas pu être relancé. Ouvre-le depuis le menu Démarrer.");
        }

        async Task ClearCache()
        {
            long before = await Task.Run(() => DiscordApp.CacheSize());
            if (before == 0) { Host.Say("Le cache de Discord est déjà vide."); return; }
            if (!Host.Ask("Vider le cache de Discord ?", "Cache à supprimer : " + Ui.Size(before) + ". Discord le recréera petit à petit.\n\n" + Warning, "Vider")) return;
            bool ok = await Host.Busy("Nettoyage de Discord...", () => DiscordApp.ClearCache());
            await ShowCache();
            Host.Say(ok ? "Cache de Discord vidé." : "Le nettoyage n'a pas pu être terminé. Vérifie que Discord est bien ouvert.");
        }

        async Task Accelerate()
        {
            bool on = acceleration.IsChecked == true, ok = false;
            try
            {
                if (!Host.Ask(on ? "Activer l'accélération matérielle ?" : "Couper l'accélération matérielle ?", Warning, on ? "Activer" : "Couper")) return;
                ok = await Host.Busy("Application du réglage...", () => DiscordApp.SetAccelerated(on));
                Host.Say(ok ? "Accélération matérielle " + (on ? "activée." : "coupée.") : "Le changement n'a pas pu être fait entièrement.");
            }
            finally { acceleration.IsChecked = DiscordApp.Accelerated(); }
        }
    }
}
