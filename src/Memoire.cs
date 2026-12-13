// Section Mémoire : mêmes commandes que le menu « Empty » de RAMMap (Sysinternals).
using System;
using System.ComponentModel;
using System.Management;
using System.Runtime.InteropServices;

namespace IXIHUB
{
    public class MemInfo
    {
        public double Total, Cache, Modified, Free;     // en Go
        public double Used { get { return Math.Max(0, Total - Cache - Modified - Free); } }
    }

    public static class Mem
    {
        const int SystemMemoryListInformation = 80;
        const int EmptyWorkingSets = 2, FlushModifiedList = 3, PurgeStandbyList = 4;

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct TokenPrivilege { public int Count; public long Luid; public int Attributes; }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus s);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string system, string name, out long luid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivilege state, int len, IntPtr prev, IntPtr prevLen);
        [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int infoClass, ref int command, int length);

        public static MemInfo Read()
        {
            const double go = 1024.0 * 1024 * 1024;
            var s = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (!GlobalMemoryStatusEx(ref s)) throw new Win32Exception();
            var m = new MemInfo { Total = s.TotalPhys / go };
            using (var q = new ManagementObjectSearcher("SELECT * FROM Win32_PerfRawData_PerfOS_Memory"))
                foreach (ManagementObject o in q.Get())
                {
                    m.Cache = (Convert.ToDouble(o["StandbyCacheCoreBytes"]) + Convert.ToDouble(o["StandbyCacheNormalPriorityBytes"]) + Convert.ToDouble(o["StandbyCacheReserveBytes"])) / go;
                    m.Modified = Convert.ToDouble(o["ModifiedPageListBytes"]) / go;
                    m.Free = Convert.ToDouble(o["FreeAndZeroPageListBytes"]) / go;
                }
            return m;
        }

        static bool Enable(string privilege)
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), 0x28, out token)) return false;
            try
            {
                var p = new TokenPrivilege { Count = 1, Attributes = 2 };
                return LookupPrivilegeValue(null, privilege, out p.Luid)
                    && AdjustTokenPrivileges(token, false, ref p, 0, IntPtr.Zero, IntPtr.Zero)
                    && Marshal.GetLastWin32Error() == 0;    // 1300 = privilège absent (pas administrateur)
            }
            finally { CloseHandle(token); }
        }

        static bool Send(int command) { return NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int)) >= 0; }

        // Partie élevée : --ram cache | --ram tout
        public static int Purge(string mode)
        {
            if (mode != "cache" && mode != "tout") return 2;
            if (!Enable("SeProfileSingleProcessPrivilege")) return 2;
            bool ok = true;
            if (mode == "tout")
            {
                ok &= Enable("SeIncreaseQuotaPrivilege") && Send(EmptyWorkingSets);
                ok &= Send(FlushModifiedList);
            }
            ok &= Send(PurgeStandbyList);
            return ok ? 0 : 2;
        }
    }
}
