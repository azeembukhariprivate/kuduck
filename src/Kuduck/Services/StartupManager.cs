using System;
using Microsoft.Win32;

namespace Kuduck.Services
{
    /// <summary>"Start with Windows" for the current user only (no admin needed).</summary>
    public static class StartupManager
    {
        /// <summary>Where Windows keeps the programs that start when you sign in (for this user).</summary>
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        /// <summary>KUDUCK's entry there.</summary>
        private const string ValueName = "KUDUCK";

        public static bool IsEnabled
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
                        return key?.GetValue(ValueName) != null;
                }
                catch { return false; }
            }
        }

        /// <summary>Starts KUDUCK when Windows starts, or stops it. False when Windows refused.</summary>
        public static bool SetEnabled(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey, true))
                {
                    if (key == null) return false;
                    if (enabled)
                        key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --startup");
                    else if (key.GetValue(ValueName) != null)
                        key.DeleteValue(ValueName, false);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
