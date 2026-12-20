// Overlay Discord : fenêtre transparente, toujours au-dessus, que la souris traverse.
// Elle affiche StreamKit, l'outil officiel de Discord : IXIHUB ne lit jamais le compte Discord.
// Ce fichier est le seul à utiliser WebView2 ; il n'est chargé que par le processus « --overlay ».
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using D = System.Drawing;
using WF = System.Windows.Forms;

namespace IXIHUB
{
    class OverlayWindow : WF.Form
    {
        const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8;
        const int ShowHideId = 0x4A4F, MoveId = 0x4A50, NextId = 0x4A51;       // Ctrl+Alt+O, Ctrl+Alt+P, Ctrl+Alt+S
        const string MoveText = "Glisse pour déplacer · Ctrl+Alt+P pour figer";
        static readonly D.Color Key = D.Color.FromArgb(1, 2, 3);       // couleur rendue invisible

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(D.Point p, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);

        readonly WebView2 voice = new WebView2(), chat = new WebView2();
        readonly WF.Label bar = new WF.Label();
        readonly WF.Timer tick = new WF.Timer { Interval = 1000 };
        readonly EventWaitHandle stop;
        CoreWebView2Environment env;
        OverlaySettings cfg;
        bool editing, hiddenByKey, ready, shown, force;
        DateTime demoUntil = DateTime.MinValue;
        uint lastPid; bool lastWasDiscord;
        D.Point editFrom;
        bool crashed;
        RegisteredWaitHandle stopWait, reloadWait;
        EventWaitHandle reload;

        public static int Run(EventWaitHandle stop)
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }      // net sur chaque écran
            WF.Application.EnableVisualStyles();
            // Si le moteur web plante, la fenêtre est recréée : 3 essais, puis un message clair.
            int failures = 0;
            while (true)
            {
                var since = DateTime.Now;
                var f = new OverlayWindow(stop);
                WF.Application.Run(f);
                if (!f.crashed) return 0;
                if (DateTime.Now - since > TimeSpan.FromMinutes(10)) failures = 0;
                if (++failures > 3)
                {
                    Prefs.SetText("OverlayErreur", "Le moteur web s'est arrêté plusieurs fois de suite : rallume l'overlay, ou redémarre le PC si ça continue.");
                    return 1;
                }
                if (stop.WaitOne(3000)) return 0;
            }
        }

        OverlayWindow(EventWaitHandle stop)
        {
            this.stop = stop;
            Text = "IXIHUB Overlay";
            FormBorderStyle = WF.FormBorderStyle.None;
            StartPosition = WF.FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Key;
            TransparencyKey = Key;
            Bounds = new D.Rectangle(-32000, -32000, 10, 10);       // placée dès que les réglages sont lus

            bar.Dock = WF.DockStyle.Bottom;
            bar.Visible = false;
            bar.BackColor = D.Color.FromArgb(32, 34, 32);
            bar.ForeColor = D.Color.FromArgb(244, 245, 242);
            bar.Font = new D.Font("Segoe UI", 9f, D.FontStyle.Bold);
            bar.TextAlign = D.ContentAlignment.MiddleCenter;
            bar.Text = MoveText;
            bar.Cursor = WF.Cursors.SizeAll;
            bar.MouseDown += (s, e) => { if (e.Button == WF.MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); } };

            foreach (var w in new[] { voice, chat })
            {
                w.DefaultBackgroundColor = D.Color.Transparent;
                w.Visible = false;
                Controls.Add(w);
            }
            Controls.Add(bar);
            tick.Tick += (s, e) => { UpdateVisibility(); Watch(); };
        }

        protected override WF.CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                return p;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RegisterHotKey(Handle, ShowHideId, 0x0001 | 0x0002 | 0x4000, (uint)'O');
            Prefs.SetInt("OverlayRaccourciPris", RegisterHotKey(Handle, MoveId, 0x0001 | 0x0002 | 0x4000, (uint)'P') ? 0 : 1);
            Prefs.SetInt("OverlayRaccourciSalonPris", RegisterHotKey(Handle, NextId, 0x0001 | 0x0002 | 0x4000, (uint)'S') ? 0 : 1);
            Prefs.SetText(Present.Pref, "");
            var ui = SynchronizationContext.Current;
            stopWait = ThreadPool.RegisterWaitForSingleObject(stop, (o, t) => ui.Post(_ => Close(), null), null, -1, true);
            reload = new EventWaitHandle(false, EventResetMode.AutoReset, OverlaySettings.ReloadName);
            reloadWait = ThreadPool.RegisterWaitForSingleObject(reload, (o, t) => ui.Post(_ => Apply(), null), null, -1, false);
            try
            {
                Prefs.SetText("OverlayErreur", "");
                env = await CoreWebView2Environment.CreateAsync(null, OverlaySettings.DataDir, null);
                foreach (var w in new[] { voice, chat })
                {
                    await w.EnsureCoreWebView2Async(env);
                    Lock(w.CoreWebView2);
                    Recover(w);
                }
                ready = true;
            }
            catch (Exception ex)
            {
                Prefs.SetText("OverlayErreur", "Le moteur web d'Edge (WebView2) n'a pas pu démarrer : " + ex.GetBaseException().Message);
                Close();
                return;
            }
            Apply();
            tick.Start();
            var trim = new WF.Timer { Interval = 15000 };
            trim.Tick += (s, ev) => { trim.Interval = 300000; GC.Collect(); EmptyWorkingSet(GetCurrentProcess()); };
            trim.Start();
        }

        // Rien d'autre que StreamKit : pas de menus, pas de nouvelles fenêtres, pas d'autres sites.
        static void Lock(CoreWebView2 c)
        {
            var s = c.Settings;
            s.AreDefaultContextMenusEnabled = false;
            s.AreDevToolsEnabled = false;
            s.IsZoomControlEnabled = false;
            s.IsStatusBarEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = false;
            s.IsGeneralAutofillEnabled = false;
            s.IsPasswordAutosaveEnabled = false;
            c.NewWindowRequested += (o, e) => e.Handled = true;
            // Diagnostic : si le fichier « overlay-debug » existe, la structure de la page est notée pour la corriger.
            c.NavigationCompleted += async (o, e) =>
            {
                string flag = System.IO.Path.Combine(NetWatch.Dir, "overlay-debug");
                if (!System.IO.File.Exists(flag)) return;
                await System.Threading.Tasks.Task.Delay(4000);
                try
                {
                    string dom = await c.ExecuteScriptAsync("(function(){var out=[];var v=document.querySelector('.voice_container');if(!v)return 'pas de voix';out.push(v.outerHTML.replace(/src=\"[^\"]*\"/g,'src=..').slice(0,1500));" +
                        "var f=function(n,e){if(!e){out.push(n+': aucun');return;}var s=getComputedStyle(e),r=e.getBoundingClientRect();out.push(n+': display='+s.display+' pos='+s.position+' flexdir='+s.flexDirection+' float='+s.float+' margin='+s.margin+' transform='+s.transform+' top='+s.top+' left='+s.left+' w='+r.width+' h='+r.height+' x='+r.left+' y='+r.top+' anim='+s.animationName);};" +
                        "f('container',v);f('ul',v.querySelector('ul'));var lis=v.querySelectorAll('li');for(var i=0;i<Math.min(3,lis.length);i++){f('li'+i,lis[i]);f('img'+i,lis[i].querySelector('img'));f('user'+i,lis[i].querySelector('.voice_username'));}" +
                        "var rules=[];for(var i=0;i<document.styleSheets.length;i++){try{var rs=document.styleSheets[i].cssRules;for(var j=0;j<rs.length;j++){if(/Voice_/.test(rs[j].cssText))rules.push(rs[j].cssText);}}catch(e){}}out.push('REGLES: '+rules.join(' | ').slice(0,2500));return out.join('\\n');})()");
                    System.IO.File.AppendAllText(System.IO.Path.Combine(NetWatch.Dir, "overlay-dom.txt"), c.Source + "\n" + dom + "\n\n");
                }
                catch (Exception) { }
            };
            c.NavigationStarting += (o, e) =>
            {
                Uri u;
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out u)) { e.Cancel = true; return; }
                bool ok = u.Scheme == "data" || u.Scheme == "about" || (u.Scheme == "https" && u.Host == "streamkit.discord.com");
                if (!ok) e.Cancel = true;
            };
            c.PermissionRequested += (o, e) => e.State = CoreWebView2PermissionState.Deny;
        }

        protected override void WndProc(ref WF.Message m)
        {
            if (m.Msg == 0x0312)
            {
                int id = m.WParam.ToInt32();
                if (id == ShowHideId) { hiddenByKey = !hiddenByKey; UpdateVisibility(); }
                if (id == MoveId) SetEditing(!editing);
                if (id == NextId) NextChannel();
            }
            base.WndProc(ref m);
        }

        // Salon favori suivant ; son nom s'affiche deux secondes.
        WF.Timer nameTimer;
        void NextChannel()
        {
            if (cfg == null || editing) return;
            var next = Kept.NextChannel(cfg.Link);
            if (next == null) return;
            Prefs.SetText("OverlayLien", next.Value);
            hiddenByKey = false;
            Apply();
            bar.Text = "Salon : " + next.Name;
            bar.Visible = true;
            bar.BringToFront();
            if (nameTimer == null)
            {
                nameTimer = new WF.Timer { Interval = 2000 };
                nameTimer.Tick += (s, e) => { nameTimer.Stop(); bar.Text = MoveText; if (!editing) bar.Visible = false; };
            }
            nameTimer.Stop();
            nameTimer.Start();
        }

        void SetEditing(bool on)
        {
            if (cfg == null) return;
            editing = on;
            if (on) { editFrom = Location; hiddenByKey = false; }
            int ex = GetWindowLong(Handle, -20);
            SetWindowLong(Handle, -20, on ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT);
            bar.Visible = on;
            if (!on && Location != editFrom)      // pas bougé : la position choisie reste
            {
                cfg.Anchor = cfg.Align;
                cfg.AnchorWidth = Width;
                cfg.Corner = OverlaySettings.Custom;
                cfg.X = Left; cfg.Y = Top;
                cfg.SavePosition();
            }
            Apply();
        }

        // Relit les réglages (après un changement dans IXIHUB) et recharge si besoin.
        void Apply()
        {
            if (!ready) return;
            string before = cfg == null ? null : cfg.Link;
            cfg = OverlaySettings.Load();
            if (before != null && before != cfg.Link) Prefs.SetText(Present.Pref, "");       // autre salon, autres personnes
            demoUntil = cfg.DemoUntil;
            Place();
            string css = cfg.Css();
            bool demo = editing || DateTime.Now < demoUntil;
            Fill(voice, cfg.Voice, demo ? null : cfg.VoiceUrl(), demo ? cfg.DemoVoice() : null, css);
            Fill(chat, cfg.Chat, demo ? null : cfg.ChatUrl(), demo ? cfg.DemoChat() : null, css);
            force = true;       // les fenêtres web ont changé : tout réappliquer
            UpdateVisibility();
        }

        readonly System.Collections.Generic.Dictionary<WebView2, string> scripts = new System.Collections.Generic.Dictionary<WebView2, string>();
        readonly System.Collections.Generic.Dictionary<WebView2, string> loaded = new System.Collections.Generic.Dictionary<WebView2, string>();

        bool ShowingDemo { get { string v; return loaded.TryGetValue(voice, out v) && v.StartsWith("demo:") || loaded.TryGetValue(chat, out v) && v.StartsWith("demo:"); } }

        async void Fill(WebView2 w, bool wanted, string url, string demoHtml, string css)
        {
            string target = !wanted ? "" : demoHtml != null ? "demo:" + demoHtml.GetHashCode() : url ?? "";
            string key = target + "|" + css;
            string current;
            if (loaded.TryGetValue(w, out current) && current == key) return;
            loaded[w] = key;
            var c = w.CoreWebView2;
            string old;
            if (scripts.TryGetValue(w, out old)) { c.RemoveScriptToExecuteOnDocumentCreated(old); scripts.Remove(w); }
            if (target == "") { c.Navigate("about:blank"); return; }
            string js = "(function(){var s=document.createElement('style');s.id='ixihub';s.textContent=" + Js(css) + ";" +
                        "var add=function(){(document.head||document.documentElement).appendChild(s)};" +
                        "if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',add);else add();})();";
            scripts[w] = await c.AddScriptToExecuteOnDocumentCreatedAsync(js);
            if (demoHtml != null) c.NavigateToString(demoHtml); else c.Navigate(url);
        }

        static string Js(string s) { return "'" + s.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", " ") + "'"; }

        // Taille et place : en pixels réels de l'écran choisi.
        void Place()
        {
            if (cfg == null) return;
            var screen = cfg.ScreenBounds();
            double dpi = Dpi(screen);
            double k = cfg.Scale / 100.0 * dpi;
            int wv = (int)(cfg.VoiceWidth * k), wc = (int)(OverlaySettings.BaseWidth * k);
            int w = Math.Max(cfg.Voice ? wv : 0, cfg.Chat ? wc : 0);
            if (w == 0) w = wc;
            int hv = cfg.Voice ? (int)(cfg.VoiceHeight * k) : 0;
            int hc = cfg.Chat ? (int)(OverlaySettings.ChatHeight * k) : 0;
            int xc = cfg.Align == 1 ? (w - wc) / 2 : cfg.Align == 2 ? w - wc : 0;     // le chat suit le côté choisi
            // La barre de déplacement se pose par-dessus le bas, souvent vide : la taille ne change jamais.
            int h = Math.Max(hv + hc, (int)(60 * dpi));
            var at = cfg.Corner == OverlaySettings.Custom ? new D.Point(cfg.CustomX(w), cfg.Y) : cfg.CornerPoint(screen, w, h, (int)(16 * dpi));
            if (cfg.Corner == OverlaySettings.Custom && !OnSomeScreen(new D.Rectangle(at, new D.Size(w, h)))) at = cfg.CornerPoint(screen, w, h, (int)(16 * dpi));
            bool resized = Width != w || Height != h;
            // La fenêtre d'abord, puis les zones web : jamais une zone web plus grande que sa fenêtre.
            Bounds = new D.Rectangle(at, new D.Size(w, h));
            bar.Height = (int)(28 * dpi);
            voice.SetBounds(0, 0, w, hv);
            chat.SetBounds(xc, hv, wc, hc);
            bar.BringToFront();
            foreach (var v in new[] { voice, chat }) if (v.CoreWebView2 != null) v.ZoomFactor = cfg.Scale / 100.0;
            // Après un changement de taille, le moteur web laisse du noir dans la partie agrandie : on le force à tout redessiner.
            if (resized) foreach (var v in new[] { voice, chat }) if (v.Visible) { v.Visible = false; v.Visible = true; }
            Invalidate(true);
        }

        static bool OnSomeScreen(D.Rectangle r)
        {
            foreach (var s in WF.Screen.AllScreens) if (s.Bounds.IntersectsWith(r)) return true;
            return false;
        }

        static double Dpi(D.Rectangle screen)
        {
            try
            {
                uint x, y;
                var mon = MonitorFromPoint(new D.Point(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2), 2);
                if (GetDpiForMonitor(mon, 0, out x, out y) == 0 && x > 0) return x / 96.0;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return 1;
        }

        void UpdateVisibility()
        {
            if (cfg == null) return;
            bool demo = editing || DateTime.Now < demoUntil;
            if (!demo && ShowingDemo) { Apply(); return; }     // fin de l'aperçu
            bool want = !hiddenByKey && (editing || demo || (cfg.HasLink && (cfg.When == 0 || GameSession.Active) && !(cfg.HideOnDiscord && DiscordInFront())));
            if (want == shown && !force) return;
            shown = want;
            force = false;
            foreach (var w in new[] { voice, chat })
            {
                w.Visible = want && (w == voice ? cfg.Voice : cfg.Chat);
                if (w.CoreWebView2 != null)
                    try { w.CoreWebView2.MemoryUsageTargetLevel = want ? CoreWebView2MemoryUsageTargetLevel.Normal : CoreWebView2MemoryUsageTargetLevel.Low; }
                    catch (NotImplementedException) { }
            }
            if (want) { if (!Visible) Show(); } else Hide();
        }

        // ----- Reprise automatique -----

        readonly System.Collections.Generic.Dictionary<WebView2, DateTime> retryAt = new System.Collections.Generic.Dictionary<WebView2, DateTime>();
        readonly System.Collections.Generic.Dictionary<WebView2, int> retries = new System.Collections.Generic.Dictionary<WebView2, int>();

        void Recover(WebView2 w)
        {
            w.CoreWebView2.NavigationCompleted += (o, e) =>
            {
                if (e.IsSuccess) { retryAt.Remove(w); retries.Remove(w); return; }
                if (e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;       // remplacée par une autre page
                int n;
                retries.TryGetValue(w, out n);
                retries[w] = n + 1;
                retryAt[w] = DateTime.Now.AddSeconds(Math.Min(60, 5 * (n + 1)));
            };
            w.CoreWebView2.ProcessFailed += (o, e) =>
            {
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                {
                    if (crashed) return;
                    crashed = true;
                    BeginInvoke((Action)Close);
                }
                else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) retryAt[w] = DateTime.Now.AddSeconds(2);
            };
        }

        void Again(WebView2 w)
        {
            string key;
            if (w.CoreWebView2 != null && loaded.TryGetValue(w, out key) && key.StartsWith("https:")) w.CoreWebView2.Navigate(key.Substring(0, key.IndexOf('|')));
        }

        // '' : rien à signaler. « absent » : pas de salon affiché. « change » : la page n'a plus la forme attendue.
        const string Check = "(function(){var v=document.querySelector('.voice_container');if(!v)return document.querySelector('[class*=Voice_]')?'change':'absent';" +
            "var u=v.querySelector('ul.voice_states');if(!u)return 'change';var l=u.querySelector('li');if(!l)return '';" +
            "return l.matches('.voice_state[data-userid]')&&l.querySelector('.voice_avatar')?'':'change';})()";

        int seconds, absentChecks;
        bool? discordOpen;
        string notice = "";

        void Say(string text) { if (text != notice) { notice = text; Prefs.SetText("OverlayAvis", text); } }

        const string WhoScript = "(function(){return Array.prototype.map.call(document.querySelectorAll('li.voice_state[data-userid]'),function(l){var n=l.querySelector('.voice_username');return l.getAttribute('data-userid')+'|'+(n?n.textContent:'').replace(/[\\r\\n|]/g,' ').slice(0,40);}).join('\\n');})()";

        // Note qui est là, pour que la page d'IXIHUB propose leur photo et leur pseudo.
        async void Who()
        {
            if (cfg == null || !cfg.Voice || !shown || ShowingDemo || voice.CoreWebView2 == null) return;
            string link = cfg.Link, json;
            try { json = await voice.CoreWebView2.ExecuteScriptAsync(WhoScript); }
            catch (Exception) { return; }       // page en train de se recharger
            if (crashed || IsDisposed || ShowingDemo || cfg.Link != link || string.IsNullOrEmpty(json) || json == "null") return;
            string now = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<string>(json), before = Prefs.Text(Present.Pref) ?? "";
            if (string.IsNullOrEmpty(now)) return;
            string all = Present.Merge(before, now);
            if (all != before) Prefs.SetText(Present.Pref, all);
        }

        async void Watch()
        {
            if (!ready || crashed || cfg == null) return;
            foreach (var w in new[] { voice, chat })
            {
                DateTime at;
                if (retryAt.TryGetValue(w, out at) && DateTime.Now >= at) { retryAt.Remove(w); Again(w); }
            }
            if (++seconds % 5 == 0) Who();
            if (seconds % 15 != 0) return;
            if (!cfg.HasLink || ShowingDemo) { absentChecks = 0; Say(""); return; }
            bool open = DiscordRunning();
            // Discord vient d'être ouvert : il lui faut un moment avant de répondre à StreamKit.
            if (open && discordOpen == false) { retryAt[voice] = retryAt[chat] = DateTime.Now.AddSeconds(20); absentChecks = 0; }
            discordOpen = open;
            if (!open) { Say("En marche, mais Discord est fermé : l'overlay reviendra tout seul quand tu l'ouvriras."); return; }
            if (retries.ContainsKey(voice) || retries.ContainsKey(chat)) { Say("StreamKit, l'outil de Discord, ne répond pas : IXIHUB réessaie tout seul. Vérifie ta connexion."); return; }
            if (!cfg.Voice || cfg.VoiceUrl() == null) { Say(""); return; }
            string state;
            try { state = (await voice.CoreWebView2.ExecuteScriptAsync(Check) ?? "").Trim('"'); }
            catch (Exception) { return; }       // page ou moteur en train de redémarrer : on revérifie dans 15 s
            if (crashed || IsDisposed || ShowingDemo) return;
            if (state == "change") { absentChecks = 0; Say("Discord a modifié la page de StreamKit : l'affichage peut être abîmé. Regarde si une mise à jour d'IXIHUB existe."); return; }
            if (state != "absent") { absentChecks = 0; Say(""); return; }
            absentChecks++;
            // Deux essais seulement (1 min, 5 min) : recharger sans fin pourrait redemander l'autorisation en boucle.
            if (absentChecks == 4 || absentChecks == 20) Again(voice);
            if (absentChecks >= 4) Say("StreamKit n'affiche pas ton salon : regarde si Discord te demande de l'autoriser, et vérifie le lien du salon.");
        }

        static bool DiscordRunning()
        {
            foreach (var name in new[] { "Discord", "DiscordPTB", "DiscordCanary" })
            {
                var all = Process.GetProcessesByName(name);
                foreach (var p in all) p.Dispose();
                if (all.Length > 0) return true;
            }
            return false;
        }

        bool DiscordInFront()
        {
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            if (pid == lastPid) return lastWasDiscord;
            lastPid = pid;
            try { using (var p = Process.GetProcessById((int)pid)) lastWasDiscord = p.ProcessName.StartsWith("Discord", StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { lastWasDiscord = false; }
            catch (InvalidOperationException) { lastWasDiscord = false; }
            return lastWasDiscord;
        }

        protected override void OnFormClosed(WF.FormClosedEventArgs e)
        {
            tick.Stop();
            if (stopWait != null) stopWait.Unregister(null);
            if (reloadWait != null) reloadWait.Unregister(null);
            if (reload != null) reload.Dispose();
            Prefs.SetText("OverlayAvis", "");
            Prefs.SetText(Present.Pref, "");
            if (nameTimer != null) nameTimer.Dispose();
            UnregisterHotKey(Handle, NextId);
            UnregisterHotKey(Handle, ShowHideId);
            UnregisterHotKey(Handle, MoveId);
            voice.Dispose(); chat.Dispose();
            base.OnFormClosed(e);
        }
    }
}
