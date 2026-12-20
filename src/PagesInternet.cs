// Pages du groupe « Internet » : connexion et surveillance.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace IXIHUB
{
    // ------------------------------------------------------------------ Connexion
    public class NetPage : PageBase
    {
        readonly Hero hero;
        readonly TextBlock down = Big(), loaded = Big(), loss = Big(), box = Ui.T("–", 13, "Soft"), internet = Ui.T("–", 13, "Soft");
        readonly Border toBox = Wire(), toInternet = Wire();
        readonly StackPanel content = new StackPanel();
        readonly TabBar tabs;
        readonly Button optimize, restore;
        string nicId, nicName;
        List<NicIssue> issues = new List<NicIssue>();
        bool nicBack;
        Report last;

        public NetPage() : base("Connexion", "Teste ta ligne et trouve ce qui la freine.")
        {
            restore = Do("Restaurer", () => Host.Do(() => Change("Remettre les réglages réseau d'origine.", "--restore")));
            optimize = Do("Optimiser", () => Host.Do(Optimize));
            Body.Children.Add(hero = new Hero("Connexion pas encore testée", "Le test télécharge environ 300 Mo.", Ui.Btn("Diagnostiquer", "\uE768", true, () => Host.Do(Diagnose))));
            hero.Add(Way());
            Body.Children.Add(Stats("Débit descendant", down, "Ping quand la ligne est chargée", loaded, "Pertes au repos", loss));
            Body.Children.Add(tabs = new TabBar(Fill, "Conseils", "Serveurs DNS", "Carte réseau"));
            Body.Children.Add(content);
            Fill();
        }

        // Le trajet : PC, box, Internet. Les traits prennent la couleur de la mesure.
        static Border Wire() { return new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.B("Chip"), Margin = new Thickness(10, 21, 10, 0), VerticalAlignment = VerticalAlignment.Top }; }

        static StackPanel Stop(string glyph, string name, TextBlock value)
        {
            var icon = Ui.Icon(glyph, 20);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            var round = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Ui.B("Chip"), Child = icon };
            var t = Ui.At(Ui.T(name, 13, "Text", true), 0, 6, 0, 0);
            t.HorizontalAlignment = value.HorizontalAlignment = HorizontalAlignment.Center;
            var p = Ui.Stack(round, t, value);
            p.Width = 130;
            return p;
        }

        UIElement Way()
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 2), MaxWidth = 760 };
            var parts = new FrameworkElement[] { Stop("\uE977", "Ton PC", Ui.T("", 13, "Soft")), toBox, Stop("\uE839", "Ta box", box), toInternet, Stop("\uE774", "Internet", internet) };
            for (int i = 0; i < parts.Length; i++)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = i % 2 == 0 ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(parts[i], i);
                g.Children.Add(parts[i]);
            }
            // Les traits vont jusqu'aux ronds, pas seulement jusqu'au bord des étiquettes.
            toBox.Margin = toInternet.Margin = new Thickness(-33, 21, -33, 0);
            return g;
        }

        void Fill()
        {
            content.Children.Clear();
            tabs.Action();
            if (tabs.Current == 0) AdviceTab(); else if (tabs.Current == 1) DnsTab(); else NicTab();
            Buttons();
        }

        void AdviceTab()
        {
            tabs.Action(optimize, restore);
            if (last == null) content.Children.Add(Panel(Ui.T("Lance un diagnostic pour voir les conseils.", 13, "Soft")));
            else content.Children.Add(Rows(Net.Advice(last).Select(a => { var t = Ui.T(a, 13); t.VerticalAlignment = VerticalAlignment.Center; return (UIElement)Ui.Line(Glyph("\uE82F", "Accent"), t, null); })));
            content.Children.Add(Hint("« Optimiser » règle le DNS, la fenêtre de réception et l'économie d'énergie Wi-Fi si le test montre que c'est utile. « Restaurer » annule tout."));
        }

        void DnsTab()
        {
            tabs.Action(Do("Vider le cache DNS", () => Host.Say(Sys.FlushDns() ? "Cache DNS vidé." : "Le cache DNS n'a pas pu être vidé.")));
            if (last == null || last.Dns.Count == 0) { content.Children.Add(Panel(Ui.T(last == null ? "Lance un diagnostic pour comparer les serveurs DNS." : "Aucun serveur DNS n'a pu être testé.", 13, "Soft"))); return; }
            var sorted = last.Dns.OrderBy(x => x.Ms < 0 ? double.MaxValue : x.Ms).ToList();
            content.Children.Add(Rows(sorted.Select(d =>
            {
                var dns = d;
                var right = Ui.Row(Value(d.Ms < 0 ? "pas de réponse" : d.Ms.ToString("0.0") + " ms", d.Ms < 0 ? "Soft" : d == sorted[0] ? "Good" : "Text"));
                right.VerticalAlignment = VerticalAlignment.Center;
                if (!d.IsCurrent && d.Ms >= 0) right.Children.Add(Ui.At(Do("Utiliser", "Utiliser " + dns.Name, () => Host.Do(() => Change("Remplacer le DNS actuel par " + dns.Name + ".\n\nÀ éviter si ce PC dépend du DNS d'une entreprise ou d'un contrôle parental.", "--apply \"" + Sys.DnsArg(last.Nic, dns) + "\""))), 14, 0, 0, 0));
                return (UIElement)Item(d.Name, d.TestAddress, right);
            })));
            content.Children.Add(Hint("Le DNS trouve l'adresse des sites. Un DNS rapide ouvre les pages plus vite, mais ne change pas le ping en jeu."));
        }

        void NicTab()
        {
            if (nicId == null) { content.Children.Add(Panel(Ui.T("Aucune carte réseau connectée.", 13, "Soft"))); return; }
            string id = nicId;
            var right = Ui.Row();
            right.VerticalAlignment = VerticalAlignment.Center;
            if (nicBack) right.Children.Add(Do("Remettre comme avant", () => Host.Do(() => FixNic(id, true))));
            if (issues.Count > 0) right.Children.Add(Do("Corriger", () => Host.Do(() => FixNic(id, false)), true));
            var rows = new List<UIElement> { Item(issues.Count == 0 ? "Carte réseau bien réglée" : issues.Count + (issues.Count > 1 ? " mauvais réglages" : " mauvais réglage") + " sur la carte réseau", nicName, right, Glyph(issues.Count == 0 ? "\uE73E" : "\uE7BA", issues.Count == 0 ? "Good" : "Warn")) };
            rows.AddRange(issues.Select(i => (UIElement)Item(i.Title, i.Detail, null)));
            content.Children.Add(Rows(rows));
        }

        public override async Task OnShow() { Buttons(); await Nic(); if (tabs.Current == 2) Fill(); }

        // Réglages de la carte réseau qui freinent ou coupent la connexion.
        async Task Nic()
        {
            var nic = await Task.Run(() => Net.ActiveNic());
            issues = nic == null ? new List<NicIssue>() : await Task.Run(() => NicCheck.Check(nic.Id));
            nicBack = nic != null && NicCheck.HasBackup(nic.Id);
            nicId = nic == null ? null : nic.Id;
            nicName = nic == null ? null : nic.Description;
            tabs.Count(2, issues.Count > 0 ? (int?)issues.Count : null);
        }

        async Task FixNic(string id, bool undo)
        {
            if (!Host.Ask(undo ? "Remettre les anciens réglages ?" : "Corriger la carte réseau ?", (undo ? "Les réglages d'avant la correction reviennent." : "Les réglages signalés reprennent leur valeur d'usine. Tu pourras revenir en arrière.") + "\n\nInternet se coupe quelques secondes : évite pendant une partie ou un appel.", "Continuer")) return;
            int code = await Host.Busy("Réglage de la carte réseau...", () => Sys.RunElevated((undo ? "--nicback " : "--nic ") + new Guid(id).ToString("B")));
            if (code == 0) await Host.Busy("Retour de la connexion...", () => { for (int i = 0; i < 20 && Net.ActiveNic() == null; i++) System.Threading.Thread.Sleep(500); return 0; });
            await Nic();
            Fill();
            Host.Say(Result(code, undo ? "Anciens réglages remis." : "Carte réseau corrigée."));
        }

        void Buttons() { restore.IsEnabled = Sys.HasBackup(); optimize.IsEnabled = last != null && last.Nic != null; }

        static void Set(TextBlock t, string text, string color) { Anim.Number(t, text); t.Foreground = Ui.B(color); }
        static string Ms(PingStats p) { return p == null || p.Avg < 0 ? "n/d" : p.Avg < 1 ? "< 1 ms" : p.Avg.ToString("0") + " ms"; }
        static string Rate(double v, double good, double ok) { return v < 0 ? "Text" : v < good ? "Good" : v < ok ? "Warn" : "Bad"; }

        async Task Diagnose()
        {
            last = await Host.Busy("Diagnostic en cours...", () => Net.Run(Host.Progress));
            Display();
        }

        void Display()
        {
            var r = last;
            foreach (var t in new[] { down, loaded, loss }) Set(t, "–", "Text");
            foreach (var t in new[] { box, internet }) Set(t, "–", "Soft");
            toBox.Background = toInternet.Background = Ui.B("Chip");
            if (r.Nic == null) hero.Say("Pas d'Internet", "Vérifie le câble ou le Wi-Fi, puis redémarre la box.", "Bad");
            else
            {
                string cBox = r.Box == null ? "Text" : Rate(r.Box.Avg, 5, 15), cNet = Rate(r.Internet.Avg, 40, 80);
                string cLoaded = r.Loaded.Avg < 0 || r.Internet.Avg < 0 ? "Text" : r.Loaded.LossPercent > 5 ? "Warn" : Rate(Math.Max(0, r.Loaded.Avg - r.Internet.Avg), 40, 100);
                string cLoss = r.Internet.Received == 0 ? "Text" : r.Internet.LossPercent == 0 ? "Good" : r.Internet.LossPercent <= 2 ? "Warn" : "Bad";
                Set(down, r.DownMbps < 0 ? "n/d" : r.DownMbps.ToString("0") + " Mb/s", "Text");
                Set(loaded, Ms(r.Loaded), cLoaded);
                Set(loss, r.Internet.Received == 0 ? "n/d" : r.Internet.LossPercent.ToString("0.#") + " %", cLoss);
                Set(box, Ms(r.Box), cBox);
                Set(internet, Ms(r.Internet), cNet);
                toBox.Background = Ui.B(cBox == "Text" ? "Chip" : cBox);
                toInternet.Background = Ui.B(cNet == "Text" ? "Chip" : cNet);
                var all = new[] { cBox, cNet, cLoaded, cLoss };
                if (r.Internet.Received == 0) hero.Say("Mesure incomplète", "Le serveur de test ne répond pas au ping.", "Warn");
                else if (all.Contains("Bad")) hero.Say("Ta connexion a un souci", "Regarde les conseils plus bas.", "Bad");
                else if (all.Contains("Warn")) hero.Say("Ta connexion peut être meilleure", "Regarde les conseils plus bas.", "Warn");
                else hero.Say("Ta connexion est bonne", "Ping bas et pas de perte.", "Good");
            }
            Fill();
        }

        async Task Optimize()
        {
            var args = new List<string>();
            var text = new List<string>();
            var dns = Net.BetterDns(last);
            if (dns != null) { args.Add(Sys.DnsArg(last.Nic, dns)); text.Add("•  Remplacer le DNS actuel par " + dns.Name); }
            if (last.AutoTuningLimited) { args.Add("tcp"); text.Add("•  Remettre la fenêtre de réception TCP en mode normal"); }
            if (last.WifiPowerSaving) { args.Add("wifi"); text.Add("•  Désactiver l'économie d'énergie Wi-Fi sur secteur"); }
            if (args.Count == 0) { Host.Say("Les réglages réseau de ce PC sont déjà bons : rien à changer."); return; }
            await Change(string.Join("\n", text), "--apply " + string.Join(" ", args.Select(a => "\"" + a + "\"")));
        }

        async Task Change(string what, string args)
        {
            if (!Host.Ask("Modifier les réglages réseau", what + (args == "--restore" ? "" : "\n\n« Restaurer », dans l'onglet Conseils, annule ce changement."), "Continuer")) return;
            int code = await Host.Busy("Application des réglages...", () => Sys.RunElevated(args));
            bool works = code != 0 || await Host.Busy("Vérification de la connexion...", () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    System.Threading.Thread.Sleep(1000);
                    try { if (System.Net.Dns.GetHostAddresses("www.microsoft.com").Length > 0) return true; } catch (System.Net.Sockets.SocketException) { }
                }
                return false;
            });
            Buttons();
            Host.Say(works ? Result(code, "Réglages réseau appliqués.") : "Les sites ne répondent plus. Clique sur « Restaurer », dans l'onglet Conseils.");
        }
    }

    // --------------------------------------------------------------- Surveillance
    public class WatchPage : PageBase
    {
        readonly Hero hero;
        readonly TextBlock count = Big(), total = Big(), longest = Big();
        readonly CheckBox on = Ui.Switch("Surveiller la connexion", false);
        readonly StackPanel history = new StackPanel();
        readonly Grid days = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        List<Outage> list = new List<Outage>();
        string shown;
        bool reading;

        public WatchPage() : base("Surveillance", "Chaque coupure d'Internet notée, avec son origine.")
        {
            on.Click += (s, e) => Host.Do(Toggle);
            Body.Children.Add(hero = new Hero("Surveiller la connexion", "", on).Add(days));
            Body.Children.Add(Stats("Coupures sur 7 jours", count, "Temps sans Internet", total, "La plus longue", longest));
            Body.Children.Add(Ui.At(Ui.Line(null, Label("Dernières coupures"), Ui.At(Ui.Row(Do("Copier le relevé", Copy), Do("Effacer", "Effacer le relevé", () => Host.Do(Clear))), 0, 0, 0, 0)), 0, 4, 0, 4));
            Body.Children.Add(history);
            Body.Children.Add(Hint("Le relevé peut servir de preuve auprès de ton opérateur. Les coupures de moins de 5 secondes environ ne sont pas vues."));
            timer.Tick += (s, e) => Host.Do(Refresh);
        }

        public override Task OnShow() { timer.Start(); return Refresh(); }
        public override void OnHide() { timer.Stop(); }

        // Une case par jour : le nombre de coupures, en couleur s'il y en a.
        void Week(List<Outage> week)
        {
            days.Children.Clear();
            days.ColumnDefinitions.Clear();
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            for (int i = 0; i < 7; i++)
            {
                var day = DateTime.Today.AddDays(i - 6);
                int n = week.Count(o => o.Start.Date == day);
                var number = Ui.T(n == 0 ? "" : n.ToString(), 14, "Page", true);
                number.HorizontalAlignment = HorizontalAlignment.Center;
                number.VerticalAlignment = VerticalAlignment.Center;
                var cell = new Border { Height = 34, CornerRadius = new CornerRadius(5), Background = Ui.B(n == 0 ? "Chip" : n < 5 ? "Warn" : "Bad"), Child = number, ToolTip = day.ToString("dddd d MMMM", fr) + " : " + (n == 0 ? "aucune coupure notée" : n + (n > 1 ? " coupures" : " coupure")) };
                var name = Ui.At(Ui.T(i == 6 ? "auj." : day.ToString("ddd", fr), 12, i == 6 ? "Text" : "Soft"), 0, 5, 0, 0);
                name.HorizontalAlignment = HorizontalAlignment.Center;
                var col = Ui.Stack(cell, name);
                col.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 6 ? 0 : 4, 0);
                days.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetColumn(col, i);
                days.Children.Add(col);
            }
        }

        async Task Refresh()
        {
            if (reading) return;
            reading = true;
            Outage live;
            bool watching;
            try { list = await Task.Run(() => NetWatch.History()); live = await Task.Run(() => NetWatch.Ongoing()); watching = NetWatch.Watching(); } finally { reading = false; }
            on.IsChecked = watching;
            if (!watching) hero.Say(null, "Éteint. Une fois allumé, il reste en arrière-plan et démarre avec Windows.");
            else if (live != null) hero.Say(null, "Internet est coupé en ce moment.", "Bad");
            else hero.Say(null, "Allumé, Internet fonctionne. Tu peux fermer IXIHUB, la surveillance continue.", "Good");

            string key = list.Count + "|" + (list.Count > 0 ? list[0].Start.ToString("s") : "") + watching + DateTime.Today.ToString("d");
            if (key == shown) return;      // rien de nouveau : on ne redessine pas
            shown = key;
            var week = list.Where(o => o.Start > DateTime.Now.AddDays(-7)).ToList();
            count.Text = week.Count.ToString();
            total.Text = week.Count == 0 ? "–" : NetWatch.Span(TimeSpan.FromSeconds(week.Sum(o => o.Length.TotalSeconds)));
            longest.Text = week.Count == 0 ? "–" : NetWatch.Span(week.Max(o => o.Length));
            Week(week);
            history.Children.Clear();
            if (list.Count == 0) history.Children.Add(Panel(Ui.T(watching ? "Aucune coupure notée pour l'instant." : "Allume la surveillance pour commencer à noter les coupures.", 13, "Soft")));
            else history.Children.Add(Rows(list.Take(50).Select(o => (UIElement)Item(NetWatch.Where(o.Cause), "Le " + o.Start.ToString("dd/MM") + " à " + o.Start.ToString("HH:mm:ss") + ". " + NetWatch.Advice(o.Cause),
                Value(NetWatch.Span(o.Length)), Glyph(o.Cause == Cause.Link ? "\uE839" : o.Cause == Cause.Box ? "\uE968" : "\uE774", "Warn")))));
        }

        async Task Toggle()
        {
            bool want = on.IsChecked == true;
            await Host.Busy(want ? "Activation de la surveillance..." : "Arrêt de la surveillance...", () => { if (want) NetWatch.Start(); else NetWatch.Stop(); return 0; });
            await Refresh();
            Host.Say(NetWatch.Watching() == want ? (want ? "Surveillance active. Tu peux fermer IXIHUB, elle continue." : "Surveillance arrêtée. Le relevé est gardé.") : "Le changement n'a pas pu être fait.");
        }

        void Copy()
        {
            if (list.Count == 0) { Host.Say("Aucune coupure à copier."); return; }
            try { Clipboard.SetText(NetWatch.Text(list)); Host.Say("Relevé copié. Colle-le dans un message à ton opérateur."); }
            catch (System.Runtime.InteropServices.COMException) { Host.Say("Le presse-papiers est occupé par un autre programme. Réessaie."); }
        }

        async Task Clear()
        {
            if (list.Count == 0) { Host.Say("Le relevé est déjà vide."); return; }
            if (!Host.Ask("Effacer le relevé ?", "Les " + list.Count + " coupures notées seront supprimées définitivement.", "Effacer")) return;
            NetWatch.Clear();
            await Refresh();
        }
    }
}
