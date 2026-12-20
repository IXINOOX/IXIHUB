// Fonds d'écran animés : la liste, la façon de les animer, les réglages et le processus d'arrière-plan.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace IXIHUB.Fonds
{
    enum Kind { Shader, Video, Gif, Image }

    class Wallpaper
    {
        public string Id, Title, Path, Credit, License, Page;      // Path : fichier sur le disque, sinon le fond est rangé dans l'exe
        public Kind Kind;
        public bool Mine;               // ajouté par la personne
        public PhotoMotion Photo;
        public Wallpaper Now;           // « Selon l'heure » : la photo du moment
        public string Resource;         // rangé dans l'exe : dessin animé ou photo 4K
        // Réglages lus en direct par le rendu
        public static volatile float Speed = 1, Bright = 1;
        public static volatile bool Music = true, Mouse = true;

        public bool IsPhoto { get { return Photo != null; } }

        public Stream Open()
        {
            if (Path != null) return new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource);
        }

        public const string Filter = "Images et vidéos|*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.webm;*.gif;*.png;*.jpg;*.jpeg;*.bmp;*.glsl|Tous les fichiers|*.*";

        public static Wallpaper FromFile(string path)
        {
            var w = new Wallpaper { Id = path, Path = path, Mine = true, Title = System.IO.Path.GetFileNameWithoutExtension(path) };
            switch (System.IO.Path.GetExtension(path).ToLowerInvariant())
            {
                case ".glsl": case ".frag": w.Kind = Kind.Shader; break;
                case ".mp4": case ".m4v": case ".mov": case ".wmv": case ".avi": case ".mkv": case ".webm": w.Kind = Kind.Video; break;
                case ".gif": w.Kind = Kind.Gif; break;
                case ".png": case ".jpg": case ".jpeg": case ".bmp": w.Kind = Kind.Image; break;
                default: return null;
            }
            return w;
        }
    }

    // Comment une photo bouge : deux zones qui coulent ou ondulent, une zone qui scintille, et des particules.
    class PhotoMotion
    {
        public const int MW = 480, MH = 270;
        public float[] A = new float[4], B = new float[4];      // direction x, direction y, vitesse, ondulation
        public float Glow, Amount;
        public int Particles;
        string zoneA = "", zoneB = "", zoneC = "";
        static readonly string[] Names = { "", "neige", "pluie", "lucioles", "poussiere", "filantes", "brume", "braises" };

        // « a=dx,dy,vitesse,onde@x,y x,y ... ; b=... ; lueur=force@... ; neige=force ». Positions en % de la photo, 0,0 en haut à gauche.
        public static PhotoMotion Parse(string s)
        {
            var m = new PhotoMotion();
            foreach (var part in s.Split(';').Select(p => p.Trim()).Where(p => p != ""))
            {
                int i = part.IndexOf('='), at = part.IndexOf('@');
                string key = part.Substring(0, i), zone = at < 0 ? "" : part.Substring(at + 1);
                var v = part.Substring(i + 1, (at < 0 ? part.Length : at) - i - 1).Split(',').Select(F).ToArray();
                if (key == "a") { m.A = v; m.zoneA = zone; }
                else if (key == "b") { m.B = v; m.zoneB = zone; }
                else if (key == "lueur") { m.Glow = v[0]; m.zoneC = zone; }
                else { m.Particles = Math.Max(0, Array.IndexOf(Names, key)); m.Amount = v[0]; }
            }
            return m;
        }
        static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        // Zones dessinées puis adoucies : aucun bord ne se voit.
        public byte[] Mask()
        {
            using (var bmp = new Bitmap(MW, MH, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(bmp)) g.Clear(Color.Black);
                var d = bmp.LockBits(new Rectangle(0, 0, MW, MH), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                var px = new byte[MW * MH * 4];
                bmp.UnlockBits(d);
                string[] zones = { zoneC, zoneB, zoneA };       // bleu, vert, rouge
                for (int c = 0; c < 3; c++)
                {
                    if (zones[c] == "") continue;
                    using (var one = new Bitmap(MW, MH, PixelFormat.Format32bppRgb))
                    {
                        using (var g = Graphics.FromImage(one))
                        {
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            foreach (var poly in zones[c].Split('/'))
                                g.FillPolygon(Brushes.White, poly.Trim().Split(' ').Select(p => p.Split(',')).Select(p => new PointF(F(p[0]) * MW / 100, F(p[1]) * MH / 100)).ToArray());
                        }
                        var o = one.LockBits(new Rectangle(0, 0, MW, MH), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                        var src = new byte[MW * MH * 4];
                        Marshal.Copy(o.Scan0, src, 0, src.Length);
                        one.UnlockBits(o);
                        var a = new float[MW * MH];
                        for (int i = 0; i < a.Length; i++) a[i] = src[i * 4];
                        for (int k = 0; k < 2; k++) { a = Blur(a, 1, MW, MH, 5); a = Blur(a, MW, MH, MW, 5); }
                        for (int i = 0; i < a.Length; i++) px[i * 4 + c] = (byte)a[i];
                    }
                }
                return px;
            }
        }
        static float[] Blur(float[] a, int step, int n, int lines, int r)
        {
            var o = new float[a.Length];
            int line = step == 1 ? MW : 1;
            for (int l = 0; l < lines; l++)
                for (int i = 0; i < n; i++)
                {
                    float s = 0;
                    for (int k = -r; k <= r; k++) s += a[l * line + Math.Max(0, Math.Min(n - 1, i + k)) * step];
                    o[l * line + i * step] = s / (2 * r + 1);
                }
            return o;
        }

        public const string Shader = @"uniform vec4 uTex;uniform vec2 uMode;uniform vec4 uA;uniform vec4 uB;uniform vec4 uC;uniform vec4 uHand;uniform float uBeat;
float h1(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n1(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h1(i),h1(i+vec2(1,0)),f.x),mix(h1(i+vec2(0,1)),h1(i+vec2(1,1)),f.x),f.y); }
// Déplacement continu d'une zone : deux copies décalées qui se relaient, donc jamais de saut.
vec3 coule(vec2 uv,vec2 da,vec2 db,float va,float vb){
  float v=max(va,vb); if(v<=0.) return texture(iChannel0,uv).rgb;
  float p=iTime*v+.35*n1(uv*5.),f0=fract(p),f1=fract(p+.5),k=abs(f0*2.-1.); vec2 d=da+db;
  return mix(texture(iChannel0,uv-d*(f0-.5)).rgb,texture(iChannel0,uv-d*(f1-.5)).rgb,k); }
vec3 points(vec2 p,float t,float k){ // p : pixels / hauteur
  vec3 c=vec3(0.); int kind=int(uC.y+.5);
  if(kind==1){ for(int i=0;i<5;i++){ float z=1.+float(i)*.8; vec2 q=p*z*3.2+vec2(t*.10+.12*sin(t*.5+float(i)*2.),t*(.55+.12*float(i)))+float(i)*7.3; vec2 id=floor(q),f=fract(q)-.5; float r=h1(id+float(i)*13.); vec2 o=(vec2(r,h1(id+5.))-.5)*.86; c+=smoothstep(.055,.01,length(f-o))*step(.45,r)*(.95-.12*float(i)); } }
  if(kind==2){ for(int i=0;i<3;i++){ float z=1.+float(i)*.7; vec2 q=vec2(p.x*z*26.+p.y*1.6,p.y*z*1.6+t*(3.2+float(i)*.5)); vec2 id=floor(q); float r=h1(vec2(id.x,float(i)*9.)); q.y+=r*9.; id=floor(q); vec2 f=fract(q); float s=step(.72,h1(id+3.)); c+=s*smoothstep(.12,0.,abs(f.x-.5))*smoothstep(0.,.4,f.y)*smoothstep(1.,.75,f.y)*vec3(.35,.4,.48)*.55; } }
  if(kind==3||kind==4){ bool fly=kind==3; for(int i=0;i<3;i++){ float z=2.2+float(i)*1.5; vec2 q=p*z+vec2(float(i)*3.7,-t*(fly?.02:.035)); vec2 id=floor(q),f=fract(q)-.5; float r=h1(id+float(i)*17.); vec2 o=.3*vec2(sin(t*(.35+r*.5)+r*40.),cos(t*(.3+r*.4)+r*70.)); float a=pow(.5+.5*sin(t*(.6+r)+r*60.),fly?3.:1.); float d=length(f-o); c+=step(fly?.62:.5,r)*a*(fly?vec3(1.,.82,.35)*(.0016/(d*d+.0012)*smoothstep(.2,.0,d)):vec3(1.,.95,.85)*smoothstep(.02,.0,d)*.5); } }
  if(kind==5){ float per=19.,id=floor(t/per),f=fract(t/per)*per; vec2 a=vec2(.25+1.1*h1(vec2(id,3.)),.55+.35*h1(vec2(id,8.))),d=normalize(vec2(h1(vec2(id,5.))>.5?1.:-1.,-.45)); float s=f*1.1; vec2 q=p-a-d*s; float l=dot(q,-d),w=abs(dot(q,vec2(-d.y,d.x))); c+=step(0.,l)*smoothstep(.28,0.,l)*smoothstep(.0028,0.,w)*smoothstep(0.,.1,f)*smoothstep(.9,.4,f)*vec3(.9,.95,1.); }
  if(kind==6){ float b=0.,a=.5; vec2 q=p*vec2(1.3,3.)+vec2(t*.05,0.); for(int i=0;i<4;i++){ b+=a*n1(q); q=q*2.03+vec2(t*.03,5.); a*=.5; } c+=vec3(.75,.8,.85)*smoothstep(.42,.85,b)*smoothstep(.75,.15,p.y)*.55; }
  if(kind==7){ for(int i=0;i<4;i++){ float z=2.6+float(i)*1.4; vec2 q=p*z+vec2(.25*sin(t*.6+p.y*4.+float(i)),-t*(.35+.1*float(i)))+float(i)*5.; vec2 id=floor(q),f=fract(q)-.5; float r=h1(id+float(i)*11.); vec2 o=(vec2(r,h1(id+2.))-.5)*.7; float d=length(f-o); c+=step(.6,r)*(.4+.6*sin(t*3.+r*50.)*.5+.3)*vec3(1.,.45,.12)*smoothstep(.035,.0,d); } }
  return c*k; }
void mainImage(out vec4 o,in vec2 fc){
  vec2 uv=fc/iResolution.xy-.5; float a=iResolution.x/iResolution.y,b=uTex.x/uTex.y;
  if(a>b) uv.y*=b/a; else uv.x*=a/b;
  if(uMode.y>.5){ uv*=.962+.010*sin(iTime*.11); uv+=iParallax*vec2(.008,.008)+vec2(sin(iTime*.07),cos(iTime*.09))*.004; }
  uv=vec2(uv.x+.5,.5-uv.y);
  if(uMode.x<.5){
    if(uC.w<.5){ o=texture(iChannel0,uv); return; }
    vec3 m=texture(iChannel1,uv).rgb; float t=iTime; vec2 q=uv*vec2(b,1.);
    vec2 w=(vec2(n1(q*vec2(9.,34.)+vec2(t*.35,-t*.9)),n1(q*vec2(7.,28.)+vec2(-t*.3,t*.8)+9.))-.5)+.5*(vec2(n1(q*vec2(21.,80.)+vec2(-t*.6,t*1.3)),n1(q*vec2(19.,70.)-t))-.5);
    uv+=w*vec2(.010,.006)*(uA.w*m.r+uB.w*m.g)*(1.+uBeat*1.6);
    vec3 c=coule(uv,uA.xy*m.r,uB.xy*m.g,m.r>.004?uA.z:0.,m.g>.004?uB.z:0.);
    float l=dot(c,vec3(.3,.6,.1)); float g=dot(textureLod(iChannel0,uv,5.).rgb,vec3(.3,.6,.1));
    // Les petits points clairs scintillent ; les grandes lueurs respirent lentement.
    c*=1.+m.b*uC.x*(smoothstep(.05,.3,l-g)*(n1(q*70.+vec2(t*1.3,-t))*1.7-.95)+smoothstep(.08,.5,g)*(n1(q*2.5+vec2(t*.22,-t*.17))-.5)*.42+uBeat*.45);
    vec2 pp=fc/iResolution.y,hd=pp-uHand.xy*iResolution.xy/iResolution.y; float hl=length(hd);
    pp-=hd/(hl+1e-4)*.06*uHand.w*exp(-hl*hl/.01);
    c+=points(pp,t,uC.z)*(1.+uBeat*.9);
    o=vec4(c,1.); return; }
  float y=(texture(iChannel0,uv).r-.0627)*1.1644; vec2 c=texture(iChannel1,uv).rg-.502;
  o=vec4(uMode.x<1.5?vec3(y+1.7927*c.y,y-.2132*c.x-.5329*c.y,y+2.1124*c.x):vec3(y+1.5960*c.y,y-.3918*c.x-.8130*c.y,y+2.0172*c.x),1.); }";
    }

    static class Library
    {
        // Les fonds rangés dans l'exe : « fonds.txt » pour les photos, un fichier par dessin animé.
        public static List<Wallpaper> Builtin()
        {
            var l = new List<Wallpaper>();
            var asm = Assembly.GetExecutingAssembly();
            using (var r = new StreamReader(asm.GetManifestResourceStream("fonds.txt"), Encoding.UTF8))
                for (string line; (line = r.ReadLine()) != null; )
                {
                    var p = line.Split('\t');
                    if (line.StartsWith("#") || p.Length != 6) continue;
                    l.Add(new Wallpaper { Id = p[0], Title = p[1], Credit = p[2], License = p[3], Page = p[4], Kind = Kind.Image, Photo = PhotoMotion.Parse(p[5]), Resource = p[0] + ".jpg" });
                }
            foreach (var n in asm.GetManifestResourceNames().Where(n => n.EndsWith(".glsl")).OrderBy(n => n, StringComparer.Ordinal))
                using (var r = new StreamReader(asm.GetManifestResourceStream(n), Encoding.UTF8))
                {
                    string first = r.ReadLine() ?? "", id = n.Substring(0, n.Length - 5);
                    l.Add(new Wallpaper { Id = id, Title = first.StartsWith("// titre:") ? first.Substring(9).Trim() : id, Kind = Kind.Shader, Resource = n });
                }
            return l;
        }

        public static List<Wallpaper> Added()
        {
            return (Prefs.Text("FondsAjouts") ?? "").Split('\n').Where(p => p != "" && File.Exists(p)).Select(Wallpaper.FromFile).Where(w => w != null).ToList();
        }
        public static void SaveAdded(IEnumerable<string> paths) { Prefs.SetText("FondsAjouts", string.Join("\n", paths.Distinct(StringComparer.OrdinalIgnoreCase))); }

        public static Wallpaper Find(List<Wallpaper> all, string id) { return all.FirstOrDefault(w => w.Id == id); }

    }

    // « Selon l'heure » : une photo d'aube, de journée, de soir ou de nuit, qui change toute seule.
    static class Daylight
    {
        public const string Id = "@heure";
        public static readonly string[] Names = { "l'aube", "la journée", "le soir", "la nuit" };
        static readonly string[][] Sets =
        {
            new[] { "matin-lac", "pins-brume", "foret-brume", "lac-nuages" },
            new[] { "cascade", "ruisseau", "plage", "ocean", "volcan" },
            new[] { "lac-dore", "lave-mer", "aurore-pastel", "shanghai" },
            new[] { "aurore-nord", "voie-lactee", "aurore-lac", "lac-etoiles", "tokyo", "dunes-nuit", "aurore-automne", "nebuleuse", "aurore-espace", "tete-cheval" },
        };

        // Lever et coucher du soleil approchés d'après la date (pays tempérés), heure d'été comprise.
        public static int Period(DateTime n)
        {
            double len = 12 + 3.6 * Math.Sin(2 * Math.PI * (n.DayOfYear - 80) / 365.0);
            double noon = 12.5 + (TimeZoneInfo.Local.IsDaylightSavingTime(n) ? 1 : 0);
            double rise = noon - len / 2, set = noon + len / 2, h = n.TimeOfDay.TotalHours;
            if (h >= rise - .75 && h < rise + 2) return 0;
            if (h >= rise + 2 && h < set - 1.5) return 1;
            if (h >= set - 1.5 && h < set + .75) return 2;
            return 3;
        }

        // Une photo différente chaque heure, et une par écran.
        public static Wallpaper Pick(List<Wallpaper> all, int screen)
        {
            DateTime n = DateTime.Now;
            var list = Sets[Period(n)].Select(id => Library.Find(all, id)).Where(w => w != null).ToList();
            if (list.Count == 0) return all.FirstOrDefault(w => w.IsPhoto);
            return list[(n.DayOfYear * 7 + n.Hour + screen) % list.Count];
        }

        // La carte de la page : se montre comme la photo du moment.
        public static Wallpaper Card(List<Wallpaper> all)
        {
            var now = Pick(all, 0);
            if (now == null) return null;
            return new Wallpaper { Id = Id, Title = "Selon l'heure", Kind = Kind.Image, Photo = now.Photo, Resource = now.Resource, Credit = now.Credit, License = now.License, Page = now.Page, Now = now };
        }
    }

    // Réglages, et le processus qui dessine derrière les icônes.
    static class Wall
    {
        public static readonly Background Job = new Background("--fonds", "Fonds");
        const string ReloadName = @"Local\IXIHUB.Fonds.Reload";
        public const string Choice = "FondsChoix";
        public static readonly int[] Speeds = { 50, 100, 150 }, Brights = { 60, 80, 100 };

        public static int Speed { get { return Pick(Speeds, "FondsVitesse"); } }
        public static int Bright { get { return Pick(Brights, "FondsLumiere"); } }
        public static int Fps { get { return Prefs.Int("FondsIps", 60) == 30 ? 30 : 60; } }
        public static bool InGame { get { return Prefs.Int("FondsPauseJeu", 1) == 1; } }
        public static bool Battery { get { return Prefs.Int("FondsPauseBatterie", 1) == 1; } }
        public static bool Music { get { return Prefs.Int("FondsMusique", 1) == 1; } }
        public static bool MouseOn { get { return Prefs.Int("FondsSouris", 1) == 1; } }
        static int Pick(int[] allowed, string pref) { int v = Prefs.Int(pref, 100); return allowed.Contains(v) ? v : 100; }

        // « écran|fond », une ligne par écran ; « * » pour tous les autres.
        public static Dictionary<string, string> Choices()
        {
            var d = new Dictionary<string, string>();
            foreach (var l in (Prefs.Text(Choice) ?? "").Split('\n')) { int i = l.IndexOf('|'); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); }
            return d;
        }
        public static void Choose(string device, string id)
        {
            var d = Choices();
            if (device == "*") d.Clear();
            d[device] = id;
            Save(d);
        }
        public static void Forget(string id)
        {
            var d = Choices();
            foreach (var k in d.Where(p => p.Value == id).Select(p => p.Key).ToList()) d.Remove(k);
            Save(d);
        }
        static void Save(Dictionary<string, string> d) { Prefs.SetText(Choice, string.Join("\n", d.Select(p => p.Key + "|" + p.Value))); }

        public static void Reload()
        {
            EventWaitHandle e;
            if (EventWaitHandle.TryOpenExisting(ReloadName, out e)) using (e) e.Set();
        }

        static Dictionary<string, Wallpaper> kept = new Dictionary<string, Wallpaper>();
        static Dictionary<string, Wallpaper> Read()
        {
            Wallpaper.Speed = Speed / 100f; Wallpaper.Bright = Bright / 100f; Wallpaper.Mouse = MouseOn;
            if (Wallpaper.Music != Music) { Wallpaper.Music = Music; kept.Clear(); }     // les fonds repartent pour écouter, ou plus
            ScreenRenderer.Fps = Fps;
            var all = Library.Builtin().Concat(Library.Added()).ToList();
            var map = new Dictionary<string, Wallpaper>();
            var choices = Choices();
            var screens = System.Windows.Forms.Screen.AllScreens;
            // « Tous » d'abord, puis les écrans qui ont leur propre fond.
            foreach (var p in choices.OrderBy(p => p.Key == "*" ? 0 : 1))
            {
                if (p.Value == Daylight.Id)
                {
                    int i = Array.FindIndex(screens, s => s.DeviceName == p.Key);
                    map[p.Key] = Keep(Daylight.Pick(all, Math.Max(0, i)));
                    // Sur « Tous », une photo différente par écran.
                    if (p.Key == "*") for (i = 0; i < screens.Length; i++) map[screens[i].DeviceName] = Keep(Daylight.Pick(all, i));
                    continue;
                }
                var w = Library.Find(all, p.Value);
                if (w != null) map[p.Key] = Keep(w);
            }
            return map;
        }
        // Le même objet si rien n'a changé : le fond ne repart pas de zéro à chaque réglage.
        static Wallpaper Keep(Wallpaper w)
        {
            if (w == null) return null;
            Wallpaper same;
            if (kept.TryGetValue(w.Id, out same)) return same;
            return kept[w.Id] = w;
        }
        static bool ByHour() { return Choices().ContainsValue(Daylight.Id); }

        public static int Run()
        {
            return Job.Own(stop =>
            {
                Prefs.SetText("FondsErreur", "");
                Win.timeBeginPeriod(1);
                using (var reload = new EventWaitHandle(false, EventResetMode.AutoReset, ReloadName))
                {
                    var host = new DesktopHost();
                    string said = null;
                    bool first = true;
                    int minute = -1;
                    while (true)
                    {
                        if (first) { first = false; Set(host); }
                        int n = WaitHandle.WaitAny(new WaitHandle[] { stop, reload }, 3000);
                        if (n == 0) break;
                        if (n == 1) { ScreenRenderer.LastError = said = null; Prefs.SetText("FondsErreur", ""); Set(host); }
                        // « Selon l'heure » : on regarde une fois par minute s'il faut changer de photo.
                        if (DateTime.Now.Minute != minute) { minute = DateTime.Now.Minute; if (ByHour()) Set(host); }
                        string error = ScreenRenderer.LastError;
                        if (error != said) { said = error; Prefs.SetText("FondsErreur", error ?? ""); }
                    }
                    host.Close();
                }
                return 0;
            });
        }
        static void Set(DesktopHost host) { host.PauseInGame = InGame; host.PauseOnBattery = Battery; host.Apply(Read()); }
    }
}
