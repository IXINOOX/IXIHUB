using System.Drawing.Drawing2D;
// Fonds d'écran : images, GIF, vidéos (lecteur de Windows) et son joué par le PC.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace IXIHUB.Fonds
{
    #region Media Foundation
    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaType
    {
        void _0(); void _1(); void _2(); void _3();
        [PreserveSig] int GetUINT32(ref Guid k, out int v);
        [PreserveSig] int GetUINT64(ref Guid k, out long v);
        void _6(); void _7(); void _8(); void _9(); void _10(); void _11();
        [PreserveSig] int GetBlob(ref Guid k, IntPtr buf, int size, out int got);
        void _13(); void _14(); void _15(); void _16(); void _17();
        void SetUINT32(ref Guid k, int v);
        void _19(); void _20();
        void SetGUID(ref Guid k, ref Guid v);
    }
    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFAttributes
    {
        void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12();
        void _13(); void _14(); void _15(); void _16(); void _17();
        void SetUINT32(ref Guid k, int v);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public short vt, r1, r2, r3; public long v; public IntPtr pad; }
    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSourceReader
    {
        void GetStreamSelection(int i, out bool sel);
        void SetStreamSelection(int i, bool sel);
        void GetNativeMediaType(int i, int n, out IMFMediaType t);
        void GetCurrentMediaType(int i, out IMFMediaType t);
        void SetCurrentMediaType(int i, IntPtr res, IMFMediaType t);
        void SetCurrentPosition(ref Guid fmt, ref PropVariant pos);
        void ReadSample(int i, int ctl, out int actual, out int flags, out long time, out IMFSample s);
    }
    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSample
    {
        void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9();
        void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19();
        void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29();
        void _30(); void _31(); void _32(); void _33(); void _34(); void _35(); void _36();
        void GetBufferByIndex(int i, out IMFMediaBuffer b);
        void ConvertToContiguousBuffer(out IMFMediaBuffer b);
    }
    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaBuffer { void Lock(out IntPtr p, out int max, out int cur); void Unlock(); }
    [ComImport, Guid("7DC9D5F9-9ED9-44ec-9BBF-0600BB589FBB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMF2DBuffer { void Lock2D(out IntPtr p, out int pitch); void Unlock2D(); }

    static class MF
    {
        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFStartup(int ver, int flags);
        [DllImport("mfplat.dll", PreserveSig = false)] public static extern void MFCreateAttributes(out IMFAttributes a, int n);
        [DllImport("mfplat.dll", PreserveSig = false)] public static extern void MFCreateMediaType(out IMFMediaType t);
        [DllImport("mfreadwrite.dll", PreserveSig = false, CharSet = CharSet.Unicode)]
        public static extern void MFCreateSourceReaderFromURL(string url, IMFAttributes a, out IMFSourceReader r);
        static bool started; static readonly object gate = new object();
        public static void Start() { lock (gate) { if (!started) { MFStartup(0x20070, 0); started = true; } } }
    }
    #endregion

    // Texture(s) alimentées par une image, un GIF ou une vidéo
    abstract class MediaSource : IDisposable
    {
        public int Tex0, Tex1, W, H; public bool Nv12, Bt601;
        public abstract void Advance(double dt);
        public abstract void Dispose();
        public static MediaSource Open(Wallpaper w, Size screen)
        {
            return w.Kind == Kind.Video ? (MediaSource)new VideoSource(w.Path) : new BitmapSource(w, screen);
        }
    }

    class BitmapSource : MediaSource
    {
        Image img; readonly System.IO.Stream data; readonly int frames; readonly int[] delays; readonly FrameDimension dim;
        int cur; double wait;
        public BitmapSource(Wallpaper w, Size screen)
        {
            string path = w.Path ?? "";
            data = w.Open();
            try { img = Image.FromStream(data); } catch (ArgumentException) { data.Dispose(); throw new Exception("cette image est abîmée ou d'un format inconnu."); }
            if (Array.IndexOf(img.PropertyIdList, 0x0112) >= 0)      // photo de téléphone prise de côté
            {
                int o = img.GetPropertyItem(0x0112).Value[0];
                if (o == 3) img.RotateFlip(RotateFlipType.Rotate180FlipNone); else if (o == 6) img.RotateFlip(RotateFlipType.Rotate90FlipNone); else if (o == 8) img.RotateFlip(RotateFlipType.Rotate270FlipNone);
            }
            W = img.Width; H = img.Height;
            double k = Math.Min(1, 5120.0 / Math.Max(W, H));       // au-delà, ça ne se voit plus et la carte graphique peut refuser
            // Pas plus grande que l'écran (avec la marge du léger mouvement) : moins de mémoire sur les petits PC.
            if (screen.Width > 0) k = Math.Min(k, 1.06 * Math.Max((double)screen.Width / W, (double)screen.Height / H));
            W = Math.Max(1, (int)(W * k)); H = Math.Max(1, (int)(H * k));
            dim = new FrameDimension(img.FrameDimensionsList[0]);
            frames = path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase) ? img.GetFrameCount(dim) : 1;
            delays = new int[frames];
            if (frames > 1)
            {
                byte[] d = img.GetPropertyItem(0x5100).Value;
                for (int i = 0; i < frames; i++) { int v = BitConverter.ToInt32(d, i * 4) * 10; delays[i] = v < 20 ? 100 : v; }
                wait = delays[0] / 1000.0;
            }
            Tex0 = GL.Texture(false);
            Upload(true);
            if (frames == 1)
            {
                GL.GenerateMipmap(0x0DE1); GL.glTexParameteri(0x0DE1, 0x2801, 0x2703);      // net même réduit
                img.Dispose(); data.Dispose(); img = null;
            }
            if (w.Photo != null)
            {
                Tex1 = GL.Texture(false);
                GL.glPixelStorei(0x0CF2, 0); GL.glPixelStorei(0x0CF5, 4);
                var pin = GCHandle.Alloc(w.Photo.Mask(), GCHandleType.Pinned);
                try { GL.glTexImage2D(0x0DE1, 0, 0x8058, PhotoMotion.MW, PhotoMotion.MH, 0, 0x80E1, 0x1401, pin.AddrOfPinnedObject()); } finally { pin.Free(); }
            }
        }
        void Upload(bool first)
        {
            using (Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    if (frames == 1) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; }
                    g.DrawImage(img, new Rectangle(0, 0, W, H));
                }
                BitmapData d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                GL.glBindTexture(0x0DE1, Tex0);
                GL.glPixelStorei(0x0CF2, 0); GL.glPixelStorei(0x0CF5, 4);
                if (first) GL.glTexImage2D(0x0DE1, 0, 0x8058, W, H, 0, 0x80E1, 0x1401, d.Scan0);
                else GL.glTexSubImage2D(0x0DE1, 0, 0, 0, W, H, 0x80E1, 0x1401, d.Scan0);
                b.UnlockBits(d);
            }
        }
        public override void Advance(double dt)
        {
            if (frames < 2) return;
            wait -= dt;
            if (wait > 0) return;
            cur = (cur + 1) % frames; wait = Math.Max(0, wait + delays[cur] / 1000.0);
            img.SelectActiveFrame(dim, cur);
            Upload(false);
        }
        public override void Dispose() { GL.glDeleteTextures(1, ref Tex0); if (Tex1 != 0) GL.glDeleteTextures(1, ref Tex1); if (img != null) { img.Dispose(); data.Dispose(); } }
    }

    class VideoSource : MediaSource
    {
        const int VIDEO = unchecked((int)0xFFFFFFFC), ALL = unchecked((int)0xFFFFFFFE);
        static Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            Size = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), Aperture = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4"),
            TypeVideo = new Guid("73646976-0000-0010-8000-00AA00389B71"), NV12 = new Guid("3231564E-0000-0010-8000-00AA00389B71"),
            AdvProc = new Guid("0f81da2c-b537-4672-a8b2-a681b17307a3"), HwT = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");

        IMFSourceReader reader; IMFSample next; long nextTime; double clock; int codedH, texW, texH, empty;

        public VideoSource(string path)
        {
            MF.Start();
            IMFAttributes a; MF.MFCreateAttributes(out a, 2);
            a.SetUINT32(ref AdvProc, 1); a.SetUINT32(ref HwT, 1);
            try { MF.MFCreateSourceReaderFromURL(path, a, out reader); }
            catch (Exception e) { throw new Exception("Vidéo illisible (" + e.Message.Trim() + ")"); }
            reader.SetStreamSelection(ALL, false);
            reader.SetStreamSelection(VIDEO, true);
            IMFMediaType t; MF.MFCreateMediaType(out t);
            t.SetGUID(ref Major, ref TypeVideo); t.SetGUID(ref Sub, ref NV12);
            try { reader.SetCurrentMediaType(VIDEO, IntPtr.Zero, t); }
            catch (Exception) { throw new Exception("Le codec de cette vidéo n'est pas installé dans Windows. Convertis-la en MP4 H.264."); }
            ReadFormat();
            Nv12 = true;
            Tex0 = GL.Texture(false); Tex1 = GL.Texture(false);
            Fetch();
            if (next == null) throw new Exception("La vidéo ne contient aucune image lisible.");
            Show();
        }
        void ReadFormat()
        {
            IMFMediaType t; reader.GetCurrentMediaType(VIDEO, out t);
            long s; t.GetUINT64(ref Size, out s);
            W = (int)(s >> 32); H = codedH = (int)(s & 0xFFFFFFFF);
            byte[] b = new byte[16]; int got; IntPtr mem = Marshal.AllocCoTaskMem(16); int hr = t.GetBlob(ref Aperture, mem, 16, out got); Marshal.Copy(mem, b, 0, 16); Marshal.FreeCoTaskMem(mem);
            if (hr == 0 && got == 16)
            {
                int w = BitConverter.ToInt32(b, 8), h = BitConverter.ToInt32(b, 12);
                if (w > 0 && w <= W && h > 0 && h <= H) { W = w; H = h; }
            }
            Bt601 = H < 720;
            Marshal.ReleaseComObject(t);
        }
        void Rewind()
        {
            Guid g = Guid.Empty; PropVariant p = new PropVariant(); p.vt = 20; p.v = 0;
            reader.SetCurrentPosition(ref g, ref p);
        }
        void Fetch()
        {
            for (int tries = 0; tries < 200; tries++)
            {
                int act, flags; long time; IMFSample s;
                reader.ReadSample(VIDEO, 0, out act, out flags, out time, out s);
                if ((flags & 0x20) != 0) ReadFormat();
                if ((flags & 2) != 0)
                {
                    if (s != null) Marshal.ReleaseComObject(s);
                    if (++empty > 2) return;       // deux fins sans image : fichier vide
                    Rewind(); clock = 0; continue;
                }
                if ((flags & 1) != 0) return;
                if (s != null) { next = s; nextTime = time; empty = 0; return; }
            }
        }
        void Show()
        {
            IMFMediaBuffer b; next.GetBufferByIndex(0, out b);
            IMF2DBuffer b2 = b as IMF2DBuffer; IntPtr p; int pitch, m, c;
            if (b2 != null) b2.Lock2D(out p, out pitch); else { b.Lock(out p, out m, out c); pitch = (W + 1) & ~1; }
            try
            {
                int cw = (W + 1) / 2, ch = (H + 1) / 2;
                GL.glPixelStorei(0x0CF5, 1);
                bool alloc = texW != W || texH != H; texW = W; texH = H;
                GL.glPixelStorei(0x0CF2, pitch); GL.glBindTexture(0x0DE1, Tex0);
                if (alloc) GL.glTexImage2D(0x0DE1, 0, 0x8229, W, H, 0, 0x1903, 0x1401, IntPtr.Zero);
                GL.glTexSubImage2D(0x0DE1, 0, 0, 0, W, H, 0x1903, 0x1401, p);
                GL.glPixelStorei(0x0CF2, pitch / 2); GL.glBindTexture(0x0DE1, Tex1);
                if (alloc) GL.glTexImage2D(0x0DE1, 0, 0x822B, cw, ch, 0, 0x8227, 0x1401, IntPtr.Zero);
                GL.glTexSubImage2D(0x0DE1, 0, 0, 0, cw, ch, 0x8227, 0x1401, new IntPtr(p.ToInt64() + (long)pitch * codedH));
                GL.glPixelStorei(0x0CF2, 0);
            }
            finally
            {
                if (b2 != null) b2.Unlock2D(); else b.Unlock();
                Marshal.ReleaseComObject(b); Drop();
            }
        }
        void Drop() { if (next != null) { Marshal.ReleaseComObject(next); next = null; } }
        public override void Advance(double dt)
        {
            clock += dt;
            for (int i = 0; i < 60; i++)
            {
                if (next == null) Fetch();
                if (next == null || nextTime / 1e7 > clock) return;
                // En retard : on saute les images déjà dépassées, sinon on affiche.
                if (clock - nextTime / 1e7 > 0.12 && i < 59) Drop(); else Show();
            }
        }
        public override void Dispose()
        {
            Drop();
            if (reader != null) { Marshal.ReleaseComObject(reader); reader = null; }
            GL.glDeleteTextures(1, ref Tex0); GL.glDeleteTextures(1, ref Tex1);
        }
    }

    #region Son
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { void _0(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        void _1(); void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        void Initialize(int share, int flags, long dur, long per, IntPtr fmt, IntPtr session);
        void _1(); void _2(); void _3(); void _4();
        void GetMixFormat(out IntPtr fmt);
        void _6(); void Start(); void Stop(); void _9(); void _10();
        void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr p, out int frames, out int flags, out long a, out long b);
        [PreserveSig] int ReleaseBuffer(int frames);
        [PreserveSig] int GetNextPacketSize(out int n);
    }

    // Écoute la sortie audio de Windows et la convertit en 64 bandes. Rien n'est enregistré.
    static class Audio
    {
        public static readonly float[] Bands = new float[64];
        public static float Level;
        public static volatile float Beat;     // 0..1 : monte sur les coups de basse
        static float slow;
        static int users; static Thread th;
        const int N = 2048;

        public static void Acquire()
        {
            if (Interlocked.Increment(ref users) >= 1 && (th == null || !th.IsAlive))
            {
                th = new Thread(Run); th.IsBackground = true; th.SetApartmentState(ApartmentState.MTA); th.Name = "audio"; th.Start();
            }
        }
        public static void Release() { Interlocked.Decrement(ref users); }

        static void Run()
        {
            while (users > 0)
            {
                try { Capture(); } catch { }
                for (int i = 0; i < 64; i++) Bands[i] = 0; Level = 0; Beat = 0;
                for (int i = 0; i < 20 && users > 0; i++) Thread.Sleep(100);
            }
        }
        static void Capture()
        {
            IMMDeviceEnumerator en = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            IMMDevice dev; if (en.GetDefaultAudioEndpoint(0, 0, out dev) != 0) return;
            string id; dev.GetId(out id);
            Guid iid = typeof(IAudioClient).GUID; object o; dev.Activate(ref iid, 23, IntPtr.Zero, out o);
            IAudioClient cl = (IAudioClient)o; IntPtr f; cl.GetMixFormat(out f);
            int ch = Marshal.ReadInt16(f, 2), rate = Marshal.ReadInt32(f, 4), bits = Marshal.ReadInt16(f, 14);
            if (bits != 32) return;
            cl.Initialize(0, 0x20000, 2000000, 0, f, IntPtr.Zero); // partagé + loopback
            Marshal.FreeCoTaskMem(f);
            iid = typeof(IAudioCaptureClient).GUID; cl.GetService(ref iid, out o);
            IAudioCaptureClient cap = (IAudioCaptureClient)o;
            float[] ring = new float[N], tmp = new float[0], re = new float[N], im = new float[N]; int w = 0;
            cl.Start();
            int tick = 0, last = Environment.TickCount;
            try
            {
                while (users > 0)
                {
                    Thread.Sleep(12);
                    int n, got = 0;
                    if (cap.GetNextPacketSize(out n) != 0) return;
                    while (n > 0)
                    {
                        IntPtr p; int fr, fl; long a, b;
                        if (cap.GetBuffer(out p, out fr, out fl, out a, out b) != 0) return;
                        if (tmp.Length < fr * ch) tmp = new float[fr * ch];
                        if ((fl & 2) == 0) Marshal.Copy(p, tmp, 0, fr * ch); else Array.Clear(tmp, 0, fr * ch);
                        for (int i = 0; i < fr; i++)
                        {
                            float s = tmp[i * ch]; if (ch > 1) s = (s + tmp[i * ch + 1]) * .5f;
                            ring[w] = s; w = (w + 1) & (N - 1);
                        }
                        cap.ReleaseBuffer(fr); got += fr;
                        if (cap.GetNextPacketSize(out n) != 0) return;
                    }
                    int now = Environment.TickCount; float dt = Math.Min(.1f, (now - last) / 1000f); last = now;
                    if (got == 0) { w = (w + 0) & (N - 1); for (int i = 0; i < N; i++) ring[i] *= .8f; }
                    Analyse(ring, w, re, im, rate, dt);
                    if (++tick % 200 == 0)
                    {
                        IMMDevice d2; string id2; if (en.GetDefaultAudioEndpoint(0, 0, out d2) != 0) return;
                        d2.GetId(out id2); if (id2 != id) return; // sortie changée : on se rebranche
                    }
                }
            }
            finally { try { cl.Stop(); } catch { } Marshal.ReleaseComObject(cap); Marshal.ReleaseComObject(cl); }
        }
        static void Analyse(float[] ring, int w, float[] re, float[] im, int rate, float dt)
        {
            double sum = 0;
            for (int i = 0; i < N; i++)
            {
                float s = ring[(w + i) & (N - 1)]; sum += s * s;
                re[i] = s * (float)(.5 - .5 * Math.Cos(2 * Math.PI * i / N)); im[i] = 0;
            }
            for (int i = 1, j = 0; i < N; i++)
            {
                int bit = N >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit;
                if (i < j) { float t = re[i]; re[i] = re[j]; re[j] = t; }
            }
            for (int len = 2; len <= N; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                for (int k = 0; k < len / 2; k++)
                {
                    float cr = (float)Math.Cos(ang * k), ci = (float)Math.Sin(ang * k);
                    for (int i = k; i < N; i += len)
                    {
                        int q = i + len / 2; float xr = re[q] * cr - im[q] * ci, xi = re[q] * ci + im[q] * cr;
                        re[q] = re[i] - xr; im[q] = im[i] - xi; re[i] += xr; im[i] += xi;
                    }
                }
            }
            double bin = (double)rate / N;
            for (int b = 0; b < 64; b++)
            {
                double f0 = 35 * Math.Pow(400, b / 64.0), f1 = 35 * Math.Pow(400, (b + 1) / 64.0);
                int i0 = Math.Max(1, (int)(f0 / bin)), i1 = Math.Min(N / 2 - 1, Math.Max(i0, (int)(f1 / bin))); double m = 0;
                for (int i = i0; i <= i1; i++) m = Math.Max(m, re[i] * re[i] + im[i] * im[i]);
                double db = 10 * Math.Log10(m / (N * N / 16.0) + 1e-12) + b * .28; // compense la chute naturelle des aigus
                float v = (float)Math.Max(0, Math.Min(1, (db + 58) / 52));
                Bands[b] += (v - Bands[b]) * Math.Min(1f, dt * (v > Bands[b] ? 38f : 7f));
            }
            float lv = (float)Math.Min(1, Math.Sqrt(sum / N) * 3);
            Level += (lv - Level) * Math.Min(1f, dt * (lv > Level ? 30f : 6f));
            float bass = (Bands[1] + Bands[2] + Bands[3] + Bands[4] + Bands[5] + Bands[6]) / 6f;
            slow += (bass - slow) * Math.Min(1f, dt * 1.2f);
            float hit = Math.Max(0f, Math.Min(1f, (bass - slow) * 4f + bass * .2f));
            Beat += (hit - Beat) * Math.Min(1f, dt * (hit > Beat ? 30f : 5f));
        }
    }
    #endregion
}
