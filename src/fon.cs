// Звичайний фон робочого стола: порожні прилади.
//
// Картинку малює сама сторінка панелі (її нерухомий шар), тут вона лягає у файл і стає фоном Windows.
// Попередній фон запам’ятовується, щоб повернути його, коли панель видалять або вимкнуть фон у налаштуваннях.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Cockpit
{
    static class Fon
    {
        // розташування картинки на екрані: номер у новому інтерфейсі Windows і відповідне значення в реєстрі
        const int Tile = 1, Fill = 4, Span = 5;
        static readonly string[] Styles = { "0", "0", "2", "6", "10", "22" };

        const string Desk = @"Control Panel\Desktop";
        const string Kinds = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";
        const string Spotlight = @"Software\Microsoft\Windows\CurrentVersion\DesktopSpotlight\Settings";
        const string Themes = @"\Microsoft\Windows\Themes\"; // тут Windows тримає власні копії фону

        static readonly string Folder = Path.Combine(Paths.Data, "fon");
        static readonly string MemoFile = Path.Combine(Folder, "fon.json");
        static readonly object Gate = new object(); // дві дії з фоном водночас не йдуть

        /// <summary>Записка на диску: що поставили ми і що було до нас.</summary>
        sealed class Memo
        {
            public string key = "", file = "", monitor = ""; // наша картинка; порожній монітор означає «всі»
            public long set;                                 // коли її поставлено
            public string was = "", copy = "";               // попередній фон і його копія
            public int pos = -1, kind = -1, spot = 0;        // його розташування, вид і чи міняла його щодня сама Windows

            public static Memo Load()
            {
                var m = new Memo();
                try
                {
                    if (!File.Exists(MemoFile)) return m;
                    Dictionary<string, object> d = Json.Read(File.ReadAllText(MemoFile, Encoding.UTF8));
                    foreach (FieldInfo f in typeof(Memo).GetFields())
                    {
                        object v;
                        if (!d.TryGetValue(f.Name, out v) || v == null) continue;
                        f.SetValue(m, Convert.ChangeType(v, f.FieldType, CultureInfo.InvariantCulture));
                    }
                }
                catch (Exception e) { Log.Error("Пам’ять про фон", e); }
                return m;
            }

            public void Save()
            {
                Dictionary<string, object> d = typeof(Memo).GetFields().ToDictionary(f => f.Name, f => f.GetValue(this));
                Directory.CreateDirectory(Folder);
                File.WriteAllText(MemoFile, Json.Write(d), Encoding.UTF8);
            }
        }

        // ── стан ──

        /// <summary>Від чого залежить вигляд порожньої панелі: доки ключ той самий, картинку перемальовувати не треба.</summary>
        public static string Key(Settings s, Rectangle a)
        {
            return a.Width + "x" + a.Height + " " + s.accent.ToLowerInvariant() + " " + s.scale + " " + s.icons
                + (s.detail ? " detail " : " ") + Paths.Stamp();
        }

        /// <summary>Фон уже наш і свіжий, потрібна нова картинка, або людина вибрала інший у Windows.</summary>
        public enum Need { Nothing, Picture, Foreign }

        public static Need Check(string key)
        {
            lock (Gate)
            {
                Memo m = Memo.Load();
                if (m.file == "") return Need.Picture;
                if (!Ours(m)) return Need.Foreign;
                return m.key == key && File.Exists(m.file) ? Need.Nothing : Need.Picture;
            }
        }

        /// <summary>Фон ввімкнули ще раз: якщо зараз стоїть не наш, саме його й запам’ятаємо як попередній.</summary>
        public static void Renew()
        {
            lock (Gate)
            {
                Memo m = Memo.Load();
                if (m.file != "" && !Ours(m)) Safe.Try("Фон", () => File.Delete(MemoFile));
            }
        }

        static string Registered { get { return Value(Desk, "WallPaper") as string ?? ""; } }

        // чи досі стоїть наша картинка
        static bool Ours(Memo m)
        {
            if (Mine(m, Registered)) return true; // найчастіший випадок: Провідник питати не треба
            IDesktopWallpaper w = Open();
            if (w == null) return false;
            try
            {
                int n;
                string monitor = m.monitor != "" ? m.monitor : Monitor(w, Rectangle.Empty, out n);
                return Mine(m, w.GetWallpaper(monitor));
            }
            catch (Exception) { return false; }
            finally { Close(w); }
        }

        // Windows може назвати не нашу картинку, а власну копію з неї: тоді звіряємо час, коли копію зроблено
        static bool Mine(Memo m, string path)
        {
            if (Same(path, m.file)) return true;
            try
            {
                if (m.set == 0 || path == null || path.IndexOf(Themes, StringComparison.OrdinalIgnoreCase) < 0 || !File.Exists(path)) return false;
                TimeSpan gap = File.GetLastWriteTimeUtc(path) - new DateTime(m.set, DateTimeKind.Utc);
                return Math.Abs(gap.TotalMinutes) < 3;
            }
            catch (Exception) { return false; }
        }

        // ── поставити ──

        /// <summary>Зберігає картинку й ставить її фоном монітора з панеллю. Решти моніторів не чіпає.</summary>
        public static bool Put(byte[] png, string key, Rectangle area)
        {
            if (png == null || png.Length < 1000 || png[0] != 0x89 || png[1] != 'P' || png[2] != 'N' || png[3] != 'G')
            {
                Log.Write("Фон: сторінка не віддала картинку");
                return false;
            }
            lock (Gate)
            {
                IDesktopWallpaper w = null;
                try
                {
                    string name = "panel-" + area.Width + "x" + area.Height + "-" + Paths.Hash(Encoding.UTF8.GetBytes(key)) + ".png";
                    string file = Path.Combine(Folder, name);
                    Directory.CreateDirectory(Folder);
                    File.WriteAllBytes(file, png);

                    // коли монітор один, фон ставимо для всіх: так само робить і сама Windows
                    int count = 0;
                    string here = null, target = null;
                    w = Open();
                    if (w != null)
                    {
                        try
                        {
                            here = Monitor(w, area, out count);
                            if (count > 1) target = here;
                        }
                        catch (Exception e)
                        {
                            Log.Error("Монітори", e);
                            Close(w);
                            w = null;
                        }
                    }

                    Memo m = Memo.Load();
                    if (m.file != "" && m.monitor != (target ?? ""))
                    {
                        // панель переїхала на інший монітор: попередньому повертаємо його фон
                        if (Ours(m)) Back(m, w);
                        m = new Memo();
                    }
                    if (m.file == "" || !Ours(m)) m = Remember(w, here);

                    Quiet(m);
                    if (!Modern(w, target, file, count))
                    {
                        if (!Plain(file, Fill))
                        {
                            Log.Write("Windows не дала змінити фон");
                            return false;
                        }
                        target = null;
                    }

                    m.key = key;
                    m.file = file;
                    m.monitor = target ?? "";
                    m.set = DateTime.UtcNow.Ticks;
                    m.Save();
                    Sweep(m);
                    Log.Write("Фон робочого стола: порожні прилади " + area.Width + "×" + area.Height + (target == null ? "" : ", лише на моніторі з панеллю"));
                    return true;
                }
                catch (Exception e)
                {
                    Log.Error("Фон", e);
                    return false;
                }
                finally { Close(w); }
            }
        }

        static bool Modern(IDesktopWallpaper w, string monitor, string file, int count)
        {
            if (w == null) return false;
            try { w.SetWallpaper(monitor, file); }
            catch (Exception e)
            {
                Log.Error("Фон через Провідник", e);
                return false;
            }
            // картинка точно під екран, тож розташування міняємо вже після неї: так нічого не перескакує
            Safe.Try("Розташування фону", () =>
            {
                int pos = w.GetPosition();
                if (count > 1 ? pos == Tile || pos == Span : pos != Fill) w.SetPosition(Fill);
            });
            return true;
        }

        // старий виклик, який є в кожній Windows: один фон на всі монітори; порожня назва лишає суцільний колір
        static bool Plain(string file, int pos)
        {
            Write(Desk, "WallpaperStyle", Styles[pos]);
            Write(Desk, "TileWallpaper", pos == Tile ? "1" : "0");
            return Native.SystemParametersInfoW(0x14, 0, file, 3);
        }

        // записує, що стояло до нас
        static Memo Remember(IDesktopWallpaper w, string monitor)
        {
            var m = new Memo { was = Registered };
            if (w != null)
            {
                Safe.Try("Попередній фон", () =>
                {
                    m.was = w.GetWallpaper(monitor) ?? "";
                    m.pos = w.GetPosition();
                });
            }
            if (m.pos < 0)
            {
                string style = Value(Desk, "WallpaperStyle") as string ?? Styles[Fill];
                m.pos = Value(Desk, "TileWallpaper") as string == "1" ? Tile : Array.IndexOf(Styles, style);
            }
            // наша ж картинка, про яку загубився запис: попередній фон невідомий
            if (m.was.StartsWith(Folder, StringComparison.OrdinalIgnoreCase)) m.was = "?";

            // копія потрібна, бо Windows часто показує фон зі свого тимчасового файлу, який зараз перепише
            Safe.Try("Копія попереднього фону", () =>
            {
                if (m.was == "" || !File.Exists(m.was) || new FileInfo(m.was).Length > 200000000) return;
                byte[] b = File.ReadAllBytes(m.was);
                string copy = Path.Combine(Folder, "before" + Kind(b, Path.GetExtension(m.was)));
                File.WriteAllBytes(copy, b);
                m.copy = copy;
            });
            return m;
        }

        // розширення за вмістом: у власних копій Windows його немає
        static string Kind(byte[] b, string otherwise)
        {
            if (b.Length < 4) return otherwise;
            if (b[0] == 0xFF && b[1] == 0xD8) return ".jpg";
            if (b[0] == 0x89 && b[1] == 'P') return ".png";
            if (b[0] == 'B' && b[1] == 'M') return ".bmp";
            return otherwise;
        }

        // Буває, що фон щодня міняє сама Windows. Вимикаємо це так само, як вибір «Зображення» в параметрах.
        static void Quiet(Memo m)
        {
            Safe.Try("Щоденний фон Windows", () =>
            {
                if (Number(Spotlight, "EnabledState") == 1)
                {
                    m.spot = 1;
                    Write(Spotlight, "EnabledState", 0);
                }
                int kind = Number(Kinds, "BackgroundType");
                if (kind > 0)
                {
                    m.kind = kind;
                    Write(Kinds, "BackgroundType", 0);
                }
            });
        }

        // ── повернути ──

        /// <summary>Повертає фон, який був до нас. Якщо людина вже вибрала інший, нічого не змінює.</summary>
        public static void Undo()
        {
            lock (Gate)
            {
                Memo m = Memo.Load();
                if (m.file == "") return;
                IDesktopWallpaper w = null;
                try
                {
                    if (Ours(m))
                    {
                        w = Open();
                        Back(m, w);
                    }
                    new Memo().Save();
                    Sweep(new Memo { copy = m.copy });
                }
                catch (Exception e) { Log.Error("Повернення фону", e); }
                finally { Close(w); }
            }
        }

        static void Back(Memo m, IDesktopWallpaper w)
        {
            // власна копія Windows уже містить нашу картинку, тож тоді беремо свою копію попереднього фону
            bool gone = m.was.IndexOf(Themes, StringComparison.OrdinalIgnoreCase) >= 0 || !File.Exists(m.was);
            string file = !gone ? m.was : File.Exists(m.copy) ? m.copy : "";
            if (file == "" && m.was != "")
            {
                Log.Write("Попередній фон не знайдено: " + m.was);
                return;
            }

            bool ok = false;
            if (w != null && file != "")
            {
                Safe.Try("Попередній фон", () =>
                {
                    if (m.pos >= 0 && m.pos != w.GetPosition()) w.SetPosition(m.pos);
                    w.SetWallpaper(m.monitor == "" ? null : m.monitor, file);
                    ok = true;
                });
            }
            if (!ok) ok = Plain(file, m.pos >= 0 && m.pos < Styles.Length ? m.pos : Fill);

            if (m.kind > 0) Write(Kinds, "BackgroundType", m.kind);
            if (m.spot == 1) Write(Spotlight, "EnabledState", 1);
            if (!ok) Log.Write("Windows не дала повернути попередній фон");
            else Log.Write("Повернуто попередній фон: " + (file == "" ? "суцільний колір" : file));
        }

        // прибирає картинки, які більше ніде не використовуються
        static void Sweep(Memo m)
        {
            string now = Registered;
            foreach (string f in Directory.GetFiles(Folder))
            {
                if (Same(f, MemoFile) || Same(f, m.file) || Same(f, m.copy) || Same(f, now)) continue;
                Safe.Quietly(() => File.Delete(f));
            }
        }

        /// <summary>Після видалення панелі лишається тільки файл, який зараз стоїть фоном.</summary>
        public static void Clear()
        {
            if (!Directory.Exists(Folder)) return;
            string now = Registered;
            foreach (string f in Directory.GetFiles(Folder))
            {
                if (!Same(f, now)) Safe.Quietly(() => File.Delete(f));
            }
            Safe.Quietly(() => Directory.Delete(Folder));
        }

        // ── Windows ──

        static IDesktopWallpaper Open()
        {
            try { return (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"))); }
            catch (Exception e)
            {
                Log.Error("Інтерфейс фону", e);
                return null;
            }
        }

        static void Close(IDesktopWallpaper w)
        {
            if (w != null) Safe.Quietly(() => Marshal.ReleaseComObject(w));
        }

        // монітор, на якому стоїть панель, і скільки їх під’єднано
        static string Monitor(IDesktopWallpaper w, Rectangle area, out int count)
        {
            string best = null;
            long most = -1;
            count = 0;
            uint n = w.GetMonitorDevicePathCount();
            for (uint i = 0; i < n; i++)
            {
                try
                {
                    string id = w.GetMonitorDevicePathAt(i);
                    Native.RECT r = w.GetMonitorRECT(id);
                    if (r.R <= r.L || r.B <= r.T) continue; // від’єднаний: Windows його пам’ятає, але місця на столі він не має
                    count++;
                    Rectangle x = Rectangle.Intersect(area, Rectangle.FromLTRB(r.L, r.T, r.R, r.B));
                    long s = (long)x.Width * x.Height;
                    if (s <= most) continue;
                    most = s;
                    best = id;
                }
                catch (Exception) { }
            }
            return best;
        }

        static object Value(string path, string name)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(path)) return k == null ? null : k.GetValue(name);
            }
            catch (Exception) { return null; }
        }

        static int Number(string path, string name)
        {
            try { return Convert.ToInt32(Value(path, name) ?? -1, CultureInfo.InvariantCulture); }
            catch (Exception) { return -1; }
        }

        static void Write(string path, string name, object v)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(path, true))
            {
                if (k != null) k.SetValue(name, v);
            }
        }

        static bool Same(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
    }

    // Штатний інтерфейс Windows 8 і новіших. Порядок методів заданий системою, змінювати його не можна.
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        Native.RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(int position);
        int GetPosition();
    }
}
