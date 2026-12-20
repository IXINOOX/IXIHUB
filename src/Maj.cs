// Mises à jour : lit la dernière version publiée sur GitHub, la télécharge, la vérifie et remplace IXIHUB.exe.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace IXIHUB
{
    public class Release { public Version Version; public string Tag, Notes, Url, Sha; public long Size; }

    public class UpdateError : Exception { public UpdateError(string message) : base(message) { } }

    public static class Updater
    {
        public static string Api = "https://api.github.com/repos/IXINOOX/IXIHUB/releases/latest";      // modifiable pour les tests
        public static string Allowed = "https://github.com/IXINOOX/IXIHUB/releases/download/";          // seule adresse de téléchargement acceptée
        const long MaxSize = 200L * 1024 * 1024;

        public static Version Mine { get { return Norm(Assembly.GetExecutingAssembly().GetName().Version); } }
        public static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }
        static Version Norm(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }

        static HttpWebRequest Request(string url, int ms)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;     // TLS 1.2, exigé par GitHub
            var q = (HttpWebRequest)WebRequest.Create(url);
            q.UserAgent = "IXIHUB/" + Mine.ToString(3);
            q.Timeout = ms; q.ReadWriteTimeout = ms;
            return q;
        }

        // null si GitHub ne répond pas ou si la réponse n'a pas la forme attendue.
        public static Release Latest()
        {
            try
            {
                var q = Request(Api, 8000);
                q.Accept = "application/vnd.github+json";
                string json;
                using (var r = q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) json = s.ReadToEnd();
                return Parse(json);
            }
            catch (WebException) { return null; }
            catch (IOException) { return null; }
        }

        public static Release Parse(string json)
        {
            Dictionary<string, object> d;
            try { d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            if (d == null) return null;
            string tag = Get(d, "tag_name") as string;
            Version v;
            if (tag == null || !Version.TryParse(tag.TrimStart('v', 'V'), out v)) return null;
            var rel = new Release { Version = Norm(v), Tag = tag, Notes = Get(d, "body") as string ?? "" };
            foreach (var o in Get(d, "assets") as object[] ?? new object[0])
            {
                var a = o as Dictionary<string, object>;
                if (a == null || !string.Equals(Get(a, "name") as string, "IXIHUB.exe", StringComparison.OrdinalIgnoreCase)) continue;
                rel.Url = Get(a, "browser_download_url") as string;
                try { rel.Size = Convert.ToInt64(Get(a, "size") ?? 0); } catch (FormatException) { } catch (InvalidCastException) { }
                string digest = Get(a, "digest") as string;
                if (digest != null && Regex.IsMatch(digest, "^sha256:[0-9a-fA-F]{64}$")) rel.Sha = digest.Substring(7).ToUpperInvariant();
            }
            if (rel.Sha == null) { var m = Regex.Match(rel.Notes, @"\b[0-9A-Fa-f]{64}\b"); if (m.Success) rel.Sha = m.Value.ToUpperInvariant(); }
            return rel.Url == null ? null : rel;
        }

        static object Get(Dictionary<string, object> d, string key) { object o; return d.TryGetValue(key, out o) ? o : null; }

        public static bool Newer(Release r) { return r != null && r.Version > Mine; }

        // Notes de version sans la mise en forme de GitHub.
        public static string Readable(string notes)
        {
            string t = Regex.Replace(notes ?? "", @"\*\*|`|^#+\s*", "", RegexOptions.Multiline);
            t = Regex.Replace(t, @"\r\n?", "\n");
            return Regex.Replace(t, @"\n{3,}", "\n\n").Trim();
        }

        public static string Folder { get { return Path.Combine(NetWatch.Dir, "maj"); } }

        // Télécharge et vérifie : empreinte publiée, nom et numéro de version du programme. Renvoie le fichier prêt.
        public static string Download(Release r, Action<int> progress)
        {
            if (string.IsNullOrEmpty(r.Url) || !r.Url.StartsWith(Allowed, StringComparison.Ordinal)) throw new UpdateError("L'adresse de téléchargement n'est pas celle d'IXIHUB : mise à jour refusée.");
            if (string.IsNullOrEmpty(r.Sha)) throw new UpdateError("Cette version n'a pas d'empreinte publiée : mise à jour refusée par sécurité.");
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, "IXIHUB.exe");
            if (File.Exists(file)) File.Delete(file);
            try
            {
                using (var resp = Request(r.Url, 20000).GetResponse())
                using (var input = resp.GetResponseStream())
                using (var output = File.Create(file))
                {
                    long total = resp.ContentLength > 0 ? resp.ContentLength : r.Size, done = 0;
                    var buffer = new byte[65536];
                    int n, last = -1;
                    while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, n);
                        done += n;
                        if (done > MaxSize) throw new UpdateError("Le fichier téléchargé est beaucoup trop gros : mise à jour refusée.");
                        int pct = total > 0 ? (int)Math.Min(100, done * 100 / total) : 0;
                        if (pct != last && progress != null) { last = pct; progress(pct); }
                    }
                }
            }
            catch (WebException) { Remove(file); throw new UpdateError("Le téléchargement a échoué. Vérifie ta connexion et réessaie."); }
            catch (UpdateError) { Remove(file); throw; }

            string sha;
            using (var s = File.OpenRead(file)) using (var h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(s)).Replace("-", "");
            if (sha != r.Sha) { Remove(file); throw new UpdateError("Le fichier téléchargé ne correspond pas à l'empreinte publiée : mise à jour refusée."); }
            AssemblyName name;
            try { name = AssemblyName.GetAssemblyName(file); }
            catch (BadImageFormatException) { name = null; }
            if (name == null || name.Name != "IXIHUB" || Norm(name.Version) != r.Version) { Remove(file); throw new UpdateError("Le fichier téléchargé n'est pas IXIHUB " + r.Version.ToString(3) + " : mise à jour refusée."); }
            return file;
        }

        static void Remove(string f) { try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        // Un programme ouvert ne peut pas être remplacé, mais il peut être renommé : l'ancien reste à côté, caché, jusqu'à ce qu'il soit libre.
        public static void Install(string file, string target)
        {
            string old = target + ".ancien";
            Remove(old);
            if (File.Exists(old)) old = target + "." + DateTime.Now.Ticks + ".ancien";
            try { File.Move(target, old); }
            catch (UnauthorizedAccessException) { throw new UpdateError("Windows refuse de modifier le dossier d'IXIHUB. Mets IXIHUB.exe sur le Bureau ou dans Documents, puis réessaie."); }
            catch (IOException) { throw new UpdateError("IXIHUB.exe n'a pas pu être remplacé. Réessaie dans un instant."); }
            try { File.Copy(file, target); }
            catch (Exception)
            {
                try { File.Move(old, target); } catch (IOException) { }
                throw new UpdateError("La nouvelle version n'a pas pu être copiée. L'ancienne est toujours là.");
            }
            try { File.SetAttributes(old, File.GetAttributes(old) | FileAttributes.Hidden); } catch (IOException) { }
            Remove(file);
        }

        // Anciennes versions laissées par une mise à jour : supprimées dès qu'elles ne tournent plus.
        public static void CleanOld()
        {
            try
            {
                string dir = Path.GetDirectoryName(Exe);
                foreach (var f in Directory.GetFiles(dir, Path.GetFileName(Exe) + "*.ancien")) { try { File.SetAttributes(f, FileAttributes.Normal); } catch (IOException) { } Remove(f); }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Première ouverture de cette version : les processus d'arrière-plan repartent avec le nouveau code.
        // Renvoie vrai s'il faut montrer les nouveautés (pas pour une toute première installation).
        public static bool FirstRunOfVersion()
        {
            string me = Mine.ToString(3), last = Prefs.Text("Version");
            if (last == me) return false;
            bool known = Prefs.Exists;
            Prefs.SetText("Version", me);
            return last != null || known;
        }

        public static void RestartJobs()
        {
            foreach (var j in new[] { NetWatch.Job, GameWatch.Job, Tray.Job, OverlaySettings.Job, Fonds.Wall.Job })
                if (j.Running && j.PointsTo(Exe)) { j.Stop(); j.Start(); }
            uint units = WinTimer.Saved();
            if (units != 0 && WinTimer.Holding() && RunPointsTo(WinTimer.RunName, Exe)) WinTimer.Start(units);
        }

        public static bool RunPointsTo(string runName, string exe)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                string cmd = k == null ? null : k.GetValue(runName) as string;
                return cmd != null && cmd.StartsWith("\"" + exe + "\"", StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
