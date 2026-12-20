// Pages du groupe « Jeux » : session de jeu, latence, écran, Discord.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace IXIHUB
{
    // ------------------------------------------------------------- Session de jeu
    public class GamePage : PageBase
    {
        readonly Hero hero;
        readonly TextBlock power = Big(), timer = Big(), closing = Big();
        readonly StackPanel content = new StackPanel();
        readonly CheckBox auto = Ui.Switch("Session automatique", false);
        readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        readonly Button start, stop;
        readonly TabBar tabs;
        bool shownActive;
        List<GameApp> list = new List<GameApp>();
        Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        List<GameInfo> games;
        GameInfo edited;      // jeu dont le profil est ouvert

        public GamePage() : base("Session de jeu", "Un clic avant de jouer, un clic après.")
        {
            stop = Ui.Btn("Terminer la session", "\uE71A", true, () => Host.Do(Stop));
            start = Ui.Btn("Démarrer la session", "\uE768", true, () => Host.Do(Start));
            auto.Click += (s, e) => Host.Do(SetAuto);
            Body.Children.Add(hero = new Hero("Session arrêtée", "IXIHUB prépare le PC, puis remet tout comme avant.", stop, start)
                .Add(Item("Session automatique", "Démarre avec ton jeu et s'arrête 30 secondes après sa fermeture. Les applis cochées se ferment alors sans te demander.", auto)));
            Body.Children.Add(Stats("Alimentation", power, "Minuteur de Windows", timer, "Applis à fermer", closing));
            Body.Children.Add(tabs = new TabBar(Fill, "Applis à fermer", "Mes jeux", "Ce que ça change"));
            Body.Children.Add(content);
            watch.Tick += (s, e) => { if (GameSession.Active != shownActive) Host.Do(Sync); };
        }

        public override Task OnShow() { watch.Start(); if (edited == null) games = null; return Sync(); }
        public override void OnHide() { watch.Stop(); }

        void Fill()
        {
            content.Children.Clear();
            tabs.Action();
            if (tabs.Current == 0) AppsTab(); else if (tabs.Current == 1) GamesTab(); else InfoTab();
        }

        void AppsTab()
        {
            tabs.Action(Do("Actualiser", () => Host.Do(Sync)));
            if (list.Count == 0) { content.Children.Add(Panel(Ui.T("Aucune appli ouverte pour l'instant. Ouvre celles que tu veux ajouter, puis clique sur Actualiser.", 13, "Soft"))); return; }
            content.Children.Add(Rows(list.Select(a =>
            {
                var app = a;
                CheckBox tick = null;
                tick = Tick(a.Title, a.Chosen, () => { app.Chosen = tick.IsChecked == true; GameSession.Choose(list); Closing(); });
                tick.IsEnabled = !shownActive;
                ImageSource icon;
                icons.TryGetValue(a.Name, out icon);
                return (UIElement)TickRow(tick, a.Title, null, Value(a.Open ? "Ouverte" : "Fermée", "Soft", false), Programs.Badge(icon, a.Title));
            })));
            content.Children.Add(Hint("Coche celles qui te gênent en jeu. Elles seront rouvertes à la fin de la session."));
        }

        void GamesTab()
        {
            if (edited != null) { ProfileEditor(); return; }
            tabs.Action(Do("Ajouter un jeu", AddGame));
            if (games == null) { content.Children.Add(Panel(Ui.T("Recherche de tes jeux...", 13, "Soft"))); Host.Do(FindGames); return; }
            var screens = Screens.List();
            if (games.Count > 0)
                content.Children.Add(Rows(games.Select(g =>
                {
                    var game = g;
                    var p = GameProfile.Load(g.Name);
                    var right = Ui.Row();
                    if (g.Added) right.Children.Add(Do("Retirer", "Retirer " + g.Title, () => { GameWatch.Remove(game.Name); GameProfile.Delete(game.Name); games = null; Fill(); }));
                    right.Children.Add(Do("Régler", "Régler " + g.Title, () => { edited = game; Fill(); }));
                    return (UIElement)Item(g.Title, p == null ? "Réglages communs" : p.Summary(screens), right, Glyph("\uE7FC", p == null ? "Soft" : "Accent"));
                })));
            else content.Children.Add(Panel(Ui.T("Aucun jeu trouvé. Ajoute les tiens avec le bouton à droite.", 13, "Soft")));
            content.Children.Add(Hint("« Régler » donne à un jeu ses propres applis à fermer et sa fréquence d'écran. Il manque un jeu, comme Minecraft ou Roblox ? Ajoute-le."));
        }

        async Task FindGames()
        {
            var found = await Task.Run(() => GameLibrary.List());
            games = found;
            if (tabs.Current == 1) Fill();
        }

        void ProfileEditor()
        {
            var g = edited;
            var p = GameProfile.Load(g.Name);
            tabs.Action(Do("Tous mes jeux", () => { edited = null; Fill(); }));
            var own = Ui.Switch("Réglages propres à ce jeu", p != null);
            own.Click += (s, e) =>
            {
                // Point de départ : les applis déjà cochées pour tous les jeux.
                if (own.IsChecked == true) new GameProfile { Game = g.Name, Apps = list.Where(a => a.Chosen).Select(a => new[] { a.Name, a.Title }).ToList() }.Save();
                else GameProfile.Delete(g.Name);
                Fill();
            };
            content.Children.Add(Panel(Item(g.Title, p == null ? "Suit les réglages communs. Allume pour lui donner les siens." : "Ce jeu a ses propres réglages.", own, Glyph("\uE7FC", p == null ? "Soft" : "Accent"))));
            if (p == null) return;

            var rows = new List<UIElement>();
            foreach (var x in Screens.List())
            {
                var screen = x;
                var pick = new WrapPanel();
                int chosen;
                if (!p.Hz.TryGetValue(x.Device, out chosen)) chosen = 0;
                Action<string, int> choice = (text, hz) => pick.Children.Add(Small(text, screen.Name + " : " + text, chosen == hz, () => { if (hz == 0) p.Hz.Remove(screen.Device); else p.Hz[screen.Device] = hz; p.Save(); Fill(); }));
                choice("Ne pas changer", 0);
                foreach (var hz in Screens.Rates(x.Device).Where(r => r >= 59).Take(8)) choice(hz + " Hz", hz);
                rows.Add(Named(x.Name, pick));
            }
            content.Children.Add(Label("Fréquence des écrans"));
            content.Children.Add(Rows(rows));

            content.Children.Add(Label("Applis à fermer"));
            var apps = list.Select(a => new { a.Name, a.Title }).Concat(p.Apps.Where(a => !list.Any(o => o.Name.Equals(a[0], StringComparison.OrdinalIgnoreCase))).Select(a => new { Name = a[0], Title = a[1] })).ToList();
            if (apps.Count == 0) content.Children.Add(Panel(Ui.T("Aucune appli ouverte pour l'instant. Ouvre celles que tu veux ajouter, puis reviens ici.", 13, "Soft")));
            else content.Children.Add(Rows(apps.Select(a =>
            {
                var app = a;
                CheckBox tick = null;
                tick = Tick(a.Title, p.Apps.Any(o => o[0].Equals(app.Name, StringComparison.OrdinalIgnoreCase)), () =>
                {
                    p.Apps.RemoveAll(o => o[0].Equals(app.Name, StringComparison.OrdinalIgnoreCase));
                    if (tick.IsChecked == true) p.Apps.Add(new[] { app.Name, app.Title });
                    p.Save();
                });
                ImageSource icon;
                icons.TryGetValue(a.Name, out icon);
                return (UIElement)TickRow(tick, a.Title, null, null, Programs.Badge(icon, a.Title));
            })));
            content.Children.Add(Hint((GameWatch.Job.Running ? "" : "Allume « Session automatique » en haut pour que ce profil serve. ") + "À la fermeture du jeu, les applis et la fréquence d'avant reviennent."));
        }

        void InfoTab()
        {
            content.Children.Add(Rows(
                Item("Performances élevées", "Le processeur reste prêt au lieu de ralentir pour économiser l'énergie. Le PC consomme un peu plus.", null, Glyph("\uE945", "Accent")),
                Item("Minuteur précis", "Même réglage que la page Latence, seulement le temps de la session.", null, Glyph("\uE916", "Accent")),
                Item("Applis fermées, puis rouvertes", "Seulement celles que tu as cochées. Une appli qui te pose une question reste ouverte.", null, Glyph("\uE8BB", "Accent"))));
            content.Children.Add(Hint("En mode automatique, IXIHUB reste en arrière-plan, sans fenêtre, et se relance avec Windows."));
        }

        void Closing()
        {
            int n = list.Count(a => a.Chosen);
            closing.Text = n == 0 ? "Aucune" : n.ToString();
        }

        void AddGame()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Choisis le programme du jeu", Filter = "Programmes|*.exe" };
            if (d.ShowDialog(Host) != true) return;
            bool ok = GameWatch.Add(d.FileName);
            games = null;
            Fill();
            Host.Say(ok ? System.IO.Path.GetFileNameWithoutExtension(d.FileName) + " est ajouté à tes jeux." : "C'est un programme de Windows, pas un jeu.");
        }

        async Task SetAuto()
        {
            bool want = auto.IsChecked == true;
            await Host.Busy(want ? "Activation..." : "Arrêt...", () => { if (want) GameWatch.Job.Start(); else GameWatch.Job.Stop(); return 0; });
            await Sync();
            Host.Say(GameWatch.Job.Running == want ? (want ? "Session automatique active. Tu peux fermer IXIHUB et lancer ton jeu." : "Session automatique coupée." + (GameSession.Active ? " Une session est encore en cours : clique sur « Terminer la session »." : "")) : "Le changement n'a pas pu être fait.");
        }

        async Task Sync()
        {
            bool on = shownActive = GameSession.Active;
            auto.IsChecked = GameWatch.Job.Running;
            if (on) hero.Say("Session en cours", GameSession.Auto ? "Démarrée toute seule" + (GameSession.Game != "" ? ", avec le profil de " + GameLibrary.TitleOf(GameSession.Game) + "." : " avec ton jeu.") : "Ton PC est prêt. Termine-la quand tu as fini de jouer.", "Good");
            else hero.Say("Session arrêtée", "IXIHUB prépare le PC, puis remet tout comme avant.");
            power.Text = GameSession.HighPower ? "Élevée" : "Normale";
            timer.Text = WinTimer.Ms(WinTimer.Current());
            start.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            stop.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            var found = await Task.Run(() => GameSession.Apps());
            icons = await Task.Run(() => found.Where(a => a.File != null).ToDictionary(a => a.Name, a => Programs.IconOf("\"" + a.File + "\"")));
            list = found;
            Closing();
            Fill();
        }

        async Task Start()
        {
            await Sync();
            var close = list.Where(a => a.Chosen && a.Open).ToList();
            if (close.Count > 0 && !Host.Ask("Démarrer la session ?", "Ces applis vont se fermer :\n\n" + string.Join("\n", close.Select(a => "•  " + a.Title)) + "\n\nEnregistre ton travail avant. Une appli qui te pose une question reste ouverte.", "Démarrer")) return;
            var r = await Host.Busy("Préparation du PC...", () => GameSession.Start(false));
            await Sync();
            Host.Say("Session démarrée. Bon jeu !" + (r.Closed.Count > 0 ? " Fermé : " + string.Join(", ", r.Closed) + "." : "") + (r.StillOpen.Count > 0 ? " Encore ouvert, peut-être près de l'horloge : " + string.Join(", ", r.StillOpen) + "." : ""));
        }

        async Task Stop()
        {
            var failed = await Host.Busy("Retour à la normale...", () => GameSession.Stop());
            await Sync();
            Host.Say("Session terminée, tout est comme avant." + (failed.Count > 0 ? " À rouvrir toi-même : " + string.Join(", ", failed) + "." : ""));
        }
    }

    // -------------------------------------------------------------------- Latence
    public class LatencyPage : PageBase
    {
        readonly Hero hero;
        readonly TextBlock now = Big(), average = Big(), worst = Big();
        readonly CheckBox global = Ui.Switch("Autoriser la précision pour tout Windows", false), hold = Ui.Switch("Garder le minuteur précis", false);
        readonly WrapPanel values = new WrapPanel();
        readonly StackPanel notice = new StackPanel(), results = new StackPanel();
        readonly DispatcherTimer refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        uint chosen = 5100;
        static Tweak Global { get { return Tweaks.All.Single(t => t.Id == "minuteur"); } }

        public LatencyPage() : base("Latence", "Un minuteur de Windows plus précis, pour des jeux plus réguliers.")
        {
            hold.Click += (s, e) => Host.Do(() => Hold(hold.IsChecked == true));
            Body.Children.Add(hero = new Hero("Minuteur précis", "", hold).Add(Named("Précision", values)));
            Body.Children.Add(notice);
            Body.Children.Add(Stats("Précision actuelle", now, "Attente de 1 ms, en réalité", average, "Pire attente mesurée", worst));
            global.Click += (s, e) => Host.Do(SetGlobal);
            Body.Children.Add(Rows(
                Item("Mesurer", "Vérifie la précision réelle sur ton PC.", Do("Mesurer", () => Host.Do(Measure), true)),
                Item("Comparer les valeurs", "Essaie 6 précisions différentes, en 10 secondes environ.", Do("Comparer", "Comparer les valeurs", () => Host.Do(Compare))),
                Item(Global.Title, Global.Description + " Redémarrage nécessaire.", global)));
            Body.Children.Add(results);
            Body.Children.Add(Hint("Le gain est petit et dépend du jeu. Minuteur précis actif, le PC consomme un peu plus."));
            refresh.Tick += (s, e) => now.Text = WinTimer.Ms(WinTimer.Current());
        }

        public override Task OnShow() { refresh.Start(); Sync(); return Task.FromResult(0); }
        public override void OnHide() { refresh.Stop(); }

        void ShowValues()
        {
            values.Children.Clear();
            foreach (var u in WinTimer.Choices)
            {
                uint units = u;
                values.Children.Add(Small(WinTimer.Ms(u), "Précision : " + WinTimer.Ms(u), u == chosen, () => { chosen = units; ShowValues(); if (hold.IsChecked == true) Host.Do(() => Hold(true)); }));
            }
        }

        void Sync()
        {
            now.Text = WinTimer.Ms(WinTimer.Current());
            global.IsChecked = Tweaks.IsOn(Global);
            bool on = WinTimer.Holding();
            hold.IsChecked = on;
            uint saved = WinTimer.Saved();
            if (on && WinTimer.Choices.Contains(saved)) chosen = saved;
            ShowValues();
            if (on) hero.Say(null, "Actif. IXIHUB reste en arrière-plan, sans fenêtre, et se relance avec Windows.", "Good");
            else hero.Say(null, "Éteint. Une fois allumé, il reste en arrière-plan et démarre avec Windows.");
            notice.Children.Clear();
            if (Process.GetProcessesByName("SetTimerResolution").Length > 0)
                notice.Children.Add(Panel(Item("SetTimerResolution.exe tourne déjà", "Il fait la même chose : garder les deux n'apporte rien. Pour utiliser IXIHUB à la place, allume l'interrupteur ci-dessus, puis coupe SetTimerResolution au démarrage.",
                    Do("Voir le démarrage", () => Host.Show("demarrage")), Glyph("\uE7BA", "Warn"))));
        }

        async Task Hold(bool on)
        {
            uint units = chosen;
            await Host.Busy(on ? "Activation du minuteur précis..." : "Arrêt du minuteur précis...", () => { if (on) WinTimer.Start(units); else WinTimer.Stop(); return 0; });
            Sync();
            Host.Say(WinTimer.Holding() == on ? (on ? "Minuteur précis actif à " + WinTimer.Ms(units) + "." : "Minuteur précis arrêté.") : "Le changement n'a pas pu être fait.");
        }

        async Task SetGlobal()
        {
            bool on = global.IsChecked == true;
            int code = await Host.Busy("Application du réglage...", () => Tweaks.Apply(new[] { Global }, on));
            Sync();
            Host.Say(Result(code, (on ? "Réglage activé." : "Réglage annulé.") + " Redémarre le PC pour terminer."));
        }

        async Task Measure()
        {
            var r = await Host.Busy("Mesure en cours...", () => WinTimer.Measure(0, 1000));
            Anim.Number(average, r.Average.ToString("0.000") + " ms");
            Anim.Number(worst, r.Worst.ToString("0.000") + " ms");
        }

        async Task Compare()
        {
            var list = await Host.Busy("Comparaison des valeurs, environ 10 secondes...", () => new uint[] { 5000, 5050, 5100, 5150, 5200, 10000 }.Select(u => new { Asked = u, Stats = WinTimer.Measure(u, 1000) }).ToList());
            // Windows applique la demande la plus précise de tous les programmes : une valeur masquée par un autre n'est pas comparable.
            var valid = list.Where(x => Math.Abs((int)x.Stats.Units - (int)x.Asked) <= 20).ToList();
            var best = valid.OrderBy(x => x.Stats.Average).FirstOrDefault();
            // D'une mesure à l'autre, la moyenne bouge d'environ 0,03 ms : sous 0,05 ms d'écart, aucune valeur n'est mise en avant.
            if (valid.Count < 2 || valid.Max(x => x.Stats.Average) - best.Stats.Average < 0.05) best = null;
            results.Children.Clear();
            results.Children.Add(Label("Comparaison"));
            results.Children.Add(Rows(list.Select(x =>
            {
                bool ok = valid.Contains(x);
                return (UIElement)Item(WinTimer.Ms(x.Asked), ok ? "Pire attente : " + x.Stats.Worst.ToString("0.000") + " ms" : "Un autre programme impose déjà " + WinTimer.Ms(x.Stats.Units) + ".",
                    Value(ok ? x.Stats.Average.ToString("0.000") + " ms en moyenne" : "non mesurable", ok ? (x == best ? "Good" : "Text") : "Soft", x == best));
            })));
            results.Children.Add(Hint((best == null ? "Pas de vraie différence entre les valeurs mesurées. " : "Plus la moyenne est proche de 1 ms, mieux c'est. ") + "Ces mesures portent sur le minuteur, pas sur le délai entre ta souris et l'écran."));
        }
    }

    // --------------------------------------------------- Écran et carte graphique
    public class ScreenPage : PageBase
    {
        readonly Border scene = new Border { Margin = new Thickness(0, 0, 0, 12) };
        readonly TextBlock heat = Big(), load = Big(), memory = Big(), watts = Big();
        readonly CheckBox windowed = Ui.Switch("Optimiser les jeux en fenêtre", false), vrr = Ui.Switch("Fréquence variable pour les anciens jeux", false), hags = Ui.Switch("Planification GPU matérielle", false);
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        bool reading;
        static Tweak Hags { get { return Tweaks.All.Single(t => t.Id == "hags"); } }

        public ScreenPage() : base("Écran et carte graphique", "Tes écrans à leur vitesse maximale, et ta carte graphique sous surveillance.")
        {
            Body.Children.Add(scene);
            Body.Children.Add(Label("Carte graphique"));
            Body.Children.Add(Stats("Température", heat, "Utilisation", load, "Mémoire", memory, "Consommation", watts));
            Body.Children.Add(Label("Options de Windows pour les jeux"));
            windowed.Click += (s, e) => Option("SwapEffectUpgradeEnable", windowed);
            vrr.Click += (s, e) => Option("VRROptimizeEnable", vrr);
            hags.Click += (s, e) => Host.Do(SetHags);
            Body.Children.Add(Rows(
                Item("Optimiser les jeux en fenêtre", "Réduit la latence des jeux DirectX 10 et 11 joués en fenêtre ou en plein écran fenêtré. Relance le jeu ensuite.", windowed),
                Item("Fréquence variable pour les anciens jeux", "G-SYNC ou FreeSync dans les jeux DirectX 11 qui ne le gèrent pas, si ton écran le permet. Relance le jeu ensuite.", vrr),
                Item(Hags.Title, Hags.Description + " Redémarrage nécessaire.", hags)));
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        public override Task OnShow() { timer.Start(); Sync(); return Refresh(); }
        public override void OnHide() { timer.Stop(); }

        void Sync()
        {
            windowed.IsChecked = DxOptions.IsOn("SwapEffectUpgradeEnable");
            vrr.IsChecked = DxOptions.IsOn("VRROptimizeEnable");
            hags.IsChecked = Tweaks.IsOn(Hags);

            var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var x in Screens.List()) row.Children.Add(Monitor(x));
            var open = Do("Paramètres d'affichage", () => Host.Launch("ms-settings:display"));
            open.HorizontalAlignment = HorizontalAlignment.Right;
            open.Margin = new Thickness(0);
            scene.Child = Panel(Ui.Stack(open, Ui.At(row, 0, 10, 0, 4)));
            ((Border)scene.Child).Margin = new Thickness(0);
        }

        // Un petit écran dessiné aux bonnes proportions, sa fréquence dedans.
        UIElement Monitor(ScreenInfo x)
        {
            var screen = x;
            bool best = x.MaxHz - x.Hz <= 1;      // Windows arrondit : 279 et 280 sont le même réglage
            double ratio = x.Height == 0 ? 16.0 / 9 : (double)x.Width / x.Height, w = ratio >= 1 ? 214 : 120 * ratio, h = w / ratio;
            var view = Scenery(4);
            view.Children.Add(Mountains(h * 0.5));
            var hz = Ui.T(x.Hz.ToString(), 30, "Text", true);
            var unit = Ui.At(Ui.T("Hz", 14, "Text"), 5, 14, 0, 0);
            var number = Ui.Row(hz, unit);
            number.HorizontalAlignment = HorizontalAlignment.Center;
            number.VerticalAlignment = VerticalAlignment.Center;
            view.Children.Add(number);
            var frame = new Border { Width = w + 10, Height = h + 10, CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(5), BorderBrush = Ui.B("Side"), Background = Ui.B("Side"), Child = view };
            var foot = new Border { Width = 34, Height = 12, Background = Ui.B("Side"), HorizontalAlignment = HorizontalAlignment.Center };
            var bottom = new Border { Width = 86, Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.B("Side"), HorizontalAlignment = HorizontalAlignment.Center };
            var name = Ui.At(Ui.T(x.Name, 14, "Text", true), 0, 12, 0, 0);
            var size = Ui.T(x.Width + " × " + x.Height, 12.5, "Soft");
            FrameworkElement state;
            if (best) state = Ui.At(Ui.Row(Ui.At(Ui.Icon("\uE73E", 13, "Good"), 0, 0, 7, 0), Ui.T("Au maximum", 13, "Good", true)), 0, 14, 0, 0);
            else { state = Do("Passer à " + x.MaxHz + " Hz", () => Host.Do(() => Faster(screen)), true); state.Margin = new Thickness(0, 8, 0, 0); }
            foreach (var e in new FrameworkElement[] { name, size, state }) e.HorizontalAlignment = HorizontalAlignment.Center;
            var slot = new Grid { Height = 40, Children = { state } };
            var all = Ui.Stack(frame, foot, bottom, name, size, slot);
            all.Margin = new Thickness(22, 0, 22, 8);
            all.VerticalAlignment = VerticalAlignment.Bottom;
            return all;
        }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            GpuState g;
            try { g = await Task.Run(() => Gpu.Read()); } finally { reading = false; }
            if (g == null) { heat.FontSize = 14; heat.Text = "Cartes NVIDIA seulement"; timer.Stop(); return; }
            Anim.Number(heat, g.Temperature + " °C");
            heat.Foreground = Ui.B(g.Temperature < 80 ? "Good" : g.Temperature < 88 ? "Warn" : "Bad");
            Anim.Number(load, g.Load < 0 ? "–" : g.Load + " %");
            Anim.Number(memory, g.Total <= 0 ? "–" : g.Used.ToString("0.0") + " / " + g.Total.ToString("0") + " Go");
            Anim.Number(watts, g.Watts < 0 ? "–" : g.Watts.ToString("0") + " W");
        }

        async Task Faster(ScreenInfo s)
        {
            if (!Screens.SetHz(s.Device, s.MaxHz, false)) { Host.Say("Windows refuse cette fréquence. Essaie depuis les paramètres d'affichage."); return; }
            await Task.Delay(1500);
            bool keep = Host.Ask("Garder " + s.MaxHz + " Hz ?", "Si l'image est normale, garde ce réglage. Sans réponse, l'ancienne fréquence revient toute seule.", "Garder", 15);
            bool ok = Screens.SetHz(s.Device, keep ? s.MaxHz : s.Hz, keep);
            Sync();
            Host.Say(!ok ? "Le changement n'a pas pu être enregistré." : keep ? "Écran réglé à " + s.MaxHz + " Hz." : "Retour à " + s.Hz + " Hz.");
        }

        void Option(string name, CheckBox sw)
        {
            DxOptions.Set(name, sw.IsChecked == true);
            Sync();
            Host.Say("Réglage " + (sw.IsChecked == true ? "activé" : "coupé") + ". Relance ton jeu pour le voir.");
        }

        async Task SetHags()
        {
            bool on = hags.IsChecked == true;
            int code = await Host.Busy("Application du réglage...", () => Tweaks.Apply(new[] { Hags }, on));
            Sync();
            Host.Say(Result(code, (on ? "Réglage activé." : "Réglage annulé.") + " Redémarre le PC pour terminer."));
        }
    }

    // -------------------------------------------------------------------- Discord
    public class DiscordPage : PageBase
    {
        const string Warning = "Discord se ferme puis se rouvre tout seul. Un appel, un stream ou un envoi de fichier en cours sera coupé.";
        readonly Hero hero;
        readonly ProgressBar bar = new ProgressBar { Maximum = 1, Height = 6, Margin = new Thickness(0, 14, 0, 4) };
        readonly TextBlock memory = Big(), share = Big(), since = Big(), cache = Value("–");
        readonly CheckBox acceleration = Ui.Switch("Accélération matérielle", false);
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        readonly Button restart;
        bool reading, installed;

        public DiscordPage() : base("Discord", "Garde-le léger, sans toucher à tes messages ni à ta connexion.")
        {
            installed = DiscordApp.Installed;
            if (!installed) { Body.Children.Add(Panel(Ui.T("Discord n'est pas installé sur ce PC."))); return; }
            restart = Ui.Btn("Relancer Discord", "\uE72C", true, () => Host.Do(Restart));
            Body.Children.Add(hero = new Hero("Discord", "", restart));
            hero.Under.Children.Add(bar);
            Body.Children.Add(Stats("Mémoire utilisée", memory, "Part de ta mémoire vive", share, "Ouvert depuis", since));
            acceleration.Click += (s, e) => Host.Do(Accelerate);
            Body.Children.Add(Rows(
                Item("Vider le cache de Discord", "Libère de la place sur le disque, pas de la mémoire. Les images se rechargeront au besoin.", Ui.Row(cache, Ui.At(Do("Vider", "Vider le cache de Discord", () => Host.Do(ClearCache)), 14, 0, 0, 0))),
                Item("Accélération matérielle", "La carte graphique affiche Discord à la place du processeur. Coupe-la si Discord gêne tes jeux ou tes streams.", acceleration)));
            Body.Children.Add(Label("Alléger l'interface"));
            Body.Children.Add(Rows(
                Item("Mode compact", "Dans Discord : Paramètres, Apparence, puis l'affichage compact des messages.", Do("Ouvrir", "Ouvrir les réglages d'apparence de Discord", () => Host.Launch("discord://-/settings/appearance"))),
                Item("Moins d'animations", "Dans Discord : Paramètres, Accessibilité, puis coupe la lecture automatique des GIF et des emojis animés.", Do("Ouvrir", "Ouvrir les réglages d'accessibilité de Discord", () => Host.Launch("discord://-/settings/accessibility")))));
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        public override async Task OnShow()
        {
            if (!installed) return;
            timer.Start();
            acceleration.IsChecked = DiscordApp.Accelerated();
            await Refresh();
            await ShowCache();
        }
        public override void OnHide() { timer.Stop(); }

        async Task ShowCache() { Anim.Number(cache, Ui.Size(await Task.Run(() => DiscordApp.CacheSize()))); }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            DiscordState d;
            MemInfo m;
            try { d = await Task.Run(() => DiscordApp.Read()); m = await Task.Run(() => Mem.Read()); } finally { reading = false; }
            bool open = d.Count > 0;
            double total = m.Total * 1073741824.0, part = open && total > 0 ? d.Memory / total : 0;
            hero.Say(open ? "Discord est ouvert" : "Discord est fermé", open ? "Le relancer libère de la mémoire quand il est ouvert depuis des heures. Inutile si ton PC a encore de la place." : "Il n'utilise pas de mémoire.");
            restart.IsEnabled = open;
            bar.Value = part;
            Anim.Number(memory, open ? Ui.Size(d.Memory) : "Fermé");
            Anim.Number(share, open && total > 0 ? (part * 100).ToString("0.0") + " %" : "–");
            var t = open ? DateTime.Now - d.Since : TimeSpan.Zero;
            since.Text = !open ? "–" : t.TotalHours >= 1 ? (int)t.TotalHours + " h " + t.Minutes.ToString("00") : Math.Max(0, t.Minutes) + " min";
        }

        async Task Restart()
        {
            long before = (await Task.Run(() => DiscordApp.Read())).Memory;
            if (before == 0) { Host.Say("Discord est fermé : il n'utilise pas de mémoire."); return; }
            if (!Host.Ask("Relancer Discord ?", Warning, "Relancer")) return;
            bool ok = await Host.Busy("Relance de Discord...", () => DiscordApp.WhileClosed(null));
            await Refresh();
            Host.Say(ok ? "Discord est relancé. Il utilisait " + Ui.Size(before) + " avant ; attends une minute pour comparer." : "Discord n'a pas pu être relancé. Ouvre-le depuis le menu Démarrer.");
        }

        async Task ClearCache()
        {
            long before = await Task.Run(() => DiscordApp.CacheSize());
            if (before == 0) { Host.Say("Le cache de Discord est déjà vide."); return; }
            if (!Host.Ask("Vider le cache de Discord ?", "Cache à supprimer : " + Ui.Size(before) + ". Discord le recréera petit à petit.\n\n" + Warning, "Vider")) return;
            bool ok = await Host.Busy("Nettoyage de Discord...", () => DiscordApp.ClearCache());
            await ShowCache();
            Host.Say(ok ? "Cache de Discord vidé." : "Le nettoyage n'a pas pu être terminé. Vérifie que Discord est bien ouvert.");
        }

        async Task Accelerate()
        {
            bool on = acceleration.IsChecked == true, ok = false;
            try
            {
                if (!Host.Ask(on ? "Activer l'accélération matérielle ?" : "Couper l'accélération matérielle ?", Warning, on ? "Activer" : "Couper")) return;
                ok = await Host.Busy("Application du réglage...", () => DiscordApp.SetAccelerated(on));
                Host.Say(ok ? "Accélération matérielle " + (on ? "activée." : "coupée.") : "Le changement n'a pas pu être fait entièrement.");
            }
            finally { acceleration.IsChecked = DiscordApp.Accelerated(); }
        }
    }
}
