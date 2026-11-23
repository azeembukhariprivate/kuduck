// The last thing done (for "Do it again") and the files used lately.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kuduck.Services
{
    /// <summary>Remembers the last action (for the duck's suggestion) and recent output files.</summary>
    public static class History
    {
        /// <summary>Raised when something was done (the duck and the home page show it).</summary>
        public static event EventHandler Changed;

        /// <summary>Remembers what a tool just did, its choices and its results.</summary>
        public static void Record(string tool, string summary, Dictionary<string, string> settings, IEnumerable<string> outputs)
        {
            AppSettings s = SettingsStore.Current;
            s.LastAction = new LastAction
            {
                Tool = tool,
                Summary = summary,
                Settings = settings ?? new Dictionary<string, string>(),
                When = DateTime.Now
            };
            s.SuggestionDismissed = false;
            if (outputs != null)
            {
                foreach (string o in outputs.Where(File.Exists))
                {
                    s.RecentFiles.Remove(o);
                    s.RecentFiles.Insert(0, o);
                }
                if (s.RecentFiles.Count > 8) s.RecentFiles = s.RecentFiles.Take(8).ToList();
            }
            SettingsStore.Save();
            Changed?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>The recent files that are still there.</summary>
        public static List<string> ExistingRecent() =>
            SettingsStore.Current.RecentFiles.Where(File.Exists).ToList();

        /// <summary>A choice from a tool's kept choices (`fallback` when it isn't there).</summary>
        public static string Get(Dictionary<string, string> settings, string key, string fallback)
        {
            if (settings != null && settings.TryGetValue(key, out string v) && !string.IsNullOrEmpty(v)) return v;
            return fallback;
        }
    }
}
