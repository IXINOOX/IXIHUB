// Fonctions de l'appli : réglages réversibles, démarrage, tâches, applis, nettoyage, sécurité, infos du PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace IXIHUB
{
    public enum After { Nothing, Explorer, SignOut, Restart }

    public class RegValue
    {
        public bool Machine, MissingIsOn, AtMost;    // AtMost : une valeur plus basse convient aussi (ne pas dégrader un réglage déjà meilleur)
        public string Path, Name;
        public object On, Off;              // Off = null : la valeur est supprimée
        public string DeleteTree;           // clé créée par le réglage, supprimée avec lui
    }

    public class Tweak
    {
        public string Id, Page, Category, Title, Description;
        public bool Recommended, OneWay;    // OneWay : protection, l'appli ne sait que l'activer
        public After After;
        public RegValue[] Values;
        public bool Admin { get { return Values.Any(v => v.Machine || v.Path.Contains(@"\Policies\")); } }
    }

    // ------------------------------------------------------ Réglages réversibles
    public static class Tweaks
    {
        public static string TestRoot;      // tests : tout est redirigé sous HKCU\<TestRoot>
        public static string UserSid;       // partie élevée : utilisateur qui a lancé l'appli
        const string Store = @"SOFTWARE\IXIHUB\Tweaks";
        const string Cv = @"Software\Microsoft\Windows\CurrentVersion\";
        const string Adv = Cv + @"Explorer\Advanced";
        const string Cdm = Cv + "ContentDeliveryManager";
        const string Pol = @"SOFTWARE\Policies\Microsoft\Windows\";

        static RegValue U(string path, string name, object on, object off) { return new RegValue { Path = path, Name = name, On = on, Off = off }; }
        static RegValue M(string path, string name, object on, object off) { return new RegValue { Machine = true, Path = path, Name = name, On = on, Off = off }; }
        static RegValue Def(RegValue v) { v.MissingIsOn = true; return v; }

        static RegValue Max(RegValue v) { v.AtMost = true; return v; }

        static Tweak T(string page, string cat, string id, string title, string desc, bool rec, After after, params RegValue[] values)
        {
            return new Tweak { Page = page, Category = cat, Id = id, Title = title, Description = desc, Recommended = rec, After = after, Values = values };
        }

        public static readonly Tweak[] All =
        {
            T("opt", "Jeux", "modejeu", "Mode Jeu", "Donne la priorité au jeu et évite les installations de mises à jour pendant une partie.", true, After.Nothing,
                Def(U(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, 0))),
            T("opt", "Jeux", "dvr", "Couper l'enregistrement en arrière-plan", "Arrête la capture vidéo permanente de la Xbox Game Bar, qui consomme du processeur graphique.", true, After.Nothing,
                U(Cv + "GameDVR", "AppCaptureEnabled", 0, 1), U(@"System\GameConfigStore", "GameDVR_Enabled", 0, 1)),
            T("opt", "Jeux", "hags", "Planification GPU matérielle", "Peut réduire la latence. Nécessaire pour la génération d'images DLSS. À désactiver si un jeu devient instable.", false, After.Restart,
                M(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, 1)),
            T("opt", "Jeux", "souris", "Couper l'accélération de la souris", "Le curseur suit exactement ta main : utile pour viser. La sensation change au début.", false, After.Nothing,
                U(@"Control Panel\Mouse", "MouseSpeed", "0", "1"), U(@"Control Panel\Mouse", "MouseThreshold1", "0", "6"), U(@"Control Panel\Mouse", "MouseThreshold2", "0", "10")),

            T("opt", "Réactivité", "delai", "Lancer les programmes de démarrage sans attendre", "Supprime le délai que Windows ajoute après l'ouverture de session.", false, After.Nothing,
                U(Cv + @"Explorer\Serialize", "StartupDelayInMSec", 0, null)),
            T("opt", "Réactivité", "menus", "Menus plus rapides", "Réduit le délai d'ouverture des sous-menus de 400 à 100 ms.", true, After.SignOut,
                Max(U(@"Control Panel\Desktop", "MenuShowDelay", "100", "400"))),
            T("opt", "Réactivité", "animations", "Couper les animations de fenêtres", "L'affichage paraît plus direct. Les performances en jeu ne changent pas.", false, After.SignOut,
                U(@"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", "1"), U(Adv, "TaskbarAnimations", 0, 1)),
            T("opt", "Réactivité", "demarragerapide", "Couper le démarrage rapide", "Chaque arrêt devient complet, ce qui règle certains bugs de pilotes. Le démarrage peut être un peu plus long.", false, After.Nothing,
                M(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0, 1)),

            T("opt", "Connexion", "partagemaj", "Ne plus envoyer les mises à jour à d'autres PC", "Windows peut utiliser ta connexion pour partager ses mises à jour. Tes propres mises à jour continuent.", true, After.Nothing,
                M(Pol + "DeliveryOptimization", "DODownloadMode", 0, null)),

            T("opt", "Confidentialité", "pubid", "Couper l'identifiant publicitaire", "Les applis ne peuvent plus l'utiliser pour personnaliser les publicités.", true, After.Nothing,
                U(Cv + "AdvertisingInfo", "Enabled", 0, 1)),
            T("opt", "Confidentialité", "suggestions", "Couper les suggestions et applis installées toutes seules", "Supprime les publicités de Windows dans le menu Démarrer et les Paramètres.", true, After.Nothing,
                U(Cdm, "SilentInstalledAppsEnabled", 0, 1), U(Cdm, "SystemPaneSuggestionsEnabled", 0, 1), U(Cdm, "SoftLandingEnabled", 0, 1),
                U(Cdm, "SubscribedContent-338388Enabled", 0, 1), U(Cdm, "SubscribedContent-338389Enabled", 0, 1), U(Cdm, "SubscribedContent-338393Enabled", 0, 1),
                U(Adv, "ShowSyncProviderNotifications", 0, 1), U(Adv, "Start_IrisRecommendations", 0, 1)),
            T("opt", "Confidentialité", "diag", "Limiter les données de diagnostic", "Envoie seulement le minimum à Microsoft et coupe les conseils personnalisés.", true, After.Nothing,
                Max(M(Pol + "DataCollection", "AllowTelemetry", 1, null)), U(Cv + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, 1)),
            T("opt", "Confidentialité", "bing", "Recherche sans résultats web", "Le menu Démarrer cherche seulement sur ton PC : c'est plus rapide.", true, After.Explorer,
                U(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, null)),
            T("opt", "Confidentialité", "activite", "Couper l'historique d'activité", "Windows n'enregistre plus les applis et fichiers que tu ouvres pour les envoyer à Microsoft.", true, After.Nothing,
                M(Pol + "System", "PublishUserActivities", 0, null), M(Pol + "System", "UploadUserActivities", 0, null)),
            T("opt", "Confidentialité", "avis", "Couper les demandes d'avis", "Windows ne te demande plus de noter ton expérience.", true, After.Nothing,
                U(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0, null)),
            T("opt", "Confidentialité", "recall", "Bloquer Recall", "Empêche Windows de prendre des captures régulières de ton écran, sur les PC compatibles.", false, After.Restart,
                M(Pol + "WindowsAI", "DisableAIDataAnalysis", 1, null)),

            T("perso", "Apparence", "sombre", "Mode sombre", "Windows et les applis passent en sombre.", false, After.Nothing,
                U(Cv + @"Themes\Personalize", "AppsUseLightTheme", 0, 1), U(Cv + @"Themes\Personalize", "SystemUsesLightTheme", 0, 1)),
            T("perso", "Apparence", "transparence", "Couper la transparence", "Fonds unis pour les menus et la barre des tâches.", false, After.Nothing,
                U(Cv + @"Themes\Personalize", "EnableTransparency", 0, 1)),

            T("perso", "Barre des tâches", "gauche", "Aligner à gauche", "Le bouton Démarrer revient dans le coin, comme sur Windows 10.", false, After.Nothing, U(Adv, "TaskbarAl", 0, 1)),
            T("perso", "Barre des tâches", "recherche", "Masquer la recherche", "La touche Windows permet toujours de chercher.", false, After.Nothing, U(Cv + "Search", "SearchboxTaskbarMode", 0, 1)),
            T("perso", "Barre des tâches", "vuetaches", "Masquer la vue des tâches", "Le raccourci Windows + Tab continue de marcher.", false, After.Nothing, U(Adv, "ShowTaskViewButton", 0, 1)),
            T("perso", "Barre des tâches", "widgets", "Désactiver les widgets", "Retire la météo et les actualités, et leurs processus.", false, After.Explorer, M(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, null)),
            T("perso", "Barre des tâches", "secondes", "Afficher les secondes", "Ajoute les secondes à l'horloge.", false, After.Explorer, U(Adv, "ShowSecondsInSystemClock", 1, 0)),
            T("perso", "Barre des tâches", "fintache", "Ajouter « Fin de tâche »", "Clic droit sur une icône pour fermer une appli bloquée.", false, After.Nothing, U(Adv + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1, 0)),

            T("perso", "Explorateur", "extensions", "Afficher les extensions de fichiers", "Aide à repérer un faux document, comme « photo.jpg.exe ».", true, After.Explorer, U(Adv, "HideFileExt", 0, 1)),
            T("perso", "Explorateur", "caches", "Afficher les fichiers cachés", "Montre les dossiers comme AppData.", false, After.Explorer, U(Adv, "Hidden", 1, 2)),
            T("perso", "Explorateur", "cepc", "Ouvrir sur « Ce PC »", "Affiche les disques au lieu de l'accueil.", false, After.Nothing, U(Adv, "LaunchTo", 1, 2)),
            T("perso", "Explorateur", "clicdroit", "Menu clic droit complet", "Retrouve l'ancien menu, sans passer par « Afficher plus d'options ».", false, After.Explorer,
                new RegValue { Path = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", Name = "", On = "", DeleteTree = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}" }),

            T("perso", "Clavier", "touches", "Couper l'alerte des touches rémanentes", "Plus de fenêtre quand tu appuies cinq fois sur Maj en jeu.", false, After.SignOut,
                U(@"Control Panel\Accessibility\StickyKeys", "Flags", "506", "510")),

            T("lat", "Minuteur", "minuteur", "Autoriser la précision pour tout Windows", "Depuis Windows 11, un programme ne peut améliorer le minuteur que pour lui-même. Ce réglage permet à IXIHUB de l'améliorer aussi pour tes jeux.", false, After.Restart,
                M(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1, null)),

            new Tweak { Page = "secu", Category = "Protection", Id = "uac", Title = "Contrôle de compte (UAC)", After = After.Restart, OneWay = true,
                Description = "Un programme doit te demander avant d'obtenir les droits administrateur.",
                Values = new[] { Def(M(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 1, 1)) } }
        };

        static RegistryKey Base(RegistryHive hive) { return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64); }

        static RegistryKey Root(RegValue v, string sub, out string path)
        {
            if (TestRoot != null) { path = TestRoot + (v.Machine ? @"\HKLM\" : @"\HKCU\") + sub; return Base(RegistryHive.CurrentUser); }
            if (v.Machine) { path = sub; return Base(RegistryHive.LocalMachine); }
            if (UserSid != null) { path = UserSid + @"\" + sub; return Base(RegistryHive.Users); }
            path = sub;
            return Base(RegistryHive.CurrentUser);
        }

        static RegistryKey StoreRoot(Tweak t, out string path)
        {
            path = (TestRoot != null ? TestRoot + @"\Sauvegarde\" : Store + @"\") + t.Id + (t.Admin && UserSid != null ? "." + UserSid : "");
            return Base(TestRoot == null && t.Admin ? RegistryHive.LocalMachine : RegistryHive.CurrentUser);
        }

        static object Read(RegValue v, out RegistryValueKind kind)
        {
            string path;
            kind = RegistryValueKind.Unknown;
            using (var root = Root(v, v.Path, out path))
            using (var k = root.OpenSubKey(path))
            {
                object o = k == null ? null : k.GetValue(v.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (o != null) kind = k.GetValueKind(v.Name);
                return o;
            }
        }

        public static bool IsOn(Tweak t)
        {
            return t.Values.All(IsOn);
        }

        static bool IsOn(RegValue v)
        {
            {
                RegistryValueKind kind;
                object o = Read(v, out kind);
                int have, want;
                if (o != null && v.AtMost && int.TryParse(Convert.ToString(o), out have) && int.TryParse(Convert.ToString(v.On), out want)) return have <= want;
                return o == null ? v.MissingIsOn : Convert.ToString(o) == Convert.ToString(v.On);
            }
        }

        static void Write(RegValue v, object data, RegistryValueKind kind)
        {
            string path;
            using (var root = Root(v, v.Path, out path))
            {
                if (data != null) { using (var k = root.CreateSubKey(path)) k.SetValue(v.Name, data, kind); return; }
                using (var k = root.OpenSubKey(path, true)) if (k != null) k.DeleteValue(v.Name, false);
                if (v.DeleteTree != null) { Root(v, v.DeleteTree, out path).Dispose(); root.DeleteSubKeyTree(path, false); }
            }
        }

        static RegistryValueKind KindOf(object o) { return o is int ? RegistryValueKind.DWord : RegistryValueKind.String; }

        public static void Set(Tweak t, bool on)
        {
            if (!on && t.OneWay) throw new InvalidOperationException("Cette protection ne se désactive pas ici.");
            string store;
            using (var root = StoreRoot(t, out store))
            {
                if (on)
                {
                    if (IsOn(t)) return;
                    if (!t.OneWay)
                        using (var k = root.CreateSubKey(store))
                            if (k.GetValue("complet") == null)      // ne jamais écraser l'état d'origine
                            {
                                for (int i = 0; i < t.Values.Length; i++)
                                {
                                    RegistryValueKind kind;
                                    object o = Read(t.Values[i], out kind);
                                    if (o != null) k.SetValue("v" + i, o, kind);
                                }
                                k.SetValue("complet", 1);
                            }
                    foreach (var v in t.Values) if (!IsOn(v)) Write(v, v.On, KindOf(v.On));
                }
                else
                {
                    using (var k = root.OpenSubKey(store))
                        for (int i = 0; i < t.Values.Length; i++)
                        {
                            var v = t.Values[i];
                            object o = k == null ? v.Off : k.GetValue("v" + i, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                            Write(v, o, k != null && o != null ? k.GetValueKind("v" + i) : KindOf(o));
                        }
                    root.DeleteSubKeyTree(store, false);
                }
            }
            if (TestRoot == null) Notify(t);
        }

        public static bool ChangedHere(Tweak t)
        {
            string store;
            if (t.OneWay) return false;
            string old = UserSid;
            if (t.Admin) UserSid = Elevation.Sid;
            try { using (var root = StoreRoot(t, out store)) using (var k = root.OpenSubKey(store)) return k != null; }
            finally { UserSid = old; }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SendNotifyMessage(IntPtr h, uint msg, IntPtr w, string l);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, int[] data, uint flags);

        static void Notify(Tweak t)
        {
            if (t.Id == "souris")
            {
                RegistryValueKind k;
                var d = new[] { t.Values[1], t.Values[2], t.Values[0] }.Select(v => { int n; int.TryParse(Convert.ToString(Read(v, out k)), out n); return n; }).ToArray();
                SystemParametersInfo(4, 0, d, 2);     // SPI_SETMOUSE, prise en compte immédiate
            }
            SendNotifyMessage(new IntPtr(0xFFFF), 0x1A, IntPtr.Zero, t.Category == "Apparence" ? "ImmersiveColorSet" : "TraySettings");
        }

        // 0 = réussi, 1 = autorisation refusée, 2 = échec
        public static int Apply(IList<Tweak> list, bool on)
        {
            int code = 0;
            var admin = list.Where(t => t.Admin).ToList();
            if (admin.Count > 0) code = Sys.RunElevated("--tweak " + (on ? "on " : "off ") + string.Join(",", admin.Select(t => t.Id)) + " " + Elevation.Sid);
            if (code == 1) return 1;
            foreach (var t in list.Where(t => !t.Admin))
                try { Set(t, on); } catch (Exception) { code = 2; }
            return code;
        }
    }

    // --------------------------------------------------------- Partie administrateur
    public static class Elevation
    {
        public static string Sid { get { return WindowsIdentity.GetCurrent().User.Value; } }

        static readonly string[] Verbs = { "--apply", "--restore", "--ram", "--tweak", "--startup", "--task", "--clean", "--trim", "--point", "--offline", "--nic", "--nicback" };
        public static bool Handles(string[] a) { return a.Length > 0 && Verbs.Contains(a[0]); }

        public static string B64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }
        static string UnB64(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }

        public static int Run(string[] a)
        {
            try
            {
                switch (a[0])
                {
                    case "--ram": return a.Length == 2 ? Mem.Purge(a[1]) : 2;
                    case "--tweak":
                        if (!Regex.IsMatch(a[3], @"^S-1-[\d-]+$")) return 2;
                        Tweaks.UserSid = a[3];
                        foreach (var id in a[2].Split(','))
                        {
                            var t = Tweaks.All.Single(x => x.Id == id);
                            if (!t.Admin) return 2;
                            Tweaks.Set(t, a[1] == "on");
                        }
                        return 0;
                    case "--startup": Startup.Write(int.Parse(a[1]), UnB64(a[2]), a[3] == "on"); return 0;
                    case "--task": Tasks.Set(UnB64(a[1]), a[2] == "on"); return 0;
                    case "--clean": foreach (var id in a[1].Split(',')) Cleaner.Clean(Cleaner.Items.Single(i => i.Id == id)); return 0;
                    case "--trim": return Sys.Exec("defrag.exe", Environment.GetEnvironmentVariable("SystemDrive") + " /L") == 0 ? 0 : 2;
                    case "--point": return RestorePoint();
                    case "--nic": return NicCheck.Apply(a[1], false);
                    case "--nicback": return NicCheck.Apply(a[1], true);
                    case "--offline": return Sys.Exec(@"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile -NonInteractive -Command \"Start-MpWDOScan -ErrorAction Stop\"") == 0 ? 0 : 2;
                    default: return Sys.Elevated(a);
                }
            }
            catch (Exception) { return 2; }
        }

        static int RestorePoint()
        {
            using (var c = new ManagementClass(@"\\.\root\default", "SystemRestore", null))
            {
                var p = c.GetMethodParameters("CreateRestorePoint");
                p["Description"] = "IXIHUB";
                p["RestorePointType"] = 12;
                p["EventType"] = 100;
                return Convert.ToInt32(c.InvokeMethod("CreateRestorePoint", p, null)["ReturnValue"]) == 0 ? 0 : 2;
            }
        }
    }

    // ------------------------------------------------------------------- Démarrage
    public class StartupEntry { public string Name, Command, Where; public int Source; public bool Enabled; public bool Admin { get { return Source == 1 || Source == 2 || Source == 4; } } }

    public static class Startup
    {
        const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        const string Run32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
        static readonly string[] Sub = { "Run", "Run", "Run32", "StartupFolder", "StartupFolder" };
        static readonly string[] Exts = { ".lnk", ".exe", ".bat", ".cmd", ".vbs", ".js", ".ps1", ".url" };

        static RegistryKey Hive(int source) { return RegistryKey.OpenBaseKey(source == 0 || source == 3 ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64); }

        static bool Enabled(int source, string name)
        {
            using (var h = Hive(source)) using (var k = h.OpenSubKey(Approved + Sub[source]))
            {
                var b = k == null ? null : k.GetValue(name) as byte[];
                return b == null || b.Length == 0 || (b[0] & 1) == 0;
            }
        }

        public static List<StartupEntry> List()
        {
            var list = new List<StartupEntry>();
            for (int s = 0; s < 3; s++)
                using (var h = Hive(s)) using (var k = h.OpenSubKey(s == 2 ? Run32 : RunKey))
                    if (k != null)
                        foreach (var n in k.GetValueNames().Where(n => n != ""))
                            list.Add(new StartupEntry { Name = n, Command = Convert.ToString(k.GetValue(n)), Source = s, Where = s == 0 ? "Registre, ton compte" : "Registre, tous les comptes", Enabled = Enabled(s, n) });
            for (int s = 3; s < 5; s++)
            {
                string dir = Environment.GetFolderPath(s == 3 ? Environment.SpecialFolder.Startup : Environment.SpecialFolder.CommonStartup);
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir).Where(f => Exts.Contains(Path.GetExtension(f).ToLowerInvariant())))
                    list.Add(new StartupEntry { Name = Path.GetFileName(f), Command = f, Source = s, Where = "Dossier Démarrage", Enabled = Enabled(s, Path.GetFileName(f)) });
            }
            return list.OrderByDescending(e => e.Enabled).ThenBy(e => e.Name).ToList();
        }

        // Même mécanisme que le Gestionnaire des tâches : rien n'est supprimé.
        public static void Write(int source, string name, bool on)
        {
            var b = new byte[12];
            b[0] = (byte)(on ? 2 : 3);
            if (!on) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4);
            using (var h = Hive(source)) using (var k = h.CreateSubKey(Approved + Sub[source])) k.SetValue(name, b, RegistryValueKind.Binary);
        }

        public static int Set(StartupEntry e, bool on)
        {
            if (e.Admin) return Sys.RunElevated("--startup " + e.Source + " " + Elevation.B64(e.Name) + (on ? " on" : " off"));
            Write(e.Source, e.Name, on);
            return 0;
        }
    }

    // ----------------------------------------------------------- Tâches planifiées
    public class TaskEntry { public string Path, Name, Action, Note; public bool Enabled, Suspicious; }

    public static class Tasks
    {
        static readonly Dictionary<string, string> Microsoft = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", "Collecte des données de compatibilité pour Microsoft." },
            { @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", "Envoie des statistiques d'utilisation à Microsoft." },
            { @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip", "Envoie des statistiques sur les périphériques USB." },
            { @"\Microsoft\Windows\Feedback\Siuf\DmClient", "Programme d'avis de Windows." }
        };

        // Interpréteur de scripts + emplacement modifiable sans droits : signature classique d'une persistance malveillante.
        public static bool LooksSuspicious(string action)
        {
            return Regex.IsMatch(action, @"\b(powershell|pwsh|wscript|cscript|mshta|rundll32|regsvr32|cmd)(\.exe)?\b", RegexOptions.IgnoreCase)
                && Regex.IsMatch(action, @"AppData|%TEMP%|\\Temp\\|\\Users\\Public|\\ProgramData\\|%ProgramData%|-enc\w*\s", RegexOptions.IgnoreCase);
        }

        static dynamic Service()
        {
            dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            s.Connect();
            return s;
        }

        static string ActionOf(dynamic task)
        {
            var parts = new List<string>();
            foreach (dynamic a in task.Definition.Actions)
                if ((int)a.Type == 0) parts.Add(((string)a.Path + " " + (string)a.Arguments).Trim());
            return parts.Count == 0 ? "Action interne de Windows" : string.Join(" ; ", parts);
        }

        static void Walk(dynamic folder, List<TaskEntry> list)
        {
            foreach (dynamic t in folder.GetTasks(1))
            {
                string path = t.Path;
                string action = ActionOf(t);
                list.Add(new TaskEntry { Path = path, Name = t.Name, Enabled = t.Enabled, Action = action, Suspicious = LooksSuspicious(action) });
            }
            foreach (dynamic f in folder.GetFolders(0))
                if (!string.Equals((string)f.Path, @"\Microsoft", StringComparison.OrdinalIgnoreCase)) Walk(f, list);
        }

        public static List<TaskEntry> List()
        {
            var list = new List<TaskEntry>();
            dynamic s = Service();
            Walk(s.GetFolder(@"\"), list);
            foreach (var m in Microsoft)
                try
                {
                    dynamic t = s.GetFolder(Path.GetDirectoryName(m.Key)).GetTask(Path.GetFileName(m.Key));
                    list.Add(new TaskEntry { Path = m.Key, Name = t.Name, Enabled = t.Enabled, Action = ActionOf(t), Note = m.Value });
                }
                catch (Exception) { }     // tâche absente de cette version de Windows
            return list.OrderByDescending(t => t.Suspicious).ThenBy(t => t.Note != null).ThenBy(t => t.Name).ToList();
        }

        public static void Set(string path, bool on)
        {
            if (path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase) && !Microsoft.ContainsKey(path)) throw new InvalidOperationException();
            dynamic t = Service().GetFolder(Path.GetDirectoryName(path)).GetTask(Path.GetFileName(path));
            if (on && LooksSuspicious(ActionOf(t))) throw new InvalidOperationException();
            t.Enabled = on;
            if (!on) t.Stop(0);
        }
    }

    // ------------------------------------------------------------- Applis préinstallées
    public class AppEntry { public string Title, Description, Package; }

    public static class Apps
    {
        static readonly string[,] Known =
        {
            { "Microsoft.BingNews", "Actualités", "Articles MSN." }, { "Microsoft.BingWeather", "Météo", "Prévisions MSN." },
            { "Microsoft.BingSearch", "Recherche Bing", "Résultats web dans la recherche." }, { "Microsoft.Copilot", "Copilot", "Assistant de Microsoft." },
            { "Microsoft.GetHelp", "Obtenir de l'aide", "Assistance Microsoft." }, { "Microsoft.Getstarted", "Astuces", "Présentation de Windows." },
            { "Microsoft.MicrosoftOfficeHub", "Microsoft 365", "Raccourci vers Office. Word et Excel ne sont pas touchés." },
            { "Microsoft.MicrosoftSolitaireCollection", "Solitaire", "Jeu avec publicités." }, { "Microsoft.People", "Contacts", "Ancien carnet d'adresses." },
            { "Microsoft.WindowsFeedbackHub", "Hub de commentaires", "Envoi d'avis à Microsoft." }, { "Microsoft.WindowsMaps", "Cartes", "Ancienne appli de cartes." },
            { "Microsoft.ZuneVideo", "Films et TV", "Lecteur vidéo." }, { "Microsoft.Todos", "Microsoft To Do", "Listes de tâches." },
            { "Microsoft.OutlookForWindows", "Nouvel Outlook", "Messagerie. À garder si tu lis tes mails avec." }, { "MSTeams", "Teams", "Appels et réunions. À garder pour l'école ou le travail." },
            { "Microsoft.PowerAutomateDesktop", "Power Automate", "Automatisation de bureau." }, { "Microsoft.Windows.DevHome", "Dev Home", "Outils de développement, abandonnés par Microsoft." },
            { "Microsoft.YourPhone", "Mobile connecté", "Lien avec ton téléphone." }, { "Microsoft.SkypeApp", "Skype", "Service fermé par Microsoft." },
            { "Microsoft.MixedReality.Portal", "Réalité mixte", "Casques Windows, service arrêté." }, { "Microsoft.Microsoft3DViewer", "Visionneuse 3D", "Ancienne appli." },
            { "Clipchamp.Clipchamp", "Clipchamp", "Montage vidéo." }, { "7EE7776C.LinkedInforWindows", "LinkedIn", "Raccourci préinstallé." },
            { "king.com.CandyCrushSaga", "Candy Crush Saga", "Jeu préinstallé." }, { "king.com.CandyCrushSodaSaga", "Candy Crush Soda", "Jeu préinstallé." },
            { "BytedancePte.Ltd.TikTok", "TikTok", "Raccourci préinstallé." }, { "Facebook.Facebook", "Facebook", "Raccourci préinstallé." },
            { "Facebook.InstagramBeta", "Instagram", "Raccourci préinstallé." }, { "Disney.37853FC22B2CE", "Disney+", "Raccourci préinstallé." },
            { "AmazonVideo.PrimeVideo", "Prime Video", "Raccourci préinstallé." }
        };

        static string PowerShell(string command, out int code)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -Command \"" + command + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var p = Process.Start(psi)) { string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); code = p.ExitCode; return o; }
        }

        public static List<AppEntry> List()
        {
            int code;
            var found = PowerShell("Get-AppxPackage | Where-Object { -not $_.NonRemovable } | ForEach-Object { $_.Name + '|' + $_.PackageFullName }", out code)
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('|')).Where(p => p.Length == 2).ToList();
            if (code != 0) throw new InvalidOperationException("Windows n'a pas pu lister les applis.");
            var list = new List<AppEntry>();
            for (int i = 0; i < Known.GetLength(0); i++)
                foreach (var f in found.Where(p => string.Equals(p[0], Known[i, 0], StringComparison.OrdinalIgnoreCase)))
                    list.Add(new AppEntry { Title = Known[i, 1], Description = Known[i, 2], Package = f[1] });
            return list;
        }

        public static bool Remove(AppEntry a)
        {
            if (!Regex.IsMatch(a.Package, @"^[\w.\-~]+$")) return false;
            int code;
            PowerShell("try { Remove-AppxPackage -Package '" + a.Package + "' -ErrorAction Stop; exit 0 } catch { exit 1 }", out code);
            return code == 0;
        }
    }

    // ------------------------------------------------------------------- Nettoyage
    public class CleanItem
    {
        public string Id, Title, Description;
        public bool Admin, Default;
        public int MinAgeHours;
        public string[] Paths;
        public long Size;
    }

    public static class Cleaner
    {
        static string Win(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), s); }
        static string Local(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), s); }
        static string Data(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), s); }

        public static readonly CleanItem[] Items =
        {
            new CleanItem { Id = "temp", Title = "Fichiers temporaires", Description = "Restes laissés par tes applis, vieux de plus de 24 heures.", Default = true, MinAgeHours = 24, Paths = new[] { Local("Temp") } },
            new CleanItem { Id = "wintemp", Title = "Fichiers temporaires de Windows", Description = "Restes du système, vieux de plus de 24 heures.", Default = true, Admin = true, MinAgeHours = 24, Paths = new[] { Win("Temp") } },
            new CleanItem { Id = "crash", Title = "Rapports de plantage des applis", Description = "Utiles seulement pour analyser un plantage.", Default = true, Paths = new[] { Local("CrashDumps") } },
            new CleanItem { Id = "dumps", Title = "Rapports d'erreur de Windows", Description = "Copies de mémoire après un écran bleu et rapports d'erreur.", Default = true, Admin = true, Paths = new[] { Win("Minidump"), Win("MEMORY.DMP"), Data(@"Microsoft\Windows\WER\ReportArchive"), Data(@"Microsoft\Windows\WER\ReportQueue") } },
            new CleanItem { Id = "wu", Title = "Téléchargements de Windows Update", Description = "Windows les retélécharge au besoin. Indisponible tant qu'un redémarrage est en attente.", Admin = true, Paths = new[] { Win(@"SoftwareDistribution\Download") } },
            new CleanItem { Id = "shaders", Title = "Cache graphique", Description = "À vider si un jeu a des bugs d'image. Les jeux peuvent saccader au premier lancement.", Paths = new[] { Local("D3DSCache"), Local(@"NVIDIA\DXCache"), Local(@"NVIDIA\GLCache") } },
            new CleanItem { Id = "corbeille", Title = "Corbeille", Description = "Supprime définitivement ce que tu as jeté.", Paths = new string[0] }
        };

        [StructLayout(LayoutKind.Sequential)] struct BinInfo { public int Size; public long Bytes, Count; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BinInfo info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);

        public static bool RebootPending()
        {
            using (var h = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var a = h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
            using (var b = h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")) return a != null || b != null;
        }

        // Parcourt un dossier sans jamais suivre un lien (jonction ou lien symbolique).
        static long Walk(FileSystemInfo node, DateTime limit, bool delete, bool isRoot)
        {
            long total = 0;
            try
            {
                if (!node.Exists || (node.Attributes & FileAttributes.ReparsePoint) != 0) return 0;
                bool old = node.CreationTime <= limit && node.LastWriteTime <= limit;
                var file = node as FileInfo;
                if (file != null)
                {
                    if (!old) return 0;
                    long size = file.Length;
                    if (delete) { if (file.IsReadOnly) file.IsReadOnly = false; file.Delete(); }
                    return size;
                }
                var dir = (DirectoryInfo)node;
                foreach (var child in dir.GetFileSystemInfos()) total += Walk(child, limit, delete, false);
                if (delete && !isRoot && old && dir.GetFileSystemInfos().Length == 0) dir.Delete();
            }
            catch (IOException) { }                     // fichier en cours d'utilisation : on le laisse
            catch (UnauthorizedAccessException) { }
            return total;
        }

        public static long Process(CleanItem i, bool delete)
        {
            if (i.Id == "corbeille")
            {
                var b = new BinInfo { Size = Marshal.SizeOf(typeof(BinInfo)) };
                SHQueryRecycleBin(null, ref b);
                if (delete && b.Count > 0) SHEmptyRecycleBin(IntPtr.Zero, null, 7);
                return b.Bytes;
            }
            if (delete && i.Id == "wu" && RebootPending()) return 0;
            var limit = i.MinAgeHours == 0 ? DateTime.MaxValue : DateTime.Now.AddHours(-i.MinAgeHours);
            return i.Paths.Sum(p => Walk(Directory.Exists(p) ? (FileSystemInfo)new DirectoryInfo(p) : new FileInfo(p), limit, delete, true));
        }

        public static void Measure() { foreach (var i in Items) i.Size = Process(i, false); }
        public static void Clean(CleanItem i) { Process(i, true); }
    }

    // --------------------------------------------------------------------- Sécurité
    public class Check { public int Level; public string Title, Detail; }    // 0 = bon, 1 = à voir, 2 = danger

    public static class Security
    {
        static object Reg(string path, string name)
        {
            using (var h = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = h.OpenSubKey(path)) return k == null ? null : k.GetValue(name);
        }

        static void Add(List<Check> l, int level, string title, string detail) { l.Add(new Check { Level = level, Title = title, Detail = detail }); }

        public static List<Check> Run()
        {
            var l = new List<Check>();
            string other = null;
            try
            {
                foreach (var o in Info.Query(@"root\SecurityCenter2", "SELECT displayName FROM AntiVirusProduct"))
                    if (!Convert.ToString(o["displayName"]).Contains("Defender")) other = Convert.ToString(o["displayName"]);
            }
            catch (ManagementException) { }

            try
            {
                var s = Info.Query(@"root\Microsoft\Windows\Defender", "SELECT * FROM MSFT_MpComputerStatus").First();
                bool live = Convert.ToBoolean(s["RealTimeProtectionEnabled"]);
                int age = Convert.ToInt32(s["AntivirusSignatureAge"]);
                Add(l, live || other != null ? 0 : 2, "Antivirus", live ? "Microsoft Defender surveille le PC en temps réel." : other != null ? other + " est installé." : "Aucune protection en temps réel.");
                if (live) Add(l, age <= 3 ? 0 : age <= 7 ? 1 : 2, "Mises à jour de l'antivirus", age == 0 ? "À jour." : "Dernière mise à jour il y a " + age + " jours.");
                if (live) Add(l, Convert.ToBoolean(s["IsTamperProtected"]) ? 0 : 1, "Protection contre les falsifications", Convert.ToBoolean(s["IsTamperProtected"]) ? "Un programme ne peut pas couper Defender." : "Désactivée : un programme peut couper Defender. À activer dans Sécurité Windows.");
            }
            catch (Exception) { Add(l, other != null ? 0 : 2, "Antivirus", other != null ? other + " est installé." : "Microsoft Defender ne répond pas."); }

            try
            {
                var p = Info.Query(@"root\Microsoft\Windows\Defender", "SELECT * FROM MSFT_MpPreference").First();
                var paths = (p["ExclusionPath"] as string[] ?? new string[0]).ToList();
                var exts = p["ExclusionExtension"] as string[] ?? new string[0];
                if (!paths.Any(x => x.StartsWith("N/A")))
                {
                    var wide = paths.Where(x => Regex.IsMatch(x.TrimEnd('\\'), @"^[A-Z]:(\\(Windows|ProgramData|Users|Program Files( \(x86\))?|Users\\[^\\]+))?$", RegexOptions.IgnoreCase))
                        .Concat(exts.Where(x => Regex.IsMatch(x, @"^\.?(exe|dll|ps1|bat|vbs|js|cmd)$", RegexOptions.IgnoreCase))).ToList();
                    Add(l, wide.Count > 0 ? 2 : 0, "Exclusions de l'antivirus", wide.Count > 0 ? "Defender ignore : " + string.Join(", ", wide) : paths.Count + exts.Length == 0 ? "Aucune." : "Aucune exclusion trop large.");
                }
            }
            catch (Exception) { }

            Add(l, Tweaks.IsOn(Tweaks.All.Single(t => t.Id == "uac")) ? 0 : 2, "Contrôle de compte (UAC)", Tweaks.IsOn(Tweaks.All.Single(t => t.Id == "uac")) ? "Activé." : "Désactivé : un programme peut devenir administrateur sans te demander.");

            bool fw = new[] { "StandardProfile", "PublicProfile" }.All(p => Convert.ToInt32(Reg(@"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\" + p, "EnableFirewall") ?? 1) == 1);
            Add(l, fw ? 0 : 2, "Pare-feu", fw ? "Activé." : "Désactivé sur au moins un type de réseau.");

            try
            {
                var bad = Tasks.List().Where(t => t.Suspicious).ToList();
                var live = bad.Where(t => t.Enabled).ToList();
                Add(l, live.Count > 0 ? 2 : bad.Count > 0 ? 1 : 0, "Tâches planifiées",
                    live.Count > 0 ? "À vérifier, elles lancent un script depuis un dossier inhabituel : " + string.Join(", ", live.Select(t => t.Name))
                    : bad.Count > 0 ? "Suspectes mais désactivées : " + string.Join(", ", bad.Select(t => t.Name)) : "Aucune tâche suspecte trouvée.");
            }
            catch (Exception) { }

            var services = new List<string>();
            using (var h = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = h.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
                foreach (var n in k.GetSubKeyNames())
                    try
                    {
                        using (var s = k.OpenSubKey(n))
                        {
                            string img = s == null ? "" : Convert.ToString(s.GetValue("ImagePath"));
                            if (s != null && Convert.ToInt32(s.GetValue("Start", 3)) == 2 && Regex.IsMatch(img, "^\"?[A-Z]:\\\\(ProgramData|Users|Windows\\\\Temp)\\\\", RegexOptions.IgnoreCase)
                                && img.IndexOf(@"\Microsoft\Windows Defender\", StringComparison.OrdinalIgnoreCase) < 0) services.Add(n);
                        }
                    }
                    catch (Exception) { }
            Add(l, services.Count > 0 ? 1 : 0, "Services", services.Count > 0 ? "Emplacement inhabituel, à vérifier : " + string.Join(", ", services) : "Aucun service automatique dans un emplacement inhabituel.");

            if (Cleaner.RebootPending()) Add(l, 1, "Redémarrage en attente", "Des mises à jour Windows attendent un redémarrage pour être installées.");
            return l.OrderByDescending(c => c.Level).ToList();
        }
    }

    // ------------------------------------------------------------------ Infos du PC
    public class DiskInfo { public string Letter, Label, Format, Model = "", Bus = ""; public bool System; public double Total, Free; }

    public class Info
    {
        public string Os = "Windows", OsDetail = "", OsTags = "", Cpu = "", CpuDetail = "", CpuTags = "", RamTags = "", Gpu = "", GpuDetail = "", GpuTags = "", Board = "", BoardTags = "";
        public double RamTotal, RamAvailable;
        public List<DiskInfo> Disks = new List<DiskInfo>();

        public static List<ManagementObject> Query(string scope, string wql)
        {
            using (var q = new ManagementObjectSearcher(scope, wql)) return q.Get().Cast<ManagementObject>().ToList();
        }

        static List<ManagementObject> Cim(string wql) { return Query(@"root\cimv2", wql); }
        static string S(object o) { return Regex.Replace(Convert.ToString(o), @"\s+", " ").Trim(); }
        static void Try(Action a) { try { a(); } catch (Exception) { } }     // une info manquante ne bloque pas les autres

        static object Hklm(string path, string name)
        {
            using (var h = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = h.OpenSubKey(path)) return k == null ? null : k.GetValue(name);
        }

        public static Info Load()
        {
            var i = new Info();
            TimeSpan up = TimeSpan.Zero;
            Try(() =>
            {
                var o = Cim("SELECT Caption, OSArchitecture, BuildNumber, InstallDate, LastBootUpTime, FreePhysicalMemory, TotalVisibleMemorySize FROM Win32_OperatingSystem").First();
                i.Os = S(o["Caption"]).Replace("Microsoft ", "");
                i.OsDetail = S(o["OSArchitecture"]) + " · " + S(Hklm(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion"));
                i.OsTags = "Build " + S(o["BuildNumber"]) + "|Installé le " + ManagementDateTimeConverter.ToDateTime(S(o["InstallDate"])).ToString("dd/MM/yyyy");
                up = DateTime.Now - ManagementDateTimeConverter.ToDateTime(S(o["LastBootUpTime"]));
                i.RamTotal = Convert.ToDouble(o["TotalVisibleMemorySize"]) / 1048576;
                i.RamAvailable = Convert.ToDouble(o["FreePhysicalMemory"]) / 1048576;
            });
            Try(() =>
            {
                var o = Cim("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, L2CacheSize, L3CacheSize FROM Win32_Processor").First();
                i.Cpu = S(o["Name"]);
                i.CpuDetail = o["NumberOfCores"] + " cœurs / " + o["NumberOfLogicalProcessors"] + " threads";
                i.CpuTags = (Convert.ToDouble(o["MaxClockSpeed"]) / 1000).ToString("0.0") + " GHz|L2 : " + Convert.ToInt32(o["L2CacheSize"]) / 1024 + " Mo|L3 : " + Convert.ToInt32(o["L3CacheSize"]) / 1024 + " Mo";
            });
            Try(() =>
            {
                var m = Cim("SELECT ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory");
                int type = Convert.ToInt32(m[0]["SMBIOSMemoryType"]);
                i.RamTags = m.Count + (m.Count > 1 ? " barrettes|" : " barrette|") + m[0]["ConfiguredClockSpeed"] + " MT/s" + (type == 34 ? "|DDR5" : type == 26 ? "|DDR4" : type == 24 ? "|DDR3" : "");
            });
            Try(() =>
            {
                var o = Cim("SELECT Name, AdapterCompatibility, DriverVersion, CurrentRefreshRate, CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController")
                    .OrderByDescending(g => g["CurrentHorizontalResolution"] != null).First();
                i.Gpu = S(o["Name"]);
                i.GpuDetail = S(o["AdapterCompatibility"]);
                if (o["CurrentHorizontalResolution"] != null) i.GpuDetail += " · " + o["CurrentHorizontalResolution"] + " × " + o["CurrentVerticalResolution"] + " à " + o["CurrentRefreshRate"] + " Hz";
                string v = S(o["DriverVersion"]), d = v.Replace(".", "");
                if (i.Gpu.StartsWith("NVIDIA") && d.Length >= 5) v = d.Substring(d.Length - 5, 3) + "." + d.Substring(d.Length - 2);
                for (int n = 0; n < 10; n++)
                {
                    string key = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\" + n.ToString("0000");
                    object mem = Hklm(key, "HardwareInformation.qwMemorySize");
                    if (mem != null && S(Hklm(key, "DriverDesc")) == i.Gpu) { i.GpuTags = (Convert.ToDouble(mem) / 1073741824).ToString("0") + " Go|"; break; }
                }
                i.GpuTags += "Pilote " + v;
            });
            Try(() =>
            {
                var o = Cim("SELECT Manufacturer, Product FROM Win32_BaseBoard").First();
                i.Board = S(o["Manufacturer"]) + " " + S(o["Product"]);
            });
            object sb = null;
            Try(() => sb = Hklm(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled"));
            i.BoardTags = "Démarrage sécurisé : " + (sb == null ? "non disponible" : Convert.ToInt32(sb) == 1 ? "activé" : "désactivé");
            Try(() => i.BoardTags += "|Alimentation : " + S(Query(@"root\cimv2\power", "SELECT ElementName FROM Win32_PowerPlan WHERE IsActive=TRUE").First()["ElementName"]));
            i.BoardTags += "|Allumé depuis " + (up.Days > 0 ? up.Days + " j " : "") + up.Hours + " h " + up.Minutes + " min";

            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            {
                var k = new DiskInfo { Letter = d.Name.Substring(0, 2), Label = d.VolumeLabel == "" ? "Disque local" : d.VolumeLabel, Format = d.DriveFormat, Total = d.TotalSize / 1073741824.0, Free = d.TotalFreeSpace / 1073741824.0,
                    System = d.Name.StartsWith(Environment.GetEnvironmentVariable("SystemDrive"), StringComparison.OrdinalIgnoreCase) };
                Try(() =>
                {
                    const string st = @"root\Microsoft\Windows\Storage";
                    var p = Query(st, "SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter='" + d.Name[0] + "'").First();
                    var h = Query(st, "SELECT FriendlyName, BusType, MediaType FROM MSFT_PhysicalDisk WHERE DeviceId='" + p["DiskNumber"] + "'").First();
                    k.Model = S(h["FriendlyName"]);
                    int bus = Convert.ToInt32(h["BusType"]), media = Convert.ToInt32(h["MediaType"]);
                    k.Bus = bus == 17 ? "SSD NVMe" : media == 4 ? "SSD" : media == 3 ? "Disque dur" : "";
                });
                i.Disks.Add(k);
            }
            return i;
        }
    }
}
