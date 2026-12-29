// Те, чого інсталятор сам не вміє: фон робочого стола, автозапуск і чемне закриття.
//
// Файли, ярлики й рядок у списку програм — справа інсталятора, спільного для всіх програм Gamer Centre (тека setup).
// Він копіює файли і кличе PanelPK.exe з одним із параметрів: --quit, --settle або --leave.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace Cockpit
{
    static class Setup
    {
        public const string Version = "2.1.1";

        /// <summary>Файли на місці. Уперше вмикаємо і фон, і автозапуск; під час оновлення лишаємо так, як людина вибрала.</summary>
        public static int Settle(bool update)
        {
            Settings settings = Settings.Load();
            Log.Write((update ? "Оновлення до " : "Встановлення ") + Version);
            if (!update) settings.wall = true;
            settings.Save();
            if (settings.wall) Fon.Renew();
            Autostart.Set(!update || Autostart.On, System.Windows.Forms.Application.ExecutablePath);
            return 0;
        }

        /// <summary>
        /// Перед видаленням: повертає попередній фон і прибирає за собою. Лишаються тільки налаштування й логотип:
        /// якщо панель колись повернеться, вона їх підхопить. Зі словом forget не лишається нічого.
        /// </summary>
        public static int Leave(bool forget)
        {
            Log.Write("Видалення");
            Stop();
            Fon.Undo();
            Settings settings = Settings.Load();
            if (!settings.fresh && settings.wall)
            {
                settings.wall = false;
                settings.Save();
            }
            Autostart.Set(false, "");
            Log.Mute = true; // далі журнал лише створював би теку заново
            Fon.Clear();
            Engine.Clear();
            foreach (string f in new[] { "panel.log", "zones.txt", "trouble.txt" }) Safe.Quietly(() => File.Delete(Path.Combine(Paths.Data, f)));
            if (forget)
            {
                Wipe(Paths.Logo);
                Safe.Quietly(() => File.Delete(Path.Combine(Paths.Data, "settings.json")));
                Safe.Quietly(() => Directory.Delete(Paths.Data)); // тека лишається, якщо в ній картинка, яка й досі стоїть фоном
            }
            return 0;
        }

        /// <summary>Закриває панель, яка зараз працює, хоч би з якої теки її запустили, і чекає, доки звільняться її файли.</summary>
        public static int Stop()
        {
            Process self = Process.GetCurrentProcess();
            Process[] all = Process.GetProcessesByName("PanelPK").Where(p => p.Id != self.Id && p.SessionId == self.SessionId).ToArray();
            if (all.Length == 0) return 0;

            bool killed = false;
            Signal.Say(Signal.Quit);
            foreach (Process p in all)
            {
                using (p)
                {
                    if (p.WaitForExit(Polite(p) ? 6000 : 200)) continue;
                    try
                    {
                        p.Kill();
                        p.WaitForExit(5000);
                        killed = true;
                    }
                    catch (Exception e) { Log.Error("Закриття панелі", e); }
                }
            }
            if (killed) Desktop.Refresh();
            return 0;
        }

        // версія 1.0 ще не вміла закриватися на прохання
        static bool Polite(Process p)
        {
            try
            {
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(p.MainModule.FileName);
                return v.FileMajorPart > 1 || v.FileMajorPart == 1 && v.FileMinorPart >= 1;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Адреса або файл у тому, чим людина їх відкриває.</summary>
        public static void Visit(string what)
        {
            Safe.Try("Посилання", () =>
            {
                using (Process.Start(new ProcessStartInfo(what) { UseShellExecute = true })) { }
            });
        }

        /// <summary>Щойно закрита програма, браузер або антивірус ще якусь мить тримають свої файли: пробуємо до чотирьох секунд.</summary>
        public static void Wipe(string dir)
        {
            for (int i = 0; i < 16 && Directory.Exists(dir); i++)
            {
                try { Directory.Delete(dir, true); }
                catch (Exception) { Thread.Sleep(250); }
            }
        }
    }
}
