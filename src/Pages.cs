// Contenu de chaque page du menu.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace IXIHUB
{
    // ------------------------------------------------------------ Tableau de bord
    public class HomePage : PageBase
    {
        readonly TextBlock security = Ui.T("Vérification en cours...", 12.5, "Soft");
        readonly ContentControl info = new ContentControl { Focusable = false };
        readonly StackPanel bilan = new StackPanel();
        bool loaded, checking;

        public HomePage() : base("Tableau de bord", null)
        {
            Actions.Children.Add(Ui.Btn("Gestionnaire des tâches", "", false, () => Host.Launch("taskmgr.exe")));
            Actions.Children.Add(Ui.Btn("Actualiser", "", true, () => Host.Do(Load)));
            Body.Children.Add(Ui.At(Ui.Columns(14,
                Shortcut("", "Sécurité", security, "securite"),
                Shortcut("", "Optimiser Windows", Ui.T("Réglages utiles, tous annulables en un clic", 12.5, "Soft"), "optimiser"),
                Shortcut("", "Nettoyer le disque", Ui.T("Retrouve de la place sans toucher à tes fichiers", 12.5, "Soft"), "nettoyage")), 0, 0, 0, 24));
            Body.Children.Add(Ui.At(bilan, 0, 0, 0, 16));
            bilan.Children.Add(Ui.At(Ui.T("Bilan du PC", 15, "Text", true), 0, 0, 0, 10));
            bilan.Children.Add(Ui.Card(Ui.T("Vérification en cours...", 13, "Soft"), 14));
            Body.Children.Add(info);
        }

        Button Shortcut(string glyph, string title, TextBlock text, string page)
        {
            var b = new Button { Style = Ui.S("BtnCard"), MinHeight = 88, Content = Ui.Line(Ui.At(Ui.Icon(glyph, 26, "Accent"), 2, 0, 16, 0), Ui.Stack(Ui.T(title, 14, "Text", true), Ui.At(text, 0, 2, 8, 0)), Ui.Icon("", 12)) };
            System.Windows.Automation.AutomationProperties.SetName(b, title);
            Anim.Arrives(b);
            b.Click += (s, e) => Host.Show(page);
            return b;
        }

        static Border Tile(string glyph, string title, string detail, UIElement extra, string chips)
        {
            var text = Ui.Stack(Ui.T(title, 14, "Text", true), Ui.At(Ui.T(detail, 12.5, "Soft"), 0, 2, 0, 0));
            if (extra != null) text.Children.Add(extra);
            text.Children.Add(Ui.Chips(chips));
            var c = Ui.Card(Ui.Line(Ui.At(Ui.Icon(glyph, 24), 2, 0, 18, 0), text, null));
            c.Margin = new Thickness(0);
            return c;
        }

        static ProgressBar Gauge(double used)
        {
            return new ProgressBar { Maximum = 1, Value = used, Margin = new Thickness(0, 10, 0, 0), Foreground = Ui.B(used > 0.9 ? "Bad" : used > 0.8 ? "Warn" : "Good") };
        }

        public override async Task OnShow() { if (!loaded) { loaded = true; await Load(); } else await Verify(); }

        // Refait à chaque passage sur l'accueil : un point réglé disparaît.
        async Task Verify()
        {
            if (checking) return;
            checking = true;
            try
            {
                var checks = await Task.Run(() => Security.Run());
                int bad = checks.Count(c => c.Level == 2), warn = checks.Count(c => c.Level == 1);
                security.Text = bad > 0 ? bad + (bad > 1 ? " dangers à régler" : " danger à régler") : warn > 0 ? warn + (warn > 1 ? " points à vérifier" : " point à vérifier") : "Aucun problème trouvé";
                security.Foreground = Ui.B(bad > 0 ? "Bad" : warn > 0 ? "Warn" : "Good");
                ShowBilan(await Task.Run(() => Bilan.Run(checks)));
            }
            finally { checking = false; }
        }

        void ShowBilan(List<Point2Fix> all)
        {
            var ignored = Bilan.Ignored();
            var list = all.Where(p => p.Level == 2 || !ignored.Contains(p.Id)).ToList();      // un danger ne peut pas être masqué
            int hidden = all.Count - list.Count;
            bilan.Children.Clear();
            var again = hidden == 0 ? null : Ui.Btn("Réafficher " + hidden + (hidden > 1 ? " points ignorés" : " point ignoré"), null, false, () => { Bilan.ShowAll(); ShowBilan(all); });
            bilan.Children.Add(Ui.At(Ui.Line(null, Ui.T("Bilan du PC" + (list.Count > 0 ? " : " + list.Count + (list.Count > 1 ? " points à régler" : " point à régler") : ""), 15, "Text", true), again), 0, 0, 0, 10));
            if (list.Count == 0) bilan.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("\uE73E", 18, "Good"), 2, 0, 16, 0), Ui.T("Rien à régler, ton PC est en ordre.", 14, "Text", true), null), 14));
            foreach (var p in list)
            {
                var point = p;
                var right = Ui.Row();
                right.VerticalAlignment = VerticalAlignment.Center;
                if (p.Level < 2) right.Children.Add(Ui.Btn("Ignorer", null, false, () => { Bilan.Ignore(point.Id); ShowBilan(all); }));
                right.Children.Add(Ui.Btn("Voir", "\uE76C", false, () => Host.Show(point.Page)));
                bilan.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon(p.Glyph, 18, p.Level == 2 ? "Bad" : "Warn"), 2, 0, 16, 0), Ui.Stack(Ui.T(p.Title, 14, "Text", true), Ui.T(p.Detail, 12.5, "Soft")), right), 14));
            }
        }

        async Task Load()
        {
            var verify = Verify();
            var i = await Task.Run(() => Info.Load());
            var p = new StackPanel();
            p.Children.Add(Ui.At(Ui.Columns(14, Tile("", i.Os, i.OsDetail, null, i.OsTags), Tile("", i.Cpu, i.CpuDetail, null, i.CpuTags)), 0, 0, 0, 14));
            double used = i.RamTotal - i.RamAvailable;
            p.Children.Add(Ui.At(Ui.Columns(14,
                Tile("", i.RamTotal.ToString("0.0") + " Go de mémoire vive", used.ToString("0.0") + " Go utilisés · " + i.RamAvailable.ToString("0.0") + " Go disponibles", Gauge(i.RamTotal > 0 ? used / i.RamTotal : 0), i.RamTags),
                Tile("", i.Gpu, i.GpuDetail, null, i.GpuTags)), 0, 0, 0, 14));
            p.Children.Add(Ui.At(Tile("", "Carte mère et système", i.Board, null, i.BoardTags), 0, 0, 0, 22));
            p.Children.Add(Ui.At(Ui.T("Stockage", 15, "Text", true), 0, 0, 0, 10));
            foreach (var d in i.Disks)
                p.Children.Add(Ui.At(Tile("", "(" + d.Letter + ") " + d.Label, d.Model + (d.Model == "" ? "" : " · ") + (d.Total - d.Free).ToString("0.0") + " Go utilisés sur " + d.Total.ToString("0.0") + " Go (" + d.Free.ToString("0.0") + " Go libres)",
                    Gauge((d.Total - d.Free) / d.Total), (d.System ? "Système|" : "") + d.Bus + "|" + d.Format), 0, 0, 0, 10));
            info.Content = p;

            await verify;
        }
    }
    // ------------------------------------------------- Optimiser et Personnaliser
    public class TweakPage : PageBase
    {
        readonly List<Tweak> list;
        readonly Dictionary<Tweak, CheckBox> switches = new Dictionary<Tweak, CheckBox>();
        bool syncing;

        public TweakPage(string page) : base(page == "opt" ? "Optimiser" : "Personnaliser",
            page == "opt" ? "Chaque réglage garde ta valeur d'origine : recoupe l'interrupteur pour la retrouver. Aucun ne touche à l'antivirus ni aux mises à jour de sécurité."
                          : "Adapte Windows à tes habitudes. Ces réglages ne changent pas les performances.")
        {
            list = Tweaks.All.Where(t => t.Page == page).ToList();
            if (page == "opt")
            {
                Actions.Children.Add(Ui.Btn("Point de restauration", "", false, () => Host.Do(Point)));
                Actions.Children.Add(Ui.Btn("Tout annuler", "", false, () => Host.Do(UndoAll)));
                Actions.Children.Add(Ui.Btn("Appliquer les conseillés", "", true, () => Host.Do(Recommended)));
            }
            else Actions.Children.Add(Ui.Btn("Relancer l'Explorateur", "", false, () => Host.Do(RestartExplorer)));
            foreach (var g in list.GroupBy(t => t.Category))
            {
                Body.Children.Add(Ui.At(Ui.T(g.Key, 15, "Text", true), 0, 6, 0, 10));
                foreach (var t in g) Body.Children.Add(Item(t));
                Body.Children.Add(new Border { Height = 10 });
            }
            if (page != "perso") return;
            Body.Children.Add(Ui.At(Ui.T("IXIHUB", 15, "Text", true), 0, 6, 0, 10));
            var sound = Ui.Switch("Son à l'ouverture", Prefs.Sound);
            sound.Click += (s, e) => { Prefs.Sound = sound.IsChecked == true; Host.Say(Prefs.Sound ? "Le son jouera à la prochaine ouverture." : "IXIHUB s'ouvrira sans son."); };
            Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(Ui.T("Son à l'ouverture", 14, "Text", true), Ui.T("Joue le bruit de la potion quand IXIHUB s'ouvre.", 12.5, "Soft")), sound), 14));
        }

        static string Needs(Tweak t) { return t.After == After.Explorer ? "Relancer l'Explorateur" : t.After == After.SignOut ? "Rouvrir la session" : t.After == After.Restart ? "Redémarrage nécessaire" : null; }

        Border Item(Tweak t)
        {
            var title = new WrapPanel();
            title.Children.Add(Ui.At(Ui.T(t.Title, 14, "Text", true), 0, 0, 10, 2));
            if (t.Recommended) title.Children.Add(Ui.Chip("Conseillé", "Accent"));
            if (Needs(t) != null) title.Children.Add(Ui.Chip(Needs(t), "Soft"));
            var sw = Ui.Switch(t.Title, false);
            switches[t] = sw;
            sw.Click += (s, e) => { if (!syncing) Host.Do(() => Toggle(t, sw.IsChecked == true)); };
            return Ui.Card(Ui.Line(null, Ui.Stack(title, Ui.T(t.Description, 12.5, "Soft")), sw), 14);
        }

        void Sync()
        {
            syncing = true;
            foreach (var p in switches) p.Value.IsChecked = Tweaks.IsOn(p.Key);
            syncing = false;
        }

        public override Task OnShow() { Sync(); return Task.FromResult(0); }

        async Task Toggle(Tweak t, bool on)
        {
            int code = await Host.Busy("Application du réglage...", () => Tweaks.Apply(new[] { t }, on));
            Sync();
            Host.Say(Result(code, "« " + t.Title + " » : " + (on ? "activé" : "annulé") + "." + (Needs(t) != null ? " " + Needs(t) + " pour le voir." : "")));
        }

        async Task Recommended()
        {
            var todo = list.Where(t => t.Recommended && !Tweaks.IsOn(t)).ToList();
            if (todo.Count == 0) { Host.Say("Tous les réglages conseillés sont déjà actifs."); return; }
            if (!Host.Ask("Appliquer " + todo.Count + (todo.Count > 1 ? " réglages" : " réglage"), string.Join("\n", todo.Select(t => "•  " + t.Title)) + "\n\nTu pourras tout annuler ensuite.", "Appliquer")) return;
            int code = await Host.Busy("Application des réglages...", () => Tweaks.Apply(todo, true));
            Sync();
            Host.Say(Result(code, "Réglages appliqués. Redémarre le PC pour les activer tous."));
        }

        async Task UndoAll()
        {
            var todo = Tweaks.All.Where(Tweaks.ChangedHere).ToList();
            if (todo.Count == 0) { Host.Say("IXIHUB n'a modifié aucun réglage."); return; }
            if (!Host.Ask("Tout annuler", "Ces réglages retrouvent leur valeur d'origine, y compris ceux de la page Personnaliser :\n\n" + string.Join("\n", todo.Select(t => "•  " + t.Title)), "Tout annuler")) return;
            int code = await Host.Busy("Retour aux réglages d'origine...", () => Tweaks.Apply(todo, false));
            Sync();
            Host.Say(Result(code, "Réglages d'origine remis. Redémarre le PC pour terminer."));
        }

        async Task Point()
        {
            int code = await Host.Busy("Création du point de restauration...", () => Sys.RunElevated("--point"));
            if (code != 2) { Host.Say(Result(code, "Demande envoyée. Windows garde un seul point de restauration par 24 heures.")); return; }
            if (Host.Ask("Point de restauration impossible", "La protection du système est sans doute désactivée. Tu peux l'activer pour le disque C: dans la fenêtre de Windows.", "Ouvrir la fenêtre")) Host.Launch("SystemPropertiesProtection.exe");
        }

        async Task RestartExplorer()
        {
            if (!Host.Ask("Relancer l'Explorateur", "Le bureau et la barre des tâches disparaissent quelques secondes. Les dossiers ouverts se ferment, pas tes applis.", "Relancer")) return;
            await Host.Busy("Relance de l'Explorateur...", () =>
            {
                int session = Process.GetCurrentProcess().SessionId;
                foreach (var p in Process.GetProcessesByName("explorer").Where(p => p.SessionId == session)) { p.Kill(); p.WaitForExit(5000); }
                System.Threading.Thread.Sleep(2000);
                if (!Process.GetProcessesByName("explorer").Any(p => p.SessionId == session)) Process.Start("explorer.exe");
                return 0;
            });
        }
    }

    // ------------------------------------------------------ Logiciels indésirables
    public class AppsPage : PageBase
    {
        bool loaded;
        public AppsPage() : base("Logiciels indésirables", "Applis préinstallées dont on peut se passer. Elles restent disponibles dans le Microsoft Store.")
        {
            Actions.Children.Add(Ui.Btn("Actualiser", "", true, () => Host.Do(Load)));
        }

        public override async Task OnShow() { if (!loaded) { loaded = true; await Load(); } }

        async Task Load()
        {
            var apps = await Host.Busy("Recherche des applis...", () => Apps.List());
            Body.Children.Clear();
            if (apps.Count == 0) Body.Children.Add(Ui.Card(Ui.T("Aucune appli préinstallée inutile trouvée sur ce PC.")));
            foreach (var a in apps)
            {
                var app = a;
                Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("", 20), 2, 0, 16, 0), Ui.Stack(Ui.T(a.Title, 14, "Text", true), Ui.T(a.Description, 12.5, "Soft")), Ui.Btn("Désinstaller", "", false, () => Host.Do(() => Remove(app)))), 14));
            }
        }

        async Task Remove(AppEntry a)
        {
            if (!Host.Ask("Désinstaller " + a.Title, "L'appli et ses données locales seront supprimées de ton compte. Tu pourras la réinstaller depuis le Microsoft Store.", "Désinstaller")) return;
            bool ok = await Host.Busy("Désinstallation de " + a.Title + "...", () => Apps.Remove(a));
            await Load();
            Host.Say(ok ? a.Title + " est désinstallé." : "Windows n'a pas pu désinstaller " + a.Title + ".");
        }
    }

    // ------------------------------------------------------------------ Connexion
    public class NetPage : PageBase
    {
        readonly TextBlock[] values = new TextBlock[5];
        readonly StackPanel result = new StackPanel(), card = new StackPanel();
        readonly Button optimize, restore;
        Report last;

        public NetPage() : base("Connexion", "Mesure ta connexion et compare les serveurs DNS. Le test de débit télécharge environ 300 Mo.")
        {
            Actions.Children.Add(restore = Ui.Btn("Restaurer", "", false, () => Host.Do(() => Change("Remettre les réglages réseau d'origine.", "--restore"))));
            Actions.Children.Add(Ui.Btn("Vider le cache DNS", null, false, () => Host.Say(Sys.FlushDns() ? "Cache DNS vidé." : "Le cache DNS n'a pas pu être vidé.")));
            Actions.Children.Add(optimize = Ui.Btn("Optimiser", "", false, () => Host.Do(Optimize)));
            Actions.Children.Add(Ui.Btn("Diagnostiquer", "", true, () => Host.Do(Diagnose)));
            string[] names = { "Débit descendant", "Ping Internet", "Ping en charge", "Ping vers la box", "Pertes au repos" };
            var tiles = names.Select((n, i) => { values[i] = Ui.T("–", 20, "Text", true); var c = Ui.Card(Ui.Stack(Ui.T(n, 12, "Soft"), Ui.At(values[i], 0, 4, 0, 0))); return (UIElement)c; }).ToArray();
            Body.Children.Add(Ui.At(Ui.Columns(10, tiles), 0, 0, 0, 12));
            Body.Children.Add(card);
            Body.Children.Add(result);
            result.Children.Add(Ui.Card(Ui.T("Lance un diagnostic pour voir les serveurs DNS et les conseils.", 13, "Soft")));
        }

        public override Task OnShow() { Buttons(); return Nic(); }

        // Réglages de la carte réseau qui freinent ou coupent la connexion.
        async Task Nic()
        {
            var nic = await Task.Run(() => Net.ActiveNic());
            var issues = nic == null ? new List<NicIssue>() : await Task.Run(() => NicCheck.Check(nic.Id));
            bool back = nic != null && NicCheck.HasBackup(nic.Id);
            card.Children.Clear();
            if (nic == null) return;
            var text = Ui.Stack(Ui.T(issues.Count == 0 ? "Carte réseau bien réglée" : issues.Count + (issues.Count > 1 ? " mauvais réglages" : " mauvais réglage") + " sur la carte réseau", 14, "Text", true));
            if (issues.Count == 0) text.Children.Add(Ui.T(nic.Description, 12.5, "Soft"));
            foreach (var i in issues) text.Children.Add(Ui.T("•  " + i.Title + ". " + i.Detail, 12.5, "Soft"));
            var right = Ui.Row();
            right.VerticalAlignment = VerticalAlignment.Center;
            if (back) right.Children.Add(Ui.Btn("Remettre comme avant", null, false, () => Host.Do(() => FixNic(nic.Id, true))));
            if (issues.Count > 0) right.Children.Add(Ui.Btn("Corriger", null, true, () => Host.Do(() => FixNic(nic.Id, false))));
            card.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("\uE839", 18, issues.Count == 0 ? "Good" : "Warn"), 2, 0, 16, 0), text, right), 14));
        }

        async Task FixNic(string id, bool undo)
        {
            if (!Host.Ask(undo ? "Remettre les anciens réglages ?" : "Corriger la carte réseau ?", (undo ? "Les réglages d'avant la correction reviennent." : "Les réglages signalés reprennent leur valeur d'usine. Tu pourras revenir en arrière.") + "\n\nInternet se coupe quelques secondes : évite pendant une partie ou un appel.", "Continuer")) return;
            int code = await Host.Busy("Réglage de la carte réseau...", () => Sys.RunElevated((undo ? "--nicback " : "--nic ") + new Guid(id).ToString("B")));
            if (code == 0) await Host.Busy("Retour de la connexion...", () => { for (int i = 0; i < 20 && Net.ActiveNic() == null; i++) System.Threading.Thread.Sleep(500); return 0; });
            await Nic();
            Host.Say(Result(code, undo ? "Anciens réglages remis." : "Carte réseau corrigée."));
        }

        void Buttons() { restore.IsEnabled = Sys.HasBackup(); optimize.IsEnabled = last != null && last.Nic != null; }

        void Set(int i, string text, string color) { Anim.Number(values[i], text); values[i].Foreground = Ui.B(color); }
        static string Ms(PingStats p) { return p == null || p.Avg < 0 ? "n/d" : p.Avg < 1 ? "< 1 ms" : p.Avg.ToString("0") + " ms"; }
        static string Rate(double v, double good, double ok) { return v < 0 ? "Text" : v < good ? "Good" : v < ok ? "Warn" : "Bad"; }

        async Task Diagnose()
        {
            last = await Host.Busy("Diagnostic en cours...", () => Net.Run(Host.Progress));
            var r = last;
            result.Children.Clear();
            for (int i = 0; i < 5; i++) Set(i, "–", "Text");
            if (r.Nic != null)
            {
                Set(0, r.DownMbps < 0 ? "n/d" : r.DownMbps.ToString("0") + " Mb/s", "Text");
                Set(1, Ms(r.Internet), Rate(r.Internet.Avg, 40, 80));
                Set(2, Ms(r.Loaded), r.Loaded.Avg < 0 || r.Internet.Avg < 0 ? "Text" : r.Loaded.LossPercent > 5 ? "Warn" : Rate(Math.Max(0, r.Loaded.Avg - r.Internet.Avg), 40, 100));
                Set(3, Ms(r.Box), r.Box == null ? "Text" : Rate(r.Box.Avg, 5, 15));
                Set(4, r.Internet.Received == 0 ? "n/d" : r.Internet.LossPercent.ToString("0.#") + " %", r.Internet.Received == 0 ? "Text" : r.Internet.LossPercent == 0 ? "Good" : r.Internet.LossPercent <= 2 ? "Warn" : "Bad");
            }
            result.Children.Add(Ui.At(Ui.T("Conseils", 15, "Text", true), 0, 0, 0, 10));
            foreach (var a in Net.Advice(r)) result.Children.Add(Ui.Card(Ui.T(a), 14));
            if (r.Dns.Count > 0) result.Children.Add(Ui.At(Ui.T("Serveurs DNS, du plus rapide au plus lent", 15, "Text", true), 0, 14, 0, 10));
            foreach (var d in r.Dns.OrderBy(x => x.Ms < 0 ? double.MaxValue : x.Ms))
            {
                var dns = d;
                var right = Ui.Row(Ui.T(d.Ms < 0 ? "pas de réponse" : d.Ms.ToString("0.0") + " ms", 14, d.Ms < 0 ? "Soft" : "Text", true));
                ((FrameworkElement)right.Children[0]).VerticalAlignment = VerticalAlignment.Center;
                if (!d.IsCurrent && d.Ms >= 0) right.Children.Add(Ui.At(Ui.Btn("Utiliser", null, false, () => Host.Do(() => Change("Remplacer le DNS actuel par " + dns.Name + ".\n\nÀ éviter si ce PC dépend du DNS d'une entreprise ou d'un contrôle parental.", "--apply \"" + Sys.DnsArg(last.Nic, dns) + "\""))), 16, 0, 0, 0));
                result.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(Ui.T(d.Name, 14, "Text", true), Ui.T(d.TestAddress, 12.5, "Soft")), right), 14));
            }
            Buttons();
        }

        async Task Optimize()
        {
            var args = new List<string>();
            var text = new List<string>();
            var dns = Net.BetterDns(last);
            if (dns != null) { args.Add(Sys.DnsArg(last.Nic, dns)); text.Add("•  Remplacer le DNS actuel par " + dns.Name); }
            if (last.AutoTuningLimited) { args.Add("tcp"); text.Add("•  Remettre la fenêtre de réception TCP en mode normal"); }
            if (last.WifiPowerSaving) { args.Add("wifi"); text.Add("•  Désactiver l'économie d'énergie Wi-Fi sur secteur"); }
            if (args.Count == 0) { Host.Say("Les réglages réseau de ce PC sont déjà bons : rien à changer."); return; }
            await Change(string.Join("\n", text), "--apply " + string.Join(" ", args.Select(a => "\"" + a + "\"")));
        }

        async Task Change(string what, string args)
        {
            if (!Host.Ask("Modifier les réglages réseau", what + (args == "--restore" ? "" : "\n\n« Restaurer » annule ce changement."), "Continuer")) return;
            int code = await Host.Busy("Application des réglages...", () => Sys.RunElevated(args));
            bool works = code != 0 || await Host.Busy("Vérification de la connexion...", () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    System.Threading.Thread.Sleep(1000);
                    try { if (System.Net.Dns.GetHostAddresses("www.microsoft.com").Length > 0) return true; } catch (System.Net.Sockets.SocketException) { }
                }
                return false;
            });
            Buttons();
            Host.Say(works ? Result(code, "Réglages réseau appliqués.") : "Les sites ne répondent plus. Clique sur « Restaurer ».");
        }
    }

    // -------------------------------------------------------------------- Mémoire
    public class MemoryPage : PageBase
    {
        static readonly string[] Names = { "Programmes et Windows", "En cache", "À écrire sur le disque", "Libre" };
        static readonly string[] Colors = { "Accent", "Warn", "Violet", "Empty" };
        readonly TextBlock[] values = new TextBlock[4];
        readonly Grid bar = new Grid { Height = 26 };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        MemInfo info;
        bool reading;

        public MemoryPage() : base("Mémoire", "Windows libère déjà le cache quand un programme a besoin de place. Le vider peut aider si un jeu saccade alors que la mémoire libre est presque à zéro.")
        {
            Actions.Children.Add(Ui.Btn("Vider tout", null, false, () => Host.Do(() => Purge("tout"))));
            Actions.Children.Add(Ui.Btn("Vider le cache", "", true, () => Host.Do(() => Purge("cache"))));
            var tiles = new UIElement[4];
            for (int i = 0; i < 4; i++)
            {
                bar.ColumnDefinitions.Add(new ColumnDefinition());
                var part = new Border { Background = Ui.B(Colors[i]) };
                Grid.SetColumn(part, i);
                bar.Children.Add(part);
                values[i] = Ui.T("–", 20, "Text", true);
                var dot = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = Ui.B(Colors[i]), Margin = new Thickness(0, 1, 7, 0) };
                tiles[i] = Ui.Stack(Ui.Row(dot, Ui.T(Names[i], 12, "Soft")), Ui.At(values[i], 0, 4, 0, 0));
            }
            Body.Children.Add(Ui.Card(Ui.Stack(bar, Ui.At(Ui.Columns(12, tiles), 0, 18, 0, 0)), 20));
            Body.Children.Add(Ui.Card(Ui.Stack(Ui.T("Vider le cache", 14, "Text", true), Ui.T("Efface les fichiers que Windows garde en mémoire. Les programmes ouverts ne sont pas touchés.", 12.5, "Soft")), 14));
            Body.Children.Add(Ui.Card(Ui.Stack(Ui.T("Vider tout", 14, "Text", true), Ui.T("Retire aussi les données peu utilisées des programmes ouverts. Le PC peut ralentir quelques secondes, le temps qu'elles reviennent.", 12.5, "Soft")), 14));
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        public override async Task OnShow() { timer.Start(); await Refresh(); }
        public override void OnHide() { timer.Stop(); }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            try { info = await Task.Run(() => Mem.Read()); } finally { reading = false; }
            double[] v = { info.Used, info.Cache, info.Modified, info.Free };
            for (int i = 0; i < 4; i++) { Anim.Number(values[i], v[i].ToString("0.0") + " Go"); bar.ColumnDefinitions[i].Width = new GridLength(Math.Max(0, v[i]), GridUnitType.Star); }
        }

        async Task Purge(string mode)
        {
            await Refresh();
            double before = info.Free;
            int code = await Host.Busy("Vidage de la mémoire...", () => { int c = Sys.RunElevated("--ram " + mode); System.Threading.Thread.Sleep(500); return c; });
            await Refresh();
            Host.Say(code == 2 ? "Le vidage a échoué." : Result(code, "Mémoire libre passée de " + before.ToString("0.0") + " à " + info.Free.ToString("0.0") + " Go."));
        }
    }

    // ------------------------------------------------------------------ Démarrage
    public class StartupPage : PageBase
    {
        public StartupPage() : base("Gestionnaire de démarrage", "Moins il y a de programmes au démarrage, plus Windows est prêt vite. Couper un programme ici ne le désinstalle pas.")
        {
            Actions.Children.Add(Ui.Btn("Actualiser", "", true, () => Host.Do(OnShow)));
        }

        public override async Task OnShow()
        {
            var list = await Task.Run(() => Startup.List());
            Body.Children.Clear();
            Body.Children.Add(Ui.At(Ui.T(list.Count(e => e.Enabled) + " actifs sur " + list.Count, 13, "Soft"), 0, 0, 0, 10));
            foreach (var e in list)
            {
                var entry = e;
                var sw = Ui.Switch(e.Name, e.Enabled);
                sw.Click += (s, a) => Host.Do(async () =>
                {
                    bool on = sw.IsChecked == true;
                    int code = await Host.Busy("Modification...", () => Startup.Set(entry, on));
                    await OnShow();
                    Host.Say(Result(code, entry.Name + (on ? " se lancera au démarrage." : " ne se lancera plus au démarrage.")));
                });
                var cmd = Ui.T(e.Command, 12, "Soft");
                cmd.TextWrapping = TextWrapping.NoWrap;
                cmd.TextTrimming = TextTrimming.CharacterEllipsis;
                cmd.ToolTip = e.Command;
                Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(Ui.T(e.Name, 14, "Text", true), cmd, Ui.At(Ui.T(e.Where, 12, "Soft"), 0, 2, 0, 0)), sw), 14));
            }
        }
    }

    // ---------------------------------------------------------- Tâches planifiées
    public class TasksPage : PageBase
    {
        public TasksPage() : base("Tâches planifiées", "Programmes que Windows lance seul. Une tâche est signalée si elle exécute un script depuis un dossier inhabituel.")
        {
            Actions.Children.Add(Ui.Btn("Planificateur Windows", null, false, () => Host.Launch("taskschd.msc")));
            Actions.Children.Add(Ui.Btn("Actualiser", "", true, () => Host.Do(OnShow)));
        }

        public override async Task OnShow()
        {
            var list = await Task.Run(() => Tasks.List());
            Body.Children.Clear();
            foreach (var t in list)
            {
                var task = t;
                var sw = Ui.Switch(t.Name, t.Enabled);
                if (t.Suspicious && !t.Enabled) { sw.IsEnabled = false; sw.ToolTip = "Bloquée : cette tâche est suspecte."; ToolTipService.SetShowOnDisabled(sw, true); }
                sw.Click += (s, a) => Host.Do(async () =>
                {
                    bool on = sw.IsChecked == true;
                    int code = await Host.Busy("Modification...", () => Sys.RunElevated("--task " + Elevation.B64(task.Path) + (on ? " on" : " off")));
                    await OnShow();
                    Host.Say(Result(code, task.Name + (on ? " est activée." : " est désactivée.")));
                });
                var title = new WrapPanel();
                title.Children.Add(Ui.At(Ui.T(t.Name, 14, "Text", true), 0, 0, 10, 2));
                if (t.Suspicious) title.Children.Add(Ui.Chip("Suspecte", "Bad"));
                if (t.Note != null) title.Children.Add(Ui.Chip("Microsoft", "Soft"));
                var text = Ui.T(t.Note ?? t.Action, 12, "Soft");
                text.TextWrapping = TextWrapping.NoWrap;
                text.TextTrimming = TextTrimming.CharacterEllipsis;
                text.ToolTip = t.Action;
                Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(title, text), sw), 14));
            }
        }
    }

    // ------------------------------------------------------------------ Nettoyage
    public class CleanPage : PageBase
    {
        readonly Dictionary<CleanItem, CheckBox> ticks = new Dictionary<CleanItem, CheckBox>();
        readonly Dictionary<CleanItem, TextBlock> sizes = new Dictionary<CleanItem, TextBlock>();
        readonly TextBlock total = Ui.T("", 13, "Soft");
        bool loaded;

        public CleanPage() : base("Nettoyage du disque", "Les fichiers en cours d'utilisation sont laissés en place. Tes documents, photos et téléchargements ne sont jamais touchés.")
        {
            Actions.Children.Add(Ui.Btn("Analyser", "", false, () => Host.Do(Measure)));
            Actions.Children.Add(Ui.Btn("Nettoyer la sélection", "", true, () => Host.Do(Clean)));
            Body.Children.Add(Ui.At(total, 0, 0, 0, 10));
            foreach (var i in Cleaner.Items)
            {
                var tick = new CheckBox { Style = Ui.S("Tick"), IsChecked = i.Default, Margin = new Thickness(2, 0, 16, 0) };
                System.Windows.Automation.AutomationProperties.SetName(tick, i.Title);
                tick.Click += (s, e) => Total();
                ticks[i] = tick;
                sizes[i] = Ui.At(Ui.T("–", 14, "Text", true), 16, 0, 4, 0);
                sizes[i].VerticalAlignment = VerticalAlignment.Center;
                Body.Children.Add(Ui.Card(Ui.Line(tick, Ui.Stack(Ui.T(i.Title, 14, "Text", true), Ui.T(i.Description, 12.5, "Soft")), sizes[i]), 14));
            }
            Body.Children.Add(Ui.At(Ui.T("Entretien du SSD", 15, "Text", true), 0, 14, 0, 10));
            Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("", 20), 2, 0, 16, 0), Ui.Stack(Ui.T("Optimiser le disque système", 14, "Text", true),
                Ui.T("Signale au SSD les blocs libérés (TRIM). Windows le fait déjà de temps en temps ; c'est utile après une grosse suppression.", 12.5, "Soft")), Ui.Btn("Optimiser", null, false, () => Host.Do(Trim))), 14));
        }

        public override async Task OnShow() { if (!loaded) { loaded = true; await Measure(); } }

        void Total() { total.Text = "Sélection : " + Ui.Size(ticks.Where(t => t.Value.IsChecked == true).Sum(t => t.Key.Size)); }

        async Task Measure()
        {
            bool pending = await Host.Busy("Analyse du disque...", () => { Cleaner.Measure(); return Cleaner.RebootPending(); });
            foreach (var i in Cleaner.Items)
            {
                Anim.Number(sizes[i], Ui.Size(i.Size));
                if (i.Id == "wu") { ticks[i].IsEnabled = !pending; if (pending) ticks[i].IsChecked = false; }
            }
            Total();
        }

        async Task Clean()
        {
            var todo = ticks.Where(t => t.Value.IsChecked == true && t.Key.Size > 0).Select(t => t.Key).ToList();
            if (todo.Count == 0) { Host.Say("Rien à nettoyer dans la sélection."); return; }
            if (!Host.Ask("Supprimer définitivement ?", string.Join("\n", todo.Select(i => "•  " + i.Title + " : " + Ui.Size(i.Size))) + "\n\nCes fichiers ne passent pas par la corbeille et ne pourront pas être récupérés.", "Supprimer")) return;
            long before = todo.Sum(i => i.Size);
            int code = await Host.Busy("Nettoyage...", () =>
            {
                foreach (var i in todo.Where(i => !i.Admin)) Cleaner.Clean(i);
                var admin = todo.Where(i => i.Admin).ToList();
                return admin.Count == 0 ? 0 : Sys.RunElevated("--clean " + string.Join(",", admin.Select(i => i.Id)));
            });
            await Measure();
            Host.Say(Ui.Size(Math.Max(0, before - todo.Sum(i => i.Size))) + " libérés." + (code == 0 ? "" : " Les fichiers de Windows n'ont pas été nettoyés."));
        }

        async Task Trim()
        {
            int code = await Host.Busy("Optimisation du SSD, cela peut prendre une minute...", () => Sys.RunElevated("--trim"));
            Host.Say(Result(code, "SSD optimisé."));
        }
    }

    // ------------------------------------------------------------------- Sécurité
    public class SecurityPage : PageBase
    {
        public SecurityPage() : base("Sécurité", "Vérifie les protections de Windows et les traces d'infection les plus courantes. Cette page ne remplace pas une analyse antivirus.")
        {
            Actions.Children.Add(Ui.Btn("Sécurité Windows", "", false, () => Host.Launch("windowsdefender:")));
            Actions.Children.Add(Ui.Btn("Analyse hors ligne", "", false, () => Host.Do(Offline)));
            Actions.Children.Add(Ui.Btn("Vérifier", "", true, () => Host.Do(OnShow)));
        }

        public override async Task OnShow()
        {
            var checks = await Host.Busy("Vérification des protections...", () => Security.Run());
            var uac = Tweaks.All.Single(t => t.Id == "uac");
            Body.Children.Clear();
            foreach (var c in checks)
            {
                string color = c.Level == 0 ? "Good" : c.Level == 1 ? "Warn" : "Bad";
                UIElement right = Ui.T(c.Level == 0 ? "Bon" : c.Level == 1 ? "À vérifier" : "Danger", 13, color, true);
                ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center;
                ((FrameworkElement)right).Margin = new Thickness(16, 0, 4, 0);
                if (c.Title.Contains("UAC") && c.Level == 2) right = Ui.Btn("Activer", null, true, () => Host.Do(async () =>
                {
                    int code = await Host.Busy("Activation...", () => Tweaks.Apply(new[] { uac }, true));
                    await OnShow();
                    Host.Say(Result(code, "UAC activé. Redémarre le PC pour terminer."));
                }));
                Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon(c.Level == 0 ? "" : "", 18, color), 2, 0, 16, 0), Ui.Stack(Ui.T(c.Title, 14, "Text", true), Ui.T(c.Detail, 12.5, "Soft")), right), 14));
            }
        }

        async Task Offline()
        {
            if (!Host.Ask("Analyse Microsoft Defender hors ligne", "Le PC va redémarrer tout de suite, puis analyser le disque avant d'ouvrir Windows. Compte environ 15 minutes.\n\nEnregistre ton travail et ferme tes applis avant de continuer.", "Redémarrer et analyser")) return;
            int code = await Host.Busy("Préparation de l'analyse...", () => Sys.RunElevated("--offline"));
            Host.Say(code == 2 ? "L'analyse n'a pas pu démarrer. Lance-la depuis Sécurité Windows, dans les options d'analyse." : Result(code, "Le PC va redémarrer."));
        }
    }
}
