// Santé du PC : lit le journal de Windows des 30 derniers jours et l'explique simplement. Ne modifie rien.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace IXIHUB
{
    public enum Trouble { App, Frozen, Blue, Cut, Graphics, Disk, Hardware }

    public class Incident { public DateTime When; public Trouble Kind; public string Title, Detail, App = "", File; public bool Serious = true; }
    public class HealthPoint { public string Title, Text, Glyph, Page, Button; public int Level; public ImageSource Icon; }       // 1 à voir, 2 sérieux
    public class DriveHealth { public string Name; public int Status; }      // 0 bon, 1 alerte, 2 mauvais, -1 inconnu

    public static class Health
    {
        const int Days = 30;

        static List<Incident> Read(string log, string provider, string ids, Func<EventRecord, Incident> make)
        {
            var l = new List<Incident>();
            string which = ids == null ? "" : " and (" + string.Join(" or ", ids.Split(',').Select(i => "EventID=" + i)) + ")";
            var q = new EventLogQuery(log, PathType.LogName, "*[System[Provider[@Name='" + provider + "']" + which + " and TimeCreated[timediff(@SystemTime) <= " + Days * 86400000L + "]]]") { ReverseDirection = true };
            try
            {
                using (var r = new EventLogReader(q))
                    for (EventRecord e; l.Count < 200 && (e = r.ReadEvent()) != null; )
                        using (e) { var i = make(e); if (i != null) { i.When = e.TimeCreated ?? DateTime.Now; l.Add(i); } }
            }
            catch (EventLogException) { }       // ce PC n'a pas cette source
            catch (UnauthorizedAccessException) { }
            return l;
        }

        static string P(EventRecord e, int n) { return n < e.Properties.Count && e.Properties[n].Value != null ? e.Properties[n].Value.ToString().Trim() : ""; }

        public static List<Incident> History()
        {
            var l = new List<Incident>();
            l.AddRange(Read("Application", "Application Error", "1000", e => new Incident { Kind = Trouble.App, App = P(e, 0), File = P(e, 10), Title = Programs.Nice(P(e, 0)) + " a planté", Detail = Blame(P(e, 3)) }));
            l.AddRange(Read("Application", "Application Hang", "1002", e => new Incident { Kind = Trouble.Frozen, App = P(e, 0), File = P(e, 5), Title = Programs.Nice(P(e, 0)) + " ne répondait plus", Detail = "Windows l'a fermé." }));
            var blue = Read("System", "Microsoft-Windows-WER-SystemErrorReporting", "1001", e => new Incident { Kind = Trouble.Blue, Title = "Écran bleu", Detail = Stop(P(e, 0)) });
            l.AddRange(blue);
            l.AddRange(Read("System", "Microsoft-Windows-Kernel-Power", "41", e =>
            {
                long code;
                long.TryParse(P(e, 0), out code);
                if (code == 0) return new Incident { Kind = Trouble.Cut, Title = "Le PC s'est éteint d'un coup", Detail = "Coupure de courant, bouton maintenu ou PC figé." };
                var at = e.TimeCreated ?? DateTime.Now;
                return blue.Any(b => Math.Abs((b.When - at).TotalMinutes) < 10) ? null : new Incident { Kind = Trouble.Blue, Title = "Écran bleu", Detail = Stop("0x" + code.ToString("x8")) };
            }));
            l.AddRange(Read("System", "Display", "4101", e => new Incident { Kind = Trouble.Graphics, Title = "Le pilote graphique a redémarré", Detail = "L'écran a pu devenir noir un instant." }));
            l.AddRange(Read("System", "nvlddmkm", "153", e => new Incident { Kind = Trouble.Graphics, Title = "La carte graphique a été relancée", Detail = "Le pilote NVIDIA ne répondait plus." }));
            l.AddRange(Read("System", "disk", "7,11,51,52,153", e => new Incident { Kind = Trouble.Disk, Title = e.Id == 52 ? "Un disque annonce une panne" : "Erreur de disque", Detail = e.Id == 7 ? "Une zone du disque est illisible." : "Windows a eu du mal à lire ou écrire." }));
            // 17 et 47 : erreurs déjà corrigées par le matériel, fréquentes et sans effet.
            l.AddRange(Read("System", "Microsoft-Windows-WHEA-Logger", null, e => new Incident { Kind = Trouble.Hardware, Serious = e.Id != 17 && e.Id != 47, Title = "Erreur matérielle", Detail = e.Id == 17 || e.Id == 47 ? "Corrigée toute seule." : "Processeur, mémoire ou carte mère." }));
            return l.OrderByDescending(i => i.When).ToList();
        }

        // Le fichier en cause donne une piste, pas une certitude.
        public static string Blame(string module)
        {
            string m = (module ?? "").ToLowerInvariant();
            if (Regex.IsMatch(m, "discordhook|overlay|rtss|reshade")) return "Piste : un overlay affiché par-dessus.";
            if (Regex.IsMatch(m, "battleye|easyanticheat|auth")) return "Piste : l'anti-triche du jeu.";
            if (Regex.IsMatch(m, @"^(nvwgf|nvoglv|nvd3d|nvlddmkm|nvgpucomp|ati|amdxx|amdvlk|igd|d3d|dxgi|vulkan)")) return "Piste : le pilote ou les réglages graphiques.";
            return "";
        }

        public static string Stop(string text)
        {
            var m = Regex.Match(text ?? "", "0x([0-9a-fA-F]+)");
            if (!m.Success) return "Cause inconnue.";
            string code = m.Groups[1].Value.TrimStart('0').ToUpperInvariant(), why;
            switch (code)
            {
                case "116": case "117": case "119": case "EA": why = "Piste : la carte graphique ou son pilote."; break;
                case "124": case "101": case "9C": why = "Piste : le matériel. Enlève l'overclocking, vérifie les températures."; break;
                case "1A": case "50": case "4E": case "3B": case "BE": case "C2": case "19": why = "Piste : la mémoire vive ou un pilote. Coupe XMP ou EXPO pour tester."; break;
                case "9F": case "D1": case "A": case "1E": case "7E": case "133": case "139": case "C4": why = "Piste : un pilote. Mets à jour ceux de la carte graphique et du réseau."; break;
                case "24": case "7A": case "7B": case "ED": case "F4": case "EF": why = "Piste : le disque ou des fichiers de Windows."; break;
                default: why = "Cherche ce code sur Internet pour en savoir plus."; break;
            }
            return "Code 0x" + code + ". " + why;
        }

        // L'état que Windows donne à chaque disque.
        public static List<DriveHealth> Drives()
        {
            var l = new List<DriveHealth>();
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, HealthStatus FROM MSFT_PhysicalDisk"))
                    foreach (ManagementObject d in s.Get())
                        using (d) { int h = Convert.ToInt32(d["HealthStatus"] ?? 5); l.Add(new DriveHealth { Name = Convert.ToString(d["FriendlyName"]).Trim(), Status = h <= 2 ? h : -1 }); }
            }
            catch (ManagementException) { }
            catch (COMException) { }
            return l;
        }

        public static bool RestartPending()
        {
            using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")) return k != null;
        }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        public static int DaysOn { get { return (int)(GetTickCount64() / 86400000); } }

        static string Times(int n) { return n + " fois"; }

        public static List<HealthPoint> Points(List<Incident> all, List<DriveHealth> drives, bool restart, int days)
        {
            var l = new List<HealthPoint>();
            Action<int, string, string, string> add = (level, glyph, title, text) => l.Add(new HealthPoint { Level = level, Glyph = glyph, Title = title, Text = text });
            Func<Trouble, List<Incident>> of = k => all.Where(i => i.Kind == k && i.Serious).ToList();

            foreach (var d in drives.Where(d => d.Status > 0)) add(d.Status, "\uEDA2", "Disque " + d.Name + (d.Status == 2 ? " en mauvais état" : " à surveiller"), "Copie tes fichiers importants ailleurs dès maintenant.");
            var x = of(Trouble.Disk);
            if (x.Count > 0) add(2, "\uEDA2", "Erreur de disque : " + Times(x.Count), "Copie tes fichiers importants ailleurs, puis vérifie le branchement du disque.");
            x = of(Trouble.Blue);
            if (x.Count > 0) add(2, "\uE7BA", "Écran bleu : " + Times(x.Count), x[0].Detail);
            x = of(Trouble.Hardware);
            if (x.Count > 0) add(2, "\uE950", "Erreur matérielle : " + Times(x.Count), "Enlève l'overclocking et vérifie les températures. Si ça continue, fais tester le PC.");
            x = of(Trouble.Graphics);
            if (x.Count > 0) { add(x.Count > 2 ? 2 : 1, "\uE7F4", "La carte graphique a décroché : " + Times(x.Count), "Mets à jour son pilote et enlève son overclocking."); l.Last().Page = "ecran"; l.Last().Button = "Voir la carte"; }
            x = of(Trouble.Cut);
            if (x.Count > 0) add(1, "\uE7E8", "Arrêt brutal : " + Times(x.Count), "Si tu n'as ni coupé le courant ni forcé l'arrêt, vérifie l'alimentation et les températures.");
            foreach (var g in all.Where(i => i.App != "").GroupBy(i => i.App.ToLowerInvariant()).Where(g => g.Count() >= 3).OrderByDescending(g => g.Count()).Take(5))
            {
                var first = g.First();
                string hint = g.Select(i => i.Detail).FirstOrDefault(d => d.StartsWith("Piste"));
                add(1, "\uE7BA", Programs.Nice(first.App) + " a planté " + Times(g.Count()), (hint != null ? hint + " " : "") + "Mets-le à jour ou réinstalle-le. Pour un jeu, répare ses fichiers depuis son lanceur.");
                l.Last().Icon = string.IsNullOrEmpty(first.File) ? null : Programs.IconOf("\"" + first.File + "\"");
            }
            if (restart) add(1, "\uE777", "Windows attend un redémarrage", "Une mise à jour n'est pas terminée." + (days > 0 ? " PC allumé depuis " + days + (days > 1 ? " jours." : " jour.") : ""));
            else if (days >= 7) add(1, "\uE777", "PC allumé depuis " + days + " jours", "Un redémarrage remet Windows à neuf.");
            return l.OrderByDescending(p => p.Level).ToList();
        }

        public static string State(int s) { return s == 0 ? "Bon" : s == 1 ? "À surveiller" : s == 2 ? "Mauvais" : "Inconnu"; }

        public static string Report(List<Incident> all, List<DriveHealth> drives)
        {
            var s = new StringBuilder("Santé du PC, 30 derniers jours (IXIHUB " + Updater.Mine.ToString(3) + ")\r\n");
            foreach (var d in drives) s.Append("Disque " + d.Name + " : " + State(d.Status) + "\r\n");
            if (all.Count == 0) s.Append("Aucun plantage.\r\n");
            foreach (var i in all.Take(60)) s.Append(i.When.ToString("dd/MM HH:mm") + "  " + i.Title + (i.Detail == "" ? "" : " (" + i.Detail.TrimEnd('.') + ")") + "\r\n");
            return s.ToString();
        }
    }

    public class HealthPage : PageBase
    {
        readonly Hero hero;
        readonly TextBlock crashes = Big(), blue = Big(), cuts = Big(), drive = Big();
        readonly TabBar tabs;
        readonly StackPanel content = new StackPanel();
        List<Incident> all = new List<Incident>();
        List<DriveHealth> drives = new List<DriveHealth>();
        List<HealthPoint> points = new List<HealthPoint>();
        Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        bool loaded;

        public HealthPage() : base("Santé du PC", "Plantages, écrans bleus et disque, sur les 30 derniers jours.")
        {
            Body.Children.Add(hero = new Hero("Lecture en cours...", "Windows note chaque plantage : IXIHUB les lit pour toi.", Do("Actualiser", () => Host.Do(Load))));
            Body.Children.Add(Stats("Applis plantées", crashes, "Écrans bleus", blue, "Arrêts brutaux", cuts, "État du disque", drive));
            Body.Children.Add(tabs = new TabBar(Fill, "À regarder", "Historique"));
            Body.Children.Add(content);
        }

        public override Task OnShow() { return loaded ? Task.FromResult(0) : Load(); }

        async Task Load()
        {
            await Task.Run(() =>
            {
                all = Health.History();
                drives = Health.Drives();
                points = Health.Points(all, drives, Health.RestartPending(), Health.DaysOn);
                icons = all.Where(i => i.App != "").GroupBy(i => i.App).ToDictionary(g => g.Key, g => string.IsNullOrEmpty(g.First().File) ? null : Programs.IconOf("\"" + g.First().File + "\""));
            });
            loaded = true;
            Display();
        }

        void Display()
        {
            Func<Trouble, int> n = k => all.Count(i => i.Kind == k);
            crashes.Text = (n(Trouble.App) + n(Trouble.Frozen)).ToString();
            blue.Text = n(Trouble.Blue).ToString();
            cuts.Text = n(Trouble.Cut).ToString();
            blue.Foreground = Ui.B(n(Trouble.Blue) > 0 ? "Bad" : "Good");
            cuts.Foreground = Ui.B(n(Trouble.Cut) > 0 ? "Warn" : "Good");
            int worst = drives.Count == 0 ? -1 : drives.Max(d => d.Status);
            drive.Text = Health.State(worst);
            drive.Foreground = Ui.B(worst == 0 ? "Good" : worst == 2 ? "Bad" : worst == 1 ? "Warn" : "Text");
            bool bad = points.Any(p => p.Level == 2);
            hero.Glyph(points.Count == 0 ? "\uE73E" : "\uE7BA", points.Count == 0 ? "Good" : bad ? "Bad" : "Warn");
            hero.Say(points.Count == 0 ? "Ton PC est stable" : bad ? "Ton PC a un vrai problème" : points.Count + (points.Count > 1 ? " points à regarder" : " point à regarder"),
                points.Count == 0 ? "Rien d'inquiétant en 30 jours." : bad ? "Regarde les conseils plus bas." : "Rien de grave.", points.Count == 0 ? "Good" : "Soft");
            tabs.Count(0, points.Count > 0 ? points.Count : (int?)null, bad ? "Bad" : "Warn");
            tabs.Count(1, all.Count > 0 ? all.Count : (int?)null);
            Fill();
        }

        void Fill()
        {
            content.Children.Clear();
            tabs.Action(Do("Copier le rapport", () =>
            {
                try { Clipboard.SetText(Health.Report(all, drives)); Host.Say("Rapport copié : colle-le à quelqu'un qui t'aide."); }
                catch (COMException) { Host.Say("Le presse-papiers est occupé : réessaie."); }
            }));
            if (tabs.Current == 0)
            {
                if (points.Count == 0) { content.Children.Add(Panel(Ui.T("Rien à faire.", 13, "Soft"))); return; }
                content.Children.Add(Rows(points.Select(p =>
                {
                    var page = p.Page;
                    return (UIElement)Item(p.Title, p.Text, page == null ? null : Do(p.Button, () => Host.Show(page)), p.Icon != null ? (UIElement)Programs.Badge(p.Icon, p.Title) : Glyph(p.Glyph, p.Level == 2 ? "Bad" : "Warn"));
                })));
                content.Children.Add(Hint("Une « piste » n'est pas une certitude : essaie une seule chose à la fois."));
                return;
            }
            if (all.Count == 0) { content.Children.Add(Panel(Ui.T("Aucun plantage en 30 jours.", 13, "Soft"))); return; }
            content.Children.Add(Rows(all.Take(60).Select(i =>
            {
                ImageSource icon = null;
                if (i.App != "") icons.TryGetValue(i.App, out icon);
                return (UIElement)Item(i.Title, i.Detail, Value(i.When.ToString("dd/MM") + " à " + i.When.ToString("HH:mm"), "Soft", false), i.App != "" ? (UIElement)Programs.Badge(icon, i.Title) : Glyph(i.Kind == Trouble.Disk ? "\uEDA2" : i.Kind == Trouble.Cut ? "\uE7E8" : "\uE7BA", i.Serious ? "Warn" : "Soft"));
            })));
            if (all.Count > 60) content.Children.Add(Hint("Les 60 plus récents sont affichés."));
        }
    }
}
