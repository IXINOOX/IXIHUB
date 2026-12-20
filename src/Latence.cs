// Page Latence : précision du minuteur de Windows (équivalent de SetTimerResolution et MeasureSleep).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace IXIHUB
{
    public class SleepStats { public double Average, Worst; public uint Units; }

    public static class WinTimer
    {
        public const string RunName = "IXIHUB Minuteur";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string MutexName = @"Local\IXIHUB.Minuteur", StopName = @"Local\IXIHUB.Minuteur.Stop";
        public static readonly uint[] Choices = { 5000, 5100, 10000 };      // en unités de 100 ns

        [StructLayout(LayoutKind.Sequential)] struct Throttling { public uint Version, ControlMask, StateMask; }
        [DllImport("ntdll.dll")] static extern int NtQueryTimerResolution(out uint coarsest, out uint finest, out uint current);
        [DllImport("ntdll.dll")] static extern int NtSetTimerResolution(uint wanted, bool set, out uint current);
        [DllImport("kernel32.dll")] static extern void Sleep(uint ms);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr process, int infoClass, ref Throttling info, int size);

        public static uint Current() { uint a, b, c; NtQueryTimerResolution(out a, out b, out c); return c; }
        public static string Ms(uint units) { return (units / 10000.0).ToString("0.00#") + " ms"; }

        // Windows 11 peut ignorer la demande d'un programme sans fenêtre visible : on refuse cette économie d'énergie.
        static void KeepPrecision()
        {
            var t = new Throttling { Version = 1, ControlMask = 4, StateMask = 0 };
            try { SetProcessInformation(GetCurrentProcess(), 4, ref t, Marshal.SizeOf(typeof(Throttling))); } catch (EntryPointNotFoundException) { }
        }

        // Processus d'arrière-plan : garde la précision demandée jusqu'au signal d'arrêt.
        public static int Hold(string value)
        {
            uint units, got;
            if (!uint.TryParse(value, out units) || !Choices.Contains(units)) return 2;
            using (var stop = new EventWaitHandle(false, EventResetMode.AutoReset, StopName))
            using (var mutex = new Mutex(false, MutexName))
            {
                bool mine;
                try { mine = mutex.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
                if (!mine)
                {
                    stop.Set();     // une autre valeur était active : elle laisse la place
                    try { mine = mutex.WaitOne(5000); } catch (AbandonedMutexException) { mine = true; }
                    if (!mine) return 2;
                }
                stop.Reset();
                KeepPrecision();
                NtSetTimerResolution(units, true, out got);
                stop.WaitOne();
                NtSetTimerResolution(units, false, out got);
                mutex.ReleaseMutex();
            }
            return 0;
        }

        public static bool Holding()
        {
            Mutex m;
            if (!Mutex.TryOpenExisting(MutexName, out m)) return false;
            m.Dispose();
            return true;
        }

        public static uint Saved()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string cmd = k == null ? null : k.GetValue(RunName) as string;
                uint u;
                return cmd != null && uint.TryParse(cmd.Split(' ').Last(), out u) ? u : 0;
            }
        }

        public static void Start(uint units)
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(RunName, "\"" + exe + "\" --timer " + units);
            Startup.Write(0, RunName, true);
            Launch(units);
        }

        // Seulement pour maintenant : rien n'est ajouté au démarrage de Windows.
        public static void Launch(uint units)
        {
            Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--timer " + units) { UseShellExecute = false });
            for (int i = 0; i < 30 && !Holding(); i++) Thread.Sleep(100);
            Thread.Sleep(300);
        }

        public static void Stop()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(RunName, false);
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true)) if (k != null) k.DeleteValue(RunName, false);
            EventWaitHandle stop;
            if (EventWaitHandle.TryOpenExisting(StopName, out stop)) using (stop) stop.Set();
            for (int i = 0; i < 30 && Holding(); i++) Thread.Sleep(100);
        }

        // Demande 1 ms d'attente à Windows et mesure le temps réellement écoulé. units = 0 : sans rien demander.
        public static SleepStats Measure(uint units, int count)
        {
            var r = new SleepStats();
            var th = new Thread(() =>
            {
                uint got;
                KeepPrecision();
                if (units > 0) { NtSetTimerResolution(units, true, out got); Sleep(50); }
                r.Units = Current();
                var sw = new Stopwatch();
                double sum = 0;
                Sleep(1);
                for (int i = 0; i < count; i++)
                {
                    sw.Restart();
                    Sleep(1);
                    double ms = sw.Elapsed.TotalMilliseconds;
                    sum += ms;
                    if (ms > r.Worst) r.Worst = ms;
                }
                r.Average = sum / count;
                if (units > 0) NtSetTimerResolution(units, false, out got);
            }) { Priority = ThreadPriority.Highest, IsBackground = true };
            th.Start();
            th.Join();
            return r;
        }
    }
}
