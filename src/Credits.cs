// Page Crédits et updates.
using System.Windows;

namespace IXIHUB
{
    public class CreditsPage : PageBase
    {
        public CreditsPage() : base("Crédits et updates", "Qui a fait IXIHUB, et ce qui est nouveau.")
        {
            Section("Crédits");
            Item("", "Lucas A.", "Idée et direction : le nom, le logo, le style et le choix des fonctions.", null);
            Item("", "Réalisé à 30 % par Lucas A. et à 70 % avec l'IA", "Lucas A. : les idées, le style et les choix. Claude (Anthropic) : l'écriture du code. Aucun code d'un autre logiciel n'est inclus.", null);
            Section("Inspirations");
            Item("", "optimizerDuck", "Le style de l'interface et l'idée de réunir les réglages de Windows au même endroit.", null);
            Item("", "RAMMap, de Microsoft Sysinternals", "La page Mémoire, pour vider le cache de la mémoire vive.", null);
            Item("", "SetTimerResolution et MeasureSleep", "La page Latence, pour régler et mesurer le minuteur de Windows.", null);
            Section("Dernière update");
            Item("\uE7FC", "Session de jeu automatique", "Démarre quand tu lances un jeu, se termine quand tu le quittes.", "Nouveau");
            Item("\uE9D5", "Bilan du PC", "Sur l'accueil, la liste de ce qui reste à régler.", "Nouveau");
            Body.Children.Add(Ui.At(Ui.T("Me contacter sur Discord : ixi9545", 12, "Soft"), 2, 10, 0, 0));
        }

        void Section(string title) { Body.Children.Add(Ui.At(Ui.T(title, 15, "Text", true), 0, 14, 0, 10)); }

        void Item(string glyph, string title, string text, string chip)
        {
            FrameworkElement right = null;
            if (chip != null) { right = Ui.Chip(chip, "Good"); right.VerticalAlignment = VerticalAlignment.Center; }
            Body.Children.Add(Ui.Card(Ui.Line(Ui.At(Ui.Icon(glyph, 18, "Good"), 2, 0, 16, 0), Ui.Stack(Ui.T(title, 14, "Text", true), Ui.T(text, 12.5, "Soft")), right), 14));
        }
    }
}
