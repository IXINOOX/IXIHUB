// Pages du groupe « Windows » : optimiser, personnaliser, démarrage, tâches planifiées.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace IXIHUB
{
    // ------------------------------------------------- Optimiser et Personnaliser
    public class TweakPage : PageBase
    {
        readonly bool opt;
        readonly List<Tweak> list;
        readonly List<string> groups;
        readonly Dictionary<Tweak, CheckBox> switches = new Dictionary<Tweak, CheckBox>();
        readonly Dictionary<Tweak, Border> chips = new Dictionary<Tweak, Border>();
        readonly Hero hero;
        readonly Button recommended;
        readonly ProgressBar bar = new ProgressBar { Maximum = 1, Height = 6, Margin = new Thickness(0, 14, 0, 2) };
        readonly TabBar tabs;
        readonly ContentControl content = new ContentControl { Focusable = false };
        readonly Dictionary<string, Border> panels = new Dictionary<string, Border>();
        bool syncing;

        public TweakPage(string page) : base(page == "opt" ? "Optimiser" : "Personnaliser", page == "opt" ? "Un Windows plus vif et plus discret." : "Windows à ton goût.")
        {
            opt = page == "opt";
            list = Tweaks.All.Where(t => t.Page == page).ToList();
            groups = list.Select(t => t.Category).Distinct().ToList();
            recommended = Ui.Btn("Appliquer les conseillés", "\uE73E", true, () => Host.Do(Recommended));
            Body.Children.Add(hero = new Hero("", ""));
            hero.Under.Children.Add(bar);
            if (opt)
            {
                hero.Right.Children.Add(recommended);
                hero.Add(Item("Retour en arrière", "Recoupe un interrupteur : ta valeur d'origine revient. Antivirus et mises à jour de sécurité restent intacts.",
                    Ui.Row(Do("Point de restauration", () => Host.Do(Point)), Do("Tout annuler", () => Host.Do(UndoAll)))));
            }
            else hero.Right.Children.Add(Do("Relancer l'Explorateur", () => Host.Do(RestartExplorer)));
            foreach (var g in groups) panels[g] = Rows(list.Where(t => t.Category == g).Select(t => (UIElement)Line(t)));
            Body.Children.Add(tabs = new TabBar(Fill, groups.ToArray()));
            Body.Children.Add(content);
            Fill();
        }

        void Fill() { content.Content = panels[groups[tabs.Current]]; }

        static string Needs(Tweak t) { return t.After == After.Explorer ? "Relance l'Explorateur pour le voir" : t.After == After.SignOut ? "Rouvre la session pour le voir" : t.After == After.Restart ? "Redémarre le PC pour l'activer" : null; }

        Grid Line(Tweak t)
        {
            var title = new WrapPanel();
            title.Children.Add(Ui.At(Ui.T(t.Title, 13.5), 0, 0, 10, 0));
            var chip = Ui.Chip("Conseillé", "Accent");
            chip.Padding = new Thickness(7, 1, 7, 1);
            chip.Margin = new Thickness(0);
            chip.Visibility = Visibility.Collapsed;
            chips[t] = chip;
            title.Children.Add(chip);
            var text = Ui.Stack(title, Ui.At(Ui.T(t.Description + (Needs(t) == null ? "" : " " + Needs(t) + "."), 12.5, "Soft"), 0, 1, 0, 0));
            text.VerticalAlignment = VerticalAlignment.Center;
            var sw = Ui.Switch(t.Title, false);
            switches[t] = sw;
            sw.Click += (s, e) => { if (!syncing) Host.Do(() => Toggle(t, sw.IsChecked == true)); };
            var line = Ui.Line(null, text, sw);
            line.MinHeight = 36;
            return line;
        }

        void Sync()
        {
            syncing = true;
            foreach (var p in switches)
            {
                bool on = Tweaks.IsOn(p.Key);
                p.Value.IsChecked = on;
                chips[p.Key].Visibility = p.Key.Recommended && !on ? Visibility.Visible : Visibility.Collapsed;      // l'étiquette montre seulement ce qui reste à faire
            }
            syncing = false;
            int active = switches.Values.Count(s => s.IsChecked == true), todo = chips.Values.Count(c => c.Visibility == Visibility.Visible);
            string title = active + (active > 1 ? " réglages actifs" : " réglage actif") + " sur " + list.Count;
            if (todo > 0) hero.Say(title, todo + (todo > 1 ? " réglages conseillés à activer." : " réglage conseillé à activer."), "Warn");
            else hero.Say(title, opt ? "Tous les réglages conseillés sont actifs." : "Ces réglages ne changent pas les performances.", opt ? "Good" : "Soft");
            bar.Value = (double)active / list.Count;
            for (int i = 0; i < groups.Count; i++)
            {
                int left = chips.Count(c => c.Key.Category == groups[i] && c.Value.Visibility == Visibility.Visible);
                tabs.Count(i, left > 0 ? (int?)left : null, "Warn");
            }
            recommended.Visibility = todo > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        public override Task OnShow() { Sync(); return Task.FromResult(0); }

        async Task Toggle(Tweak t, bool on)
        {
            int code = await Host.Busy("Application du réglage...", () => Tweaks.Apply(new[] { t }, on));
            Sync();
            Host.Say(Result(code, "« " + t.Title + " » : " + (on ? "activé" : "annulé") + "." + (Needs(t) != null ? " " + Needs(t) + "." : "")));
        }

        async Task Recommended()
        {
            var todo = list.Where(t => t.Recommended && !Tweaks.IsOn(t)).ToList();
            if (todo.Count == 0) { Host.Say("Tous les réglages conseillés sont déjà actifs."); return; }
            if (!Host.Ask("Appliquer " + todo.Count + (todo.Count > 1 ? " réglages" : " réglage"), string.Join("\n", todo.Select(t => "•  " + t.Title)) + "\n\nTu pourras tout annuler ensuite.", "Appliquer")) return;
            int code = await Host.Busy("Application des réglages...", () => Tweaks.Apply(todo, true));
            Sync();
            Host.Say(Result(code, "Réglages appliqués. Redémarre le PC pour les activer tous."));
        }

        async Task UndoAll()
        {
            var todo = Tweaks.All.Where(Tweaks.ChangedHere).ToList();
            if (todo.Count == 0) { Host.Say("IXIHUB n'a modifié aucun réglage."); return; }
            if (!Host.Ask("Tout annuler", "Ces réglages retrouvent leur valeur d'origine, y compris ceux de la page Personnaliser :\n\n" + string.Join("\n", todo.Select(t => "•  " + t.Title)), "Tout annuler")) return;
            int code = await Host.Busy("Retour aux réglages d'origine...", () => Tweaks.Apply(todo, false));
            Sync();
            Host.Say(Result(code, "Réglages d'origine remis. Redémarre le PC pour terminer."));
        }

        async Task Point()
        {
            int code = await Host.Busy("Création du point de restauration...", () => Sys.RunElevated("--point"));
            if (code != 2) { Host.Say(Result(code, "Demande envoyée. Windows garde un seul point de restauration par 24 heures.")); return; }
            if (Host.Ask("Point de restauration impossible", "La protection du système est sans doute désactivée. Tu peux l'activer pour le disque C: dans la fenêtre de Windows.", "Ouvrir la fenêtre")) Host.Launch("SystemPropertiesProtection.exe");
        }

        async Task RestartExplorer()
        {
            if (!Host.Ask("Relancer l'Explorateur", "Le bureau et la barre des tâches disparaissent quelques secondes. Les dossiers ouverts se ferment, pas tes applis.", "Relancer")) return;
            await Host.Busy("Relance de l'Explorateur...", () =>
            {
                int session = Process.GetCurrentProcess().SessionId;
                foreach (var p in Process.GetProcessesByName("explorer").Where(p => p.SessionId == session)) { p.Kill(); p.WaitForExit(5000); }
                System.Threading.Thread.Sleep(2000);
                if (!Process.GetProcessesByName("explorer").Any(p => p.SessionId == session)) Process.Start("explorer.exe");
                return 0;
            });
        }
    }

    // ------------------------------------------------------------------ Démarrage
    public class StartupPage : PageBase
    {
        readonly Hero hero;
        readonly TabBar tabs;
        readonly StackPanel content = new StackPanel();
        List<StartupEntry> list = new List<StartupEntry>();
        List<ImageSource> icons = new List<ImageSource>();

        public StartupPage() : base("Gestionnaire de démarrage", "Moins de programmes au démarrage, un PC prêt plus vite.")
        {
            Body.Children.Add(hero = new Hero("Lecture en cours...", "", Do("Actualiser", () => Host.Do(OnShow))));
            Body.Children.Add(tabs = new TabBar(Fill, "Se lancent avec Windows", "Coupés"));
            Body.Children.Add(content);
        }

        public override async Task OnShow()
        {
            var found = await Task.Run(() => Startup.List());
            var pictures = await Task.Run(() => found.Select(e => Programs.IconOf(e.Command)).ToList());
            list = found;
            icons = pictures;
            int on = list.Count(e => e.Enabled);
            hero.Say(on == 0 ? "Aucun programme ne se lance avec Windows" : on + (on > 1 ? " programmes se lancent avec Windows" : " programme se lance avec Windows"),
                on > 10 ? "C'est beaucoup : coupe ceux dont tu n'as pas besoin tout de suite." : "Couper un programme ici ne le désinstalle pas.", on > 10 ? "Warn" : "Soft");
            tabs.Count(0, on);
            tabs.Count(1, list.Count - on);
            Fill();
        }

        void Fill()
        {
            content.Children.Clear();
            var rows = new List<UIElement>();
            for (int i = 0; i < list.Count; i++) if (list[i].Enabled == (tabs.Current == 0)) rows.Add(Line(list[i], icons[i]));
            content.Children.Add(rows.Count > 0 ? Rows(rows) : Panel(Ui.T(tabs.Current == 0 ? "Rien ne se lance avec Windows." : "Aucun programme coupé.", 13, "Soft")));
        }

        Grid Line(StartupEntry e, ImageSource icon)
        {
            string name = Programs.Nice(e.Name);
            var sw = Ui.Switch(name, e.Enabled);
            sw.Click += (s, a) => Host.Do(async () =>
            {
                bool on = sw.IsChecked == true;
                int code = await Host.Busy("Modification...", () => Startup.Set(e, on));
                await OnShow();
                Host.Say(Result(code, name + (on ? " se lancera au démarrage." : " ne se lancera plus au démarrage.")));
            });
            return ItemPath(name, Programs.FileOf(e.Command) ?? e.Command, e.Name + "\n" + e.Command + "\n" + e.Where, sw, Programs.Badge(icon, name));
        }
    }

    // ---------------------------------------------------------- Tâches planifiées
    public class TasksPage : PageBase
    {
        readonly Hero hero;
        readonly TabBar tabs;
        readonly StackPanel alerts = new StackPanel(), content = new StackPanel();
        List<TaskEntry> list = new List<TaskEntry>();
        Dictionary<TaskEntry, ImageSource> icons = new Dictionary<TaskEntry, ImageSource>();

        public TasksPage() : base("Tâches planifiées", "Ce que Windows lance tout seul, à heure fixe.")
        {
            Body.Children.Add(hero = new Hero("Lecture en cours...", "", Do("Planificateur Windows", () => Host.Launch("taskschd.msc")), Do("Actualiser", () => Host.Do(OnShow))));
            Body.Children.Add(alerts);
            Body.Children.Add(tabs = new TabBar(Fill, "Programmes", "Windows"));
            Body.Children.Add(content);
        }

        // Les tâches suspectes ont leur propre panneau, au-dessus des onglets.
        static bool Internal(TaskEntry t) { return t.Note != null || t.Action == "Action interne de Windows"; }
        IEnumerable<TaskEntry> Of(int tab) { return list.Where(t => !t.Suspicious && Internal(t) == (tab == 1)); }

        public override async Task OnShow()
        {
            var found = await Task.Run(() => Tasks.List());
            icons = await Task.Run(() => found.ToDictionary(t => t, t => Internal(t) ? null : Programs.IconOf(t.Action)));
            list = found;
            Display();
        }

        void Display()
        {
            int bad = list.Count(t => t.Suspicious), on = list.Count(t => t.Enabled);
            if (bad > 0) hero.Say(bad + (bad > 1 ? " tâches suspectes" : " tâche suspecte"), "Un script se lance depuis un dossier inhabituel. Coupe-le si tu ne le connais pas.", "Bad");
            else hero.Say(on + (on > 1 ? " tâches actives" : " tâche active"), "Aucune tâche suspecte : aucun script ne se lance depuis un dossier inhabituel.");
            alerts.Children.Clear();
            if (bad > 0) alerts.Children.Add(Rows(list.Where(t => t.Suspicious).Select(t => (UIElement)Line(t))));
            tabs.Count(0, Of(0).Count());
            tabs.Count(1, Of(1).Count());
            Fill();
        }

        void Fill()
        {
            content.Children.Clear();
            var rows = Of(tabs.Current).Select(t => (UIElement)Line(t)).ToList();
            content.Children.Add(rows.Count > 0 ? Rows(rows) : Panel(Ui.T("Aucune tâche ici.", 13, "Soft")));
        }

        Grid Line(TaskEntry t)
        {
            string name = Programs.Nice(t.Name);
            var sw = Ui.Switch(name, t.Enabled);
            if (t.Suspicious && !t.Enabled) { sw.IsEnabled = false; sw.ToolTip = "Bloquée : cette tâche est suspecte."; ToolTipService.SetShowOnDisabled(sw, true); }
            sw.Click += (s, a) => Host.Do(async () =>
            {
                bool on = sw.IsChecked == true;
                int code = await Host.Busy("Modification...", () => Sys.RunElevated("--task " + Elevation.B64(t.Path) + (on ? " on" : " off")));
                await OnShow();
                Host.Say(Result(code, name + (on ? " est activée." : " est désactivée.")));
            });
            ImageSource icon;
            icons.TryGetValue(t, out icon);
            UIElement left = t.Suspicious ? Ui.At(Ui.Icon("\uE7BA", 20, "Bad"), 2, 0, 16, 0) : Internal(t) ? Ui.At(Ui.Icon("\uE770", 18, "Soft"), 3, 0, 17, 0) : Programs.Badge(icon, name);
            return ItemPath(name, t.Note ?? (t.Suspicious || Internal(t) ? t.Action : Programs.FileOf(t.Action)), t.Name + "\n" + t.Action, sw, left);
        }
    }
}
