// IXIHUB - diagnostic et optimisation de la connexion (Windows, .NET Framework 4)
// L'appli tourne sans droits administrateur. Seule l'application d'un réglage
// relance l'exe avec élévation (invite UAC), après sauvegarde de l'état d'origine.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("IXIHUB")]
[assembly: System.Reflection.AssemblyVersion("3.1.0.0")]

namespace IXIHUB
{
    public class DnsChoice
    {
        public string Name;
        public string[] V4 = new string[0];
        public string[] V6 = new string[0];
        public bool IsCurrent;
        public string TestAddress;
        public double Ms = -1;      // médiane, -1 = pas de réponse
        public int Failures;
    }

    public class PingStats
    {
        public int Sent, Received;
        public double Avg = -1, Jitter = -1;
        public double LossPercent { get { return Sent == 0 ? 0 : 100.0 * (Sent - Received) / Sent; } }
    }

    public class Report
    {
        public NetworkInterface Nic;
        public bool IsWifi;
        public double LinkMbps;
        public string Gateway;
        public PingStats Box, Internet, Loaded;
        public double DownMbps = -1;
        public List<DnsChoice> Dns = new List<DnsChoice>();
        public bool AutoTuningLimited;
        public bool WifiPowerSaving;
    }

    // ---------------------------------------------------------------- Mesures
    public static class Net
    {
        public const string InternetTarget = "1.1.1.1";
        static readonly string[] Domains = { "google.com", "youtube.com", "wikipedia.org", "amazon.fr", "microsoft.com", "orange.fr", "netflix.com", "github.com" };

        public static List<DnsChoice> Providers()
        {
            return new List<DnsChoice> {
                new DnsChoice { Name = "Cloudflare", V4 = new[] { "1.1.1.1", "1.0.0.1" }, V6 = new[] { "2606:4700:4700::1111", "2606:4700:4700::1001" } },
                new DnsChoice { Name = "Google", V4 = new[] { "8.8.8.8", "8.8.4.4" }, V6 = new[] { "2001:4860:4860::8888", "2001:4860:4860::8844" } },
                new DnsChoice { Name = "Quad9 (bloque les sites malveillants)", V4 = new[] { "9.9.9.9", "149.112.112.112" }, V6 = new[] { "2620:fe::fe", "2620:fe::9" } }
            };
        }

        // Carte réellement utilisée pour sortir sur Internet (aucun paquet n'est envoyé).
        public static NetworkInterface ActiveNic()
        {
            IPAddress local;
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(InternetTarget, 53);
                    local = ((IPEndPoint)s.LocalEndPoint).Address;
                }
            }
            catch (SocketException) { return null; }
            return NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(n => n.GetIPProperties().UnicastAddresses.Any(a => a.Address.Equals(local)));
        }

        public static bool HasGlobalV6(NetworkInterface nic)
        {
            return nic.GetIPProperties().UnicastAddresses.Any(a =>
                a.Address.AddressFamily == AddressFamily.InterNetworkV6 && (a.Address.GetAddressBytes()[0] & 0xE0) == 0x20);
        }

        public static PingStats PingMany(string host, int count, int delayMs, CancellationToken stop)
        {
            var st = new PingStats();
            var times = new List<double>();
            using (var p = new Ping())
            {
                for (int i = 0; i < count && !stop.IsCancellationRequested; i++)
                {
                    st.Sent++;
                    try
                    {
                        var r = p.Send(host, 1000);
                        if (r.Status == IPStatus.Success) { st.Received++; times.Add(r.RoundtripTime); }
                    }
                    catch (PingException) { }
                    Thread.Sleep(delayMs);
                }
            }
            if (times.Count > 0) st.Avg = times.Average();
            if (times.Count > 1) st.Jitter = times.Zip(times.Skip(1), (a, b) => Math.Abs(a - b)).Average();
            return st;
        }

        // Un ping toutes les delayMs sans attendre la réponse : assez de mesures méme si des paquets se perdent.
        static PingStats PingOverlapped(string host, int delayMs, CancellationToken stop)
        {
            var tasks = new List<Task<PingStats>>();
            while (!stop.IsCancellationRequested && tasks.Count < 150)
            {
                tasks.Add(Task.Factory.StartNew(() => PingMany(host, 1, 0, CancellationToken.None), TaskCreationOptions.LongRunning));
                Thread.Sleep(delayMs);
            }
            var all = tasks.Select(t => t.Result).ToList();
            var ok = all.Where(p => p.Received > 0).ToList();
            return new PingStats { Sent = all.Count, Received = ok.Count, Avg = ok.Count > 0 ? ok.Average(p => p.Avg) : -1 };
        }

        public static double DnsQueryMs(string server, string domain, int id)
        {
            var q = new List<byte> { (byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
            foreach (var label in domain.Split('.'))
            {
                q.Add((byte)label.Length);
                q.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
            }
            q.AddRange(new byte[] { 0, 0, 1, 0, 1 });
            var ip = IPAddress.Parse(server);
            try
            {
                using (var s = new Socket(ip.AddressFamily, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.ReceiveTimeout = 1000;
                    s.Connect(ip, 53);
                    var sw = Stopwatch.StartNew();
                    s.Send(q.ToArray());
                    var buf = new byte[2048];
                    int n = s.Receive(buf);
                    double ms = sw.Elapsed.TotalMilliseconds;
                    bool ok = n >= 12 && buf[0] == q[0] && buf[1] == q[1] && (buf[3] & 0x0F) == 0 && (buf[6] != 0 || buf[7] != 0);
                    return ok ? ms : -1;
                }
            }
            catch (SocketException) { return -1; }
        }

        public static void TestDns(DnsChoice c)
        {
            var ok = new List<double>();
            int id = Environment.TickCount & 0x7FFF;
            c.Failures = 0;
            for (int round = 0; round < 3; round++)
                foreach (var d in Domains)
                {
                    double ms = DnsQueryMs(c.TestAddress, d, (++id) & 0xFFFF);
                    if (ms >= 0) ok.Add(ms); else c.Failures++;
                    if (ok.Count == 0 && c.Failures >= 4) { c.Ms = -1; return; }
                }
            ok.Sort();
            c.Ms = ok[ok.Count / 2];
        }

        public static List<DnsChoice> DnsCandidates(NetworkInterface nic)
        {
            var list = new List<DnsChoice>();
            var current = nic.GetIPProperties().DnsAddresses.ToList();
            if (current.Count > 0)
                list.Add(new DnsChoice {
                    Name = "Actuel", IsCurrent = true, TestAddress = current[0].ToString(),
                    V4 = current.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).ToArray(),
                    V6 = current.Where(a => a.AddressFamily == AddressFamily.InterNetworkV6).Select(a => a.ToString()).ToArray() });
            foreach (var p in Providers()) { p.TestAddress = p.V4[0]; list.Add(p); }
            return list;
        }

        // 4 flux en parallèle, 8 s ou 300 Mo maximum. La première seconde (montée en charge) est ignorée.
        static readonly string[] SpeedUrls = {
            "https://proof.ovh.net/files/1Gb.dat",
            "https://fsn1-speed.hetzner.com/1GB.bin",
            "https://speed.cloudflare.com/__down?bytes=25000000"
        };

        public static double DownloadMbps()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 16;
            const long cap = 300L * 1000 * 1000;
            long total = 0, atWarm = -1;
            double warmAt = 0, lastAt = 0;
            var gate = new object();
            var sw = Stopwatch.StartNew();
            var threads = new List<Thread>();
            for (int t = 0; t < 4; t++)
            {
                var th = new Thread(() =>
                {
                    var buf = new byte[65536];
                    int server = 0;
                    while (server < SpeedUrls.Length && sw.Elapsed.TotalSeconds < 8 && Interlocked.Read(ref total) < cap)
                    {
                        try
                        {
                            var req = (HttpWebRequest)WebRequest.Create(SpeedUrls[server]);
                            req.UserAgent = "IXIHUB/1.0";
                            req.Timeout = 3000;
                            req.ReadWriteTimeout = 5000;
                            using (var resp = req.GetResponse())
                            using (var st = resp.GetResponseStream())
                            {
                                int n;
                                while ((n = st.Read(buf, 0, buf.Length)) > 0)
                                {
                                    bool done;
                                    lock (gate)
                                    {
                                        total += n;
                                        lastAt = sw.Elapsed.TotalSeconds;
                                        if (atWarm < 0 && lastAt >= 1) { atWarm = total; warmAt = lastAt; }
                                        done = lastAt >= 8 || total >= cap;
                                    }
                                    if (done) { req.Abort(); return; }
                                }
                            }
                        }
                        catch (WebException) { server++; }   // serveur indisponible ou limite atteinte : on passe au suivant
                        catch (IOException) { server++; }
                    }
                });
                th.IsBackground = true;
                th.Start();
                threads.Add(th);
            }
            foreach (var th in threads) th.Join(15000);
            lock (gate)
            {
                if (atWarm >= 0 && lastAt - warmAt > 0.5) return (total - atWarm) * 8 / 1e6 / (lastAt - warmAt);
                return -1;   // test trop court ou interrompu : pas de chiffre plutot qu'un chiffre faux
            }
        }

        public static Report Run(Action<string> progress)
        {
            var r = new Report();
            progress("Recherche de la carte réseau active...");
            r.Nic = ActiveNic();
            if (r.Nic == null) return r;
            r.IsWifi = r.Nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
            r.LinkMbps = r.Nic.Speed / 1e6;
            var gw = r.Nic.GetIPProperties().GatewayAddresses.FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork);
            r.Gateway = gw == null ? null : gw.Address.ToString();

            progress("Mesure de la latence...");
            var box = r.Gateway == null ? null : Task.Run(() => PingMany(r.Gateway, 30, 100, CancellationToken.None));
            r.Internet = PingMany(InternetTarget, 30, 100, CancellationToken.None);
            if (box != null) r.Box = box.Result;

            progress("Comparaison des serveurs DNS...");
            r.Dns = DnsCandidates(r.Nic);
            foreach (var c in r.Dns) TestDns(c);

            progress("Test de débit (8 secondes maximum)...");
            using (var cts = new CancellationTokenSource())
            {
                var loaded = Task.Run(() => { Thread.Sleep(800); return PingOverlapped(InternetTarget, 100, cts.Token); });
                r.DownMbps = DownloadMbps();
                cts.Cancel();
                r.Loaded = loaded.Result;
            }

            progress("Vérification des réglages Windows...");
            int at = Sys.AutoTuningLevel();
            r.AutoTuningLimited = at >= 0 && at < 3;
            r.WifiPowerSaving = r.IsWifi && Sys.WifiPowerAc() > 0;
            return r;
        }

        // DNS conseillé seulement si le gain est réel (3 ms et 20 % au moins) et le serveur fiable.
        public static DnsChoice BetterDns(Report r)
        {
            var cur = r.Dns.FirstOrDefault(d => d.IsCurrent);
            var best = r.Dns.Where(d => !d.IsCurrent && d.Ms >= 0 && d.Failures == 0).OrderBy(d => d.Ms).FirstOrDefault();
            if (best == null) return null;
            if (cur == null || cur.Ms < 0) return best;
            return cur.Ms - best.Ms >= 3 && best.Ms <= cur.Ms * 0.8 ? best : null;
        }

        public static List<string> Advice(Report r)
        {
            var a = new List<string>();
            if (r.Nic == null) { a.Add("Aucune connexion Internet détectée. Vérifie le câble ou le Wi-Fi, puis redémarre la box."); return a; }
            bool localBad = r.Box != null && r.Box.Received > 0 && (r.Box.LossPercent > 2 || r.Box.Avg > 10);
            if (localBad)
                a.Add(r.IsWifi ? "La liaison Wi-Fi vers la box est instable : rapproche-toi, passe en 5 GHz, ou branche un câble."
                               : "La liaison par câble vers la box est instable : essaie un autre câble ou un autre port.");
            if (!r.IsWifi && r.LinkMbps > 0 && r.LinkMbps <= 100)
                a.Add("La carte est bloquée à 100 Mb/s : un câble Cat 5e ou mieux permettrait en général 1 Gb/s.");
            if (r.DownMbps < 0)
                a.Add("Les serveurs de test de débit sont indisponibles ou limitent les tests rapprochés : réessaie dans une heure.");
            if (r.Internet.Received == 0)
                a.Add("Le serveur de test ne répond pas au ping : la latence n'a pas pu être mesurée.");
            else if (!localBad && r.Internet.LossPercent > 2)
                a.Add("Des paquets se perdent entre la box et Internet : redémarre la box, puis contacte ton opérateur si cela continue.");
            if (r.Loaded.Avg >= 0 && r.Internet.Avg >= 0 && r.Loaded.Avg - r.Internet.Avg > 40)
                a.Add("Le ping monte de " + (r.Loaded.Avg - r.Internet.Avg).ToString("0") + " ms quand la ligne est chargée : c'est ce qui fait laguer en jeu ou en visio. Limite les téléchargements simultanés, ou active la QoS de la box si elle existe.");
            if (r.Internet.Received > 0 && r.Loaded.Sent >= 10 && r.Loaded.LossPercent > 5)
                a.Add(r.Loaded.LossPercent.ToString("0") + " % des pings se perdent quand la ligne est saturée. Évite les gros téléchargements pendant un jeu ou une visio, ou limite leur vitesse dans Steam, Windows Update, etc.");
            if (r.LinkMbps > 0 && r.DownMbps > r.LinkMbps * 0.85)
                a.Add("Le débit atteint presque la limite de la carte réseau : le PC exploite bien la liaison.");
            var dns = BetterDns(r);
            if (dns != null) a.Add("DNS : " + dns.Name + " répond plus vite que le DNS actuel. Les pages s'ouvriront un peu plus vite ; le débit ne change pas.");
            if (r.AutoTuningLimited) a.Add("Windows limite la fenêtre de réception TCP, ce qui peut brider le débit. « Optimiser » peut le corriger.");
            if (r.WifiPowerSaving) a.Add("L'économie d'énergie Wi-Fi est active sur secteur. « Optimiser » peut la désactiver.");
            if (dns == null && !r.AutoTuningLimited && !r.WifiPowerSaving) a.Add("Aucun réglage à changer dans Windows sur ce PC.");
            return a;
        }
    }

    // ------------------------------------------------------- Réglages Windows
    public static class Sys
    {
        const string BackupKey = @"SOFTWARE\IXIHUB\Backup";   // HKLM : modifiable uniquement par un administrateur
        static readonly Guid WifiSub = new Guid("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1");
        static readonly Guid WifiMode = new Guid("12bbebe6-58d6-4636-95bb-3217ef867c1a");
        static readonly string[] Levels = { "disabled", "highlyrestricted", "restricted", "normal", "experimental" };

        [DllImport("dnsapi.dll")] static extern int DnsFlushResolverCache();
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        public static bool FlushDns() { return DnsFlushResolverCache() != 0; }

        internal static Guid ActiveScheme()
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty;
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); }
        }

        public static int WifiPowerAc()
        {
            Guid s = ActiveScheme(), sub = WifiSub, set = WifiMode;
            uint v;
            return s != Guid.Empty && PowerReadACValueIndex(IntPtr.Zero, ref s, ref sub, ref set, out v) == 0 ? (int)v : -1;
        }

        public static int AutoTuningLevel()
        {
            try
            {
                using (var q = new ManagementObjectSearcher(@"root\StandardCimv2", "SELECT AutoTuningLevelLocal FROM MSFT_NetTCPSetting WHERE SettingName='Internet'"))
                    foreach (ManagementObject o in q.Get())
                        if (o["AutoTuningLevelLocal"] != null) return Convert.ToInt32(o["AutoTuningLevelLocal"]);
            }
            catch (ManagementException) { }
            return -1;
        }

        static RegistryKey Hklm() { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); }

        public static bool HasBackup()
        {
            using (var h = Hklm()) using (var k = h.OpenSubKey(BackupKey)) return k != null && k.ValueCount > 0;
        }

        internal static int Exec(string exe, string args)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args) { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi)) { p.WaitForExit(); return p.ExitCode; }
        }

        static string ReadStaticDns(string guid, bool v6)
        {
            string path = @"SYSTEM\CurrentControlSet\Services\" + (v6 ? "Tcpip6" : "Tcpip") + @"\Parameters\Interfaces\" + guid;
            using (var h = Hklm()) using (var k = h.OpenSubKey(path)) return k == null ? "" : (k.GetValue("NameServer") as string ?? "");
        }

        static int IndexOf(string guid)
        {
            var n = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => string.Equals(x.Id, guid, StringComparison.OrdinalIgnoreCase));
            return n == null ? -1 : n.GetIPProperties().GetIPv4Properties().Index;
        }

        // Liste vide = retour au mode automatique (DHCP / box).
        static bool WriteDns(int index, string list, bool v6)
        {
            string ctx = "interface " + (v6 ? "ipv6" : "ipv4");
            var ips = list.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => IPAddress.Parse(x).ToString()).ToList();
            if (ips.Count == 0) return Exec("netsh.exe", ctx + " set dnsservers name=" + index + " source=dhcp") == 0;
            bool ok = Exec("netsh.exe", ctx + " set dnsservers name=" + index + " source=static address=" + ips[0] + " validate=no") == 0;
            for (int i = 1; i < ips.Count; i++)
                ok &= Exec("netsh.exe", ctx + " add dnsservers name=" + index + " address=" + ips[i] + " index=" + (i + 1) + " validate=no") == 0;
            return ok;
        }

        static void SaveOnce(RegistryKey k, string name, string value)
        {
            if (k.GetValue(name) == null) k.SetValue(name, value);   // ne jamais écraser l'état d'origine
        }

        // Partie élevée. Arguments : --apply dns={guid};v4,v4;v6,v6  tcp  wifi   |   --restore
        public static int Elevated(string[] args)
        {
            try
            {
                return args[0] == "--restore" ? Restore() : Apply(args.Skip(1));
            }
            catch (Exception) { return 2; }
        }

        static int Apply(IEnumerable<string> items)
        {
            bool ok = true;
            using (var h = Hklm())
            using (var k = h.CreateSubKey(BackupKey))
                foreach (var item in items)
                {
                    if (item.StartsWith("dns="))
                    {
                        var parts = item.Substring(4).Split(';');
                        string guid = new Guid(parts[0]).ToString("B").ToUpperInvariant();
                        int idx = IndexOf(guid);
                        if (idx < 0) return 2;
                        SaveOnce(k, "dns4" + guid, ReadStaticDns(guid, false));
                        ok &= WriteDns(idx, parts[1], false);
                        if (parts[2] != "")
                        {
                            SaveOnce(k, "dns6" + guid, ReadStaticDns(guid, true));
                            ok &= WriteDns(idx, parts[2], true);
                        }
                    }
                    else if (item == "tcp")
                    {
                        int lvl = AutoTuningLevel();
                        if (lvl < 0 || lvl >= Levels.Length) { ok = false; continue; }
                        SaveOnce(k, "tcp", Levels[lvl]);
                        ok &= Exec("netsh.exe", "interface tcp set global autotuninglevel=normal") == 0;
                    }
                    else if (item == "wifi")
                    {
                        Guid s = ActiveScheme();
                        int v = WifiPowerAc();
                        if (v < 0) { ok = false; continue; }
                        SaveOnce(k, "wifi" + s.ToString("B"), v.ToString());
                        ok &= SetWifiPower(s, 0);
                    }
                }
            FlushDns();
            return ok ? 0 : 2;
        }

        static bool SetWifiPower(Guid scheme, int value)
        {
            return Exec("powercfg.exe", "/setacvalueindex " + scheme + " " + WifiSub + " " + WifiMode + " " + value) == 0
                && (ActiveScheme() != scheme || Exec("powercfg.exe", "/setactive " + scheme) == 0);
        }

        static int Restore()
        {
            bool all = true;
            using (var h = Hklm())
            using (var k = h.OpenSubKey(BackupKey, true))
            {
                if (k == null) return 0;
                foreach (var name in k.GetValueNames())
                {
                    string val = (string)k.GetValue(name);
                    bool ok = false;
                    if (name.StartsWith("dns4") || name.StartsWith("dns6"))
                    {
                        int idx = IndexOf(name.Substring(4));
                        ok = idx >= 0 && WriteDns(idx, val, name[3] == '6');
                    }
                    else if (name == "tcp") ok = Levels.Contains(val) && Exec("netsh.exe", "interface tcp set global autotuninglevel=" + val) == 0;
                    else if (name.StartsWith("wifi")) ok = SetWifiPower(new Guid(name.Substring(4)), int.Parse(val));
                    if (ok) k.DeleteValue(name); else all = false;   // en cas d'échec, la sauvegarde est gardée
                }
            }
            FlushDns();
            return all ? 0 : 2;
        }

        // 0 = réussi, 1 = refusé par l'utilisateur, 2 = échec
        public static int RunElevated(string args)
        {
            try
            {
                var psi = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, args) { UseShellExecute = true, Verb = "runas" };
                using (var p = Process.Start(psi)) { p.WaitForExit(); return p.ExitCode; }
            }
            catch (System.ComponentModel.Win32Exception e) { return e.NativeErrorCode == 1223 ? 1 : 2; }
        }

        public static string DnsArg(NetworkInterface nic, DnsChoice c)
        {
            return "dns=" + nic.Id + ";" + string.Join(",", c.V4) + ";" + (Net.HasGlobalV6(nic) ? string.Join(",", c.V6) : "");
        }
    }
}
