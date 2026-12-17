// Page Paramètres : couleur, son, icône près de l'horloge, raccourci et mises à jour. Liste des nouveautés.
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace IXIHUB
{
    public static class Palette
    {
        public static readonly string[] Names = { "Vert", "Rouge potion", "Violet", "Bleu" };
        // Couleur principale, survol, texte posé dessus.
        static readonly string[][] Values =
        {
            new[] { "#B9EBC5", "#D2F5DA", "#14241A" },
            new[] { "#FFA8AE", "#FFC7CB", "#3B0D13" },
            new[] { "#CDB9F6", "#E1D5FB", "#22163F" },
            new[] { "#A8D2FF", "#C9E3FF", "#0C2135" },
        };
        static readonly string[] Keys = { "Accent", "AccentHover", "OnAccent" };

        public static Color Swatch(int i) { return (Color)ColorConverter.ConvertFromString(Values[i][0]); }
        public static string Hex(int i) { return Values[Math.Max(0, Math.Min(Values.Length - 1, i))][0]; }

        // Les pinceaux sont modifiés sur place : tout ce qui est déjà affiché change aussitôt.
        public static void Apply(ResourceDictionary theme, int i)
        {
            for (int k = 0; k < Keys.Length; k++)
            {
                var c = (Color)ColorConverter.ConvertFromString(Values[i][k]);
                var b = theme[Keys[k]] as SolidColorBrush;
                if (b != null && !b.IsFrozen) b.Color = c; else theme[Keys[k]] = new SolidColorBrush(c);
            }
        }
    }

    // Nouveautés de cette version : affichées après une mise à jour et dans Crédits.
    public static class News
    {
        public static readonly string[][] Items =
        {
            new[] { "", "Overlay Discord", "Qui parle et les nouveaux messages, par-dessus tes jeux, sur un fond transparent que la souris traverse. Page « Overlay Discord »." },
            new[] { "", "Tout se règle", "Position, écran, taille, fond, pseudos, me cacher moi-même, cacher les micros coupés, durée des messages." },
            new[] { "", "Avatars à ton goût", "Photos rondes, arrondies ou carrées, petites ou grandes, et 5 animations quand quelqu'un parle : anneau, lueur, pulsation, rebond, agrandir." },
            new[] { "", "Rangée de cartes", "Les avatars côte à côte, le pseudo dessous, comme chez les streamers. Un clic suffit." },
            new[] { "", "Photos de profil perso", "Mets l'image de ton choix à la place de la photo Discord de quelqu'un, même un GIF animé." },
            new[] { "", "Lien pour OBS", "Un clic copie le lien et le style pour afficher le même overlay dans ton stream." },
            new[] { "", "Ctrl+Alt+O et Ctrl+Alt+P", "Afficher ou cacher l'overlay, et le placer à la souris." },
            new[] { "", "Seulement en jeu", "L'overlay peut n'apparaître que pendant une session de jeu, et se cache quand Discord est devant." },
        };
    }

    public class SettingsPage : PageBase
    {
        readonly StackPanel colors = Ui.Row();
        readonly CheckBox tray = Ui.Switch("Icône près de l'horloge", false), hotkey = Ui.Switch("Raccourci Ctrl+Alt+J", true), check = Ui.Switch("Rechercher les mises à jour", true);
        readonly TextBlock hotkeyText = Ui.T("", 12.5, "Soft");

        public SettingsPage() : base("Paramètres", "Les réglages d'IXIHUB lui-même.")
        {
            Section("Apparence");
            Body.Children.Add(Ui.Card(Ui.Stack(Ui.T("Couleur", 14, "Text", true), Ui.T("Pour les boutons, les interrupteurs et la sélection du menu.", 12.5, "Soft"), Ui.At(colors, 0, 12, 0, 0)), 14));
            var sound = Ui.Switch("Son à l'ouverture", Prefs.Sound);
            sound.Click += (s, e) => { Prefs.Sound = sound.IsChecked == true; Host.Say(Prefs.Sound ? "Le son jouera à la prochaine ouverture." : "IXIHUB s'ouvrira sans son."); };
            Item("Son à l'ouverture", Ui.T("Joue le bruit de la potion quand IXIHUB s'ouvre.", 12.5, "Soft"), sound);

            Section("Près de l'horloge");
            tray.Click += (s, e) => Host.Do(SetTray);
            Item("Icône près de l'horloge", Ui.T("Température de la carte graphique, état d'Internet et session de jeu en un clic. Elle se lance avec Windows et utilise très peu de mémoire.", 12.5, "Soft"), tray);
            hotkey.Click += (s, e) => Host.Do(SetHotkey);
            Item("Raccourci Ctrl+Alt+J", hotkeyText, hotkey);

            Section("Mises à jour");
            check.IsChecked = Prefs.UpdateCheck;
            check.Click += (s, e) => { Prefs.UpdateCheck = check.IsChecked == true; Host.Say(Prefs.UpdateCheck ? "IXIHUB regardera s'il existe une nouvelle version à chaque ouverture." : "IXIHUB ne cherchera plus de nouvelle version tout seul."); };
            Item("Rechercher à l'ouverture", Ui.T("Version installée : " + Updater.Mine.ToString(3) + ". IXIHUB demande toujours avant d'installer.", 12.5, "Soft"), check);
            Actions.Children.Add(Ui.Btn("Rechercher une mise à jour", "", true, () => Host.Do(() => Host.CheckUpdate(true))));
            ShowColors();
        }

        void Section(string title) { Body.Children.Add(Ui.At(Ui.T(title, 15, "Text", true), 0, 14, 0, 10)); }
        void Item(string title, TextBlock text, CheckBox sw) { Body.Children.Add(Ui.Card(Ui.Line(null, Ui.Stack(Ui.T(title, 14, "Text", true), text), sw), 14)); }

        void ShowColors()
        {
            colors.Children.Clear();
            for (int i = 0; i < Palette.Names.Length; i++)
            {
                int n = i;
                bool on = Prefs.Color == i;
                var dot = new Grid { Width = 30, Height = 30 };
                dot.Children.Add(new Ellipse { Fill = new SolidColorBrush(Palette.Swatch(i)) });
                if (on) dot.Children.Add(new Ellipse { Margin = new Thickness(-4), Stroke = Ui.B("Text"), StrokeThickness = 2 });
                var b = new Button { Style = Ui.S("Btn"), Background = Brushes.Transparent, Height = double.NaN, Padding = new Thickness(10, 8, 12, 8), Margin = new Thickness(0, 0, 8, 0),
                    Content = Ui.Row(Ui.At(dot, 4, 0, 10, 0), Ui.At(Ui.T(Palette.Names[i], 13, on ? "Text" : "Soft", on), 0, 6, 0, 0)) };
                System.Windows.Automation.AutomationProperties.SetName(b, "Couleur " + Palette.Names[i]);
                b.Click += (s, e) => { Prefs.Color = n; Palette.Apply(Ui.Theme, n); ShowColors(); Host.Say("Couleur « " + Palette.Names[n] + " » choisie."); };
                colors.Children.Add(b);
            }
        }

        public override Task OnShow() { Sync(); return Task.FromResult(0); }

        void Sync()
        {
            bool running = Tray.Job.Running;
            tray.IsChecked = running;
            hotkey.IsChecked = Prefs.Hotkey;
            hotkeyText.Text = !running ? "Démarre ou termine la session de jeu, même en plein jeu. Marche quand l'icône près de l'horloge est active."
                : Prefs.Hotkey && Prefs.Int("RaccourciPris", 0) == 1 ? "Un autre programme utilise déjà Ctrl+Alt+J : le raccourci ne peut pas marcher."
                : "Démarre ou termine la session de jeu, même en plein jeu. Les applis cochées dans Session de jeu se ferment sans te demander.";
            hotkeyText.Foreground = Ui.B(running && Prefs.Hotkey && Prefs.Int("RaccourciPris", 0) == 1 ? "Warn" : "Soft");
        }

        async Task SetTray()
        {
            bool want = tray.IsChecked == true;
            await Host.Busy(want ? "Ajout de l'icône..." : "Retrait de l'icône...", () => { if (want) Tray.Job.Start(); else Tray.Job.Stop(); return 0; });
            Sync();
            Host.Say(Tray.Job.Running == want ? (want ? "L'icône est près de l'horloge. Si tu ne la vois pas, clique sur la petite flèche ^." : "Icône retirée.") : "Le changement n'a pas pu être fait.");
        }

        async Task SetHotkey()
        {
            Prefs.Hotkey = hotkey.IsChecked == true;
            if (Tray.Job.Running) await Host.Busy("Mise à jour du raccourci...", () => { Tray.Job.Stop(); Tray.Job.Start(); System.Threading.Thread.Sleep(500); return 0; });
            Sync();
            Host.Say(Prefs.Hotkey ? (Tray.Job.Running ? "Raccourci actif : Ctrl+Alt+J." : "Active aussi l'icône près de l'horloge pour que le raccourci marche.") : "Raccourci coupé.");
        }
    }
}
