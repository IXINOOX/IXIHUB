// Overlay Discord : réglages et lancement du processus « --overlay ».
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
        public int Fade, Background, Scale, Screen, Corner, X, Y, When, Color, Anchor, AnchorWidth;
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
            c.Anchor = Math.Max(0, Math.Min(2, Prefs.Int("OverlayAncre", c.Row ? 1 : 0)));
            c.AnchorWidth = Math.Max(0, Prefs.Int("OverlayAncreLargeur", 0));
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

        public void SavePosition() { Prefs.SetInt("OverlayCoin", Corner); Prefs.SetInt("OverlayX", X); Prefs.SetInt("OverlayY", Y); Prefs.SetInt("OverlayAncre", Anchor); Prefs.SetInt("OverlayAncreLargeur", AnchorWidth); }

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
        public static readonly string[] AvatarNames = { "Petites", "Normales", "Grandes" };
        public static readonly int[] AvatarSizes = { 28, 40, 75 };
        int Avatar { get { return AvatarSizes[AvatarSize]; } }
        int Slot { get { return Math.Max(Avatar, 64) + 16; } }

        // Taille de la zone vocale, en pixels à 100 % : liste haute et étroite, ou rangée large et basse.
        public int VoiceWidth { get { return Row ? 8 * Slot + 16 : BaseWidth; } }
        public int VoiceHeight { get { return Row ? Avatar + 32 + (Names ? 34 : 0) : 6 * (Avatar + 12) + 16; } }
        // Placé à la souris : garde l'alignement d'avant, et le même point fixe si la largeur change ensuite.
        public int CustomX(int width) { return X + (AnchorWidth > 0 ? (AnchorWidth - width) * Anchor / 2 : 0); }
        public int Align { get { return Corner == Custom ? Anchor : Corner == 6 || Corner == 7 ? 1 : Corner == 1 || Corner == 3 || Corner == 5 ? 2 : 0; } }    // 0 gauche, 1 milieu, 2 droite

        // Modèles en un clic : 0 liste, 1 rangée, 2 cartes de streamer. Ne touche ni aux personnes affichées ni aux textes.
        static readonly int[][] Looks = { new[] { 0, 1, 0, 0, 0, 0 }, new[] { 1, 1, 0, 0, 0, 0 }, new[] { 1, 2, 1, 4, 1, 1 } };
        public int Look      // -1 : réglé à la main
        {
            get
            {
                var now = new[] { Row ? 1 : 0, AvatarSize, Shape, Anim, Ring, Dim ? 1 : 0 };
                return Array.FindIndex(Looks, l => l.SequenceEqual(now));
            }
        }
        public static void SetLook(int n)
        {
            var keys = new[] { "OverlayDisposition", "OverlayAvatar", "OverlayForme", "OverlayAnimation", "OverlayCouleurAnim", "OverlayGriser" };
            for (int i = 0; i < keys.Length; i++) Prefs.SetInt(keys[i], Looks[n][i]);
            int corner = Prefs.Int("OverlayCoin", 0);
            if (n == 0 && (corner == 6 || corner == 7)) Prefs.SetInt("OverlayCoin", corner == 6 ? 0 : 4);      // une liste se lit mieux sur un bord
            if (n > 0 && corner != Custom && corner != 6) Prefs.SetInt("OverlayCoin", 7);                      // une rangée : en bas au milieu
        }

        public string Accent { get { return Ring == 1 ? "#3BA55D" : Ring == 2 ? "#FFFFFF" : Palette.Hex(Color); } }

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
            s.Append(Crowd());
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

        // Beaucoup de monde : tout rétrécit pour tenir dans la même zone (32 personnes en rangée, 24 en liste).
        string Crowd()
        {
            const string ul = "ul.voice_states:has(>li:nth-child(";
            if (Row)
                return "li.voice_state{flex:none!important}" + ul + "9)){zoom:.666}" +
                       ul + "13)){zoom:.5;flex-wrap:wrap!important;align-content:flex-start!important}";
            return ul + "7)){zoom:.666}" + ul + "10)){zoom:.5}" +
                   ul + "13)){display:flex!important;flex-direction:column!important;flex-wrap:wrap!important;align-content:flex-start!important;box-sizing:border-box!important;height:" + 2 * VoiceHeight + "px!important}" +
                   ul + "13))>li{flex:none!important;width:300px!important}" +
                   ul + "13)) .voice_username span{display:inline-block;max-width:200px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;vertical-align:middle}";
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

    // Petites listes « nom|valeur » gardées dans les préférences : salons favoris et styles.
    public class Kept
    {
        public string Name, Value;
        public const string Channels = "OverlaySalons", Styles = "OverlayStyles";

        public static System.Collections.Generic.List<Kept> List(string pref)
        {
            return (Prefs.Text(pref) ?? "").Split('\n').Select(l => l.Split('|')).Where(p => p.Length == 2 && p[0] != "" && p[1] != "").Select(p => new Kept { Name = p[0], Value = p[1] }).ToList();
        }
        static void Save(string pref, System.Collections.Generic.IEnumerable<Kept> l) { Prefs.SetText(pref, string.Join("\n", l.Select(k => k.Name + "|" + k.Value))); }
        static string Clean(string s) { return (s ?? "").Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Trim(); }

        // Même nom : remplacé.
        public static void Add(string pref, string name, string value)
        {
            name = Clean(name);
            Save(pref, List(pref).Where(k => !k.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase)).Concat(new[] { new Kept { Name = name, Value = Clean(value) } }));
        }
        public static void Remove(string pref, string name) { Save(pref, List(pref).Where(k => k.Name != name)); }

        // Un style : tout ce qui change l'apparence, sans la position ni les personnes.
        static readonly string[] Look = { "OverlayDisposition", "OverlayAvatar", "OverlayForme", "OverlayAnimation", "OverlayCouleurAnim", "OverlayGriser", "OverlayTaille", "OverlayFond", "OverlayPseudos" };
        public static string Style(OverlaySettings c) { return string.Join(" ", new[] { c.Row ? 1 : 0, c.AvatarSize, c.Shape, c.Anim, c.Ring, c.Dim ? 1 : 0, c.Scale, c.Background, c.Names ? 1 : 0 }); }
        public static void Apply(string style)
        {
            var v = style.Split(' ');
            int n;
            if (v.Length != Look.Length || !v.All(x => int.TryParse(x, out n))) return;
            for (int i = 0; i < v.Length; i++) Prefs.SetInt(Look[i], int.Parse(v[i]));       // valeurs hors limites : corrigées à la lecture
        }

        // Le salon favori qui suit celui d'aujourd'hui, ou null s'il n'y a rien à changer.
        public static Kept NextChannel(string link)
        {
            var l = List(Channels);
            if (l.Count == 0) return null;
            int at = l.FindIndex(k => k.Value == link);
            var next = l[(at + 1) % l.Count];
            return next.Value == link ? null : next;
        }
    }

    // Les gens vus dans le salon, donnés par la page de StreamKit affichée sur ce PC. Effacés quand l'overlay s'arrête.
    public static class Present
    {
        public class Person { public string Id, Name; }
        public const string Pref = "OverlayPresents";

        public static System.Collections.Generic.List<Person> List()
        {
            return Parse(Prefs.Text(Pref));
        }
        public static System.Collections.Generic.List<Person> Parse(string text)
        {
            var l = new System.Collections.Generic.List<Person>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                int i = line.IndexOf('|');
                if (i > 0 && CustomAvatars.ValidId(line.Substring(0, i)) && !l.Any(p => p.Id == line.Substring(0, i))) l.Add(new Person { Id = line.Substring(0, i), Name = line.Substring(i + 1).Trim() });
            }
            return l;
        }
        // Les derniers vus restent : en mode « seulement ceux qui parlent », StreamKit ne montre pas les autres.
        public static string Merge(string before, string now)
        {
            var l = Parse(now);
            l.AddRange(Parse(before).Where(p => !l.Any(o => o.Id == p.Id)));
            return string.Join("\n", l.Take(30).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).Select(p => p.Id + "|" + p.Name.Replace("\n", " ")));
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
}
