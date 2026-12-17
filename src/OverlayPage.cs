// Overlay Discord : réglages, lancement du processus « --overlay » et page de l'appli.
// Rien ici n'utilise WebView2 directement : l'appli principale ne charge pas le moteur web.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using D = System.Drawing;
using WF = System.Windows.Forms;

namespace IXIHUB
{
    public class OverlaySettings
    {
        public static readonly Background Job = new Background("--overlay", "Overlay");
        public const string ReloadName = @"Local\IXIHUB.Overlay.Reload";
        public const int Custom = 8, BaseWidth = 320, ChatHeight = 270;
        public static readonly string[] Corners = { "Haut gauche", "Haut droite", "Milieu gauche", "Milieu droite", "Bas gauche", "Bas droite", "Haut milieu", "Bas milieu" };
        public static readonly int[] Scales = { 75, 100, 125, 150 }, Backgrounds = { 0, 30, 60, 90 }, Fades = { 0, 10, 30, 60 };
        public static string DataDir { get { return Path.Combine(NetWatch.Dir, "overlay"); } }

        public string Link, ChatLink;
        public bool Voice, Chat, Speaking, HideMe, HideMuted, Names, HideOnDiscord;
        public int Fade, Background, Scale, Screen, Corner, X, Y, When, Color;
        public DateTime DemoUntil;

        public static OverlaySettings Load()
        {
            var c = new OverlaySettings();
            c.Link = Prefs.Text("OverlayLien") ?? "";
            c.ChatLink = Prefs.Text("OverlayLienChat") ?? "";
            c.Voice = Prefs.Int("OverlayVoix", 1) == 1;
            c.Chat = Prefs.Int("OverlayChat", 1) == 1;
            c.Speaking = Prefs.Int("OverlayParle", 1) == 1;
            c.HideMe = Prefs.Int("OverlayCacherMoi", 0) == 1;
            c.HideMuted = Prefs.Int("OverlayCacherMuets", 0) == 1;
            c.Row = Prefs.Int("OverlayDisposition", 0) == 1;
            c.AvatarSize = Math.Max(0, Math.Min(AvatarSizes.Length - 1, Prefs.Int("OverlayAvatar", 1)));
            c.Names = Prefs.Int("OverlayPseudos", 1) == 1;
            c.HideOnDiscord = Prefs.Int("OverlayCacheDiscord", 1) == 1;
            c.Fade = Pick(Fades, Prefs.Int("OverlayEffacer", 30), 30);
            c.Background = Pick(Backgrounds, Prefs.Int("OverlayFond", 60), 60);
            c.Scale = Pick(Scales, Prefs.Int("OverlayTaille", 100), 100);
            c.Screen = Math.Max(0, Prefs.Int("OverlayEcran", 0));
            c.Corner = Math.Max(0, Math.Min(Custom, Prefs.Int("OverlayCoin", 0)));
            c.X = Prefs.Int("OverlayX", 0);
            c.Y = Prefs.Int("OverlayY", 0);
            c.When = Math.Max(0, Math.Min(1, Prefs.Int("OverlayQuand", 0)));
            c.Color = Prefs.Color;
            c.Shape = Math.Max(0, Math.Min(Shapes.Length - 1, Prefs.Int("OverlayForme", 0)));
            c.Anim = Math.Max(0, Math.Min(Anims.Length - 1, Prefs.Int("OverlayAnimation", 0)));
            c.Ring = Math.Max(0, Math.Min(RingColors.Length - 1, Prefs.Int("OverlayCouleurAnim", 0)));
            c.Dim = Prefs.Int("OverlayGriser", 0) == 1;
            long t;
            c.DemoUntil = long.TryParse(Prefs.Text("OverlayApercu"), out t) && t > 0 && t < DateTime.MaxValue.Ticks ? new DateTime(t) : DateTime.MinValue;
            return c;
        }

        static int Pick(int[] allowed, int v, int def) { return allowed.Contains(v) ? v : def; }

        public void SavePosition() { Prefs.SetInt("OverlayCoin", Corner); Prefs.SetInt("OverlayX", X); Prefs.SetInt("OverlayY", Y); }

        // Lien copié dans Discord : https://discord.com/channels/<serveur>/<salon>
        static readonly Regex LinkPattern = new Regex(@"^https://(?:(?:ptb|canary)\.)?discord(?:app)?\.com/channels/(\d{15,22})/(\d{15,22})/?$", RegexOptions.IgnoreCase);
        public static bool Parse(string link, out string guild, out string channel)
        {
            guild = channel = null;
            var m = LinkPattern.Match((link ?? "").Trim());
            if (!m.Success) return false;
            guild = m.Groups[1].Value; channel = m.Groups[2].Value;
            return true;
        }

        public bool HasLink { get { string g, c; return Parse(Link, out g, out c) || Parse(ChatLink, out g, out c); } }

        string Common()
        {
            string op = (Background / 100.0).ToString("0.##", CultureInfo.InvariantCulture);
            int shadow = Background < 30 ? 3 : 0;      // fond transparent : une ombre garde le texte lisible
            return "icon=true&online=true&logo=white&text_color=%23ffffff&text_size=14&text_outline_color=%23000000&text_outline_size=0" +
                   "&text_shadow_color=%23000000&text_shadow_size=" + shadow + "&bg_color=%231e2124&bg_opacity=" + op + "&bg_shadow_color=%23000000&bg_shadow_size=0";
        }

        public string VoiceUrl()
        {
            string g, c;
            if (!Parse(Link, out g, out c)) return null;
            return "https://streamkit.discord.com/overlay/voice/" + g + "/" + c + "?" + Common() +
                   "&limit_speaking=" + B(Speaking) + "&small_avatars=false" + "&hide_names=" + B(!Names);
        }

        public string ChatUrl()
        {
            string g, c;
            if (!Parse(ChatLink, out g, out c) && !Parse(Link, out g, out c)) return null;
            return "https://streamkit.discord.com/overlay/chat/" + g + "/" + c + "?" + Common() + "&fade_chat=" + Fade;
        }

        static string B(bool b) { return b ? "true" : "false"; }

        public static readonly string[] Shapes = { "Rond", "Arrondi", "Carré" }, Anims = { "Anneau", "Lueur", "Pulsation", "Rebond", "Agrandir", "Aucune" }, RingColors = { "Couleur d'IXIHUB", "Vert Discord", "Blanc" };
        public int Shape, Anim, Ring;
        public bool Dim, Row;
        public int AvatarSize;
        public static readonly string[] AvatarNames = { "Petits", "Normaux", "Grands" }, Layouts = { "Liste", "Rangée" };
        public static readonly int[] AvatarSizes = { 28, 40, 75 };
        int Avatar { get { return AvatarSizes[AvatarSize]; } }
        int Slot { get { return Math.Max(Avatar, 64) + 16; } }

        // Taille de la zone vocale, en pixels à 100 % : liste haute et étroite, ou rangée large et basse.
        public int VoiceWidth { get { return Row ? 8 * Slot + 16 : BaseWidth; } }
        public int VoiceHeight { get { return Row ? Avatar + 32 + (Names ? 34 : 0) : 6 * (Avatar + 12) + 16; } }
        public int Align { get { return Corner == 6 || Corner == 7 ? 1 : Corner == 1 || Corner == 3 || Corner == 5 ? 2 : 0; } }    // 0 gauche, 1 milieu, 2 droite

        // Préréglage « Rangée de cartes » : comme les overlays de streamers, une carte par personne.
        public static void CardsPreset()
        {
            Prefs.SetInt("OverlayDisposition", 1); Prefs.SetInt("OverlayAvatar", 2); Prefs.SetInt("OverlayForme", 1);
            Prefs.SetInt("OverlayAnimation", 4); Prefs.SetInt("OverlayCouleurAnim", 1); Prefs.SetInt("OverlayGriser", 1);
            Prefs.SetInt("OverlayParle", 0); Prefs.SetInt("OverlayPseudos", 1); Prefs.SetInt("OverlayFond", 90);
            Prefs.SetInt("OverlayCoin", 7);      // en bas au milieu, comme la barre des tâches
        }

        public static void ListPreset()
        {
            Prefs.SetInt("OverlayDisposition", 0); Prefs.SetInt("OverlayAvatar", 1); Prefs.SetInt("OverlayForme", 0);
            Prefs.SetInt("OverlayAnimation", 0); Prefs.SetInt("OverlayCouleurAnim", 0); Prefs.SetInt("OverlayGriser", 0);
            Prefs.SetInt("OverlayParle", 1); Prefs.SetInt("OverlayPseudos", 1); Prefs.SetInt("OverlayFond", 60);
            if (Prefs.Int("OverlayCoin", 0) == 6 || Prefs.Int("OverlayCoin", 0) == 7) Prefs.SetInt("OverlayCoin", 0);
        }

        string Accent { get { return Ring == 1 ? "#3BA55D" : Ring == 2 ? "#FFFFFF" : Palette.Hex(Color); } }

        string AccentA(double alpha)
        {
            string h = Accent.TrimStart('#');
            return "rgba(" + Convert.ToInt32(h.Substring(0, 2), 16) + "," + Convert.ToInt32(h.Substring(2, 2), 16) + "," + Convert.ToInt32(h.Substring(4, 2), 16) + "," + alpha.ToString("0.##", CultureInfo.InvariantCulture) + ")";
        }
        // Ajouté à la page de StreamKit : fond invisible, forme des avatars, animation de celui qui parle.
        // Pour OBS : pas de zoom de fenêtre, donc la taille choisie passe par le style.
        public string ObsCss() { return Css() + (Scale != 100 ? "body{zoom:" + (Scale / 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "}" : ""); }


        public string Css()
        {
            var s = new StringBuilder("html,body,#root,#app{background:transparent!important}body{overflow:hidden!important;margin:0}::-webkit-scrollbar{display:none}");
            string a = Accent, radius = Shape == 2 ? "4px" : Shape == 1 ? "28%" : "50%";
            s.Append(".voice_avatar{width:" + Avatar + "px!important;height:" + Avatar + "px!important;border-radius:" + radius + "!important;border-color:transparent!important;object-fit:cover;transition:box-shadow .15s,transform .15s,opacity .2s,filter .2s}");
            // StreamKit fait flotter la photo à gauche dans une ligne de 50 px : avec une grande photo, ça fait un escalier.
            s.Append(".voice_avatar{float:none!important;margin:0!important;flex:none!important;box-sizing:border-box!important}" +
                     "li.voice_state{height:auto!important;min-height:0!important}.voice_username{padding-top:0!important}");
            if (!Row)
                s.Append("ul.voice_states{padding:8px!important;margin:0!important}" +
                         "li.voice_state{display:flex!important;flex-direction:row!important;align-items:center!important;margin:0 0 8px 0!important}" +
                         ".voice_username{margin:0 0 0 10px!important}");
            if (Row)
            {
                string justify = Align == 1 ? "center" : Align == 2 ? "flex-end" : "flex-start";
                int w = Slot - 8;
                s.Append("ul.voice_states{display:flex!important;flex-direction:row!important;flex-wrap:nowrap!important;justify-content:" + justify + "!important;align-items:flex-start!important;padding:12px 8px!important;margin:0!important}" +
                         "li.voice_state{display:flex!important;flex-direction:column!important;align-items:center!important;height:auto!important;margin:0 4px!important;width:" + w + "px!important}" +
                         ".voice_username{margin:7px 0 0 0!important;padding:0!important;text-align:center!important;max-width:" + w + "px!important;width:auto!important}" +
                         ".voice_username span{display:inline-block!important;max-width:" + (w - 4) + "px!important;overflow:hidden!important;text-overflow:ellipsis!important;white-space:nowrap!important;vertical-align:top;font-weight:700!important}");
            }
            const string sp = ".wrapper_speaking .voice_avatar";
            switch (Anim)
            {
                case 0: s.Append(sp + "{box-shadow:0 0 0 3px " + a + "!important}"); break;
                case 1: s.Append(sp + "{box-shadow:0 0 0 2px " + a + ",0 0 14px 5px " + AccentA(0.75) + "!important}"); break;
                case 2: s.Append("@keyframes ixipulse{0%{box-shadow:0 0 0 0 " + AccentA(0.9) + "}70%{box-shadow:0 0 0 11px " + AccentA(0) + "}100%{box-shadow:0 0 0 0 " + AccentA(0) + "}}" +
                                 sp + "{box-shadow:0 0 0 2px " + a + ";animation:ixipulse 1.1s ease-out infinite!important}"); break;
                case 3: s.Append("@keyframes ixibounce{from{transform:translateY(0)}to{transform:translateY(-5px)}}" +
                                 sp + "{box-shadow:0 0 0 2px " + a + "!important;animation:ixibounce .32s ease-in-out infinite alternate!important}"); break;
                case 4: s.Append(sp + "{box-shadow:0 0 0 2px " + a + "!important;transform:scale(1.18)!important}"); break;
                default: s.Append(sp + "{box-shadow:none!important}"); break;
            }
            if (Dim) s.Append(".voice_state:not(.wrapper_speaking) .voice_avatar{filter:brightness(.45)!important}");
            foreach (var p in CustomAvatars.List())
            {
                string data = CustomAvatars.DataUri(p.Id);
                if (data != null) s.Append("li[data-userid=\"" + p.Id + "\"] .voice_avatar{content:url(" + data + ")!important;object-fit:cover}");
                if (p.Name != "")      // pseudo perso : le vrai est masqué, le nouveau s'affiche à sa place
                    s.Append("li[data-userid=\"" + p.Id + "\"] .voice_username span{font-size:0!important}" +
                             "li[data-userid=\"" + p.Id + "\"] .voice_username span::after{content:\"" + CustomAvatars.CssText(p.Name) + "\";font-size:14px}");
            }
            if (HideMe) s.Append(".is_widget_owner{display:none!important}");
            if (HideMuted) s.Append(".self_mute,.mute,.self_deaf,.deaf{display:none!important}");
            return s.ToString();
        }

        // Aperçu avec de faux pseudos : même apparence et mêmes options que StreamKit.
        string Pill()
        {
            string op = (Background / 100.0).ToString("0.##", CultureInfo.InvariantCulture);
            return "background:rgba(30,33,36," + op + ");" + (Background < 30 ? "text-shadow:1px 1px 3px #000;" : "");
        }

        public string DemoVoice()
        {
            var people = new[] { new[] { "Toi", "#7C6CF2", "owner" }, new[] { "Max", "#E8A33D", "speaking" }, new[] { "Inès", "#3DA5E8", "" }, new[] { "Sam", "#4CC38A", "self_mute" }, new[] { "KyoKaneko_le_long", "#E86A8A", "" }, new[] { "Nao", "#B07CF2", "" } };
            var s = new StringBuilder("<!DOCTYPE html><html><head><meta charset='utf-8'><style>body{font:600 14px 'Segoe UI',sans-serif;color:#fff}ul{list-style:none;margin:0;padding:8px}li{display:flex;align-items:center;margin-bottom:8px}" +
                ".voice_avatar{border-radius:50%;border:3px solid transparent;display:flex;align-items:center;justify-content:center;font-size:" + (Avatar * 10 / 26) + "px}" +
                ".voice_username{margin-left:8px}.voice_username span{padding:4px 8px;border-radius:3px;" + Pill() + "}</style></head><body><ul class='voice_states'>");
            var custom = CustomAvatars.List();
            int next = 0;
            foreach (var p in people)
            {
                bool speaking = p[2] == "speaking";
                if (Speaking && !speaking) continue;
                string cls = "voice_state" + (speaking ? " wrapper_speaking" : "") + (p[2] == "owner" ? " is_widget_owner" : "") + (p[2] == "self_mute" ? " self_mute" : "");
                // Les photos perso remplacent les faux pseudos, pour les voir dans l'aperçu.
                string id = p[2] != "owner" && next < custom.Count ? custom[next++].Id : "0";
                s.Append("<li class='" + cls + "' data-userid='" + id + "'><div class='voice_avatar' style='background:" + p[1] + "'>" + p[0].Substring(0, 1) + "</div>");
                if (Names) s.Append("<div class='voice_username'><span>" + p[0] + "</span></div>");
                s.Append("</li>");
            }
            return s.Append("</ul></body></html>").ToString();
        }

        public string DemoChat()
        {
            var lines = new[] { new[] { "Max", "#E8A33D", "on lance une partie ?" }, new[] { "Inès", "#3DA5E8", "go, je rejoins dans 2 min" }, new[] { "Sam", "#4CC38A", "aperçu de l'overlay IXIHUB" } };
            var s = new StringBuilder("<!DOCTYPE html><html><head><meta charset='utf-8'><style>body{font:14px 'Segoe UI',sans-serif;color:#fff;padding:8px}" +
                ".m{padding:6px 9px;border-radius:4px;margin-bottom:6px;" + Pill() + "}.m b{margin-right:6px}</style></head><body>");
            foreach (var l in lines) s.Append("<div class='m'><b style='color:" + l[1] + "'>" + l[0] + "</b>" + l[2] + "</div>");
            return s.Append("</body></html>").ToString();
        }

        // Écrans : le principal d'abord.
        public static D.Rectangle[] ScreensArea()
        {
            return WF.Screen.AllScreens.OrderBy(s => s.Primary ? 0 : 1).Select(s => s.WorkingArea).ToArray();
        }

        public D.Rectangle ScreenBounds()
        {
            var all = ScreensArea();
            return all[Math.Min(Screen, all.Length - 1)];
        }

        public D.Point CornerPoint(D.Rectangle a, int w, int h, int margin)
        {
            int left = a.Left + margin, right = a.Right - w - margin;
            int top = a.Top + margin, middle = a.Top + (a.Height - h) / 2, bottom = a.Bottom - h - margin;
            switch (Corner)
            {
                case 1: return new D.Point(right, top);
                case 2: return new D.Point(left, middle);
                case 3: return new D.Point(right, middle);
                case 4: return new D.Point(left, bottom);
                case 5: return new D.Point(right, bottom);
                case 6: return new D.Point(a.Left + (a.Width - w) / 2, top);
                case 7: return new D.Point(a.Left + (a.Width - w) / 2, bottom);
                default: return new D.Point(left, top);
            }
        }

        // Prévient l'overlay qu'un réglage a changé.
        public static void Signal()
        {
            EventWaitHandle h;
            if (EventWaitHandle.TryOpenExisting(ReloadName, out h)) using (h) h.Set();
        }

        public static string RuntimeVersion()
        {
            const string id = @"\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
            foreach (var path in new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node" + id, @"HKEY_LOCAL_MACHINE\SOFTWARE" + id, @"HKEY_CURRENT_USER\Software" + id })
            {
                var v = Registry.GetValue(path, "pv", null) as string;
                if (!string.IsNullOrEmpty(v) && v != "0.0.0.0") return v;
            }
            return null;
        }

        // ----- Processus « --overlay » -----

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string path);

        public static int Run()
        {
            return Job.Own(stop =>
            {
                try
                {
                    if (!Environment.Is64BitProcess) throw new InvalidOperationException("l'overlay demande Windows 64 bits");
                    PrepareWebView2();
                }
                catch (Exception e)
                {
                    Prefs.SetText("OverlayErreur", "Les fichiers du moteur web n'ont pas pu être préparés : " + e.Message);
                    return 1;
                }
                return Start(stop);
            });
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Start(EventWaitHandle stop) { return OverlayWindow.Run(stop); }

        static byte[] Res(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }

        // Les 3 fichiers de Microsoft sont rangés dans l'exe. Les deux .NET se chargent depuis la mémoire ;
        // le chargeur natif est écrit dans le dossier d'IXIHUB, vérifié octet par octet, puis chargé.
        static void PrepareWebView2()
        {
            var cache = new System.Collections.Generic.Dictionary<string, Assembly>();
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                if (name != "Microsoft.Web.WebView2.Core" && name != "Microsoft.Web.WebView2.WinForms") return null;
                lock (cache)
                {
                    Assembly a;
                    if (!cache.TryGetValue(name, out a)) cache[name] = a = Assembly.Load(Res(name + ".dll"));
                    return a;
                }
            };
            string dir = Path.Combine(NetWatch.Dir, "webview2");
            Directory.CreateDirectory(dir);
            string loader = Path.Combine(dir, "WebView2Loader.dll");
            byte[] want = Res("WebView2Loader.dll");
            if (!File.Exists(loader) || !File.ReadAllBytes(loader).SequenceEqual(want)) File.WriteAllBytes(loader, want);
            if (!File.ReadAllBytes(loader).SequenceEqual(want)) throw new IOException("fichier WebView2Loader.dll modifié");
            if (LoadLibrary(loader) == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        }
    }

    // Photos de profil perso : une image du PC remplace la photo Discord d'une personne, repérée par son identifiant.
    public static class CustomAvatars
    {
        public class Entry { public string Id, Name, Ext; }
        public static string Dir { get { return Path.Combine(NetWatch.Dir, "avatars"); } }
        static readonly Regex IdPattern = new Regex(@"^\d{15,22}$");

        public static bool ValidId(string id) { return IdPattern.IsMatch(id ?? ""); }

        public static System.Collections.Generic.List<Entry> List()
        {
            var l = new System.Collections.Generic.List<Entry>();
            foreach (var line in (Prefs.Text("OverlayAvatarsPerso") ?? "").Split('\n'))
            {
                var p = line.Split('|');
                if (p.Length == 3 && ValidId(p[0]) && (p[2] == "png" || p[2] == "gif" || p[2] == "")) l.Add(new Entry { Id = p[0], Name = p[1] == "Sans nom" ? "" : p[1], Ext = p[2] });
            }
            return l;
        }

        static void Save(System.Collections.Generic.IEnumerable<Entry> l) { Prefs.SetText("OverlayAvatarsPerso", string.Join("\n", l.Select(e => e.Id + "|" + e.Name.Replace("|", " ").Replace("\n", " ") + "|" + e.Ext))); }

        public static string FileOf(Entry e) { return Path.Combine(Dir, e.Id + "." + e.Ext); }

        // Texte sûr dans une chaîne CSS : rien ne peut fermer la chaîne ni la balise style.
        public static string CssText(string v)
        {
            var b = new StringBuilder();
            foreach (char ch in v) { if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '_' || ch == '-' || ch == '.') b.Append(ch); else b.Append("\\" + ((int)ch).ToString("X") + " "); }
            return b.ToString();
        }

        static string Clean(string name) { name = (name ?? "").Replace("|", " ").Replace("\n", " ").Replace("\r", " ").Trim(); return name.Length > 32 ? name.Substring(0, 32) : name; }

        // Seulement le pseudo : garde la photo perso s'il y en a une.
        public static void SetName(string id, string name)
        {
            if (!ValidId(id)) throw new UpdateError("L'identifiant Discord est un nombre de 15 à 22 chiffres.");
            var l = List(); var e = l.FirstOrDefault(x => x.Id == id);
            if (e == null) { e = new Entry { Id = id, Ext = "" }; l.Add(e); }
            e.Name = Clean(name);
            Save(l.Where(x => x.Name != "" || x.Ext != ""));
        }

        public static string DataUri(string id)
        {
            var e = List().FirstOrDefault(x => x.Id == id);
            if (e == null || e.Ext == "" || !File.Exists(FileOf(e))) return null;
            return "data:image/" + e.Ext + ";base64," + Convert.ToBase64String(File.ReadAllBytes(FileOf(e)));
        }

        // Un GIF animé léger est gardé tel quel ; le reste est recadré en carré de 160 px.
        public static void Add(string id, string name, string source)
        {
            if (!ValidId(id)) throw new UpdateError("L'identifiant Discord est un nombre de 15 à 22 chiffres.");
            var info = new FileInfo(source);
            if (!info.Exists) throw new UpdateError("Image introuvable.");
            if (info.Length > 15 * 1024 * 1024) throw new UpdateError("Image trop lourde (15 Mo maximum).");
            Directory.CreateDirectory(Dir);
            foreach (var old in Directory.GetFiles(Dir, id + ".*")) File.Delete(old);
            string ext;
            if (info.Extension.Equals(".gif", StringComparison.OrdinalIgnoreCase) && info.Length <= 2 * 1024 * 1024)
            {
                using (var check = D.Image.FromFile(source)) { }      // refuse un faux GIF
                File.Copy(source, Path.Combine(Dir, id + ".gif"), true);
                ext = "gif";
            }
            else
            {
                try
                {
                    using (var img = D.Image.FromFile(source))
                    using (var bmp = new D.Bitmap(160, 160))
                    using (var g = D.Graphics.FromImage(bmp))
                    {
                        int side = Math.Min(img.Width, img.Height);
                        var from = new D.Rectangle((img.Width - side) / 2, (img.Height - side) / 2, side, side);
                        g.InterpolationMode = D.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(img, new D.Rectangle(0, 0, 160, 160), from, D.GraphicsUnit.Pixel);
                        bmp.Save(Path.Combine(Dir, id + ".png"), D.Imaging.ImageFormat.Png);
                    }
                }
                catch (OutOfMemoryException) { throw new UpdateError("Ce fichier n'est pas une image lisible (PNG, JPG, GIF ou BMP)."); }
                ext = "png";
            }
            var l = List().Where(e => e.Id != id).ToList();
            var before = List().FirstOrDefault(e => e.Id == id);
            l.Add(new Entry { Id = id, Name = string.IsNullOrWhiteSpace(name) && before != null ? before.Name : Clean(name), Ext = ext });
            Save(l);
        }

        public static void Remove(string id)
        {
            foreach (var e in List().Where(x => x.Id == id)) if (e.Ext != "" && File.Exists(FileOf(e))) File.Delete(FileOf(e));
            Save(List().Where(e => e.Id != id));
        }
    }

    public class OverlayPage : PageBase
    {
        readonly CheckBox on = Ui.Switch("Overlay activé", false);
        readonly TextBlock status = Ui.T("", 12.5, "Soft");
        readonly TextBox link = Box(), chatLink = Box();
        readonly TextBlock linkText = Ui.T("", 12.5, "Soft");
        readonly StackPanel choices = new StackPanel();

        public OverlayPage() : base("Overlay Discord", "Qui parle et les nouveaux messages, par-dessus tes jeux. Transparent, et la souris passe au travers.")
        {
            Actions.Children.Add(Ui.Btn("Aperçu 20 s", "", false, Preview));
            Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(Ui.T("Overlay", 14, "Text", true), status), on), 14));
            on.Click += (s, e) => Host.Do(SetOn);

            Section("Salon Discord");
            var save = Ui.Btn("Enregistrer", null, true, () => Host.Do(SaveLinks));
            Body.Children.Add(Ui.Card(Ui.Stack(
                Ui.T("Lien du salon vocal", 14, "Text", true),
                Ui.T("Dans Discord : clic droit sur le salon vocal, puis « Copier le lien ». Colle-le ici.", 12.5, "Soft"),
                Ui.At(link, 0, 10, 0, 0),
                Ui.At(Ui.T("Salon du chat (facultatif, sinon le chat du salon vocal)", 13, "Text", true), 0, 14, 0, 0),
                Ui.At(chatLink, 0, 6, 0, 0),
                Ui.At(Ui.Line(null, linkText, save), 0, 12, 0, 0),
                Ui.At(Ui.T("Discord doit être ouvert sur ce PC. La première fois, Discord te demande d'autoriser StreamKit, son outil officiel : accepte. IXIHUB ne lit jamais ton compte.", 12.5, "Soft"), 0, 10, 0, 0)), 14));

            Body.Children.Add(choices);
            Build();
        }

        static TextBox Box()
        {
            return new TextBox { FontSize = 13, Padding = new Thickness(8, 6, 8, 6), Background = Ui.B("Page"), Foreground = Ui.B("Text"), CaretBrush = Ui.B("Text"), BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(1) };
        }

        void Section(string title) { Body.Children.Add(Ui.At(Ui.T(title, 15, "Text", true), 0, 14, 0, 10)); }

        void Build()
        {
            var c = OverlaySettings.Load();
            choices.Children.Clear();
            Head("Ce qui s'affiche");
            Toggle("Qui parle", "Le salon vocal : avatar et pseudo.", "OverlayVoix", c.Voice);
            Toggle("Seulement ceux qui parlent", "Sinon tout le salon. Rien ne s'affiche quand personne ne parle.", "OverlayParle", c.Speaking);
            Toggle("Me cacher moi-même", "Tu ne te vois pas dans la liste.", "OverlayCacherMoi", c.HideMe);
            Toggle("Cacher les micros coupés", "Les gens muets ou en sourdine disparaissent.", "OverlayCacherMuets", c.HideMuted);
            Toggle("Afficher les pseudos", "Sinon seulement les avatars.", "OverlayPseudos", c.Names);
            Toggle("Nouveaux messages", "Le chat du salon, sous la liste vocale.", "OverlayChat", c.Chat);
            Pick("Effacer les messages après", new[] { "Jamais", "10 s", "30 s", "1 min" }, Array.IndexOf(OverlaySettings.Fades, c.Fade), i => Prefs.SetInt("OverlayEffacer", OverlaySettings.Fades[i]));

            Head("Apparence");
            Pick("Taille", OverlaySettings.Scales.Select(v => v + " %").ToArray(), Array.IndexOf(OverlaySettings.Scales, c.Scale), i => Prefs.SetInt("OverlayTaille", OverlaySettings.Scales[i]));
            Pick("Fond derrière les pseudos", new[] { "Invisible", "Léger", "Moyen", "Foncé" }, Array.IndexOf(OverlaySettings.Backgrounds, c.Background), i => Prefs.SetInt("OverlayFond", OverlaySettings.Backgrounds[i]));

            Head("Avatars et animation");
            var presets = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            presets.Children.Add(Ui.At(Ui.Btn("Rangée de cartes", "", true, () => { OverlaySettings.CardsPreset(); Changed(); Host.Say("Rangée de cartes : grands avatars côte à côte, pseudo dessous, assombris quand ils ne parlent pas. « Aperçu 20 s » pour voir."); }), -8, 0, 8, 6));
            presets.Children.Add(Ui.At(Ui.Btn("Liste discrète", "", false, () => { OverlaySettings.ListPreset(); Changed(); Host.Say("Liste discrète : petits ronds l'un sous l'autre, seulement ceux qui parlent."); }), -8, 0, 8, 6));
            choices.Children.Add(Ui.Card(Ui.Stack(Ui.T("Styles tout prêts", 14, "Text", true), Ui.T("Un clic règle tout d'un coup. Tu peux ensuite changer chaque détail plus bas.", 12.5, "Soft"), presets), 14));
            Pick("Disposition", new[] { "Liste (l'un sous l'autre)", "Rangée (côte à côte, pseudo dessous)" }, c.Row ? 1 : 0, i => Prefs.SetInt("OverlayDisposition", i));
            Pick("Taille des photos de profil", OverlaySettings.AvatarNames, c.AvatarSize, i => Prefs.SetInt("OverlayAvatar", i));
            Pick("Forme des photos de profil", OverlaySettings.Shapes, c.Shape, i => Prefs.SetInt("OverlayForme", i));
            Pick("Animation quand quelqu'un parle", OverlaySettings.Anims, c.Anim, i => Prefs.SetInt("OverlayAnimation", i));
            Pick("Couleur de l'animation", OverlaySettings.RingColors, c.Ring, i => Prefs.SetInt("OverlayCouleurAnim", i));
            Toggle("Griser ceux qui ne parlent pas", "Les autres sont assombris : on voit tout de suite qui parle.", "OverlayGriser", c.Dim);
            choices.Children.Add(Ui.Card(Ui.T("« Aperçu 20 s », en haut, montre le résultat avec de faux pseudos. La couleur d'IXIHUB se choisit dans Paramètres.", 12.5, "Soft"), 14));

            Head("Photos et pseudos perso");
            var list = new StackPanel();
            foreach (var e in CustomAvatars.List())
            {
                var entry = e;
                UIElement pic = Ui.Icon("", 20, "Soft");
                if (e.Ext != "") try
                {
                    var bi = new System.Windows.Media.Imaging.BitmapImage();
                    bi.BeginInit(); bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; bi.UriSource = new Uri(CustomAvatars.FileOf(e)); bi.DecodePixelWidth = 80; bi.EndInit();
                    pic = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(8), Background = new ImageBrush(bi) { Stretch = Stretch.UniformToFill } };
                }
                catch (Exception) { }
                ((FrameworkElement)pic).Margin = new Thickness(0, 0, 12, 0);
                var remove = Ui.Btn("Retirer", null, false, () => { CustomAvatars.Remove(entry.Id); Changed(); Host.Say("Retiré : sa photo et son pseudo Discord reviennent."); });
                string what = (e.Ext == "gif" ? "GIF animé" : e.Ext == "png" ? "photo perso" : "photo Discord") + " · " + (e.Name != "" ? "pseudo perso" : "pseudo Discord");
                list.Children.Add(Ui.At(Ui.Line(pic, Ui.Stack(Ui.T(e.Name != "" ? e.Name : "Pseudo inchangé", 13.5, "Text", true), Ui.T("Identifiant " + e.Id + " · " + what, 12, "Soft")), remove), 0, 0, 0, 8));
            }
            if (list.Children.Count == 0) list.Children.Add(Ui.At(Ui.T("Aucune pour l'instant.", 12.5, "Soft"), 0, 0, 0, 8));
            var who = Box(); var label = Box();
            var rename = Ui.Btn("Changer seulement le pseudo", null, false, () =>
            {
                string id = (who.Text ?? "").Trim();
                if (!CustomAvatars.ValidId(id)) { Host.Say("Colle d'abord l'identifiant Discord de la personne : un nombre de 15 à 22 chiffres."); return; }
                if (string.IsNullOrWhiteSpace(label.Text)) { Host.Say("Écris le pseudo à afficher."); return; }
                CustomAvatars.SetName(id, label.Text); Changed(); Host.Say("Pseudo changé. « Aperçu 20 s » pour le voir.");
            });
            var add = Ui.Btn("Choisir une image", "", true, () => Host.Do(() => AddAvatar(who.Text, label.Text)));
            choices.Children.Add(Ui.Card(Ui.Stack(
                Ui.T("Changer la photo ou le pseudo de quelqu'un", 14, "Text", true),
                Ui.T("Ils s'affichent à la place des vrais, dans l'overlay, l'aperçu et OBS. Seulement chez toi : rien ne change sur Discord.", 12.5, "Soft"),
                Ui.At(list, 0, 12, 0, 4),
                Ui.T("Identifiant Discord de la personne", 13, "Text", true),
                Ui.T("Dans Discord : Paramètres, Avancés, active « Mode développeur ». Puis clic droit sur la personne, « Copier l'identifiant de l'utilisateur ».", 12, "Soft"),
                Ui.At(who, 0, 6, 0, 0),
                Ui.At(Ui.T("Pseudo à afficher (vide = son vrai pseudo)", 13, "Text", true), 0, 10, 0, 0),
                Ui.At(label, 0, 6, 0, 0),
                Ui.At(Ui.Row(Ui.At(add, -8, 0, 8, 0), rename), 0, 12, 0, 0)), 14));

            Head("Position");
            int screens = OverlaySettings.ScreensArea().Length;
            if (screens > 1) Pick("Écran", Enumerable.Range(1, screens).Select(n => n == 1 ? "Écran 1 (principal)" : "Écran " + n).ToArray(), Math.Min(c.Screen, screens - 1), i => { Prefs.SetInt("OverlayEcran", i); if (c.Corner == OverlaySettings.Custom) Prefs.SetInt("OverlayCoin", 0); });
            var corners = OverlaySettings.Corners.Concat(c.Corner == OverlaySettings.Custom ? new[] { "Où tu l'as mis" } : new string[0]).ToArray();
            Pick("Emplacement", corners, c.Corner, i => Prefs.SetInt("OverlayCoin", i));
            choices.Children.Add(Ui.Card(Ui.T("Pour le placer à la souris : Ctrl+Alt+P, glisse la barre du bas, puis Ctrl+Alt+P pour le figer." + (Prefs.Int("OverlayRaccourciPris", 0) == 1 ? " Attention : un autre programme utilise déjà Ctrl+Alt+P." : ""), 12.5, "Soft"), 14));

            Head("Pour OBS");
            if (!c.HasLink) choices.Children.Add(Ui.Card(Ui.T("Enregistre d'abord le lien du salon : les liens pour OBS apparaîtront ici.", 12.5, "Soft"), 14));
            else
            {
                var obs = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
                if (c.VoiceUrl() != null) obs.Children.Add(Ui.At(Ui.Btn("Copier le lien vocal", "", true, () => Copy(c.VoiceUrl(), "Lien vocal copié. Dans OBS : Sources, +, Navigateur, colle-le dans « URL ». Taille conseillée : " + (c.VoiceWidth * c.Scale / 100) + " × " + (c.VoiceHeight * c.Scale / 100) + ".")), -8, 0, 8, 6));
                obs.Children.Add(Ui.At(Ui.Btn("Copier le lien du chat", "", false, () => Copy(c.ChatUrl(), "Lien du chat copié. Dans OBS : Sources, +, Navigateur, colle-le dans « URL ». Taille conseillée : " + (OverlaySettings.BaseWidth * c.Scale / 100) + " × " + (OverlaySettings.ChatHeight * c.Scale / 100) + ".")), -8, 0, 8, 6));
                obs.Children.Add(Ui.At(Ui.Btn("Copier le style", "", false, () => Copy(c.ObsCss(), "Style copié. Dans OBS, colle-le dans « CSS personnalisé » de la source : fond transparent, me cacher, couleur d'IXIHUB.")), -8, 0, 8, 6));
                choices.Children.Add(Ui.Card(Ui.Stack(Ui.T("Afficher l'overlay dans ton stream", 14, "Text", true),
                    Ui.T("Les mêmes réglages que plus haut. OBS doit tourner sur ce PC, avec Discord ouvert ; la première fois, Discord demande d'autoriser StreamKit.", 12.5, "Soft"), obs), 14));
            }

            Head("Quand l'afficher");
            Pick("Afficher", new[] { "Tout le temps", "Pendant une session de jeu" }, c.When, i => Prefs.SetInt("OverlayQuand", i));
            Toggle("Cacher quand Discord est devant", "Inutile de voir l'overlay par-dessus Discord lui-même.", "OverlayCacheDiscord", c.HideOnDiscord);
            choices.Children.Add(Ui.Card(Ui.T("Ctrl+Alt+O l'affiche ou le cache à tout moment. Il apparaît sur les jeux en plein écran fenêtré (« borderless ») ; en plein écran exclusif, Windows ne laisse aucune fenêtre passer devant le jeu.", 12.5, "Soft"), 14));
        }

        async Task AddAvatar(string id, string name)
        {
            id = (id ?? "").Trim();
            if (!CustomAvatars.ValidId(id)) { Host.Say("Colle d'abord l'identifiant Discord de la personne : un nombre de 15 à 22 chiffres."); return; }
            var pick = new Microsoft.Win32.OpenFileDialog { Title = "Choisis une image", Filter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp" };
            if (pick.ShowDialog() != true) return;
            string file = pick.FileName;
            await Host.Busy("Préparation de l'image...", () => { CustomAvatars.Add(id, name, file); return 0; });
            Changed();
            Host.Say("Photo ajoutée. « Aperçu 20 s » pour la voir.");
        }

        void Copy(string text, string done)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { Clipboard.SetText(text); Host.Say(done); }
            catch (COMException) { Host.Say("Le presse-papiers est occupé : réessaie."); }
        }

        void Head(string title) { choices.Children.Add(Ui.At(Ui.T(title, 15, "Text", true), 0, 14, 0, 10)); }

        void Toggle(string title, string text, string pref, bool value)
        {
            var sw = Ui.Switch(title, value);
            sw.Click += (s, e) => { Prefs.SetInt(pref, sw.IsChecked == true ? 1 : 0); Changed(); };
            choices.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(Ui.T(title, 14, "Text", true), Ui.T(text, 12.5, "Soft")), sw), 14));
        }

        void Pick(string title, string[] labels, int current, Action<int> set)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            for (int i = 0; i < labels.Length; i++)
            {
                int n = i;
                bool sel = i == current;
                var b = new Button { Style = Ui.S(sel ? "BtnPrimary" : "Btn"), Margin = new Thickness(0, 0, 8, 6), Content = Ui.T(labels[i], 13, sel ? "OnAccent" : "Text") };
                System.Windows.Automation.AutomationProperties.SetName(b, title + " : " + labels[i]);
                b.Click += (s, e) => { set(n); Changed(); };
                row.Children.Add(b);
            }
            choices.Children.Add(Ui.Card(Ui.Stack(Ui.T(title, 14, "Text", true), row), 14));
        }

        void Changed()
        {
            OverlaySettings.Signal();
            double y = Host == null ? 0 : ScrollOffset();
            Build();
            Dispatcher.BeginInvoke((Action)(() => RestoreScroll(y)), System.Windows.Threading.DispatcherPriority.Loaded);
            Sync();
        }

        ScrollViewer Scroller()
        {
            DependencyObject p = this;
            while (p != null && !(p is ScrollViewer)) p = VisualTreeHelper.GetParent(p);
            return p as ScrollViewer;
        }
        double ScrollOffset() { var s = Scroller(); return s == null ? 0 : s.VerticalOffset; }
        void RestoreScroll(double y) { var s = Scroller(); if (s != null) s.ScrollToVerticalOffset(y); }

        public override Task OnShow()
        {
            var c = OverlaySettings.Load();
            link.Text = c.Link;
            chatLink.Text = c.ChatLink;
            Sync();
            return Task.FromResult(0);
        }

        void Sync()
        {
            bool running = OverlaySettings.Job.Running;
            on.IsChecked = running;
            var c = OverlaySettings.Load();
            string error = Prefs.Text("OverlayErreur");
            if (OverlaySettings.RuntimeVersion() == null) { status.Text = "Le moteur web d'Edge (WebView2) n'est pas installé : l'overlay ne peut pas marcher."; status.Foreground = Ui.B("Warn"); }
            else if (!running && !string.IsNullOrEmpty(error)) { status.Text = error; status.Foreground = Ui.B("Warn"); }
            else if (!running) { status.Text = "Coupé. Allumé, il démarre avec Windows et utilise environ 300 Mo de mémoire."; status.Foreground = Ui.B("Soft"); }
            else if (!c.HasLink) { status.Text = "En marche, mais il manque le lien du salon : colle-le plus bas. « Aperçu » montre déjà à quoi il ressemble."; status.Foreground = Ui.B("Warn"); }
            else { status.Text = "En marche. Ctrl+Alt+O pour l'afficher ou le cacher, Ctrl+Alt+P pour le déplacer."; status.Foreground = Ui.B("Good"); }
            string g, ch;
            bool ok = OverlaySettings.Parse(c.Link, out g, out ch);
            linkText.Text = c.Link == "" ? "Aucun salon pour l'instant." : ok ? "Salon enregistré." : "Ce lien n'est pas un lien de salon Discord.";
            linkText.Foreground = Ui.B(c.Link != "" && !ok ? "Warn" : "Soft");
        }

        Task SaveLinks()
        {
            string g, c;
            string a = link.Text.Trim(), b = chatLink.Text.Trim();
            if (a != "" && !OverlaySettings.Parse(a, out g, out c)) { Host.Say("Le lien du salon vocal doit ressembler à https://discord.com/channels/123.../456..."); return Task.FromResult(0); }
            if (b != "" && !OverlaySettings.Parse(b, out g, out c)) { Host.Say("Le lien du salon du chat doit ressembler à https://discord.com/channels/123.../456..."); return Task.FromResult(0); }
            Prefs.SetText("OverlayLien", a);
            Prefs.SetText("OverlayLienChat", b);
            OverlaySettings.Signal();
            Changed();
            Host.Say(a == "" && b == "" ? "Lien retiré." : OverlaySettings.Job.Running ? "Salon enregistré : l'overlay se recharge." : "Salon enregistré. Allume l'overlay en haut de la page.");
            return Task.FromResult(0);
        }

        async Task SetOn()
        {
            bool want = on.IsChecked == true;
            if (want && OverlaySettings.RuntimeVersion() == null) { on.IsChecked = false; Host.Say("Le moteur web d'Edge (WebView2) manque sur ce PC."); return; }
            if (want) Prefs.SetText("OverlayErreur", "");
            await Host.Busy(want ? "Démarrage de l'overlay..." : "Arrêt de l'overlay...", () =>
            {
                if (want) { OverlaySettings.Job.Start(); Thread.Sleep(1500); } else OverlaySettings.Job.Stop();
                return 0;
            });
            Sync();
            string error = Prefs.Text("OverlayErreur");
            if (want && !string.IsNullOrEmpty(error)) Host.Say(error);
            else Host.Say(OverlaySettings.Job.Running == want ? (want ? "Overlay allumé." + (OverlaySettings.Load().HasLink ? "" : " Colle le lien du salon pour le remplir.") : "Overlay coupé.") : "Le changement n'a pas pu être fait.");
        }

        void Preview()
        {
            if (!OverlaySettings.Job.Running) { Host.Say("Allume d'abord l'overlay, en haut de la page."); return; }
            Prefs.SetText("OverlayApercu", DateTime.Now.AddSeconds(20).Ticks.ToString(CultureInfo.InvariantCulture));
            OverlaySettings.Signal();
            Host.Say("Aperçu pendant 20 secondes, avec de faux pseudos.");
        }
    }
}
