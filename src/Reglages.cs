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
            new[] { "\uE91B", "Fonds d'écran animés", "Des photos 4K et des animations derrière tes icônes. Elles dansent sur ta musique, ondulent sous ta souris et peuvent suivre l'heure du jour. Pause automatique pendant tes jeux." },
            new[] { "\uE9D2", "Test de FPS", "Mesure ton jeu, change un réglage, refais le test : IXIHUB te dit si c'est vraiment mieux." },
            new[] { "\uE95E", "Santé du PC", "Plantages, écrans bleus et état du disque des 30 derniers jours, expliqués simplement." },
            new[] { "\uE7FC", "Profils par jeu", "Chaque jeu peut avoir ses applis à fermer et sa fréquence d'écran. Page Session de jeu, onglet « Mes jeux »." },
            new[] { "\uE7B3", "Overlay Discord plus rapide", "Salons favoris (Ctrl+Alt+S pour passer au suivant), styles gardés, et la photo ou le pseudo des gens du salon en un clic." },
            new[] { "\uE700", "Menu plus lisible", "Il s'adapte à la hauteur de la fenêtre : à la taille normale, toutes les pages se voient sans défiler." },
            new[] { "\uE790", "Nouveau look partout (3.1.1)", "Toutes les pages sont plus simples : l'essentiel en haut, des onglets courts, et les icônes de tes programmes." },
            new[] { "\uE90F", "Overlay plus solide (3.1.1)", "Il reste centré quand tu le déplaces, tout le monde tient à l'écran, et il se relance tout seul en cas de coupure." },
        };
    }
}
