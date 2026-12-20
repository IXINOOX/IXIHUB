// Fonds d'écran : rendu d'un fond, puis affichage entre le papier peint de Windows et les icônes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace IXIHUB.Fonds
{
    struct Frame
    {
        public double Dt; public float Mx, My; public float Px, Py;
        public float Hx, Hy, Stir, Near;    // la souris : position (0..1), remous quand elle bouge, présence sur cet écran
        public double T;
    }

    // Un fond d'écran chargé dans un contexte OpenGL donné
    class Scene : IDisposable
    {
        public readonly Wallpaper W;
        readonly int prog; readonly MediaSource media; readonly bool audio, dance; readonly Target target;
        readonly Dictionary<string, int> loc = new Dictionary<string, int>();
        double time; int frame; public bool UsesAudio { get { return audio; } }
        // Danse sur la musique : pour les fonds qui n'écoutent pas déjà le son eux-mêmes.
        public bool Dance { get { return dance; } }
        const double Wrap = 7200; // au-delà, la précision des flottants se dégrade

        const string Head = "#version 330\nout vec4 _o;\nuniform vec3 iResolution;uniform float iTime;uniform float iTimeDelta;uniform int iFrame;uniform vec4 iMouse;uniform vec4 iDate;" +
            "uniform vec2 iParallax;uniform float iAudio;uniform float iSpectrum[64];uniform sampler2D iChannel0;uniform sampler2D iChannel1;uniform sampler2D iChannel2;uniform sampler2D iChannel3;\n";
        const string Tail = "\nvoid main(){vec4 c=vec4(0.,0.,0.,1.);mainImage(c,gl_FragCoord.xy);_o=vec4(clamp(c.rgb,0.,1.),1.);}\n";
        const string MediaFrag = PhotoMotion.Shader;

        public double Time { get { return time; } }

        public Scene(Wallpaper w, double start, Size screen = default(Size))
        {
            W = w; time = start; target = new Target(w.Kind == Kind.Shader);
            string src;
            if (w.Kind == Kind.Shader)
            {
                using (StreamReader r = new StreamReader(w.Open(), Encoding.UTF8)) src = r.ReadToEnd();
                if (src.IndexOf("mainImage") < 0) throw new Exception("Ce fichier ne contient pas de fonction mainImage (format Shadertoy).");
                audio = src.Contains("iSpectrum") || src.Contains("iAudio");
            }
            else { src = MediaFrag; media = MediaSource.Open(w, screen); }
            prog = GL.Program(Head + "#line 1\n" + src + Tail);
            dance = !audio && Wallpaper.Music;
            if (audio || dance) Audio.Acquire();
        }
        int L(string n) { int v; if (!loc.TryGetValue(n, out v)) { v = GL.GetUniformLocation(prog, n); loc[n] = v; } return v; }

        // Fondu appliqué autour du retour à zéro du temps
        public float Fade
        {
            get { return media != null && W.Photo == null ? 1f : (float)Math.Min(1, Math.Min(frame < 3 ? 1 : time + .0, Wrap - time)); }
        }
        public Target Render(int w, int h, Frame f)
        {
            double dt = f.Dt * Wallpaper.Speed;
            time += dt; frame++;
            if (time > Wrap) time -= Wrap;
            if (media != null) media.Advance(dt);
            target.Bind(w, h);
            GL.UseProgram(prog);
            GL.Uniform3f(L("iResolution"), w, h, 1);
            GL.Uniform1f(L("iTime"), (float)time); GL.Uniform1f(L("iTimeDelta"), (float)dt); GL.Uniform1i(L("iFrame"), frame);
            GL.Uniform4f(L("iMouse"), f.Mx * w, f.My * h, 0, 0); GL.Uniform2f(L("iParallax"), f.Px, f.Py);
            DateTime n = DateTime.Now; GL.Uniform4f(L("iDate"), n.Year, n.Month - 1, n.Day, (float)n.TimeOfDay.TotalSeconds);
            if (audio) { GL.Uniform1fv(L("iSpectrum"), 64, Audio.Bands); GL.Uniform1f(L("iAudio"), Audio.Level); }
            for (int i = 0; i < 4; i++)
            {
                GL.ActiveTexture(0x84C0 + i);
                GL.glBindTexture(0x0DE1, media == null ? 0 : i == 0 ? media.Tex0 : i == 1 ? media.Tex1 : 0);
                GL.Uniform1i(L("iChannel" + i), i);
            }
            GL.ActiveTexture(0x84C0);
            if (media != null)
            {
                GL.Uniform4f(L("uTex"), media.W, media.H, 0, 0);
                GL.Uniform2f(L("uMode"), media.Nv12 ? (media.Bt601 ? 2 : 1) : 0, W.Kind == Kind.Image ? 1 : 0);
                if (W.Photo != null) { PhotoMotion p = W.Photo; GL.Uniform4f(L("uA"), p.A[0], p.A[1], p.A[2], p.A[3]); GL.Uniform4f(L("uB"), p.B[0], p.B[1], p.B[2], p.B[3]); GL.Uniform4f(L("uC"), p.Glow, p.Particles, p.Amount, 1); }
                GL.Uniform4f(L("uHand"), f.Hx, f.Hy, f.Stir, f.Near); GL.Uniform1f(L("uBeat"), dance ? Audio.Beat : 0);
            }
            GL.glDrawArrays(4, 0, 3);
            return target;
        }
        public void Dispose()
        {
            if (audio || dance) Audio.Release();
            if (media != null) media.Dispose();
            target.Dispose(); GL.DeleteProgram(prog);
        }
    }

    // Passe finale : teinte, luminosité, fondu, tramage contre les dégradés en escalier
    class Post
    {
        readonly int p, uT, uB, uH, uF, uY, uR, uT2, uX, uM, uK;
        public Post()
        {
            p = GL.Program("#version 330\nout vec4 o;uniform sampler2D t;uniform sampler2D t2;uniform float x;uniform float b;uniform float h;uniform float f;uniform float y;uniform vec2 r;uniform vec4 m;uniform float k;\n" +
                "void main(){ vec2 uv=gl_FragCoord.xy/r; float s=1.;\n" +
                // La souris remue l'image comme de l'eau : des cercles qui partent d'elle.
                "if(m.z>.002){ vec2 d=(gl_FragCoord.xy-m.xy)/r.y; float l=length(d),e=m.z*exp(-l*8.),w=l*80.-k*7.; uv+=d/(l+1e-4)*sin(w)*.006*e*vec2(r.y/r.x,1.); s+=.10*e*cos(w); }\n" +
                // Sur un coup de basse : l'image s'approche un peu et s'éclaire.
                "if(m.w>0.){ uv=(uv-.5)/(1.+.012*m.w)+.5; s*=1.+.08*m.w; }\n" +
                "if(y>.5) uv.y=1.-uv.y; vec3 c=texture(t,uv).rgb; if(x<1.) c=mix(texture(t2,uv).rgb,c,x); c*=s;\n" +
                "if(h!=0.){ vec3 k=vec3(.57735); float s=sin(h),q=cos(h); c=c*q+cross(k,c)*s+k*dot(k,c)*(1.-q); }\n" +
                "float n=fract(52.9829189*fract(dot(gl_FragCoord.xy,vec2(.06711056,.00583715))));\n" +
                "o=vec4(max(c,0.)*b*f+(n-.5)/255.,1.); }");
            uT = GL.GetUniformLocation(p, "t"); uB = GL.GetUniformLocation(p, "b"); uH = GL.GetUniformLocation(p, "h");
            uF = GL.GetUniformLocation(p, "f"); uY = GL.GetUniformLocation(p, "y"); uR = GL.GetUniformLocation(p, "r");
            uT2 = GL.GetUniformLocation(p, "t2"); uX = GL.GetUniformLocation(p, "x"); uM = GL.GetUniformLocation(p, "m"); uK = GL.GetUniformLocation(p, "k");
        }
        // prev : l'ancien fond, mélangé au nouveau pendant le passage de l'un à l'autre (mix de 0 à 1).
        public void Draw(Target src, Target prev, float mix, int fbo, int w, int h, float fade, bool flip, Frame fr, float beat)
        {
            GL.BindFramebuffer(0x8D40, fbo); GL.glViewport(0, 0, w, h);
            GL.UseProgram(p);
            GL.ActiveTexture(0x84C1); GL.glBindTexture(0x0DE1, prev != null ? prev.Tex : src.Tex);
            GL.ActiveTexture(0x84C0); GL.glBindTexture(0x0DE1, src.Tex);
            GL.Uniform1i(uT, 0); GL.Uniform1i(uT2, 1); GL.Uniform1f(uX, prev != null ? mix : 1); GL.Uniform1f(uB, Wallpaper.Bright); GL.Uniform1f(uH, 0);
            GL.Uniform4f(uM, fr.Hx * w, (flip ? 1 - fr.Hy : fr.Hy) * h, fr.Stir, beat); GL.Uniform1f(uK, (float)(fr.T % 1000));
            GL.Uniform1f(uF, fade); GL.Uniform1f(uY, flip ? 1 : 0); GL.Uniform2f(uR, w, h);
            GL.glDrawArrays(4, 0, 3);
        }
    }

    static class Win
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        const string U = "user32.dll";
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string t);
        [DllImport(U)] public static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int f, int ms, out IntPtr r);
        [DllImport(U)] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport(U)] public static extern IntPtr SetParent(IntPtr h, IntPtr p);
        [DllImport(U)] public static extern IntPtr GetAncestor(IntPtr h, int f);
        [DllImport(U)] public static extern IntPtr GetWindow(IntPtr h, int c);
        [DllImport(U)] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, int f);
        [DllImport(U)] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport(U)] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport(U)] public static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte a, int f);
        [DllImport(U)] public static extern int MapWindowPoints(IntPtr a, IntPtr b, ref POINT p, int n);
        [DllImport(U)] public static extern bool IsWindow(IntPtr h);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);
        [DllImport(U)] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport(U)] public static extern bool IsIconic(IntPtr h);
        [DllImport(U)] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport(U)] public static extern bool GetCursorPos(out POINT p);
        [DllImport(U)] public static extern IntPtr GetDC(IntPtr h);
        [DllImport(U)] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport(U)] public static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr rgn, int f);
        [DllImport(U, CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int s);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport(U)] public static extern IntPtr GetForegroundWindow();
        [DllImport(U)] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v);
        // Vraies tailles en pixels, même avec deux écrans réglés différemment.
        public static void RealPixels() { try { SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { } }
        [DllImport("winmm.dll")] public static extern int timeBeginPeriod(int ms);
        public const int EX = -20, STYLE = -16;
    }

    class SurfaceWindow : NativeWindow
    {
        public SurfaceWindow(Rectangle r, bool layered, IntPtr parent = default(IntPtr))
        {
            CreateParams cp = new CreateParams();
            cp.Caption = "IXIHUB.Fond"; cp.ClassStyle = layered ? 0 : 0x20; // CS_OWNDC est interdit sur une fenêtre layered
            cp.Style = unchecked((int)0x80000000) | 0x04000000 | 0x02000000; // popup, clipsiblings, clipchildren
            cp.ExStyle = 0x08000000 | 0x80 | (layered ? 0x80000 : 0);
            cp.X = r.X; cp.Y = r.Y; cp.Width = r.Width; cp.Height = r.Height;
            if (parent != IntPtr.Zero) { cp.Parent = parent; cp.Style = 0x40000000 | 0x04000000; }
            CreateHandle(cp);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; }   // WM_ERASEBKGND
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; } // WM_NCHITTEST : transparent
            base.WndProc(ref m);
        }
    }

    // Dessine un fond sur un écran, dans son propre thread
    class ScreenRenderer
    {
        public readonly string Device; public readonly Rectangle Bounds; public readonly SurfaceWindow Window;
        public volatile bool Covered; volatile bool stop, changed; Wallpaper pending; readonly Thread th;
        public static volatile int Fps = 60; public static volatile bool AutoScale = true; volatile int scale = 100; public int Scale { get { return scale; } }
        public static string LastError; public long Frames; public static double Sleepy = 20;

        public ScreenRenderer(string dev, Rectangle b, SurfaceWindow w, Wallpaper wp)
        {
            Device = dev; Bounds = b; Window = w; pending = wp; changed = true;
            th = new Thread(Run); th.IsBackground = true; th.SetApartmentState(ApartmentState.MTA); th.Name = "rendu " + dev;
            th.Priority = ThreadPriority.AboveNormal;
            handle = w.Handle; th.Start();
        }
        readonly IntPtr handle;
        public void Show(Wallpaper w) { pending = w; changed = true; }
        public void Stop() { stop = true; th.Join(3000); }

        void Run()
        {
            Win.RealPixels();
            IntPtr dc = Win.GetDC(handle), rc = IntPtr.Zero; Scene scene = null, prev = null;
            try
            {
                rc = GL.CreateContext(dc); Post post = new Post();
                Stopwatch sw = Stopwatch.StartNew(); double last = 0, next = 0; float px = 0, py = 0, fade = 0; double since = 0, hidden = 0, resume = 20; bool asleep = false; long counted = 0;
                float cross = 1, stir = 0, near = 0; int lx = int.MinValue, ly = 0;
                while (!stop)
                {
                    if (!Covered) hidden = 0;
                    if (changed || (asleep && !Covered))
                    {
                        bool waking = asleep && !changed; asleep = false; changed = false; Wallpaper w = pending;
                        if (scene == null || scene.W != w)
                        {
                            Scene old = scene; bool made = false;
                            try { scene = new Scene(w, waking ? resume : 20, Bounds.Size); made = true; }
                            catch (Exception e) { LastError = w.Title + " : " + e.Message; scene = old; }
                            if (made)
                            {
                                // Un fond en remplace un autre : on passe de l'un à l'autre en douceur.
                                if (old != null) { if (prev != null) prev.Dispose(); prev = old; cross = 0; fade = 1; }
                                else fade = waking ? 1 : 0;
                            }
                            scale = 100; since = sw.Elapsed.TotalSeconds; counted = Frames;
                            GC.Collect();
                        }
                        last = sw.Elapsed.TotalSeconds;
                    }
                    // Caché depuis un moment (un jeu, par exemple) : toute la mémoire du fond est rendue.
                    if (scene != null && Covered && fade >= 1)
                    {
                        if (hidden == 0) hidden = sw.Elapsed.TotalSeconds;
                        else if (sw.Elapsed.TotalSeconds - hidden > Sleepy) { resume = scene.Time; scene.Dispose(); scene = null; if (prev != null) { prev.Dispose(); prev = null; } cross = 1; asleep = true; GL.glFinish(); GC.Collect(); Win.SetProcessWorkingSetSize(Win.GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1)); }
                    }
                    if (scene == null || (Covered && fade >= 1)) { Thread.Sleep(60); last = next = since = sw.Elapsed.TotalSeconds; counted = Frames; continue; }
                    double now = sw.Elapsed.TotalSeconds; Frame f = new Frame(); f.Dt = Math.Min(.1, now - last); last = now;
                    Win.POINT c; Win.GetCursorPos(out c);
                    float mx = (c.X - Bounds.X) / (float)Bounds.Width, my = 1 - (c.Y - Bounds.Y) / (float)Bounds.Height;
                    mx = Math.Max(0, Math.Min(1, mx)); my = Math.Max(0, Math.Min(1, my));
                    float k = 1 - (float)Math.Exp(-f.Dt * 3.5);
                    px += (mx * 2 - 1 - px) * k; py += (my * 2 - 1 - py) * k;
                    f.Mx = mx; f.My = my; f.Px = px; f.Py = py;
                    // La souris : des remous quand elle bouge sur cet écran, qui se calment ensuite.
                    bool inside = Wallpaper.Mouse && c.X >= Bounds.Left && c.X < Bounds.Right && c.Y >= Bounds.Top && c.Y < Bounds.Bottom;
                    if (lx == int.MinValue) { lx = c.X; ly = c.Y; }
                    float moved = (float)(Math.Sqrt((double)(c.X - lx) * (c.X - lx) + (double)(c.Y - ly) * (c.Y - ly)) / Bounds.Height / Math.Max(.001, f.Dt));
                    lx = c.X; ly = c.Y;
                    float want = inside ? Math.Min(1, moved / 1.2f) : 0;
                    stir = want > stir ? stir + (want - stir) * Math.Min(1, (float)f.Dt * 8) : stir * (float)Math.Exp(-f.Dt * 1.3);
                    near += ((inside ? 1 : 0) - near) * Math.Min(1, (float)f.Dt * 3);
                    f.Hx = mx; f.Hy = my; f.Stir = stir < .002f ? 0 : stir; f.Near = near; f.T = now;
                    int s = scene.W.Kind == Kind.Shader ? scale : 100, w2 = Math.Max(1, Bounds.Width * s / 100), h2 = Math.Max(1, Bounds.Height * s / 100);
                    Target t = scene.Render(w2, h2, f), pt = null;
                    if (prev != null)
                    {
                        int ps = prev.W.Kind == Kind.Shader ? scale : 100;
                        pt = prev.Render(Math.Max(1, Bounds.Width * ps / 100), Math.Max(1, Bounds.Height * ps / 100), f);
                        cross = Math.Min(1, cross + (float)f.Dt * .7f);
                    }
                    fade = Math.Min(1, fade + (float)f.Dt * 1.6f);
                    post.Draw(t, pt, cross * cross * (3 - 2 * cross), 0, Bounds.Width, Bounds.Height, fade * fade * (3 - 2 * fade) * scene.Fade, false, f, scene.Dance ? Audio.Beat : 0);
                    if (prev != null && cross >= 1) { prev.Dispose(); prev = null; GC.Collect(); }
                    if (!GL.SwapBuffers(dc) && !Win.IsWindow(handle)) break;
                    Frames++;
                    // Carte graphique trop lente : définition réduite par paliers, pour rester fluide. Les photos restent en pleine définition.
                    if (now - since > 2)
                    {
                        if (AutoScale && scale > 50 && (Frames - counted) / (now - since) < Fps * .8) scale -= 15;
                        since = now; counted = Frames;
                    }
                    next += 1.0 / Fps; double left = next - sw.Elapsed.TotalSeconds;
                    if (left < -.1) next = sw.Elapsed.TotalSeconds;
                    else if (left > 0)
                    {
                        if (left > .002) Thread.Sleep((int)((left - .001) * 1000));
                        while (sw.Elapsed.TotalSeconds < next) Thread.SpinWait(40);
                    }
                }
            }
            catch (Exception e) { LastError = e.Message; }
            finally
            {
                try { if (scene != null) scene.Dispose(); if (prev != null) prev.Dispose(); } catch { }
                GL.wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
                if (rc != IntPtr.Zero) GL.wglDeleteContext(rc);
                Win.ReleaseDC(handle, dc);
            }
        }
    }

    // Place les surfaces entre le papier peint de Windows et les icônes du bureau
    class DesktopHost
    {
        Control ui; Thread th; readonly List<ScreenRenderer> list = new List<ScreenRenderer>();
        Dictionary<string, Wallpaper> want = new Dictionary<string, Wallpaper>();
        IntPtr progman, host, defview; bool raised; public volatile bool PauseCovered = true, PauseInGame = true, PauseOnBattery = true, Locked;

        public DesktopHost()
        {
            ManualResetEvent ready = new ManualResetEvent(false);
            th = new Thread(delegate()
            {
                Win.RealPixels();
                ui = new Control(); ui.CreateControl(); IntPtr force = ui.Handle;
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 400; t.Tick += delegate { Tick(); }; t.Start();
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { Rebuild(); };
                Microsoft.Win32.SystemEvents.SessionSwitch += delegate(object o, Microsoft.Win32.SessionSwitchEventArgs e)
                {
                    if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) Locked = true;
                    if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) Locked = false;
                };
                ready.Set(); Application.Run();
            });
            th.IsBackground = true; th.SetApartmentState(ApartmentState.STA); th.Name = "fonds"; th.Start(); ready.WaitOne();
        }
        public void Apply(Dictionary<string, Wallpaper> map)
        {
            Dictionary<string, Wallpaper> copy = new Dictionary<string, Wallpaper>(map);
            ui.BeginInvoke((Action)delegate { want = copy; Sync(false); });
        }
        public void Rebuild() { ui.BeginInvoke((Action)delegate { Sync(true); }); }
        public void Close() { try { ui.Invoke((Action)delegate { want.Clear(); Sync(true); }); } catch { } }
        public string Status()
        {
            string s = "";
            ui.Invoke((Action)delegate
            {
                s = "progman=" + progman.ToString("X") + " host=" + host.ToString("X") + " defview=" + defview.ToString("X") + " raised=" + raised + " err=" + ScreenRenderer.LastError;
                foreach (ScreenRenderer r in list) s += "\r\n" + r.Device + " " + r.Bounds + " frames=" + r.Frames + " covered=" + r.Covered + " by=" + coveredBy + " scale=" + r.Scale;
            });
            return s;
        }

        // « * » : le fond de tous les écrans qui n'ont pas le leur.
        Wallpaper For(string device) { Wallpaper w; return want.TryGetValue(device, out w) || want.TryGetValue("*", out w) ? w : null; }

        // Un jeu ou une vidéo en plein écran : tout s'arrête, même sur les autres écrans, pour lui laisser la carte graphique.
        bool FullScreen()
        {
            IntPtr f = Win.GetForegroundWindow(); Win.RECT b;
            if (f == IntPtr.Zero || !Win.GetWindowRect(f, out b)) return false;
            StringBuilder sb = new StringBuilder(64); Win.GetClassName(f, sb, 64); string c = sb.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow") return false;
            Rectangle s = Screen.FromHandle(f).Bounds;
            return b.L <= s.Left && b.T <= s.Top && b.R >= s.Right && b.B >= s.Bottom && (Win.GetWindowLong(f, Win.STYLE) & 0x00C00000) != 0x00C00000;      // sans barre de titre
        }

        bool Locate()
        {
            progman = Win.FindWindow("Progman", null); if (progman == IntPtr.Zero) return false;
            IntPtr res; Win.SendMessageTimeout(progman, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out res);
            // Windows 11 24H2 et suivants : icônes et papier peint sont des enfants de Progman.
            raised = (Win.GetWindowLong(progman, Win.EX) & 0x00200000) != 0;
            defview = Win.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (raised && defview != IntPtr.Zero) { host = progman; return true; }
            raised = false; host = IntPtr.Zero;
            Win.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                IntPtr d = Win.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (d != IntPtr.Zero) { defview = d; host = Win.FindWindowEx(IntPtr.Zero, h, "WorkerW", null); }
                return true;
            }, IntPtr.Zero);
            if (host == IntPtr.Zero) host = progman;
            return true;
        }
        void Remove(ScreenRenderer r) { r.Stop(); try { r.Window.DestroyHandle(); } catch { } list.Remove(r); }

        void Sync(bool all)
        {
            foreach (ScreenRenderer r in list.ToArray())
            {
                Wallpaper w = For(r.Device);
                if (all || w == null || !Win.IsWindow(r.Window.Handle)) Remove(r); else r.Show(w);
            }
            foreach (Screen s in Screen.AllScreens)
            {
                Wallpaper w = For(s.DeviceName); if (w == null) continue;
                if (list.Exists(delegate(ScreenRenderer r) { return r.Device == s.DeviceName; })) continue;
                if (!Locate()) return; // l'Explorateur redémarre : on réessaiera
                // Créée d'emblée comme enfant du bureau : avec SetParent après coup, Windows 11 récent ne l'affiche pas.
                SurfaceWindow win = new SurfaceWindow(s.Bounds, raised, host); IntPtr h = win.Handle;
                if (raised) Win.SetLayeredWindowAttributes(h, 0, 255, 2);
                Win.POINT p; p.X = s.Bounds.X; p.Y = s.Bounds.Y; Win.MapWindowPoints(IntPtr.Zero, host, ref p, 1);
                Win.SetWindowPos(h, raised ? defview : IntPtr.Zero, p.X, p.Y, s.Bounds.Width, s.Bounds.Height, 0x10 | 0x40);
                list.Add(new ScreenRenderer(s.DeviceName, s.Bounds, win, w));
            }
            if (host != IntPtr.Zero && Win.IsWindow(host) && (list.Count == 0 || all)) Win.RedrawWindow(host, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x4 | 0x80 | 0x100);
        }

        string coveredBy = "";
        void Tick()
        {
            if (list.Count == 0) { if (want.Count > 0) Sync(false); return; }
            foreach (ScreenRenderer r in list)
                if (!Win.IsWindow(r.Window.Handle) || !Win.IsWindow(host)) { Sync(true); return; }
            if (raised)
            {
                // Windows peut recréer ou remonter son propre papier peint au-dessus de nous
                bool above = false; IntPtr w = Win.GetWindow(defview, 2);
                int seen = 0;
                while (w != IntPtr.Zero && seen < list.Count)
                {
                    if (list.Exists(delegate(ScreenRenderer r) { return r.Window.Handle == w; })) seen++;
                    else if (Win.IsWindowVisible(w)) above = true;
                    w = Win.GetWindow(w, 2);
                }
                if (above || seen < list.Count) foreach (ScreenRenderer r in list) Win.SetWindowPos(r.Window.Handle, defview, 0, 0, 0, 0, 0x13);
            }
            List<ScreenRenderer> open = new List<ScreenRenderer>(list); List<ScreenRenderer> cov = new List<ScreenRenderer>();
            if (Locked || (PauseInGame && FullScreen()) || (PauseOnBattery && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline)) { cov.AddRange(open); }
            else if (PauseCovered) Win.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!Win.IsWindowVisible(h) || Win.IsIconic(h)) return true;
                int ex = Win.GetWindowLong(h, Win.EX); if ((ex & (0x20 | 0x80 | 0x08000000)) != 0) return true; // superpositions, outils
                int cloak; if (Win.DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak != 0) return true;
                Win.RECT b; if (Win.DwmGetWindowAttribute(h, 9, out b, 16) != 0) Win.GetWindowRect(h, out b);
                foreach (ScreenRenderer r in open.ToArray())
                {
                    Rectangle wa = Screen.FromRectangle(r.Bounds).WorkingArea;
                    if (b.L <= wa.Left + 2 && b.T <= wa.Top + 2 && b.R >= wa.Right - 2 && b.B >= wa.Bottom - 2)
                    {
                        StringBuilder sb = new StringBuilder(64); Win.GetClassName(h, sb, 64); string c = sb.ToString();
                        if (c == "Progman" || c == "WorkerW") continue;
                        open.Remove(r); cov.Add(r); coveredBy = c;
                    }
                }
                return open.Count > 0;
            }, IntPtr.Zero);
            foreach (ScreenRenderer r in list) r.Covered = cov.Contains(r);
        }
    }
}
