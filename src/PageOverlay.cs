// Page « Overlay Discord » : l'interrupteur, un aperçu, puis les réglages rangés en 5 onglets courts.
using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace IXIHUB
{
    public class OverlayPage : PageBase
    {
        readonly CheckBox on = Ui.Switch("Overlay activé", false);
        readonly Hero hero;
        readonly StackPanel channel = new StackPanel(), choices = new StackPanel();
        readonly Border preview = new Border();
        readonly TabBar tabs;
        bool changeLink, byId;
        string seen = "";       // personnes affichées dans l'onglet
        readonly System.Windows.Threading.DispatcherTimer people = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        string personId = "", personName = "";       // saisie en cours dans l'onglet Personnes

        public OverlayPage() : base("Overlay Discord", "Qui parle, par-dessus tes jeux.")
        {
            Body.Children.Add(hero = new Hero("Overlay", "", on));
            hero.Under.Children.Add(channel);
            on.Click += (s, e) => Host.Do(SetOn);
            Body.Children.Add(preview);
            Body.Children.Add(tabs = new TabBar(Build, "Style", "Personnes", "Position", "Stream", "Options"));
            Body.Children.Add(choices);
            people.Tick += (s, e) => { if (tabs.Current == 1 && !choices.IsKeyboardFocusWithin && (Prefs.Text(Present.Pref) ?? "") != seen) Build(); };
            Build();
        }

        // ----- Briques de la page -----

        static TextBox Box(string text, string name)
        {
            var b = new TextBox { Text = text, FontSize = 13, Padding = new Thickness(8, 6, 8, 6), Background = Ui.B("Page"), Foreground = Ui.B("Text"), CaretBrush = Ui.B("Text"), BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(1) };
            AutomationProperties.SetName(b, name);
            return b;
        }

        void Group(params UIElement[] rows) { choices.Children.Add(Rows(rows)); }

        Grid Pick(string title, string[] labels, int current, Action<int> set)
        {
            var row = new WrapPanel();
            for (int i = 0; i < labels.Length; i++)
            {
                int n = i;
                row.Children.Add(Small(labels[i], title + " : " + labels[i], i == current, () => { set(n); Changed(); }));
            }
            return Named(title, row);
        }

        Grid Pick(string title, string[] labels, int current, string pref) { return Pick(title, labels, current, i => Prefs.SetInt(pref, i)); }

        Grid Toggle(string title, string pref, bool value)
        {
            var sw = Ui.Switch(title, value);
            sw.Click += (s, e) => { Prefs.SetInt(pref, sw.IsChecked == true ? 1 : 0); Changed(); };
            var t = Ui.T(title, 13.5);
            t.VerticalAlignment = VerticalAlignment.Center;
            return Ui.Line(null, t, sw);
        }

        void Note(string text) { choices.Children.Add(Hint(text)); }

        // ----- Contenu -----

        void Build()
        {
            var c = OverlaySettings.Load();
            BuildChannel(c);
            preview.Child = Scene(c);
            choices.Children.Clear();
            switch (tabs.Current)
            {
                case 0: Look(c); break;
                case 1: People(c); break;
                case 2: Position(c); break;
                case 3: Stream(c); break;
                default: Options(c); break;
            }
        }

        void BuildChannel(OverlaySettings c)
        {
            channel.Children.Clear();
            string g, ch;
            bool ok = OverlaySettings.Parse(c.Link, out g, out ch);
            if (ok && !changeLink)
            {
                var kept = Kept.List(Kept.Channels);
                var now = kept.FirstOrDefault(k => k.Value == c.Link);
                var row = new WrapPanel();
                foreach (var k in kept)
                {
                    var one = k;
                    row.Children.Add(Small(k.Name, "Salon : " + k.Name, k == now, () => { if (one != now) SaveLink("OverlayLien", one.Value, true); }));
                }
                if (now == null) row.Children.Add(Small("Salon actuel", "Salon actuel", true, () => { }));
                var right = Ui.Row(now == null
                    ? Do("Garder en favori", () => KeepChannel(c.Link))
                    : Do("Oublier", "Oublier le salon " + now.Name, () => { Kept.Remove(Kept.Channels, now.Name); Build(); Host.Say("Retiré des favoris. L'overlay reste sur ce salon."); }),
                    Do("Autre salon", () => { changeLink = true; Build(); }));
                channel.Children.Add(new Border { Height = 1, Background = Ui.B("Line"), Margin = new Thickness(0, 12, 0, 8) });
                channel.Children.Add(Ui.Line(null, Named("Salon vocal", row), right));
                if (kept.Count > 1) channel.Children.Add(Ui.At(Ui.T(Prefs.Int("OverlayRaccourciSalonPris", 0) == 1 ? "Ctrl+Alt+S est déjà pris par un autre programme." : "En jeu, Ctrl+Alt+S passe au salon suivant.", 12.5, "Soft"), 150, 2, 0, 0));
                return;
            }
            var link = Box(c.Link, "Lien du salon vocal");
            var save = Ui.Btn("Enregistrer", null, true, () => SaveLink("OverlayLien", link.Text, true));
            channel.Children.Add(Ui.At(Ui.T("Dans Discord : clic droit sur ton salon vocal, « Copier le lien », puis colle-le ici.", 12.5, "Soft"), 0, 12, 0, 6));
            channel.Children.Add(Ui.Line(null, link, ok ? (UIElement)Ui.Row(save, Do("Annuler", "Garder le salon actuel", () => { changeLink = false; Build(); })) : save));
            if (!ok) channel.Children.Add(Ui.At(Ui.T("La première fois, Discord demande d'autoriser StreamKit, son outil officiel : accepte. IXIHUB ne lit jamais ton compte.", 12, "Soft"), 0, 8, 0, 0));
        }

        void Look(OverlaySettings c)
        {
            var styles = Kept.List(Kept.Styles);
            string style = Kept.Style(c);
            var mine = new WrapPanel();
            foreach (var k in styles) { var one = k; mine.Children.Add(Small(k.Name, "Style : " + k.Name, k.Value == style, () => { Kept.Apply(one.Value); Changed(); })); }
            var current = styles.FirstOrDefault(k => k.Value == style);
            if (styles.Count == 0) mine.Children.Add(Ui.At(Ui.T("Aucun pour l'instant.", 12.5, "Soft"), 0, 9, 0, 0));
            Group(
                Pick("Modèle", new[] { "Liste", "Rangée", "Cartes de streamer" }, c.Look, OverlaySettings.SetLook),
                Ui.Line(null, Named("Mes styles", mine), current == null
                    ? Do("Garder ce style", () => KeepStyle(style))
                    : Do("Retirer", "Retirer le style " + current.Name, () => { Kept.Remove(Kept.Styles, current.Name); Build(); Host.Say("Style retiré de ta liste."); })));
            Group(
                Pick("Disposition", new[] { "Empilés", "Côte à côte" }, c.Row ? 1 : 0, "OverlayDisposition"),
                Pick("Photos", OverlaySettings.AvatarNames, c.AvatarSize, "OverlayAvatar"),
                Pick("Forme", OverlaySettings.Shapes, c.Shape, "OverlayForme"),
                Pick("Quand ça parle", OverlaySettings.Anims, c.Anim, "OverlayAnimation"),
                Pick("Couleur", OverlaySettings.RingColors, c.Ring, "OverlayCouleurAnim"),
                Pick("Taille générale", OverlaySettings.Scales.Select(v => v + " %").ToArray(), Array.IndexOf(OverlaySettings.Scales, c.Scale), i => Prefs.SetInt("OverlayTaille", OverlaySettings.Scales[i])),
                Toggle("Assombrir ceux qui ne parlent pas", "OverlayGriser", c.Dim));
        }

        void People(OverlaySettings c)
        {
            Group(
                Pick("Afficher", new[] { "Tout le salon", "Seulement ceux qui parlent" }, c.Speaking ? 1 : 0, "OverlayParle"),
                Toggle("Afficher les pseudos", "OverlayPseudos", c.Names),
                Toggle("Me cacher", "OverlayCacherMoi", c.HideMe),
                Toggle("Cacher les micros coupés", "OverlayCacherMuets", c.HideMuted));

            seen = Prefs.Text(Present.Pref) ?? "";
            var here = Present.Parse(seen);
            var custom = CustomAvatars.List();
            var rows = here.Select(p => PersonRow(p.Id, p.Name, custom.FirstOrDefault(e => e.Id == p.Id)))
                .Concat(custom.Where(e => !here.Any(p => p.Id == e.Id)).Select(e => PersonRow(e.Id, null, e))).ToList();
            choices.Children.Add(Label("Photos et pseudos perso"));
            if (here.Count == 0)
                rows.Insert(0, Item(!OverlaySettings.Job.Running ? "Allume l'overlay pour voir les gens du salon" : "Personne n'a été repéré pour l'instant",
                    c.Speaking ? "Ils apparaissent ici dès qu'ils parlent." : "Ils apparaissent ici quand ils sont dans le salon.", null, Glyph("\uE716")));
            rows.Add(Item("Quelqu'un manque ?", "Ajoute-le avec son identifiant Discord.", Do(byId ? "Fermer" : "Ajouter", "Ajouter avec un identifiant", () => { byId = !byId; Build(); })));
            Group(rows.ToArray());
            if (byId)
            {
                var id = Box(personId, "Identifiant Discord");
                id.TextChanged += (s, e) => personId = id.Text;
                var label = Box(personName, "Pseudo à afficher");
                label.TextChanged += (s, e) => personName = label.Text;
                var add = Ui.Btn("Choisir une photo", "\uE8B9", true, () => Host.Do(() => AddPhoto(personId.Trim(), personName)));
                var rename = Ui.Btn("Changer le pseudo", null, false, Rename);
                rename.Background = Ui.B("Chip");
                Group(Ui.Stack(
                    Ui.At(Ui.T("L'identifiant : active le Mode développeur de Discord (Paramètres, Avancés), puis clic droit sur la personne, « Copier l'identifiant ».", 12.5, "Soft"), 0, 0, 0, 12),
                    Ui.Columns(12, Ui.Stack(Ui.At(Ui.T("Identifiant", 12.5, "Soft"), 0, 0, 0, 4), id), Ui.Stack(Ui.At(Ui.T("Pseudo (facultatif)", 12.5, "Soft"), 0, 0, 0, 4), label)),
                    Ui.At(Ui.Row(add, rename), 0, 12, 0, 0)));
            }
            Note("Visible seulement chez toi : Discord et les autres ne voient rien.");
        }

        // Une personne : sa photo, son pseudo, et de quoi les changer en un clic.
        UIElement PersonRow(string id, string real, CustomAvatars.Entry e)
        {
            string shown = e != null && e.Name != "" ? e.Name : !string.IsNullOrEmpty(real) ? real : "Identifiant ..." + id.Substring(id.Length - 4);
            Brush photo = Photo(e);
            var pic = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = photo ?? Ui.B("Chip"), Margin = new Thickness(0, 0, 14, 0) };
            if (photo == null) pic.Child = new TextBlock { Text = shown.Substring(0, 1).ToUpper(), Foreground = Ui.B("Text"), FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var right = Ui.Row(
                Do("Photo", "Photo de " + shown, () => Host.Do(() => AddPhoto(id, ""))),
                Do("Pseudo", "Pseudo de " + shown, () =>
                {
                    string name = Host.AskText("Changer le pseudo", "Le pseudo affiché à la place de « " + (string.IsNullOrEmpty(real) ? shown : real) + " », seulement chez toi.", "Changer", shown, 32);
                    if (name == null) return;
                    CustomAvatars.SetName(id, name);
                    Changed();
                    Host.Say("Pseudo changé.");
                }));
            if (e != null) right.Children.Add(Do("Remettre", "Remettre " + shown + " comme sur Discord", () => { CustomAvatars.Remove(id); Changed(); Host.Say("Sa photo et son pseudo Discord reviennent."); }));
            return Item(shown, e != null && e.Name != "" && !string.IsNullOrEmpty(real) && real != e.Name ? real + " sur Discord" : null, right, pic);
        }

        // Un petit écran : on clique là où l'overlay doit aller.
        void Position(OverlaySettings c)
        {
            var spots = new[] { 0, 6, 1, 2, -1, 3, 4, 7, 5 };
            var g = new Grid { Height = 190 };
            for (int i = 0; i < 3; i++) { g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); }
            for (int i = 0; i < spots.Length; i++)
            {
                int n = spots[i];
                if (n < 0) continue;
                var b = Small(OverlaySettings.Corners[n], "Place : " + OverlaySettings.Corners[n], c.Corner == n, () => { Prefs.SetInt("OverlayCoin", n); Changed(); });
                b.HorizontalAlignment = i % 3 == 0 ? HorizontalAlignment.Left : i % 3 == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right;
                b.VerticalAlignment = i < 3 ? VerticalAlignment.Top : i < 6 ? VerticalAlignment.Center : VerticalAlignment.Bottom;
                b.Margin = new Thickness(0);
                Grid.SetColumn(b, i % 3); Grid.SetRow(b, i / 3);
                g.Children.Add(b);
            }
            var screen = new Border { Width = 520, HorizontalAlignment = HorizontalAlignment.Left, BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Background = Ui.B("Page"), Child = g };
            int screens = OverlaySettings.ScreensArea().Length;
            Group(
                Ui.Stack(Ui.At(Ui.T("Clique là où tu le veux", 13.5), 0, 0, 0, 10), screen),
                screens > 1 ? Pick("Écran", Enumerable.Range(1, screens).Select(n => n == 1 ? "Principal" : "Écran " + n).ToArray(), Math.Min(c.Screen, screens - 1), i => { Prefs.SetInt("OverlayEcran", i); if (c.Corner == OverlaySettings.Custom) Prefs.SetInt("OverlayCoin", 0); }) : null);
            Note((c.Corner == OverlaySettings.Custom ? "Il est là où tu l'as mis à la souris. " : "") + "À la souris : Ctrl+Alt+P, glisse la barre du bas, puis Ctrl+Alt+P pour figer." +
                (Prefs.Int("OverlayRaccourciPris", 0) == 1 ? " Attention : un autre programme utilise déjà Ctrl+Alt+P." : ""));
        }

        void Stream(OverlaySettings c)
        {
            if (!c.HasLink) { Note("Enregistre d'abord ton salon, en haut de la page."); return; }
            string size = (c.VoiceWidth * c.Scale / 100) + " × " + (c.VoiceHeight * c.Scale / 100), chatSize = (OverlaySettings.BaseWidth * c.Scale / 100) + " × " + (OverlaySettings.ChatHeight * c.Scale / 100);
            Group(
                c.VoiceUrl() == null ? null : Step("1", "Dans OBS, ajoute une source « Navigateur » et colle ce lien dans « URL ». Taille : " + size + ".", "Copier le lien", () => Copy(c.VoiceUrl(), "Lien copié. Taille de la source : " + size + ".")),
                Step("2", "Colle ce style dans « CSS personnalisé ». À refaire si tu changes le style ici.", "Copier le style", () => Copy(c.ObsCss(), "Style copié : colle-le dans « CSS personnalisé ».")),
                Step("+", "Facultatif : le chat, dans une deuxième source. Taille : " + chatSize + ".", "Copier le chat", () => Copy(c.ChatUrl(), "Lien du chat copié. Taille de la source : " + chatSize + ".")));
            Note("OBS doit tourner sur ce PC, avec Discord ouvert.");
        }

        static Grid Step(string number, string text, string button, Action click)
        {
            var n = Ui.T(number, 18, "Accent", true);
            n.Width = 30; n.VerticalAlignment = VerticalAlignment.Center;
            var t = Ui.T(text, 13);
            t.VerticalAlignment = VerticalAlignment.Center;
            var b = Ui.Btn(button, "\uE8C8", false, click);
            b.Background = Ui.B("Chip"); b.Margin = new Thickness(16, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center;
            return Ui.Line(n, t, b);
        }

        void Options(OverlaySettings c)
        {
            Group(
                Pick("Quand l'afficher", new[] { "Tout le temps", "En session de jeu" }, c.When, "OverlayQuand"),
                Toggle("Cacher quand Discord est devant", "OverlayCacheDiscord", c.HideOnDiscord),
                Pick("Fond des textes", new[] { "Invisible", "Léger", "Moyen", "Foncé" }, Array.IndexOf(OverlaySettings.Backgrounds, c.Background), i => Prefs.SetInt("OverlayFond", OverlaySettings.Backgrounds[i])));
            UIElement fade = null, other = null;
            if (c.Chat)
            {
                fade = Pick("Effacer après", new[] { "Jamais", "10 s", "30 s", "1 min" }, Array.IndexOf(OverlaySettings.Fades, c.Fade), i => Prefs.SetInt("OverlayEffacer", OverlaySettings.Fades[i]));
                var chat = Box(c.ChatLink, "Lien d'un autre salon pour le chat");
                other = Ui.Stack(Ui.At(Ui.T("Chat d'un autre salon (facultatif : colle son lien)", 13.5), 0, 0, 0, 6), Ui.Line(null, chat, Ui.Btn("Enregistrer", null, true, () => SaveLink("OverlayLienChat", chat.Text, false))));
            }
            Group(Toggle("Afficher qui parle", "OverlayVoix", c.Voice), Toggle("Afficher le chat", "OverlayChat", c.Chat), fade, other);
            Note("Ctrl+Alt+O l'affiche ou le cache. En jeu, choisis le mode « fenêtré sans bordure » : en plein écran exclusif, Windows ne montre rien par-dessus.");
        }

        // ----- Aperçu dans la page -----

        static ImageBrush Photo(CustomAvatars.Entry e)
        {
            if (e == null || e.Ext == "") return null;
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache; bi.UriSource = new Uri(CustomAvatars.FileOf(e)); bi.DecodePixelWidth = 160; bi.EndInit();
                return new ImageBrush(bi) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception) { return null; }      // image effacée ou illisible : couleur unie
        }

        UIElement Scene(OverlaySettings c)
        {
            var people = new StackPanel { Orientation = c.Row ? Orientation.Horizontal : Orientation.Vertical };
            if (c.Voice)
            {
                var names = new[] { "Toi", "Max", "Inès", "Sam", "Nao" };
                var colors = new[] { "#7C6CF2", "#E8A33D", "#3DA5E8", "#4CC38A", "#B07CF2" };
                var custom = CustomAvatars.List();
                int next = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    bool speaking = i == 1;
                    if ((c.Speaking && !speaking) || (c.HideMe && i == 0) || (c.HideMuted && i == 3)) continue;
                    var e = i > 0 && next < custom.Count ? custom[next++] : null;
                    Brush photo = Photo(e);
                    people.Children.Add(Person(c, e != null && e.Name != "" ? e.Name : names[i], photo ?? new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i])), photo != null, speaking));
                }
            }
            int corner = c.Corner == OverlaySettings.Custom ? (c.Anchor == 1 ? 7 : c.Anchor == 2 ? 5 : 4) : c.Corner;
            var box = new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform, Margin = new Thickness(16, 14, 16, 14), Child = people,
                HorizontalAlignment = corner >= 6 ? HorizontalAlignment.Center : corner % 2 == 1 ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = corner == 0 || corner == 1 || corner == 6 ? VerticalAlignment.Top : corner == 2 || corner == 3 ? VerticalAlignment.Center : VerticalAlignment.Bottom
            };
            // Un décor de jeu tout simple, pour juger les couleurs.
            var scene = Scenery(8);
            scene.Height = 230;
            scene.Children.Add(Mountains(130));
            scene.Children.Add(box);
            var show = Small("Voir à l'écran 20 s", "Voir à l'écran 20 s", false, Preview);
            show.HorizontalAlignment = corner == 1 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            show.VerticalAlignment = VerticalAlignment.Top;
            show.Margin = new Thickness(12);
            scene.Children.Add(show);
            return scene;
        }

        static UIElement Person(OverlaySettings c, string name, Brush fill, bool photo, bool speaking)
        {
            double size = OverlaySettings.AvatarSizes[c.AvatarSize], radius = c.Shape == 2 ? 4 : c.Shape == 1 ? size * 0.28 : size / 2;
            var accent = (Color)ColorConverter.ConvertFromString(c.Accent);
            var face = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(radius), Background = fill };
            if (!photo) face.Child = new TextBlock { Text = name.Substring(0, 1), FontSize = size * 0.4, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var holder = new Grid { Width = size + 8, Height = size + 8, RenderTransformOrigin = new Point(0.5, 0.5) };
            holder.Children.Add(face);
            if (!speaking && c.Dim) holder.Children.Add(new Border { Width = size, Height = size, CornerRadius = new CornerRadius(radius), Background = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)) });
            if (speaking && c.Anim != 5)
            {
                double thick = c.Anim == 0 ? 3 : 2;
                var ring = new Border { Width = size + 2 * thick, Height = size + 2 * thick, CornerRadius = new CornerRadius(radius + thick), BorderThickness = new Thickness(thick), BorderBrush = new SolidColorBrush(accent) };
                holder.Children.Add(ring);
                if (c.Anim == 1) ring.Effect = new DropShadowEffect { Color = accent, BlurRadius = 18, ShadowDepth = 0, Opacity = 1 };
                if (c.Anim == 2 && Anim.On)
                {
                    var wave = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(radius), BorderThickness = new Thickness(3), BorderBrush = new SolidColorBrush(accent), RenderTransformOrigin = new Point(0.5, 0.5) };
                    var grow = new ScaleTransform(1, 1);
                    wave.RenderTransform = grow;
                    var to = new DoubleAnimation(1, 1.35, TimeSpan.FromMilliseconds(1100)) { RepeatBehavior = RepeatBehavior.Forever };
                    grow.BeginAnimation(ScaleTransform.ScaleXProperty, to);
                    grow.BeginAnimation(ScaleTransform.ScaleYProperty, to);
                    wave.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.9, 0, TimeSpan.FromMilliseconds(1100)) { RepeatBehavior = RepeatBehavior.Forever });
                    holder.Children.Add(wave);
                }
                if (c.Anim == 3 && Anim.On)
                {
                    var move = new TranslateTransform();
                    holder.RenderTransform = move;
                    move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -5, TimeSpan.FromMilliseconds(320)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
                }
                if (c.Anim == 4) holder.RenderTransform = new ScaleTransform(1.18, 1.18);
            }
            var one = new StackPanel { Orientation = c.Row ? Orientation.Vertical : Orientation.Horizontal, Margin = c.Row ? new Thickness(4, 8, 4, 0) : new Thickness(8, 2, 4, 2) };
            if (c.Row) one.Width = Math.Max(size, 64) + 8;
            one.Children.Add(holder);
            if (c.Names)
                one.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb((byte)(c.Background * 255 / 100), 30, 33, 36)), CornerRadius = new CornerRadius(3), Padding = new Thickness(6, 3, 6, 3),
                    Margin = c.Row ? new Thickness(0, 5, 0, 0) : new Thickness(6, 0, 0, 0), HorizontalAlignment = c.Row ? HorizontalAlignment.Center : HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis }
                });
            return one;
        }

        // ----- Actions -----

        void Rename()
        {
            string id = personId.Trim();
            if (!CustomAvatars.ValidId(id)) { Host.Say("Colle d'abord l'identifiant Discord de la personne : un nombre de 15 à 22 chiffres."); return; }
            if (string.IsNullOrWhiteSpace(personName)) { Host.Say("Écris le pseudo à afficher."); return; }
            CustomAvatars.SetName(id, personName);
            personId = personName = "";
            Changed();
            Host.Say("Pseudo changé.");
        }

        void KeepChannel(string link)
        {
            string name = Host.AskText("Garder ce salon", "Donne-lui un nom court, pour le retrouver en un clic.", "Garder", "", 20);
            if (name == null) return;
            Kept.Add(Kept.Channels, name, link);
            Build();
            Host.Say("Salon gardé en favori.");
        }

        void KeepStyle(string style)
        {
            string name = Host.AskText("Garder ce style", "Donne-lui un nom : taille, forme, couleur et animation seront gardées.", "Garder", "", 20);
            if (name == null) return;
            Kept.Add(Kept.Styles, name, style);
            Build();
            Host.Say("Style gardé.");
        }

        async Task AddPhoto(string id, string name)
        {
            if (!CustomAvatars.ValidId(id)) { Host.Say("Colle d'abord l'identifiant Discord de la personne : un nombre de 15 à 22 chiffres."); return; }
            var pick = new Microsoft.Win32.OpenFileDialog { Title = "Choisis une image", Filter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp" };
            if (pick.ShowDialog() != true) return;
            string file = pick.FileName;
            await Host.Busy("Préparation de l'image...", () => { CustomAvatars.Add(id, name, file); return 0; });
            personId = personName = "";
            Changed();
            Host.Say("Photo ajoutée.");
        }

        void Copy(string text, string done)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { Clipboard.SetText(text); Host.Say(done); }
            catch (COMException) { Host.Say("Le presse-papiers est occupé : réessaie."); }
        }

        void SaveLink(string pref, string text, bool voice)
        {
            string g, c;
            text = (text ?? "").Trim();
            if (text != "" && !OverlaySettings.Parse(text, out g, out c)) { Host.Say("Ce n'est pas un lien de salon. Il doit ressembler à https://discord.com/channels/123.../456..."); return; }
            Prefs.SetText(pref, text);
            if (voice) changeLink = false;
            Changed();
            Host.Say(text == "" ? "Lien retiré." : OverlaySettings.Job.Running ? "Salon enregistré : l'overlay se recharge." : "Salon enregistré. Allume l'overlay en haut de la page.");
        }

        void Changed()
        {
            OverlaySettings.Signal();
            Build();
            Sync();
        }

        public override Task OnShow()
        {
            changeLink = false;
            people.Start();
            Build();
            Sync();
            return Task.FromResult(0);
        }

        // Page quittée : plus d'animation en arrière-plan.
        public override void OnHide() { people.Stop(); preview.Child = null; }

        void Sync()
        {
            bool running = OverlaySettings.Job.Running;
            on.IsChecked = running;
            string error = Prefs.Text("OverlayErreur"), notice = Prefs.Text("OverlayAvis");
            if (OverlaySettings.RuntimeVersion() == null) Status("Le moteur web d'Edge (WebView2) n'est pas installé : l'overlay ne peut pas marcher.", "Warn");
            else if (!running) Status(string.IsNullOrEmpty(error) ? "Éteint. Une fois allumé, il démarre avec Windows." : error, string.IsNullOrEmpty(error) ? "Soft" : "Warn");
            else if (!OverlaySettings.Load().HasLink) Status("Allumé, mais il manque le lien du salon.", "Warn");
            else if (!string.IsNullOrEmpty(notice)) Status(notice, "Warn");
            else Status("Allumé.", "Good");
        }

        void Status(string text, string color) { hero.Say(null, text, color); }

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
