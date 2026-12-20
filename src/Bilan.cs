// Bilan du PC : la liste courte de ce qui reste à régler, avec la page où le faire.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace IXIHUB
{
    public class Point2Fix { public string Id, Title, Detail, Page, Glyph; public int Level; }     // 1 = à voir, 2 = danger

    public static class Bilan
    {
        const string Key = @"Software\IXIHUB", Value = "Ignores";

        public static List<string> Ignored() { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return ((k == null ? null : k.GetValue(Value) as string[]) ?? new string[0]).ToList(); }
        static void Save(IEnumerable<string> l) { using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(Value, l.ToArray()); }
        public static void Ignore(string id) { Save(Ignored().Concat(new[] { id }).Distinct()); }
        public static void ShowAll() { Save(new string[0]); }

        static void Try(Action a) { try { a(); } catch (Exception) { } }      // une vérification impossible ne bloque pas les autres

        public static List<Point2Fix> Run(List<Check> security)
        {
            var l = new List<Point2Fix>();
            Action<string, string, string, string, string> add = (id, glyph, title, detail, page) => l.Add(new Point2Fix { Id = id, Glyph = glyph, Title = title, Detail = detail, Page = page, Level = 1 });

            foreach (var c in security.Where(c => c.Level > 0)) l.Add(new Point2Fix { Id = "secu:" + c.Title, Glyph = "", Title = c.Title, Detail = c.Detail, Page = "securite", Level = c.Level });

            Try(() =>
            {
                foreach (var s in Screens.List().Where(s => s.MaxHz - s.Hz > 1))
                    add("ecran:" + s.Width + "x" + s.Height + ":" + s.Name, "", s.Name + " à " + s.Hz + " Hz au lieu de " + s.MaxHz, "L'image serait plus fluide à la fréquence maximale.", "ecran");
            });
            Try(() =>
            {
                var nic = Net.ActiveNic();
                int n = nic == null ? 0 : NicCheck.Check(nic.Id).Count;
                if (n > 0) add("reseau", "", "Carte réseau mal réglée", n + (n > 1 ? " réglages peuvent freiner" : " réglage peut freiner") + " ou couper ta connexion.", "connexion");
            });
            Try(() =>
            {
                var week = NetWatch.History().Where(o => o.Start > DateTime.Now.AddDays(-7)).ToList();
                if (week.Count > 0) add("coupures:" + week[0].Start.ToString("s"), "", week.Count + (week.Count > 1 ? " coupures" : " coupure") + " d'Internet en 7 jours", "Regarde d'où elles viennent : câble, box ou opérateur.", "surveillance");
            });
            Try(() =>
            {
                // Seulement le sérieux ou le récent : le détail est dans la page Santé du PC.
                var all = Health.History();
                var last = all.Where(i => i.Serious && i.When > DateTime.Now.AddDays(-7)).ToList();
                var bad = last.Where(i => i.Kind != Trouble.App && i.Kind != Trouble.Frozen && i.Kind != Trouble.Cut).ToList();
                if (bad.Count > 0) add("sante:" + bad[0].When.ToString("s"), "\uE95E", bad[0].Title, "Le " + bad[0].When.ToString("dd/MM") + ". " + bad[0].Detail, "sante");
                foreach (var g in last.Where(i => i.App != "").GroupBy(i => i.App.ToLowerInvariant()).Where(g => g.Count() >= 3).Take(2))
                    add("plante:" + g.Key + ":" + g.First().When.ToString("s"), "\uE95E", Programs.Nice(g.First().App) + " plante souvent", g.Count() + " fois en 7 jours.", "sante");
            });
            foreach (var page in new[] { "opt", "perso" })
                Try(() =>
                {
                    var off = Tweaks.All.Where(t => t.Page == page && t.Recommended && !Tweaks.IsOn(t)).ToList();
                    if (off.Count > 0) add("conseils:" + string.Join(",", off.Select(t => t.Id)), "", off.Count + (off.Count > 1 ? " réglages conseillés à activer" : " réglage conseillé à activer"), string.Join(", ", off.Take(3).Select(t => t.Title)) + (off.Count > 3 ? "..." : "."), page == "opt" ? "optimiser" : "perso");
                });
            Try(() =>
            {
                var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                double free = d.TotalFreeSpace / 1073741824.0;
                if (free < 30 || free < d.TotalSize / 1073741824.0 * 0.1) add("place", "", "Plus que " + free.ToString("0") + " Go libres sur le disque", "Un disque presque plein ralentit Windows et bloque les mises à jour.", "nettoyage");
            });
            Try(() =>
            {
                int n = Startup.List().Count(e => e.Enabled);
                if (n > 10) add("demarrage", "", n + " programmes se lancent avec Windows", "Coupe ceux dont tu n'as pas besoin tout de suite.", "demarrage");
            });
            Try(() => { if (GameSession.Active && !GameSession.Auto) add("session", "", "Session de jeu encore en cours", "Termine-la quand tu as fini de jouer.", "jeu"); });
            return l.OrderByDescending(p => p.Level).ToList();
        }
    }
}
