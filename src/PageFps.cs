// Page « Test de FPS » : mesure un jeu, garde les résultats et les compare.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace IXIHUB
{
    public class FpsPage : PageBase
    {
        const string Ready = "Lance le test, puis va dans ton jeu. Un son annonce le début et la fin.";
        static readonly int[] Lengths = { 30, 60, 120 };
        static IntPtr begin, end;

        readonly Hero hero;
        readonly Button start, stop;
        readonly WrapPanel lengths = new WrapPanel();
        readonly TabBar tabs;
        readonly StackPanel content = new StackPanel();
        readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        List<FpsTest> all = new List<FpsTest>();
        FpsTest shown, against;

        FpsLink link;
        string game, raw;      // nom affiché, nom reconnu
        int pid, steady, away;
        DateTime since;

        public FpsPage() : base("Test de FPS", "Mesure ton jeu, change un réglage, compare.")
        {
            start = Ui.Btn("Lancer le test", "\uE768", true, () => Host.Do(Start));
            stop = Ui.Btn("Annuler", "\uE711", false, Cancel);
            stop.Background = Ui.B("Chip");
            stop.Visibility = Visibility.Collapsed;
            Body.Children.Add(hero = new Hero("Prêt à mesurer", Ready, stop, start).Add(Named("Durée", lengths)));
            Body.Children.Add(tabs = new TabBar(Fill, "Résultat", "Mes tests", "Comment ça marche"));
            Body.Children.Add(content);
            watch.Tick += (s, e) => Step();
            DrawLengths();
        }

        // Le test continue si tu changes de page : le minuteur n'est pas arrêté en la quittant.
        public override Task OnShow() { Reload(); return Task.FromResult(0); }

        int Seconds { get { int v = Prefs.Int("FpsDuree", 60); return Lengths.Contains(v) ? v : 60; } }

        void DrawLengths()
        {
            lengths.Children.Clear();
            foreach (var l in Lengths)
            {
                int n = l;
                var b = Small(l < 60 ? l + " s" : l / 60 + " min", "Durée : " + l + " secondes", l == Seconds, () => { Prefs.SetInt("FpsDuree", n); DrawLengths(); });
                b.IsEnabled = link == null;
                lengths.Children.Add(b);
            }
        }

        void Reload()
        {
            all = Fps.History();
            if (shown != null) shown = all.FirstOrDefault(t => t.When == shown.When);
            if (shown == null) { shown = all.FirstOrDefault(); against = null; }
            if (against != null) against = all.FirstOrDefault(t => t.When == against.When);
            if (against == null && shown != null) against = Previous(shown);
            Fill();
        }

        FpsTest Previous(FpsTest t) { return all.FirstOrDefault(x => x.When < t.When && x.Game == t.Game); }

        // ----- Le test -----

        async Task Start()
        {
            if (link != null) return;
            if (FpsTarget.RiotOpen()) { Host.Say("Pas de mesure avec Valorant ou League of Legends : leur anti-triche est trop strict pour prendre le risque."); return; }
            string id = Guid.NewGuid().ToString("N");
            int seconds = Seconds;
            link = FpsLink.Create(id);
            game = raw = null; pid = steady = away = 0;
            start.Visibility = Visibility.Collapsed; stop.Visibility = Visibility.Visible;
            DrawLengths();
            hero.Say("Préparation...", FpsWorker.Allowed ? "Quelques secondes." : "Windows te demande ton accord : la mesure en a besoin sur ce PC.");
            watch.Start();
            int code = 2;
            try { code = await Task.Run(() => FpsWorker.Launch(id, seconds)); }
            finally { Finish(code); }
        }

        void Cancel() { if (link != null) { link.Cancel = true; hero.Say("Annulation...", ""); } }

        void Step()
        {
            if (link == null || link.Cancel || link.Phase == 0) return;
            int front;
            string name = FpsTarget.Front(out front);
            if (link.Phase == FpsLink.Waiting && link.Pid == 0)
            {
                if (FpsTarget.RiotOpen()) { Cancel(); return; }
                steady = name != null && front == pid ? steady + 1 : 0;
                pid = front; if (name != null && name != raw) { raw = name; game = GameLibrary.TitleOf(name); }
                hero.Say(name == null ? "Va dans ton jeu" : game, name == null ? "La mesure démarre quand ton jeu est devant depuis 3 secondes." : "Jeu repéré : reste dedans.", name == null ? "Warn" : "Good");
                if (steady < 6) return;
                link.Pid = front;
                since = DateTime.Now;
                Play(ref begin, Sounds.Begin);
                return;
            }
            if (link.Phase != FpsLink.Recording) return;
            if (front != pid) away++;
            int left = Math.Max(0, Seconds - (int)(DateTime.Now - since).TotalSeconds);
            hero.Say("Mesure de " + game, left > 0 ? "Joue normalement : encore " + left + " s." : "Calcul en cours...", "Good");
        }

        static void Play(ref IntPtr sound, Func<byte[]> make) { if (sound == IntPtr.Zero) sound = Sounds.Fix(make()); Sounds.Play(sound); }

        void Finish(int code)
        {
            watch.Stop();
            int state = link.Phase;
            bool cancelled = link.Cancel;
            var t = state == FpsLink.Done ? link.Get() : null;
            link.Dispose();
            link = null;
            start.Visibility = Visibility.Visible; stop.Visibility = Visibility.Collapsed;
            DrawLengths();
            if (t != null && !cancelled)
            {
                t.Game = game; t.Setup = Fps.Setup();
                Play(ref end, Sounds.End);
                Fps.Save(Fps.History().Concat(new[] { t }));
                shown = null; against = null;
                tabs.Select(0);
                Reload();
                if (away > 4) hero.Say("Test terminé", "Tu as quitté le jeu pendant la mesure : refais-la pour un résultat fiable.", "Warn");
                else hero.Say("Test terminé", "Change un seul réglage, puis refais le même passage du jeu pour comparer.", "Good");
                return;
            }
            if (cancelled) hero.Say("Test annulé", Ready);
            else if (code == 1) hero.Say("Accord refusé", "Sans l'accord de Windows, IXIHUB ne peut pas mesurer les images sur ce PC.", "Warn");
            else if (state == FpsLink.Nothing) hero.Say("Aucune image mesurée", "Ce jeu ne donne pas ses images à Windows, ou il était en pause. Réessaie pendant une partie.", "Warn");
            else if (code == 0) hero.Say("Test arrêté", "Aucun jeu n'est passé devant pendant 10 minutes.", "Warn");
            else hero.Say("La mesure a échoué", "Un autre outil de mesure est peut-être ouvert. Ferme-le et réessaie.", "Warn");
        }

        // ----- L'affichage -----

        void Fill()
        {
            content.Children.Clear();
            tabs.Action();
            tabs.Count(1, all.Count > 0 ? all.Count : (int?)null);
            if (tabs.Current == 0) ResultTab(); else if (tabs.Current == 1) ListTab(); else HelpTab();
        }

        static string Text(double fps) { return Math.Round(fps).ToString(); }
        static TextBlock Figure(string text, string color = "Text") { return Ui.T(text, 20, color, true); }

        void ResultTab()
        {
            if (shown == null) { content.Children.Add(Panel(Ui.T("Pas encore de test. Le premier te servira de point de départ.", 13, "Soft"))); return; }
            var t = shown;
            string limit = t.Gpu < 0 ? "–" : t.Gpu >= 0.9 ? "Carte graphique" : "Processeur ou limite FPS";
            content.Children.Add(Ui.At(Ui.Row(Ui.T(t.Game, 14, "Text", true), Ui.At(Ui.T("le " + When(t) + ", pendant " + Math.Round(t.Seconds) + " s", 12.5, "Soft"), 10, 2, 0, 0)), 4, 4, 4, 10));
            content.Children.Add(Stats("FPS en moyenne", Figure(Text(t.Average)), "Pires moments", Figure(Text(t.Low1) + " FPS"), "Saccades", Figure(t.Stutters.ToString(), t.Stutters == 0 ? "Good" : t.Stutters > t.Seconds / 10 ? "Warn" : "Text"), "Ce qui limite", Ui.T(limit, 15, "Text", true)));
            if (t.Points.Length > 1) content.Children.Add(Panel(Chart(t, against)));
            if (against != null) content.Children.Add(Compare(against, t));
            else content.Children.Add(Hint("Refais un test du même jeu après avoir changé un réglage : IXIHUB comparera les deux."));
        }

        static string When(FpsTest t) { return t.When.ToString("d MMMM", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + " à " + t.When.ToString("HH:mm"); }
        static string Signed(double v) { return (v >= 0 ? "+" : "−") + Math.Abs(v).ToString("0") + " %"; }

        static UIElement Compare(FpsTest old, FpsTest now)
        {
            int v = Fps.Verdict(old, now);
            string title = v == 1 ? "C'est mieux qu'avant" : v == -1 ? "C'est moins bien qu'avant" : v == 2 ? "Résultat partagé" : "Pas de vraie différence";
            string color = v == 1 ? "Good" : v == 0 ? "Soft" : "Warn", glyph = v == 1 ? "\uE74A" : v == -1 ? "\uE74B" : "\uE8AB";
            var changes = Fps.Changes(old.Setup, now.Setup);
            Func<string, string, string, double, UIElement> row = (name, a, b, change) => Item(name, null, Ui.Row(Value(a, "Soft", false), Value("→", "Soft", false), Value(b), Value(double.IsNaN(change) ? "" : Signed(change), Math.Abs(change) < 5 ? "Soft" : change > 0 ? "Good" : "Warn")));
            return Rows(
                Item(title, "Comparé au test du " + When(old) + "." + (v == 0 ? " Un jeu varie toujours un peu d'un test à l'autre." : ""), null, Glyph(glyph, color)),
                row("FPS en moyenne", Text(old.Average), Text(now.Average), Fps.Change(old.Average, now.Average)),
                row("Pires moments", Text(old.Low1), Text(now.Low1), Fps.Change(old.Low1, now.Low1)),
                row("Saccades", old.Stutters.ToString(), now.Stutters.ToString(), double.NaN),
                Item("Réglages changés entre les deux", changes.Count == 0 ? "Aucun réglage connu d'IXIHUB." : string.Join(", ", changes) + ".", null));
        }

        // Courbe des FPS : ce test en couleur, celui d'avant en gris.
        static UIElement Chart(FpsTest t, FpsTest old)
        {
            var sets = new List<double[]> { t.Points };
            if (old != null && old.Points.Length > 1) sets.Insert(0, old.Points);
            double top = Math.Max(30, Math.Ceiling(sets.Max(s => s.Max()) * 1.08 / 10) * 10);
            var g = new Grid { Height = 170 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (var part in new[] { 1.0, 0.5, 0.0 })
            {
                var side = part == 1 ? VerticalAlignment.Top : part == 0 ? VerticalAlignment.Bottom : VerticalAlignment.Center;
                var l = Ui.T(Text(top * part), 12, "Soft");
                l.VerticalAlignment = side;
                g.Children.Add(l);
                var line = new Border { Height = 1, Background = Ui.B("Line"), VerticalAlignment = side };
                Grid.SetColumn(line, 1);
                g.Children.Add(line);
            }
            var area = new Canvas { ClipToBounds = true };
            Grid.SetColumn(area, 1);
            g.Children.Add(area);
            area.SizeChanged += (s, e) =>
            {
                area.Children.Clear();
                for (int k = 0; k < sets.Count; k++)
                {
                    bool mine = k == sets.Count - 1;
                    var p = sets[k];
                    var line = new Polyline { Stroke = Ui.B(mine ? "Accent" : "Soft"), StrokeThickness = mine ? 2 : 1.5, Opacity = mine ? 1 : 0.55, StrokeLineJoin = PenLineJoin.Round };
                    for (int i = 0; i < p.Length; i++) line.Points.Add(new Point(i * area.ActualWidth / (p.Length - 1), area.ActualHeight * (1 - Math.Min(top, p[i]) / top)));
                    area.Children.Add(line);
                }
            };
            System.Windows.Automation.AutomationProperties.SetName(g, "Courbe des FPS pendant le test");
            var names = Ui.Row(Key("Accent", "Ce test"));
            if (sets.Count > 1) names.Children.Add(Key("Soft", "Le test comparé"));
            return Ui.Stack(Ui.Line(null, Ui.T("FPS pendant le test", 13.5), names), Ui.At(g, 0, 10, 0, 0));
        }

        static UIElement Key(string color, string text)
        {
            var dot = new Border { Width = 14, Height = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.B(color), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 2, 7, 0) };
            return Ui.Row(dot, Ui.T(text, 12.5, "Soft"));
        }

        void ListTab()
        {
            if (all.Count == 0) { content.Children.Add(Panel(Ui.T("Tes tests s'afficheront ici.", 13, "Soft"))); return; }
            tabs.Action(Do("Tout effacer", () =>
            {
                if (!Host.Ask("Effacer tous les tests ?", (all.Count > 1 ? "Tes " + all.Count + " tests seront effacés." : "Ton test sera effacé.") + " Tu ne pourras pas les récupérer.", "Effacer")) return;
                Fps.Save(new FpsTest[0]);
                Reload();
            }));
            content.Children.Add(Rows(all.Take(40).Select(x =>
            {
                var t = x;
                string who = t.Game + " du " + When(t);
                var right = Ui.Row(Value(Text(t.Average) + " FPS"), Ui.At(Do("Voir", "Voir " + who, () => { shown = t; against = Previous(t); tabs.Select(0); Fill(); }), 16, 0, 0, 0));
                if (shown != null && t.When != shown.When && t.Game == shown.Game)
                    right.Children.Add(Do("Comparer", "Comparer avec " + who, () =>
                    {
                        var other = shown;
                        shown = t.When > other.When ? t : other;
                        against = t.When > other.When ? other : t;
                        tabs.Select(0);
                        Fill();
                    }));
                right.Children.Add(Do("Effacer", "Effacer " + who, () => { Fps.Save(all.Where(o => o.When != t.When)); Reload(); }));
                return (UIElement)Item(t.Game, When(t) + "  ·  " + Math.Round(t.Seconds) + " s  ·  " + t.Stutters + (t.Stutters > 1 ? " saccades" : " saccade"), right, Glyph("\uE7FC", shown != null && t.When == shown.When ? "Accent" : "Soft"));
            })));
        }

        void HelpTab()
        {
            content.Children.Add(Rows(
                Item("FPS en moyenne", "Le nombre d'images par seconde. Plus c'est haut, plus c'est fluide.", null, Glyph("\uE9D9", "Accent")),
                Item("Pires moments", "Les FPS pendant les 1 % d'images les plus lentes. C'est ce que tu sens quand ça rame.", null, Glyph("\uE74B", "Accent")),
                Item("Saccades", "Le nombre de fois où l'image s'est figée un court instant.", null, Glyph("\uE7BA", "Accent")),
                Item("Ce qui limite", "« Carte graphique » : baisse les graphismes pour gagner des FPS. Sinon, c'est le processeur, ou une limite de FPS dans le jeu.", null, Glyph("\uE950", "Accent")),
                Item("Un test fiable", "Même jeu, même endroit, un seul réglage changé à la fois. En cas de doute, refais la mesure deux fois.", null, Glyph("\uE73E", "Accent"))));
            content.Children.Add(Hint("La mesure utilise PresentMon, l'outil d'Intel. Il lit seulement ce que Windows affiche : rien n'est ajouté au jeu. Par prudence, IXIHUB ne mesure pas Valorant ni League of Legends."));
        }
    }
}
