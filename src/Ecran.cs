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

        // Fréquences possibles à la taille actuelle, de la plus haute à la plus basse.
        public static List<int> Rates(string device)
        {
            var l = new List<int>();
            var now = NewMode();
            if (!EnumDisplaySettingsW(device, -1, ref now)) return l;
            var m = NewMode();
            for (int n = 0; EnumDisplaySettingsW(device, n, ref m); n++, m = NewMode())
                if (m.Width == now.Width && m.Height == now.Height && m.Bits == now.Bits && (m.Flags & 2) == 0 && !l.Any(x => Math.Abs(x - (int)m.Frequency) <= 1)) l.Add((int)m.Frequency);
            return l.OrderByDescending(x => x).ToList();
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
}
