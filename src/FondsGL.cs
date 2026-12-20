// Fonds d'écran : dessin par la carte graphique (OpenGL, fourni par Windows).
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace IXIHUB.Fonds
{
    // Liaison OpenGL minimale, sans dépendance externe.
    static class GL
    {
        const string L = "opengl32.dll";
        [DllImport("opengl32.dll")] public static extern void glFinish();
        [DllImport(L)] public static extern void glViewport(int x, int y, int w, int h);
        [DllImport(L)] public static extern void glClearColor(float r, float g, float b, float a);
        [DllImport(L)] public static extern void glClear(int mask);
        [DllImport(L)] public static extern void glDisable(int cap);
        [DllImport(L)] public static extern void glDrawArrays(int mode, int first, int count);
        [DllImport(L)] public static extern void glGenTextures(int n, out int id);
        [DllImport(L)] public static extern void glDeleteTextures(int n, ref int id);
        [DllImport(L)] public static extern void glBindTexture(int target, int id);
        [DllImport(L)] public static extern void glTexParameteri(int target, int name, int v);
        [DllImport(L)] public static extern void glPixelStorei(int name, int v);
        [DllImport(L)] public static extern void glTexImage2D(int target, int level, int ifmt, int w, int h, int border, int fmt, int type, IntPtr data);
        [DllImport(L)] public static extern void glTexSubImage2D(int target, int level, int x, int y, int w, int h, int fmt, int type, IntPtr data);
        [DllImport(L)] public static extern void glReadPixels(int x, int y, int w, int h, int fmt, int type, byte[] data);
        [DllImport(L)] public static extern IntPtr wglCreateContext(IntPtr dc);
        [DllImport(L)] public static extern bool wglDeleteContext(IntPtr rc);
        [DllImport(L)] public static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
        [DllImport(L, CharSet = CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string name);
        [DllImport("gdi32.dll")] public static extern bool SwapBuffers(IntPtr dc);
        [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref PFD p);
        [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int f, ref PFD p);

        [StructLayout(LayoutKind.Sequential)]
        struct PFD
        {
            public short size, version; public int flags; public byte type, color;
            public byte r, rs, g, gs, b, bs, a, As, accum, ar, ag, ab, aa, depth, stencil, aux, layer, res;
            public int layerMask, visMask, dmgMask;
        }

        public delegate int DI_I(int a);
        public delegate int DI_V();
        public delegate void DV_I(int a);
        public delegate void DV_II(int a, int b);
        public delegate void DGen(int n, out int id);
        public delegate void DDel(int n, ref int id);
        public delegate void DSrc(int s, int n, string[] src, int[] len);
        public delegate void DGet(int s, int name, out int v);
        public delegate void DLog(int s, int max, out int len, StringBuilder sb);
        public delegate int DLoc(int p, [MarshalAs(UnmanagedType.LPStr)] string name);
        public delegate void D1F(int l, float a);
        public delegate void D2F(int l, float a, float b);
        public delegate void D3F(int l, float a, float b, float c);
        public delegate void D4F(int l, float a, float b, float c, float d);
        public delegate void D1FV(int l, int n, float[] v);
        public delegate void DFbTex(int t, int att, int tt, int tex, int level);
        public delegate int DSwap(int i);

        public static DI_I CreateShader; public static DSrc ShaderSource; public static DV_I CompileShader, LinkProgram, UseProgram, DeleteShader, DeleteProgram, ActiveTexture, BindVertexArray;
        public static DGet GetShaderiv, GetProgramiv; public static DLog GetShaderInfoLog, GetProgramInfoLog;
        public static DI_V CreateProgram; public static DV_II AttachShader, BindFramebuffer, Uniform1i; public static DLoc GetUniformLocation;
        public static D1F Uniform1f; public static D2F Uniform2f; public static D3F Uniform3f; public static D4F Uniform4f; public static D1FV Uniform1fv;
        public static DGen GenFramebuffers, GenVertexArrays; public static DDel DeleteFramebuffers; public static DFbTex FramebufferTexture2D;
        public static DSwap SwapInterval; public static DV_I GenerateMipmap;

        static T Get<T>(string name) where T : class
        {
            IntPtr p = wglGetProcAddress(name);
            long v = p.ToInt64();
            if (v >= -1 && v <= 3) throw new Exception("La carte graphique ne gère pas " + name + " (OpenGL 3.3 est nécessaire).");
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        static readonly object gate = new object();
        static bool loaded;

        static void Load()
        {
            if (loaded) return;
            CreateShader = Get<DI_I>("glCreateShader"); ShaderSource = Get<DSrc>("glShaderSource"); CompileShader = Get<DV_I>("glCompileShader");
            LinkProgram = Get<DV_I>("glLinkProgram"); UseProgram = Get<DV_I>("glUseProgram"); DeleteShader = Get<DV_I>("glDeleteShader"); DeleteProgram = Get<DV_I>("glDeleteProgram");
            ActiveTexture = Get<DV_I>("glActiveTexture"); BindVertexArray = Get<DV_I>("glBindVertexArray");
            GetShaderiv = Get<DGet>("glGetShaderiv"); GetProgramiv = Get<DGet>("glGetProgramiv");
            GetShaderInfoLog = Get<DLog>("glGetShaderInfoLog"); GetProgramInfoLog = Get<DLog>("glGetProgramInfoLog");
            CreateProgram = Get<DI_V>("glCreateProgram"); AttachShader = Get<DV_II>("glAttachShader"); BindFramebuffer = Get<DV_II>("glBindFramebuffer"); Uniform1i = Get<DV_II>("glUniform1i");
            GetUniformLocation = Get<DLoc>("glGetUniformLocation");
            Uniform1f = Get<D1F>("glUniform1f"); Uniform2f = Get<D2F>("glUniform2f"); Uniform3f = Get<D3F>("glUniform3f"); Uniform4f = Get<D4F>("glUniform4f"); Uniform1fv = Get<D1FV>("glUniform1fv");
            GenFramebuffers = Get<DGen>("glGenFramebuffers"); GenVertexArrays = Get<DGen>("glGenVertexArrays"); DeleteFramebuffers = Get<DDel>("glDeleteFramebuffers");
            FramebufferTexture2D = Get<DFbTex>("glFramebufferTexture2D");
            GenerateMipmap = Get<DV_I>("glGenerateMipmap");
            try { SwapInterval = Get<DSwap>("wglSwapIntervalEXT"); } catch { }
            loaded = true;
        }

        // Crée un contexte sur la fenêtre et le rend courant sur ce thread.
        public static IntPtr CreateContext(IntPtr dc)
        {
            lock (gate)
            {
                PFD p = new PFD();
                p.size = (short)Marshal.SizeOf(typeof(PFD)); p.version = 1;
                p.flags = 0x4 | 0x20 | 0x1 | 0x8000; // window, opengl, doublebuffer, composition
                p.color = 32;
                int f = ChoosePixelFormat(dc, ref p);
                if (f == 0 || !SetPixelFormat(dc, f, ref p)) throw new Exception("OpenGL : format de pixels refusé (" + Marshal.GetLastWin32Error() + ").");
                IntPtr rc = wglCreateContext(dc);
                if (rc == IntPtr.Zero || !wglMakeCurrent(dc, rc)) throw new Exception("OpenGL : création du contexte impossible.");
                Load();
                if (SwapInterval != null) SwapInterval(0);
                int vao; GenVertexArrays(1, out vao); BindVertexArray(vao);
                glDisable(0x0B71); glDisable(0x0BE2);
                return rc;
            }
        }

        const string Vertex = "#version 330\nvoid main(){ vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2); gl_Position=vec4(p*2.-1.,0.,1.); }";

        static int Shader(int type, string src)
        {
            int s = CreateShader(type), ok;
            byte[] utf = Encoding.UTF8.GetBytes(src);
            // Les pilotes n'acceptent que l'ASCII hors commentaires : on neutralise le reste.
            StringBuilder sb = new StringBuilder(src.Length);
            foreach (char c in src) sb.Append(c < 128 ? c : '?');
            ShaderSource(s, 1, new string[] { sb.ToString() }, null);
            CompileShader(s);
            GetShaderiv(s, 0x8B81, out ok);
            if (ok == 0)
            {
                StringBuilder log = new StringBuilder(4096); int n;
                GetShaderInfoLog(s, 4096, out n, log); DeleteShader(s);
                throw new Exception(log.ToString());
            }
            return s;
        }

        public static int Program(string fragment)
        {
            int v = Shader(0x8B31, Vertex), f = Shader(0x8B30, fragment), ok;
            int p = CreateProgram();
            AttachShader(p, v); AttachShader(p, f); LinkProgram(p);
            DeleteShader(v); DeleteShader(f);
            GetProgramiv(p, 0x8B82, out ok);
            if (ok == 0)
            {
                StringBuilder log = new StringBuilder(4096); int n;
                GetProgramInfoLog(p, 4096, out n, log); DeleteProgram(p);
                throw new Exception(log.ToString());
            }
            return p;
        }

        public static int Texture(bool repeat)
        {
            int t; glGenTextures(1, out t); glBindTexture(0x0DE1, t);
            glTexParameteri(0x0DE1, 0x2801, 0x2601); glTexParameteri(0x0DE1, 0x2800, 0x2601);
            int wrap = repeat ? 0x2901 : 0x812F;
            glTexParameteri(0x0DE1, 0x2802, wrap); glTexParameteri(0x0DE1, 0x2803, wrap);
            return t;
        }
    }

    // Cible de rendu hors écran
    class Target : IDisposable
    {
        public int Tex, Fbo, W, H; readonly bool hdr;
        public Target(bool hdr) { this.hdr = hdr; }
        public void Bind(int w, int h)
        {
            if (Fbo == 0) { GL.GenFramebuffers(1, out Fbo); Tex = GL.Texture(false); }
            GL.BindFramebuffer(0x8D40, Fbo);
            if (w != W || h != H)
            {
                GL.glBindTexture(0x0DE1, Tex);
                GL.glTexImage2D(0x0DE1, 0, hdr ? 0x881A : 0x8058, w, h, 0, 0x1908, 0x1401, IntPtr.Zero);
                GL.FramebufferTexture2D(0x8D40, 0x8CE0, 0x0DE1, Tex, 0);
                W = w; H = h;
            }
            GL.glViewport(0, 0, w, h);
        }
        public void Dispose()
        {
            if (Fbo != 0) { GL.DeleteFramebuffers(1, ref Fbo); GL.glDeleteTextures(1, ref Tex); Fbo = 0; }
        }
    }
}
