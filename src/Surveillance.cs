// Surveillance de la connexion (coupures, durée, origine) et vérification des réglages de la carte réseau.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace IXIHUB
{
    public enum Cause { Unknown, Internet, Box, Link }      // de la plus lointaine à la plus proche du PC
    public class Outage { public DateTime Start, End; public Cause Cause; public TimeSpan Length { get { return End - Start; } } }
    public class Probe { public bool Internet, Box, BoxKnown, Link; }

    // Décide à partir des mesures successives. Séparé du réseau pour pouvoir être testé.
    public class OutageDetector
    {
        public Outage Current;
        DateTime first, last, quiet;
        int fails;

        // Renvoie une coupure quand elle vient de se terminer.
        public Outage Step(DateTime now, Probe p)
        {
            Outage done = null;
            if (last == DateTime.MinValue || (now - last).TotalSeconds > 60)
            {
                // Démarrage ou sortie de veille : la carte réseau met un moment à revenir, ce n'est pas une coupure.
                done = Current; Current = null; fails = 0;
                quiet = now.AddSeconds(60);
            }
            last = now;
            if (p.Internet)
            {
                if (Current != null) { Current.End = now; done = Current; Current = null; }
                fails = 0;
                quiet = DateTime.MinValue;
                return done;
            }
            if (now < quiet) return done;
            if (fails++ == 0) first = now;
            if (fails < 2) return done;        // un seul échec ne suffit pas
            if (Current == null) Current = new Outage { Start = first };
            var cause = !p.Link ? Cause.Link : !p.BoxKnown ? Cause.Unknown : !p.Box ? Cause.Box : Cause.Internet;
            if (cause > Current.Cause) Current.Cause = cause;
            Current.End = now;
            return done;
        }
    }

    public static class NetWatch
    {
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IXIHUB");    // modifiable pour les tests
        static string Log { get { return Path.Combine(Dir, "coupures.csv"); } }
        static string Live { get { return Path.Combine(Dir, "en_cours.csv"); } }
        public static readonly Background Job = new Background("--watch", "Surveillance");

        static string gateway, nic;
        static bool boxAnswers;

        static bool Ping(string host) { try { using (var p = new Ping()) return p.Send(host, 1500).Status == IPStatus.Success; } catch (PingException) { return false; } catch (InvalidOperationException) { return false; } }

        static bool Connect(string host)
        {
            try { using (var c = new TcpClient()) return c.ConnectAsync(host, 443).Wait(2000) && c.Connected; }
            catch (AggregateException) { return false; }
            catch (SocketException) { return false; }
        }

        static void Learn()
        {
            var n = Net.ActiveNic();
            if (n == null) return;
            var g = n.GetIPProperties().GatewayAddresses.FirstOrDefault(x => x.Address.AddressFamily == AddressFamily.InterNetwork);
            string address = g == null ? null : g.Address.ToString();
            if (address != gateway) boxAnswers = false;
            gateway = address; nic = n.Id;
        }

        public static Probe Look()
        {
            if (nic == null) Learn();
            string g = gateway;
            var box = Task.Run(() => g != null && Ping(g));
            var a = Task.Run(() => Ping("1.1.1.1"));
            var b = Task.Run(() => Ping("8.8.8.8"));
            // Une ligne saturée perd des pings : avant de parler de coupure, on essaie de vraies connexions.
            bool ok = a.Result || b.Result;
            if (!ok) { var c = Task.Run(() => Connect("1.1.1.1")); var d = Task.Run(() => Connect("8.8.8.8")); ok = c.Result | d.Result; }
            if (box.Result) boxAnswers = true;
            var card = nic == null ? null : NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Id == nic);
            return new Probe { Internet = ok, Box = box.Result, BoxKnown = boxAnswers, Link = nic == null ? NetworkInterface.GetIsNetworkAvailable() : card != null && card.OperationalStatus == OperationalStatus.Up };
        }

        static string Line(Outage o) { return o.Start.ToString("s") + ";" + o.End.ToString("s") + ";" + o.Cause; }

        static Outage Parse(string line)
        {
            var p = line.Split(';');
            DateTime a, b; Cause c;
            if (p.Length != 3 || !DateTime.TryParseExact(p[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out a) || !DateTime.TryParseExact(p[1], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out b) || !Enum.TryParse(p[2], out c)) return null;
            return new Outage { Start = a, End = b, Cause = c };
        }

        static void Retry(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (IOException) { if (i == 10) return; Thread.Sleep(200); } }

        static List<Outage> ReadFile(string f)
        {
            var l = new List<Outage>();
            Retry(() => { if (File.Exists(f)) l = File.ReadAllLines(f).Select(Parse).Where(o => o != null).ToList(); });
            return l;
        }

        public static List<Outage> History() { return ReadFile(Log).OrderByDescending(o => o.Start).ToList(); }
        public static Outage Ongoing() { return Watching() ? ReadFile(Live).FirstOrDefault() : null; }
        public static void Clear() { Retry(() => File.Delete(Log)); }

        public static void Save(Outage done, Outage current)
        {
            Directory.CreateDirectory(Dir);
            if (done != null) Retry(() => File.AppendAllText(Log, Line(done) + "\r\n"));
            if (current != null) Retry(() => File.WriteAllText(Live, Line(current)));
            else if (File.Exists(Live)) Retry(() => File.Delete(Live));
        }

        // Processus d'arrière-plan, sans fenêtre.
        public static int Run()
        {
            var d = new OutageDetector();
            int turn = 0;
            return Job.Loop(3000,
                () => Save(ReadFile(Live).FirstOrDefault(), null),      // PC éteint pendant une coupure : on garde ce qui avait été vu
                () =>
                {
                    try
                    {
                        var p = Look();
                        if (p.Internet && turn++ % 20 == 0) Learn();
                        var done = d.Step(DateTime.Now, p);
                        if (done != null || d.Current != null) Save(done, d.Current);
                    }
                    catch (NetworkInformationException) { }      // carte en train de changer d'état : on réessaie au tour suivant
                    catch (UnauthorizedAccessException) { }
                },
                () => { if (d.Current != null) Save(d.Current, null); });
        }

        public static bool Watching() { return Job.Running; }
        public static void Start() { Job.Start(); }
        public static void Stop() { Job.Stop(); }
        public static string Where(Cause c)
        {
            return c == Cause.Link ? "Liaison perdue entre le PC et la box" : c == Cause.Box ? "La box ne répondait plus" : c == Cause.Internet ? "La box répondait, mais pas Internet" : "Origine inconnue";
        }

        public static string Advice(Cause c)
        {
            return c == Cause.Link ? "Câble débranché ou abîmé, ou box qui redémarre." : c == Cause.Box ? "Box bloquée ou qui redémarre." : c == Cause.Internet ? "Le problème vient de la ligne ou de l'opérateur." : "La box ne répond jamais aux tests, donc impossible de savoir.";
        }

        public static string Span(TimeSpan t) { return t.TotalHours >= 1 ? (int)t.TotalHours + " h " + t.Minutes.ToString("00") : t.TotalMinutes >= 1 ? (int)t.TotalMinutes + " min " + t.Seconds.ToString("00") + " s" : Math.Max(1, (int)t.TotalSeconds) + " s"; }

        public static string Text(List<Outage> list)
        {
            return "Relevé des coupures Internet (IXIHUB)\r\nMesures faites depuis mon PC, toutes les 3 secondes environ.\r\n\r\n"
                + string.Join("\r\n", list.OrderBy(o => o.Start).Select(o => o.Start.ToString("dd/MM/yyyy HH:mm:ss") + "  -  durée " + Span(o.Length) + "  -  " + Where(o.Cause)))
                + "\r\n\r\nTotal : " + list.Count + " coupure" + (list.Count > 1 ? "s" : "") + ", " + Span(TimeSpan.FromSeconds(list.Sum(o => o.Length.TotalSeconds))) + " sans Internet.";
        }
    }

    public class WatchPage : PageBase
    {
        readonly TextBlock now = Ui.T("–", 20, "Text", true), count = Ui.T("–", 20, "Text", true), total = Ui.T("–", 20, "Text", true);
        readonly CheckBox on = Ui.Switch("Surveiller la connexion", false);
        readonly StackPanel history = new StackPanel();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        List<Outage> list = new List<Outage>();
        string shown;
        bool reading;

        public WatchPage() : base("Surveillance", "Note chaque coupure d'Internet et son origine : câble, box ou opérateur. Utile comme preuve auprès de ton opérateur.")
        {
            Actions.Children.Add(Ui.Btn("Effacer", "", false, () => Host.Do(Clear)));
            Actions.Children.Add(Ui.Btn("Copier le relevé", "", true, Copy));
            Body.Children.Add(Ui.At(Ui.Columns(10, Tile("Connexion", now), Tile("Coupures sur 7 jours", count), Tile("Temps sans Internet sur 7 jours", total)), 0, 0, 0, 12));
            on.Click += (s, e) => Host.Do(Toggle);
            Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("", 18), 2, 0, 16, 0), Ui.Stack(Ui.T("Surveiller la connexion", 14, "Text", true),
                Ui.T("IXIHUB reste en arrière-plan, sans fenêtre, et se relance avec Windows. Les coupures de moins de 5 secondes environ ne sont pas vues.", 12.5, "Soft")), on), 14));
            Body.Children.Add(Ui.At(Ui.T("Dernières coupures", 15, "Text", true), 0, 14, 0, 10));
            Body.Children.Add(history);
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        static Border Tile(string name, TextBlock value) { return Ui.Card(Ui.Stack(Ui.T(name, 12, "Soft"), Ui.At(value, 0, 4, 0, 0))); }

        public override Task OnShow() { timer.Start(); return Refresh(); }
        public override void OnHide() { timer.Stop(); }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            Outage live;
            bool watching;
            try { list = await Task.Run(() => NetWatch.History()); live = await Task.Run(() => NetWatch.Ongoing()); watching = NetWatch.Watching(); } finally { reading = false; }
            on.IsChecked = watching;
            now.Text = !watching ? "Non surveillée" : live != null ? "Coupée" : "Surveillée";
            now.Foreground = Ui.B(!watching ? "Text" : live != null ? "Bad" : "Good");
            var week = list.Where(o => o.Start > DateTime.Now.AddDays(-7)).ToList();
            count.Text = week.Count.ToString();
            total.Text = week.Count == 0 ? "–" : NetWatch.Span(TimeSpan.FromSeconds(week.Sum(o => o.Length.TotalSeconds)));

            string key = list.Count + "|" + (list.Count > 0 ? list[0].Start.ToString("s") : "") + watching;
            if (key == shown) return;      // rien de nouveau : on ne redessine pas
            shown = key;
            history.Children.Clear();
            if (list.Count == 0) history.Children.Add(Ui.Card(Ui.T(watching ? "Aucune coupure notée pour l'instant." : "Active la surveillance pour commencer à noter les coupures.", 13, "Soft"), 14));
            foreach (var o in list.Take(50))
            {
                var length = Ui.At(Ui.T(NetWatch.Span(o.Length), 14, "Text", true), 16, 0, 4, 0);
                length.VerticalAlignment = VerticalAlignment.Center;
                history.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon(o.Cause == Cause.Link ? "" : o.Cause == Cause.Box ? "" : "", 18, "Warn"), 2, 0, 16, 0),
                    Ui.Stack(Ui.T(NetWatch.Where(o.Cause), 14, "Text", true), Ui.T("Le " + o.Start.ToString("dd/MM") + " à " + o.Start.ToString("HH:mm:ss") + ". " + NetWatch.Advice(o.Cause), 12.5, "Soft")), length), 14));
            }
        }

        async Task Toggle()
        {
            bool want = on.IsChecked == true;
            await Host.Busy(want ? "Activation de la surveillance..." : "Arrêt de la surveillance...", () => { if (want) NetWatch.Start(); else NetWatch.Stop(); return 0; });
            await Refresh();
            Host.Say(NetWatch.Watching() == want ? (want ? "Surveillance active. Tu peux fermer IXIHUB, elle continue." : "Surveillance arrêtée. Le relevé est gardé.") : "Le changement n'a pas pu être fait.");
        }

        void Copy()
        {
            if (list.Count == 0) { Host.Say("Aucune coupure à copier."); return; }
            try { Clipboard.SetText(NetWatch.Text(list)); Host.Say("Relevé copié. Colle-le dans un message à ton opérateur."); }
            catch (System.Runtime.InteropServices.COMException) { Host.Say("Le presse-papiers est occupé par un autre programme. Réessaie."); }
        }

        async Task Clear()
        {
            if (list.Count == 0) { Host.Say("Le relevé est déjà vide."); return; }
            if (!Host.Ask("Effacer le relevé ?", "Les " + list.Count + " coupures notées seront supprimées définitivement.", "Effacer")) return;
            NetWatch.Clear();
            await Refresh();
        }
    }

    // -------------------------------------------------- Réglages de la carte réseau
    public class NicIssue { public string Key, Title, Detail, Now, Default; }

    public static class NicCheck
    {
        public static string TestRoot;      // tests : tout est redirigé sous HKCU\<TestRoot>
        const string Class = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
        const string Backup = @"SOFTWARE\IXIHUB\CarteReseau";

        // Seulement les réglages qui freinent vraiment. Les choix de latence ou d'énergie ne sont pas signalés.
        static readonly string[,] Known =
        {
            { "*SpeedDuplex", "Vitesse forcée", "La carte ne négocie plus la vitesse avec la box, ce qui peut causer des coupures." },
            { "*IPChecksumOffloadIPv4", "Vérification IPv4 coupée", "Le processeur fait ce travail à la place de la carte." },
            { "*TCPChecksumOffloadIPv4", "Vérification TCP IPv4 coupée", "Le processeur fait ce travail à la place de la carte." },
            { "*TCPChecksumOffloadIPv6", "Vérification TCP IPv6 coupée", "Le processeur fait ce travail à la place de la carte." },
            { "*UDPChecksumOffloadIPv4", "Vérification UDP IPv4 coupée", "Le processeur fait ce travail à la place de la carte." },
            { "*UDPChecksumOffloadIPv6", "Vérification UDP IPv6 coupée", "Le processeur fait ce travail à la place de la carte." },
            { "*LsoV2IPv4", "Gros envois IPv4 modifiés", "Le processeur découpe les envois à la place de la carte." },
            { "*LsoV2IPv6", "Gros envois IPv6 modifiés", "Le processeur découpe les envois à la place de la carte." },
            { "*RSS", "Répartition sur plusieurs cœurs coupée", "Un seul cœur du processeur reçoit tout le trafic, ce qui limite les gros débits." },
            { "*JumboPacket", "Grandes trames modifiées", "La plupart des box ne les acceptent pas." }
        };

        static RegistryKey Root() { return RegistryKey.OpenBaseKey(TestRoot != null ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64); }
        static string At(string path) { return TestRoot != null ? TestRoot + "\\" + path : path; }

        static string KeyOf(Guid id)
        {
            using (var r = Root()) using (var c = r.OpenSubKey(At(Class)))
                foreach (var n in c.GetSubKeyNames().Where(n => n.Length == 4))
                    using (var k = c.OpenSubKey(n))
                    {
                        Guid g;
                        if (Guid.TryParse(Convert.ToString(k.GetValue("NetCfgInstanceId")), out g) && g == id) return At(Class) + "\\" + n;
                    }
            return null;
        }

        public static List<NicIssue> Check(string nicId)
        {
            var l = new List<NicIssue>();
            string path = KeyOf(new Guid(nicId));
            if (path == null) return l;
            using (var r = Root()) using (var k = r.OpenSubKey(path))
                for (int i = 0; i < Known.GetLength(0); i++)
                    using (var p = k.OpenSubKey(@"Ndi\Params\" + Known[i, 0]))
                    {
                        string def = p == null ? null : p.GetValue("default") as string, now = k.GetValue(Known[i, 0]) as string;
                        if (def != null && now != null && now != def) l.Add(new NicIssue { Key = Known[i, 0], Title = Known[i, 1], Detail = Known[i, 2], Now = now, Default = def });
                    }
            return l;
        }

        public static bool HasBackup(string nicId)
        {
            using (var r = Root()) using (var k = r.OpenSubKey(At(Backup) + "\\" + new Guid(nicId).ToString("B"))) return k != null;
        }

        // Partie élevée : remet les valeurs d'usine, ou celles d'avant avec undo.
        public static int Apply(string nicId, bool undo)
        {
            Guid id = new Guid(nicId);
            string path = KeyOf(id), store = At(Backup) + "\\" + id.ToString("B");
            if (path == null) return 2;
            using (var r = Root())
            {
                using (var k = r.OpenSubKey(path, true))
                    if (undo)
                    {
                        using (var b = r.OpenSubKey(store))
                        {
                            if (b == null) return 0;
                            foreach (var n in b.GetValueNames()) k.SetValue(n, b.GetValue(n), RegistryValueKind.String);
                        }
                        r.DeleteSubKeyTree(store, false);
                    }
                    else using (var b = r.CreateSubKey(store))
                        foreach (var i in Check(nicId))
                        {
                            if (b.GetValue(i.Key) == null) b.SetValue(i.Key, i.Now);      // ne jamais écraser l'état d'origine
                            k.SetValue(i.Key, i.Default, RegistryValueKind.String);
                        }
            }
            if (TestRoot != null) return 0;
            return Sys.Exec(@"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile -NonInteractive -Command \"Get-NetAdapter | Where-Object { $_.InterfaceGuid -eq '" + id.ToString("B") + "' } | Restart-NetAdapter -Confirm:$false -ErrorAction Stop\"") == 0 ? 0 : 2;
        }
    }
}
