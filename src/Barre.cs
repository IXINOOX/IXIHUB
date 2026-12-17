// Icône près de l'horloge et raccourci Ctrl+Alt+J. Processus d'arrière-plan léger : il ne charge pas l'interface.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using D = System.Drawing;
using WF = System.Windows.Forms;

namespace IXIHUB
{
    public static class Tray
    {
        public static readonly Background Job = new Background("--tray", "Icone");
        const int HotkeyId = 0x4A58;        // « JX »

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);

        // Rend à Windows la mémoire qui n'a servi qu'au lancement.
        static void Trim() { GC.Collect(); GC.WaitForPendingFinalizers(); EmptyWorkingSet(GetCurrentProcess()); }

        // Fenêtre invisible qui reçoit le raccourci.
        class Receiver : WF.NativeWindow
        {
            public Action Pressed;
            public Receiver() { CreateHandle(new WF.CreateParams { Parent = new IntPtr(-3) }); }      // fenêtre « message seulement »
            protected override void WndProc(ref WF.Message m)
            {
                if (m.Msg == 0x0312 && m.WParam.ToInt32() == HotkeyId && Pressed != null) Pressed();
                base.WndProc(ref m);
            }
        }

        class Dark : WF.ProfessionalColorTable
        {
            static readonly D.Color Back = D.Color.FromArgb(43, 44, 43), Hover = D.Color.FromArgb(62, 65, 62), Edge = D.Color.FromArgb(70, 73, 70);
            public override D.Color ToolStripDropDownBackground { get { return Back; } }
            public override D.Color ImageMarginGradientBegin { get { return Back; } }
            public override D.Color ImageMarginGradientMiddle { get { return Back; } }
            public override D.Color ImageMarginGradientEnd { get { return Back; } }
            public override D.Color MenuBorder { get { return Edge; } }
            public override D.Color MenuItemBorder { get { return Hover; } }
            public override D.Color MenuItemSelected { get { return Hover; } }
            public override D.Color SeparatorDark { get { return Edge; } }
            public override D.Color SeparatorLight { get { return Back; } }
            public override D.Color CheckBackground { get { return Hover; } }
            public override D.Color CheckSelectedBackground { get { return Hover; } }
        }

        static WF.NotifyIcon icon;
        static WF.ToolStripMenuItem gpuLine, netLine, sessionLine, toggle;
        static SynchronizationContext ui;
        static bool working, internet = true, hotkeyOn;
        static string gpuText = "–";
        static DateTime lastLook;

        public static int Run()
        {
            return Job.Own(stop =>
            {
                WF.Application.EnableVisualStyles();
                var menu = new WF.ContextMenuStrip { Renderer = new WF.ToolStripProfessionalRenderer(new Dark()), ShowImageMargin = false, Font = new D.Font("Segoe UI", 9.5f) };
                ui = new WF.WindowsFormsSynchronizationContext();
                SynchronizationContext.SetSynchronizationContext(ui);

                var open = Item(menu, "Ouvrir IXIHUB", OpenApp);
                open.Font = new D.Font(menu.Font, D.FontStyle.Bold);
                menu.Items.Add(new WF.ToolStripSeparator());
                gpuLine = Info(menu); netLine = Info(menu); sessionLine = Info(menu);
                menu.Items.Add(new WF.ToolStripSeparator());
                toggle = Item(menu, "Démarrer la session de jeu", ToggleSession);
                menu.Items.Add(new WF.ToolStripSeparator());
                Item(menu, "Retirer l'icône", () => { Job.Forget(); WF.Application.ExitThread(); });
                menu.Opening += (s, e) => Refresh(true);

                using (var logo = Assembly.GetExecutingAssembly().GetManifestResourceStream("IXIHUB.ico"))
                    icon = new WF.NotifyIcon { Icon = new D.Icon(logo, WF.SystemInformation.SmallIconSize), ContextMenuStrip = menu, Text = "IXIHUB", Visible = true };
                icon.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) OpenApp(); };
                icon.MouseMove += (s, e) => Refresh(false);

                var keys = new Receiver { Pressed = ToggleSession };
                if (Prefs.Hotkey)
                {
                    hotkeyOn = RegisterHotKey(keys.Handle, HotkeyId, 0x0001 | 0x0002 | 0x4000, (uint)'J');      // Alt + Ctrl, sans répétition
                    Prefs.SetInt("RaccourciPris", hotkeyOn ? 0 : 1);
                    if (hotkeyOn) toggle.ShortcutKeyDisplayString = "Ctrl+Alt+J";
                }

                var timer = new WF.Timer { Interval = 10000 };
                timer.Tick += (s, e) => Refresh(false);
                timer.Start();
                Refresh(true);
                int ticks = 0;
                var trim = new WF.Timer { Interval = 5000 };
                trim.Tick += (s, e) => { trim.Interval = 300000; if (ticks++ < 1000) Trim(); };
                trim.Start();

                // Arrêt demandé par l'appli (interrupteur coupé ou mise à jour).
                ThreadPool.RegisterWaitForSingleObject(stop, (o, t) => ui.Post(_ => WF.Application.ExitThread(), null), null, -1, true);
                WF.Application.Run();

                timer.Stop();
                if (hotkeyOn) UnregisterHotKey(keys.Handle, HotkeyId);
                keys.DestroyHandle();
                icon.Visible = false;
                icon.Dispose();
                return 0;
            });
        }

        static WF.ToolStripMenuItem Item(WF.ContextMenuStrip menu, string text, Action click)
        {
            var i = new WF.ToolStripMenuItem(text) { ForeColor = D.Color.FromArgb(244, 245, 242) };
            i.Click += (s, e) => click();
            menu.Items.Add(i);
            return i;
        }

        static WF.ToolStripMenuItem Info(WF.ContextMenuStrip menu)
        {
            var i = new WF.ToolStripMenuItem("–") { Enabled = false };
            menu.Items.Add(i);
            return i;
        }

        // Les mesures se font hors du fil de l'icône ; au plus une fois toutes les 3 secondes.
        static void Refresh(bool now)
        {
            if (!now && (DateTime.Now - lastLook).TotalSeconds < 3) { Show(); return; }
            lastLook = DateTime.Now;
            Show();
            Task.Run(() =>
            {
                var g = Gpu.Read();
                string t = g == null ? null : g.Temperature + " °C";
                bool net = Online();
                ui.Post(_ => { gpuText = t; internet = net; Show(); }, null);
            });
        }

        static bool Online()
        {
            if (NetWatch.Watching()) return NetWatch.Ongoing() == null;      // la surveillance sait déjà
            if (!NetworkInterface.GetIsNetworkAvailable()) return false;
            foreach (var host in new[] { "1.1.1.1", "8.8.8.8" })
                try { using (var p = new Ping()) if (p.Send(host, 1200).Status == IPStatus.Success) return true; }
                catch (PingException) { }
                catch (InvalidOperationException) { }
            return false;
        }

        static void Show()
        {
            bool active = GameSession.Active;
            string session = working ? "Un instant..." : active ? (GameSession.Auto ? "en cours (auto)" : "en cours") : "arrêtée";
            gpuLine.Text = gpuText == null ? "Carte graphique : non lue" : "Carte graphique : " + gpuText;
            netLine.Text = "Internet : " + (internet ? "connecté" : "coupé");
            sessionLine.Text = "Session de jeu : " + session;
            toggle.Text = active ? "Terminer la session de jeu" : "Démarrer la session de jeu";
            toggle.Enabled = !working;
            string tip = "IXIHUB\n" + (gpuText == null ? "" : "GPU " + gpuText + " · ") + (internet ? "Internet OK" : "Internet coupé") + "\nSession " + (active ? "en cours" : "arrêtée");
            icon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        static void ToggleSession()
        {
            if (working) return;
            working = true;
            Show();
            bool starting = !GameSession.Active;
            System.Media.SystemSounds.Asterisk.Play();
            Task.Run(() =>
            {
                string text;
                try
                {
                    if (starting)
                    {
                        var r = GameSession.Start(false);
                        text = "Session démarrée. Bon jeu !" + (r.Closed.Count > 0 ? " Fermé : " + string.Join(", ", r.Closed) + "." : "") + (r.StillOpen.Count > 0 ? " Encore ouvert : " + string.Join(", ", r.StillOpen) + "." : "");
                    }
                    else
                    {
                        var failed = GameSession.Stop();
                        text = "Session terminée, tout est comme avant." + (failed.Count > 0 ? " À rouvrir toi-même : " + string.Join(", ", failed) + "." : "");
                    }
                }
                catch (Exception e) { text = "La session n'a pas pu changer : " + e.Message; }
                ui.Post(_ =>
                {
                    working = false;
                    Show();
                    icon.ShowBalloonTip(4000, starting ? "Session de jeu" : "Fin de la session", text, WF.ToolTipIcon.None);
                }, null);
            });
        }

        // Ramène la fenêtre si IXIHUB est déjà ouvert, sinon l'ouvre.
        static void OpenApp()
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            int me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                using (p)
                {
                    if (p.Id == me || p.MainWindowHandle == IntPtr.Zero) continue;
                    if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9);
                    SetForegroundWindow(p.MainWindowHandle);
                    return;
                }
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }); }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
