// Мови. Слова лежать у words.cs (їх пише dash/words.py), вибір — у реєстрі, в одному місці для всіх програм Gamer Centre:
// туди ж записує мову й інсталятор.
using System;
using System.Globalization;
using System.IO;
using Microsoft.Win32;

namespace Cockpit
{
    static partial class Words
    {
        const string Family = @"Software\Gamer Centre\COCKPIT";
        public static readonly string[] Tags = { "en", "uk", "ru", "ro", "he" };
        /// <summary>Кожна мова називає себе сама.</summary>
        public static readonly string[] Names = { "English", "Українська", "Русский", "Română", "עברית" };
        static volatile int now = Read();

        public static int Language
        {
            get { return now; }
            set
            {
                if (value < 0 || value >= Tags.Length) return;
                now = value;
                try { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Family)) k.SetValue("Language", Tags[value]); }
                catch (Exception e) { Log.Error("Мова", e); }
            }
        }

        public static string Tag { get { return Tags[now]; } }
        /// <summary>Пишеться справа наліво.</summary>
        public static bool Mirrored { get { return Tag == "he"; } }

        static int Read()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Family))
                {
                    int i = Array.IndexOf(Tags, k == null ? null : k.GetValue("Language") as string);
                    if (i >= 0) return i;
                }
            }
            catch (Exception) { }
            // до версії 2.0 мова була одна: хто нею користувався, тому вона й лишається
            return File.Exists(Settings.FilePath) ? 1 : 0;
        }

        public static string Say(Word w) { return All[(int)w, now]; }
        public static string Say(Word w, string hole, object with)
        {
            return Say(w).Replace("{" + hole + "}", Convert.ToString(with, CultureInfo.InvariantCulture));
        }
    }
}
