// Page Écran et carte graphique : fréquence de l'écran, options de Windows pour les jeux, température en direct.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace IXIHUB
{
    public class ScreenInfo { public string Device, Name; public int Width, Height, Hz, MaxHz; }

    public static class Screens
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public ushort SpecVersion, DriverVersion, Size, DriverExtra;
            public uint Fields;
            public int X, Y;
            public uint Orientation, FixedOutput;
            public short Color, Duplex, YResolution, TtOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public ushort LogPixels;
            public uint Bits, Width, Height, Flags, Frequency, IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Device
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public uint State;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string device, uint index, ref Device d, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, ref DevMode d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string device, ref DevMode d, IntPtr window, uint flags, IntPtr param);

        static DevMode NewMode() { return new DevMode { Size = (ushort)Marshal.SizeOf(typeof(DevMode)) }; }
        static Device NewDevice() { return new Device { Size = Marshal.SizeOf(typeof(Device)) }; }

        public static List<ScreenInfo> List()
        {
            var l = new List<ScreenInfo>();
            var d = NewDevice();
            for (uint i = 0; EnumDisplayDevicesW(null, i, ref d, 0); i++, d = NewDevice())
            {
                if ((d.State & 1) == 0) continue;      // écran non utilisé
                var now = NewMode();
                if (!EnumDisplaySettingsW(d.Name, -1, ref now)) continue;
                int max = (int)now.Frequency;
                var m = NewMode();
                for (int n = 0; EnumDisplaySettingsW(d.Name, n, ref m); n++, m = NewMode())
                    if (m.Width == now.Width && m.Height == now.Height && m.Bits == now.Bits && (m.Flags & 2) == 0) max = Math.Max(max, (int)m.Frequency);
                l.Add(new ScreenInfo { Device = d.Name, Name = "Écran " + (l.Count + 1), Width = (int)now.Width, Height = (int)now.Height, Hz = (int)now.Frequency, MaxHz = max });
            }
            return l;
        }

        // save = false : essai, oublié au prochain redémarrage si rien ne le confirme.
        public static bool SetHz(string device, int hz, bool save)
        {
            var m = NewMode();
            if (!EnumDisplaySettingsW(device, -1, ref m)) return false;
            m.Frequency = (uint)hz;
            m.Fields = 0x400000 | 0x80000 | 0x100000 | 0x40000;      // fréquence, largeur, hauteur, couleurs
            return ChangeDisplaySettingsExW(device, ref m, IntPtr.Zero, 2, IntPtr.Zero) == 0      // Windows vérifie d'abord que l'écran accepte
                && ChangeDisplaySettingsExW(device, ref m, IntPtr.Zero, save ? 1u : 0u, IntPtr.Zero) == 0;
        }
    }

    // Options de la page « Graphiques » de Windows, rangées ensemble dans un seul texte « nom=valeur; ».
    public static class DxOptions
    {
        public static string Key = @"Software\Microsoft\DirectX\UserGpuPreferences";      // modifiable pour les tests
        const string Name = "DirectXUserGlobalSettings";

        static string Read() { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k == null ? "" : k.GetValue(Name) as string ?? ""; }
        public static bool IsOn(string option) { return Regex.IsMatch(Read(), @"(^|;)\s*" + option + "=1(;|$)"); }

        public static void Set(string option, bool on)
        {
            string old = Read(), value = option + "=" + (on ? "1" : "0");
            var r = new Regex(@"(?<=^|;)\s*" + option + "=[^;]*");
            string text = r.IsMatch(old) ? r.Replace(old, value) : old + (old == "" || old.EndsWith(";") ? "" : ";") + value + ";";
            using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(Name, text);
        }
    }

    public class GpuState { public int Temperature, Load; public double Used, Total, Watts; }

    // Bibliothèque installée avec le pilote NVIDIA, chargée seulement depuis le dossier de Windows.
    public static class Gpu
    {
        [StructLayout(LayoutKind.Sequential)] struct Rates { public uint Gpu, Memory; }
        [StructLayout(LayoutKind.Sequential)] struct Bytes { public ulong Total, Free, Used; }
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlInit_v2();
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlShutdown();
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint value);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Rates rates);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out Bytes bytes);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliwatts);

        // null si la carte n'est pas une NVIDIA ou si le pilote ne répond pas.
        public static GpuState Read()
        {
            try
            {
                if (nvmlInit_v2() != 0) return null;
                try
                {
                    IntPtr d; uint t, w; Rates r; Bytes b;
                    if (nvmlDeviceGetHandleByIndex_v2(0, out d) != 0 || nvmlDeviceGetTemperature(d, 0, out t) != 0) return null;
                    var s = new GpuState { Temperature = (int)t, Load = -1, Watts = -1 };
                    if (nvmlDeviceGetUtilizationRates(d, out r) == 0) s.Load = (int)r.Gpu;
                    if (nvmlDeviceGetMemoryInfo(d, out b) == 0) { s.Used = b.Used / 1073741824.0; s.Total = b.Total / 1073741824.0; }
                    if (nvmlDeviceGetPowerUsage(d, out w) == 0) s.Watts = w / 1000.0;
                    return s;
                }
                finally { nvmlShutdown(); }
            }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
            catch (BadImageFormatException) { return null; }
        }
    }

    public class ScreenPage : PageBase
    {
        readonly TextBlock heat = Ui.T("–", 20, "Text", true), load = Ui.T("–", 20, "Text", true), memory = Ui.T("–", 20, "Text", true), watts = Ui.T("–", 20, "Text", true);
        readonly StackPanel screens = new StackPanel();
        readonly CheckBox windowed = Ui.Switch("Optimiser les jeux en fenêtre", false), vrr = Ui.Switch("Fréquence variable pour les anciens jeux", false), hags = Ui.Switch("Planification GPU matérielle", false);
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        bool reading;
        static Tweak Hags { get { return Tweaks.All.Single(t => t.Id == "hags"); } }

        public ScreenPage() : base("Écran et carte graphique", "Vérifie que ton écran tourne à sa vitesse maximale et surveille ta carte graphique.")
        {
            Actions.Children.Add(Ui.Btn("Paramètres d'affichage", "", false, () => Host.Launch("ms-settings:display")));
            Body.Children.Add(Ui.At(Ui.Columns(10, Tile("Température", heat), Tile("Utilisation", load), Tile("Mémoire graphique", memory), Tile("Consommation", watts)), 0, 0, 0, 12));
            Body.Children.Add(Ui.At(Ui.T("Écrans", 15, "Text", true), 0, 2, 0, 10));
            Body.Children.Add(screens);
            Body.Children.Add(Ui.At(Ui.T("Options de Windows pour les jeux", 15, "Text", true), 0, 14, 0, 10));
            windowed.Click += (s, e) => Option("SwapEffectUpgradeEnable", windowed);
            vrr.Click += (s, e) => Option("VRROptimizeEnable", vrr);
            hags.Click += (s, e) => Host.Do(SetHags);
            Card("Optimiser les jeux en fenêtre", "Réduit la latence des jeux DirectX 10 et 11 joués en fenêtre ou en plein écran fenêtré.", "Relancer le jeu", windowed);
            Card("Fréquence variable pour les anciens jeux", "Utilise G-SYNC ou FreeSync dans les jeux DirectX 11 en plein écran qui ne le gèrent pas. Utile seulement si ton écran le permet.", "Relancer le jeu", vrr);
            Card(Hags.Title, Hags.Description, "Redémarrage nécessaire", hags);
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        static Border Tile(string name, TextBlock value) { return Ui.Card(Ui.Stack(Ui.T(name, 12, "Soft"), Ui.At(value, 0, 4, 0, 0))); }

        void Card(string title, string text, string chip, CheckBox sw)
        {
            var head = new WrapPanel();
            head.Children.Add(Ui.At(Ui.T(title, 14, "Text", true), 0, 0, 10, 2));
            head.Children.Add(Ui.Chip(chip, "Soft"));
            Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(head, Ui.T(text, 12.5, "Soft")), sw), 14));
        }

        public override Task OnShow() { timer.Start(); Sync(); return Refresh(); }
        public override void OnHide() { timer.Stop(); }

        void Sync()
        {
            windowed.IsChecked = DxOptions.IsOn("SwapEffectUpgradeEnable");
            vrr.IsChecked = DxOptions.IsOn("VRROptimizeEnable");
            hags.IsChecked = Tweaks.IsOn(Hags);
            screens.Children.Clear();
            foreach (var x in Screens.List())
            {
                var screen = x;
                bool best = x.MaxHz - x.Hz <= 1;      // Windows arrondit : 279 et 280 sont le même réglage
                FrameworkElement right = best ? (FrameworkElement)Ui.At(Ui.T("Au maximum", 13, "Good", true), 16, 0, 4, 0) : Ui.Btn("Passer à " + x.MaxHz + " Hz", null, true, () => Host.Do(() => Faster(screen)));
                right.VerticalAlignment = VerticalAlignment.Center;
                screens.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon("", 18, best ? "Good" : "Warn"), 2, 0, 16, 0), Ui.Stack(Ui.T(x.Name + " : " + x.Hz + " Hz", 14, "Text", true),
                    Ui.T(x.Width + " × " + x.Height + (best ? "" : ". Cet écran peut monter à " + x.MaxHz + " Hz dans cette définition."), 12.5, "Soft")), right), 14));
            }
        }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            GpuState g;
            try { g = await Task.Run(() => Gpu.Read()); } finally { reading = false; }
            if (g == null) { heat.Text = "NVIDIA seulement"; timer.Stop(); return; }
            Anim.Number(heat, g.Temperature + " °C");
            heat.Foreground = Ui.B(g.Temperature < 80 ? "Good" : g.Temperature < 88 ? "Warn" : "Bad");
            Anim.Number(load, g.Load < 0 ? "–" : g.Load + " %");
            Anim.Number(memory, g.Total <= 0 ? "–" : g.Used.ToString("0.0") + " / " + g.Total.ToString("0") + " Go");
            Anim.Number(watts, g.Watts < 0 ? "–" : g.Watts.ToString("0") + " W");
        }

        async Task Faster(ScreenInfo s)
        {
            if (!Screens.SetHz(s.Device, s.MaxHz, false)) { Host.Say("Windows refuse cette fréquence. Essaie depuis les paramètres d'affichage."); return; }
            await Task.Delay(1500);
            bool keep = Host.Ask("Garder " + s.MaxHz + " Hz ?", "Si l'image est normale, garde ce réglage. Sans réponse, l'ancienne fréquence revient toute seule.", "Garder", 15);
            bool ok = Screens.SetHz(s.Device, keep ? s.MaxHz : s.Hz, keep);
            Sync();
            Host.Say(!ok ? "Le changement n'a pas pu être enregistré." : keep ? "Écran réglé à " + s.MaxHz + " Hz." : "Retour à " + s.Hz + " Hz.");
        }

        void Option(string name, CheckBox sw)
        {
            DxOptions.Set(name, sw.IsChecked == true);
            Sync();
            Host.Say("Réglage " + (sw.IsChecked == true ? "activé" : "coupé") + ". Relance ton jeu pour le voir.");
        }

        async Task SetHags()
        {
            bool on = hags.IsChecked == true;
            int code = await Host.Busy("Application du réglage...", () => Tweaks.Apply(new[] { Hags }, on));
            Sync();
            Host.Say(Result(code, (on ? "Réglage activé." : "Réglage annulé.") + " Redémarre le PC pour terminer."));
        }
    }
}
