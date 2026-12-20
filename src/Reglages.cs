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
            new[] { "\uE790", "Nouveau look partout (3.1.1)", "Toutes les pages sont plus simples : l'essentiel en haut, des onglets courts, et les icônes de tes programmes." },
            new[] { "\uE90F", "Overlay plus solide (3.1.1)", "Il reste centré quand tu le déplaces, tout le monde tient à l'écran, et il se relance tout seul en cas de coupure." },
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
}
