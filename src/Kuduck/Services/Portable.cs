// A portable copy: KUDUCK.portable next to KUDUCK.exe (the portable zip has it) makes KUDUCK keep its settings and the
// saved signature in a Data folder next to it instead of %AppData%\KUDUCK. Its first start brings along what KUDUCK
// already keeps on that PC. Like kudu-common's Core/Portable.cs, made for KUDUCK's own settings file.
// lang.py: only Lang.T texts
using System;
using System.IO;

namespace Kuduck.Services
{
    public static class Portable
    {
        /// <summary>The file that makes a copy portable.</summary>
        public const string Marker = AppPaths.AppName + ".portable";

        /// <summary>The folder KUDUCK.exe is in (the tests use their own).</summary>
        private static string _appDir;
        /// <summary>The usual data folder (the tests use their own).</summary>
        private static string _usual;

        private static string AppDir => _appDir ?? AppPaths.AppDir;

        /// <summary>KUDUCK's usual data folder: %AppData%\KUDUCK.</summary>
        public static string UsualFolder => _usual ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppPaths.AppName);

        /// <summary>True when this copy is portable.</summary>
        public static bool IsOn
        {
            get
            {
                try { return File.Exists(Path.Combine(AppDir, Marker)); }
                catch { return false; }
            }
        }

        /// <summary>Where KUDUCK keeps its files: Data next to the exe when portable, else the usual folder.</summary>
        public static string Folder => IsOn ? Path.Combine(AppDir, "Data") : UsualFolder;

        /// <summary>For the tests: an exe folder and a usual data folder of their own (null for the real ones).</summary>
        public static void UseForTests(string appDir, string usualFolder)
        {
            _appDir = appDir;
            _usual = usualFolder;
        }

        /// <summary>
        /// The first start of a portable copy: makes its Data folder and copies in what KUDUCK keeps on this PC (the
        /// settings, the saved signature). Later starts, and copies that aren't portable, change nothing. Never fails.
        /// </summary>
        public static void Start()
        {
            try
            {
                if (!IsOn) return;
                string data = Folder;
                if (Directory.Exists(data)) return;
                string temp = data + ".unfinished";
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
                Directory.CreateDirectory(temp);
                if (Directory.Exists(UsualFolder)) CopyFolder(UsualFolder, temp);
                Directory.Move(temp, data);
            }
            catch
            {
                // Without the copy it starts with the usual settings; the Data folder is made when they're saved.
            }
        }

        /// <summary>Copies a folder's files and folders, never following links to other places.</summary>
        private static void CopyFolder(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from))
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), false);
            }
            foreach (string dir in Directory.GetDirectories(from))
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) continue;
                string sub = Path.Combine(to, Path.GetFileName(dir));
                Directory.CreateDirectory(sub);
                CopyFolder(dir, sub);
            }
        }
    }
}
