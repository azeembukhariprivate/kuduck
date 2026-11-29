// KUDUCK's settings, kept in settings.json in its data folder: the look, the duck, where results go, the last action
// and recent files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Kuduck.Services
{
    public class LastAction
    {
        /// <summary>The tool used.</summary>
        public string Tool { get; set; }
        /// <summary>What it did, in words.</summary>
        public string Summary { get; set; }
        /// <summary>Its choices, so it can be done again the same way.</summary>
        public Dictionary<string, string> Settings { get; set; } = new Dictionary<string, string>();
        /// <summary>When.</summary>
        public DateTime When { get; set; }
    }

    public class AppSettings
    {
        /// <summary>True for the dark look.</summary>
        public bool DarkMode { get; set; }
        /// <summary>True when the tools window stays on top of other windows.</summary>
        public bool PinOnTop { get; set; } = true;
        /// <summary>True when KUDUCK checks for a newer version by itself.</summary>
        public bool CheckForUpdates { get; set; } = true;
        /// <summary>The language chosen in Settings: a code ("ml"), or empty for the same as Windows.</summary>
        public string Language { get; set; } = string.Empty;
        /// <summary>When it last checked.</summary>
        public DateTime LastUpdateCheck { get; set; }
        /// <summary>The duck on the desktop is something to switch on; KUDUCK itself lives in the icon by the clock.</summary>
        public bool ShowDuck { get; set; }
        /// <summary>How big the duck is: 1 is its usual size.</summary>
        public double DuckSize { get; set; } = 1;
        /// <summary>Whether the one-time note saying where KUDUCK lives (the icon by the clock) has been shown.</summary>
        public bool WelcomeShown { get; set; }
        /// <summary>Where the duck is on the screen (not a number until it's been moved).</summary>
        public double DuckLeft { get; set; } = double.NaN;
        /// <summary>Where the duck is on the screen.</summary>
        public double DuckTop { get; set; } = double.NaN;
        /// <summary>True when results are saved beside the original file.</summary>
        public bool SaveNextToOriginal { get; set; } = true;
        /// <summary>The folder results are saved in otherwise.</summary>
        public string OutputFolder { get; set; }
        /// <summary>The last thing done, for "Do it again".</summary>
        public LastAction LastAction { get; set; }
        /// <summary>Files used lately.</summary>
        public List<string> RecentFiles { get; set; } = new List<string>();
        /// <summary>True once the person closed the suggestion note.</summary>
        public bool SuggestionDismissed { get; set; }
        /// <summary>Last version the tray notification was shown for (so it pops up only once per version).</summary>
        public string NotifiedVersion { get; set; }
        /// <summary>The Watermark tool's choices of last time (words, picture, place, size...), or null.</summary>
        public Dictionary<string, string> Watermark { get; set; }
    }

    /// <summary>The sizes the duck comes in.</summary>
    public static class DuckSizes
    {
        /// <summary>Each size: the key kept in settings, its name, and how much bigger or smaller than usual.</summary>
        public static readonly (string Key, string Name, double Size)[] All =
        {
            ("small", "Small", 0.7), ("medium", "Medium", 1.0), ("large", "Large", 1.4), ("huge", "Extra large", 1.9)
        };

        /// <summary>The size on offer nearest to a number (a settings file may hold anything).</summary>
        public static double Nearest(double size)
        {
            if (double.IsNaN(size) || double.IsInfinity(size)) return 1;
            double best = 1;
            foreach ((string _, string _, double s) in All)
                if (Math.Abs(s - size) < Math.Abs(best - size)) best = s;
            return best;
        }

        /// <summary>The key of the size nearest to a scale.</summary>
        public static string KeyOf(double size)
        {
            double nearest = Nearest(size);
            foreach ((string key, string _, double s) in All) if (s == nearest) return key;
            return "medium";
        }

        /// <summary>The scale of a size by its key (usual size when the key isn't known).</summary>
        public static double SizeOf(string key)
        {
            foreach ((string k, string _, double s) in All) if (k == key) return s;
            return 1;
        }
    }

    public static class SettingsStore
    {
        /// <summary>How the settings are written: readable, and leaving out what isn't set.</summary>
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
        };

        /// <summary>The settings in use.</summary>
        public static AppSettings Current { get; private set; } = new AppSettings();

        /// <summary>Where they're kept.</summary>
        public static string FilePath => Path.Combine(AppPaths.DataDir, "settings.json");

        /// <summary>Reads the settings (the usual ones when the file is missing or damaged).</summary>
        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    AppSettings loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options);
                    if (loaded != null) Current = loaded;
                }
            }
            catch
            {
                Current = new AppSettings();
            }
            if (Current.RecentFiles == null) Current.RecentFiles = new List<string>();
            Current.DuckSize = DuckSizes.Nearest(Current.DuckSize);
        }

        /// <summary>Keeps the settings.</summary>
        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, Options));
            }
            catch
            {
                // Settings are best-effort; never crash the app over them.
            }
        }
    }
}
