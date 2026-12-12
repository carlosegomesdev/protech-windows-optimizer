using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace WinDevOptimizer
{
    public class UpdateInfo
    {
        public Version Version { get; set; }
        public string Tag { get; set; }
        public string Notes { get; set; }
        public string ExeUrl { get; set; }
        public string ShaUrl { get; set; }
        public string HtmlUrl { get; set; }
    }

    /// <summary>
    /// Atualização automática via GitHub Releases.
    /// Fluxo: consulta /releases/latest -> baixa PROTech.exe + PROTech.exe.sha256 ->
    /// valida o hash -> troca o executável (renomeia o atual para .old, copia o novo)
    /// -> reinicia. Builds locais (versão 0.0.0) nunca se atualizam.
    /// </summary>
    public static class AutoUpdater
    {
        public const string RepoOwner = "carlosegomesdev";
        public const string RepoName = "protech-windows-optimizer";
        public const string ExeAssetName = "PROTech.exe";
        public const string ShaAssetName = "PROTech.exe.sha256";
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PROTech";

        public static Version CurrentVersion
        {
            get { return Normalize(typeof(AutoUpdater).Assembly.GetName().Version); }
        }

        public static string CurrentVersionText
        {
            get { return ToText(CurrentVersion); }
        }

        /// <summary>Build de desenvolvimento (compilado localmente sem -Version).</summary>
        public static bool IsDevBuild
        {
            get { return CurrentVersion.Major == 0 && CurrentVersion.Minor == 0 && CurrentVersion.Build == 0; }
        }

        public static string CurrentExePath
        {
            get { return Process.GetCurrentProcess().MainModule.FileName; }
        }

        public static string ToText(Version v)
        {
            return string.Format("{0}.{1}.{2}", v.Major, v.Minor, Math.Max(0, v.Build));
        }

        private static Version Normalize(Version v)
        {
            if (v == null) return new Version(0, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        private static Version ParseTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string t = tag.Trim().TrimStart('v', 'V');
            int dash = t.IndexOf('-');
            if (dash >= 0) t = t.Substring(0, dash);
            Version v;
            if (!Version.TryParse(t, out v)) return null;
            return Normalize(v);
        }

        private static WebClient CreateClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            WebClient wc = new WebClient();
            wc.Encoding = Encoding.UTF8;
            wc.Headers[HttpRequestHeader.UserAgent] = "PROTech-Updater";
            return wc;
        }

        /// <summary>Retorna a release mais nova que a versão atual, ou null.</summary>
        public static UpdateInfo CheckForUpdate()
        {
            string url = string.Format("https://api.github.com/repos/{0}/{1}/releases/latest", RepoOwner, RepoName);
            string json;
            using (WebClient wc = CreateClient())
            {
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                json = wc.DownloadString(url);
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> rel = ser.Deserialize<Dictionary<string, object>>(json);
            if (rel == null) return null;

            string tag = GetString(rel, "tag_name");
            Version latest = ParseTag(tag);
            if (latest == null || latest <= CurrentVersion) return null;

            UpdateInfo info = new UpdateInfo
            {
                Version = latest,
                Tag = tag,
                Notes = GetString(rel, "body"),
                HtmlUrl = GetString(rel, "html_url")
            };

            object assetsObj;
            if (rel.TryGetValue("assets", out assetsObj) && assetsObj is IEnumerable)
            {
                foreach (object a in (IEnumerable)assetsObj)
                {
                    Dictionary<string, object> asset = a as Dictionary<string, object>;
                    if (asset == null) continue;
                    string name = GetString(asset, "name");
                    string dl = GetString(asset, "browser_download_url");
                    if (string.Equals(name, ExeAssetName, StringComparison.OrdinalIgnoreCase)) info.ExeUrl = dl;
                    else if (string.Equals(name, ShaAssetName, StringComparison.OrdinalIgnoreCase)) info.ShaUrl = dl;
                }
            }

            // Release sem binário ou sem hash (ex: CI ainda rodando): ignora por enquanto.
            if (string.IsNullOrEmpty(info.ExeUrl) || string.IsNullOrEmpty(info.ShaUrl)) return null;
            return info;
        }

        /// <summary>Baixa o novo executável e valida o SHA-256. Retorna o caminho do arquivo baixado.</summary>
        public static string DownloadAndVerify(UpdateInfo info)
        {
            string dir = Path.Combine(Path.GetTempPath(), "PROTech-Update");
            Directory.CreateDirectory(dir);
            string target = Path.Combine(dir, "PROTech_" + ToText(info.Version) + ".exe");

            string expectedHash;
            using (WebClient wc = CreateClient())
            {
                expectedHash = wc.DownloadString(info.ShaUrl).Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                wc.DownloadFile(info.ExeUrl, target);
            }

            string actualHash = ComputeSha256(target);
            if (!string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(target); } catch { }
                throw new InvalidDataException("Hash SHA-256 do download não confere. Atualização cancelada por segurança.");
            }
            return target;
        }

        /// <summary>
        /// Substitui o executável em execução. O Windows permite renomear um .exe em uso,
        /// então o atual vira PROTech.exe.old e o novo é copiado no lugar.
        /// </summary>
        public static void ApplyUpdate(string downloadedExe, Version newVersion)
        {
            string current = CurrentExePath;
            string old = current + ".old";

            if (File.Exists(old))
            {
                try { File.Delete(old); } catch { }
            }
            File.Move(current, old);
            try
            {
                File.Copy(downloadedExe, current, true);
            }
            catch
            {
                // Rollback: devolve o executável original
                try { if (File.Exists(current)) File.Delete(current); } catch { }
                File.Move(old, current);
                throw;
            }

            try { File.Delete(downloadedExe); } catch { }
            UpdateRegisteredVersion(Path.GetDirectoryName(current), newVersion);
        }

        public static void RestartApp()
        {
            ProcessStartInfo psi = new ProcessStartInfo(CurrentExePath);
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        /// <summary>Remove o PROTech.exe.old deixado pela atualização anterior.</summary>
        public static void CleanupPreviousVersion()
        {
            try
            {
                string old = CurrentExePath + ".old";
                if (File.Exists(old)) File.Delete(old);
            }
            catch { }
        }

        private static void UpdateRegisteredVersion(string installDir, Version v)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(UninstallKey, true))
                {
                    if (key == null) return;
                    string loc = key.GetValue("InstallLocation") as string;
                    if (string.IsNullOrEmpty(loc)) return;
                    if (!string.Equals(Path.GetFullPath(loc).TrimEnd('\\'), Path.GetFullPath(installDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                    key.SetValue("DisplayVersion", ToText(v), RegistryValueKind.String);
                }
            }
            catch { }
        }

        private static string ComputeSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string GetString(Dictionary<string, object> d, string key)
        {
            object v;
            return (d.TryGetValue(key, out v) && v != null) ? v.ToString() : "";
        }
    }
}
