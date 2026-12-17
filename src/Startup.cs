using System.Windows.Forms;
using Microsoft.Win32;

namespace EssentialS3Osd
{
    /// <summary>
    /// "Start with Windows". Installed for all users, Windows starts the app in every profile and a setting lets each
    /// one opt out, since only an admin could change the entry. Otherwise the profile has its own entry.
    /// </summary>
    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "EssentialS3-OSD", OldRunValue = "ScreenSwap"; // the app used to be called Screen Swap

        /// <summary>Argument that tells the app that Windows started it, not the user.</summary>
        public const string Argument = "--startup";

        /// <summary>Full command, the same one that installer\setup.iss writes.</summary>
        static string Command { get { return "\"" + Application.ExecutablePath + "\" " + Argument; } }

        public static bool ForAllUsers { get { return HasEntry(Registry.LocalMachine); } }

        static bool HasEntry(RegistryKey root)
        {
            using (var key = root.OpenSubKey(RunKey)) return key != null && key.GetValue(RunValue) != null;
        }

        public static bool IsEnabled(Settings settings)
        {
            return ForAllUsers ? settings.StartWithWindows : HasEntry(Registry.CurrentUser);
        }

        public static void Toggle(Settings settings)
        {
            if (ForAllUsers)
            {
                settings.StartWithWindows = !settings.StartWithWindows;
                settings.Save();
                return;
            }
            bool enable = !HasEntry(Registry.CurrentUser);
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable) key.SetValue(RunValue, Command);
                else key.DeleteValue(RunValue, false);
            }
        }

        /// <summary>
        /// Removes this profile's own entry when there's one for all users (it may point to an old copy of the app), and
        /// moves the one with the old name, which points to a file that no longer exists.
        /// </summary>
        public static void CleanUp()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                bool old = key.GetValue(OldRunValue) != null;
                if (old) key.DeleteValue(OldRunValue, false);
                if (ForAllUsers) key.DeleteValue(RunValue, false);
                else if (old) key.SetValue(RunValue, Command);
            }
        }
    }
}
