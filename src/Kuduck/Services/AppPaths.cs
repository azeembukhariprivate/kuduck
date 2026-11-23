// Where KUDUCK's files are (its data folder, the helper, the background-removal model, the icon) and opening web pages
// and folders.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace Kuduck.Services
{
    public static class AppPaths
    {
        /// <summary>The app's name.</summary>
        public const string AppName = "KUDUCK";
        /// <summary>The GitHub account the app lives in.</summary>
        public const string RepoOwner = "azeembukhariprivate";
        /// <summary>The app's repository name on GitHub.</summary>
        public const string RepoName = "kuduck";

        /// <summary>
        /// KUDUCK's data folder (%LocalAppData%\KUDUCK): settings, the saved signature, temporary files.
        /// </summary>
        public static string DataDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);

        public static string TempDir
        {
            get
            {
                string dir = Path.Combine(Path.GetTempPath(), AppName);
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        /// <summary>The folder KUDUCK is installed in.</summary>
        public static string AppDir => AppContext.BaseDirectory;

        /// <summary>The background-removal model.</summary>
        public static string ModelPath => Path.Combine(AppDir, "Assets", "models", "silueta.onnx");

        /// <summary>The document helper (PDF to Word and Excel).</summary>
        public static string HelperPath => Path.Combine(AppDir, "helper", "kuduck_helper.exe");

        /// <summary>The app's icon file.</summary>
        public static string IconPath => Path.Combine(AppDir, "Assets", "kuduck.ico");

        public static string Version
        {
            get
            {
                System.Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }

        /// <summary>The app's Releases page on GitHub.</summary>
        public static string ReleasesUrl => $"https://github.com/{RepoOwner}/{RepoName}/releases";

        /// <summary>Opens a web page in the default browser. Only http and https links are opened, never files or programs.</summary>
        public static void OpenUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)) return;
            try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); } catch { }
        }

        /// <summary>Opens File Explorer at a file (chosen) or a folder.</summary>
        public static void ShowInExplorer(string path)
        {
            try
            {
                if (File.Exists(path))
                    Process.Start("explorer.exe", $"/select,\"{path}\"");
                else if (Directory.Exists(path))
                    Process.Start("explorer.exe", $"\"{path}\"");
            }
            catch { }
        }
    }
}
