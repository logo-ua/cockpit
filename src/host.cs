// COCKPIT: панель приладів комп’ютера. До версії 2.0 вона звалася «Панель приладів», у версії 2.0 — METRIQ.
// Вікно під значками робочого столу та читання датчиків засобами самої Windows і драйвера відеокарти.
// Поруч: fon.cs — звичайний фон робочого стола, window.cs — налаштування й «Про програму», speech.cs і words.cs — мови,
// setup.cs — те, про що просить інсталятор.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: AssemblyTitle("COCKPIT")]
[assembly: AssemblyProduct("COCKPIT")]
[assembly: AssemblyCompany("Gamer Centre")]
[assembly: AssemblyCopyright("© 2026 Gamer Centre")]
[assembly: AssemblyDescription("Instrument panel for the desktop")]
[assembly: AssemblyVersion("2.1.1.0")]
[assembly: AssemblyFileVersion("2.1.1.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2", FrameworkDisplayName = ".NET Framework 4.7.2")]

namespace Cockpit
{
    // ───────────────────────── загальне ─────────────────────────
    static class Paths
    {
        public static readonly string App = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PanelPK");
        public static readonly string Logo = Path.Combine(Data, "logo");
        public static readonly string Web = Path.Combine(App, "web");

        public static string Hash(params byte[][] parts)
        {
            uint h = 2166136261; // FNV-1a: короткий відбиток, не для захисту
            foreach (byte[] p in parts)
            {
                foreach (byte b in p) h = unchecked((h ^ b) * 16777619);
            }
            return h.ToString("x8");
        }

        /// <summary>Мітка вмісту сторінки: після оновлення файлів браузер не покаже стару копію з кешу, а фон перемалюється.</summary>
        public static string Stamp()
        {
            return Hash(new[] { "index.html", "panel.css", "words.js", "panel.js" }.Select(n => File.ReadAllBytes(Path.Combine(Web, n))).ToArray());
        }
    }

    static class Log
    {
        static readonly object Gate = new object();
        public static bool Mute;
        public static void Write(string text)
        {
            if (Mute) return;
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Paths.Data);
                    string f = Path.Combine(Paths.Data, "panel.log");
                    if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f);
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss  ") + text + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch (Exception) { }
        }

        public static void Error(string where, Exception e)
        {
            Write(where + ": " + Name(e));
        }

        static string Name(Exception e)
        {
            if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            return e.GetType().Name + ": " + e.Message;
        }

        static readonly HashSet<string> told = new HashSet<string>();
        /// <summary>Те, що повторюється щосекунди, пишемо лише раз: журнал має лишатися читабельним.</summary>
        public static void Once(string where, Exception e)
        {
            string text = where + ": " + Name(e);
            lock (told)
            {
                if (told.Count > 200 || !told.Add(text)) return;
            }
            Write(text);
        }
    }

    /// <summary>
    /// Чому панель не запустилася, людською мовою. Якщо на неї чекає інсталятор, він прочитає це й покаже у своєму вікні.
    /// </summary>
    static class Trouble
    {
        static string FilePath { get { return Path.Combine(Paths.Data, "trouble.txt"); } }
        public static void Say(string text)
        {
            Safe.Quietly(() =>
            {
                Directory.CreateDirectory(Paths.Data);
                File.WriteAllText(FilePath, text, Encoding.UTF8);
            });
        }

        public static void Clear()
        {
            Safe.Quietly(() => { if (File.Exists(FilePath)) File.Delete(FilePath); });
        }
    }

    /// <summary>Те, що не страшно не зробити: помилку записуємо в журнал або просто пропускаємо.</summary>
    static class Safe
    {
        public static void Try(string what, Action work)
        {
            try { work(); }
            catch (Exception e) { Log.Error(what, e); }
        }

        public static void Quietly(Action work)
        {
            try { work(); }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// Потік вікон. Вікна й рушій сторінки слухаються лише його, тож усе, що чекало на відповідь, має продовжитися саме тут.
    /// WinForms дбає про це через «контекст», який ставить сам, коли створює перше вікно. Та якщо перше вікно з’явилося
    /// всередині async-методу, то з виходом із нього контекст губиться, і нового WinForms уже не поставить: далі робота
    /// продовжується в чужому потоці, і рушій відповідає «CoreWebView2 can only be accessed from the UI thread». Тому контекст
    /// ставимо самі, до всього іншого, і нікому не даємо його міняти.
    /// </summary>
    static class Ui
    {
        static WindowsFormsSynchronizationContext context;
        static int thread;

        /// <summary>Викликається один раз, у потоці вікон, перед створенням будь-чого.</summary>
        public static void Begin()
        {
            WindowsFormsSynchronizationContext.AutoInstall = false;
            context = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(context);
            thread = Thread.CurrentThread.ManagedThreadId;
        }

        public static bool Here { get { return Thread.CurrentThread.ManagedThreadId == thread; } }
        /// <summary>Робить це в потоці вікон, щойно він звільниться. Кликати можна звідусіль.</summary>
        public static void Post(string what, Action work) { context.Post(state => Safe.Try(what, work), null); }

        /// <summary>«await Ui.Home» — і далі вже напевно потік вікон.</summary>
        public static Way Home { get { return new Way(); } }
        public struct Way : INotifyCompletion
        {
            public Way GetAwaiter() { return this; }
            public bool IsCompleted { get { return Here; } }
            public void OnCompleted(Action next) { context.Post(state => next(), null); }
            public void GetResult() { }
        }
    }

    static class Json
    {
        static readonly JavaScriptSerializer S = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        public static string Write(object o) { return S.Serialize(o); }
        public static Dictionary<string, object> Read(string s) { return S.Deserialize<Dictionary<string, object>>(s); }
        // NaN у JSON не буває: невідоме значення передаємо як null
        public static object Num(double v, int digits)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? null : (object)Math.Round(v, digits);
        }

        public static object Num(double v) { return Num(v, 2); }
    }

    sealed class Settings
    {
        public string logo = "", city = "", accent = "#1C4EFF";
        public bool logoShow = true, detail, wall; // wall — порожні прилади стоять звичайним фоном Windows
        public int logoSize = 100, hero = 0, smooth = 1, scale = 100, icons = 0, monitor = 0;
        public int pace = 4; // раз на скільки секунд міняються цифри
        public bool fresh; // перший запуск

        public static string FilePath { get { return Path.Combine(Paths.Data, "settings.json"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath))
                {
                    s.fresh = true;
                    return s;
                }
                var d = Json.Read(File.ReadAllText(FilePath, Encoding.UTF8));
                foreach (FieldInfo f in typeof(Settings).GetFields())
                {
                    object v;
                    if (f.Name == "fresh" || !d.TryGetValue(f.Name, out v) || v == null) continue;
                    f.SetValue(s, Convert.ChangeType(v, f.FieldType, CultureInfo.InvariantCulture));
                }
            }
            catch (Exception e) { Log.Error("Налаштування", e); }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Paths.Data);
                File.WriteAllText(FilePath, Json.Write(Values()), Encoding.UTF8);
            }
            catch (Exception e) { Log.Error("Збереження налаштувань", e); }
        }

        /// <summary>Монітор, на якому стоїть панель: вибраний або основний.</summary>
        public static int MonitorIndex(Settings s)
        {
            Screen[] a = Screen.AllScreens;
            if (s.monitor >= 1 && s.monitor <= a.Length) return s.monitor - 1;
            return Math.Max(0, Array.FindIndex(a, x => x.Primary));
        }

        public Dictionary<string, object> Values()
        {
            var d = new Dictionary<string, object>();
            foreach (FieldInfo f in typeof(Settings).GetFields())
                if (f.Name != "fresh") d[f.Name] = f.GetValue(this);
            return d;
        }
    }

    static class Autostart
    {
        const string Name = "PanelPK";
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Allowed = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        /// <summary>Команда, записана в автозапуск, або нуль.</summary>
        public static string Command
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k == null ? null : k.GetValue(Name) as string; }
                catch (Exception) { return null; }
            }
        }

        // у Диспетчері завдань автозапуск можна вимкнути, не видаляючи запису: перший байт стає непарним
        static bool Off
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(Allowed))
                    {
                        var b = k == null ? null : k.GetValue(Name) as byte[];
                        return b != null && b.Length > 0 && (b[0] & 1) == 1;
                    }
                }
                catch (Exception) { return false; }
            }
        }

        public static bool On
        {
            get { return Command != null && !Off; }
            set { Set(value, Application.ExecutablePath); }
        }

        public static void Set(bool on, string exe)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    if (on) k.SetValue(Name, "\"" + exe + "\"");
                    else k.DeleteValue(Name, false);
                }
                using (var k = Registry.CurrentUser.OpenSubKey(Allowed, true))
                {
                    if (k != null) k.DeleteValue(Name, false);
                }
            }
            catch (Exception e) { Log.Error("Автозапуск", e); }
        }
    }

    // ───────────────────────── виклики Windows ─────────────────────────
    static class Native
    {
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int L, T, R, B;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS
        {
            public IntPtr hwnd, after;
            public int x, y, cx, cy;
            public uint flags;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowW(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr res);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr h, uint flag);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")]
        public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")]
        public static extern int MapWindowPoints(IntPtr from, IntPtr to, ref RECT r, uint n);
        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr h, uint dir);
        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessageW(string s);
        [DllImport("user32.dll")]
        public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool SystemParametersInfoW(uint a, uint b, string c, uint d);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")]
        public static extern bool SystemFlag(uint a, uint b, out int v, uint d);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int v, int size);

        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS
        {
            public int Left, Right, Top, Bottom;
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhOpenQueryW(string src, IntPtr user, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhAddEnglishCounterW(IntPtr q, string path, IntPtr user, out IntPtr c);
        [DllImport("pdh.dll")]
        public static extern uint PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhGetFormattedCounterArrayW(IntPtr c, uint fmt, ref uint size, out uint n, IntPtr buf);

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public uint Length, Load;
            public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirt, AvailVirt, Ext;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PERFORMANCE_INFORMATION
        {
            public uint cb;
            public UIntPtr CommitTotal, CommitLimit, CommitPeak, PhysTotal, PhysAvail, SystemCache, KernelTotal, KernelPaged,
                KernelNonpaged, PageSize;
            public uint Handles, Processes, Threads;
        }

        [DllImport("kernel32.dll")]
        public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("psapi.dll")]
        public static extern bool GetPerformanceInfo(out PERFORMANCE_INFORMATION p, uint cb);
        [DllImport("kernel32.dll")]
        public static extern ulong GetTickCount64();
        [DllImport("ntdll.dll")]
        public static extern int NtQuerySystemInformation(int what, byte[] buf, int size, out int got);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFileW(
            string name, uint access, uint share, IntPtr sec, uint mode, uint flags, IntPtr tpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool DeviceIoControl(
            SafeFileHandle h, uint code, byte[] inp, int inSize, byte[] outp, int outSize, out int got, IntPtr ov);

        [StructLayout(LayoutKind.Sequential)]
        public struct D3DKMT_ADAPTERINFO
        {
            public uint Handle, LuidLow;
            public int LuidHigh;
            public uint Sources;
            public int Flag;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct D3DKMT_ENUMADAPTERS2
        {
            public uint Count;
            public IntPtr List;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct D3DKMT_QUERYADAPTERINFO
        {
            public uint Handle, Type;
            public IntPtr Data;
            public uint Size;
        }

        [DllImport("gdi32.dll")]
        public static extern int D3DKMTEnumAdapters2(ref D3DKMT_ENUMADAPTERS2 e);
        [DllImport("gdi32.dll")]
        public static extern int D3DKMTQueryAdapterInfo(ref D3DKMT_QUERYADAPTERINFO q);
        [DllImport("gdi32.dll")]
        public static extern int D3DKMTCloseAdapter(ref uint handle);

        // бібліотека, яку ставить драйвер NVIDIA
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int nvmlInit_v2();
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int nvmlDeviceGetCount_v2(out uint n);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern int nvmlDeviceGetName(IntPtr d, StringBuilder s, uint n);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int nvmlDeviceGetTemperature(IntPtr d, uint sensor, out uint c);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int nvmlDeviceGetClockInfo(IntPtr d, uint type, out uint mhz);
        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        public static extern int nvmlDeviceGetFanSpeed(IntPtr d, out uint pct);
    }

    /// <summary>Повідомлення між копіями програми: відкрити налаштування, закритися, панель уже на місці.</summary>
    static class Signal
    {
        public static readonly uint Show = Native.RegisterWindowMessageW("PanelPK.Settings"),
                                    Quit = Native.RegisterWindowMessageW("PanelPK.Quit");
        const string Shown = "PanelPK-shown"; // дзвінок, який створює інсталятор
        public static void Say(uint what) { Native.PostMessageW(new IntPtr(0xFFFF), what, IntPtr.Zero, IntPtr.Zero); }

        /// <summary>Інсталятор чекає, доки панель стане на місце.</summary>
        public static bool Awaited { get { return Bell(b => { }); } }
        public static void Ring() { Bell(b => b.Set()); }
        static bool Bell(Action<EventWaitHandle> use)
        {
            try
            {
                EventWaitHandle bell;
                if (!EventWaitHandle.TryOpenExisting(Shown, out bell)) return false;
                using (bell) use(bell);
                return true;
            }
            catch (Exception) { return false; }
        }
    }

    // ───────────────────────── лічильники продуктивності ─────────────────────────
    sealed class Pdh
    {
        const uint Fmt = 0x200 | 0x8000, MoreData = 0x800007D2; // double, без обрізання на 100 %
        readonly IntPtr query;
        readonly Dictionary<string, IntPtr> counters = new Dictionary<string, IntPtr>();
        IntPtr buf = IntPtr.Zero;
        uint cap;

        public Pdh()
        {
            if (Native.PdhOpenQueryW(null, IntPtr.Zero, out query) != 0) query = IntPtr.Zero;
        }

        // англійські назви працюють у Windows будь-якою мовою
        public bool Add(string key, params string[] paths)
        {
            foreach (string p in paths)
            {
                IntPtr c;
                if (query != IntPtr.Zero && Native.PdhAddEnglishCounterW(query, p, IntPtr.Zero, out c) == 0)
                {
                    counters[key] = c;
                    return true;
                }
            }
            Log.Write("Лічильник недоступний: " + paths[0]);
            return false;
        }

        public bool Has(string key) { return counters.ContainsKey(key); }
        public void Collect()
        {
            if (query != IntPtr.Zero) Native.PdhCollectQueryData(query);
        }

        public void Each(string key, bool skipZero, Action<string, double> f)
        {
            IntPtr c;
            if (!counters.TryGetValue(key, out c)) return;
            uint size = cap, n, r = Native.PdhGetFormattedCounterArrayW(c, Fmt, ref size, out n, buf);
            if (r == MoreData)
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                cap = size + size / 4 + 4096;
                buf = Marshal.AllocHGlobal((int)cap);
                size = cap;
                r = Native.PdhGetFormattedCounterArrayW(c, Fmt, ref size, out n, buf);
            }
            if (r != 0) return;
            for (int i = 0; i < n; i++) // запис 24 байти: назва, стан, значення
            {
                int st = Marshal.ReadInt32(buf, i * 24 + 8);
                if (st != 0 && st != 1) continue;
                double v = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf, i * 24 + 16));
                if (skipZero && v == 0) continue;
                f(Marshal.PtrToStringUni(Marshal.ReadIntPtr(buf, i * 24)) ?? "", v);
            }
        }

        public double One(string key, string instance)
        {
            double res = double.NaN;
            Each(key, false, delegate(string n, double v) {
                if (string.Equals(n, instance, StringComparison.OrdinalIgnoreCase)) res = v;
            });
            return res;
        }
    }

    // ───────────────────────── відеокарта ─────────────────────────
    sealed class Gpu
    {
        sealed class Card
        {
            public uint Handle;
            public string Luid, Name;
            public double Memory;
            public bool Own;
        }

        List<Card> cards = new List<Card>();
        Card main;
        IntPtr nv = IntPtr.Zero;
        bool nvTried;

        public string Name { get { return main == null ? "" : main.Name; } }
        public string Luid { get { return main == null ? null : main.Luid; } }
        public bool Own { get { return main != null && main.Own; } }
        public double Memory { get { return main == null ? double.NaN : main.Memory; } }
        public double Temp, Power, PowerPct, Clock, MemClock, Volt, Fan, FanPct;

        static byte[] Ask(uint adapter, uint type, byte[] data)
        {
            IntPtr p = Marshal.AllocHGlobal(data.Length);
            try
            {
                Marshal.Copy(data, 0, p, data.Length);
                var q = new Native.D3DKMT_QUERYADAPTERINFO { Handle = adapter, Type = type, Data = p, Size = (uint)data.Length };
                if (Native.D3DKMTQueryAdapterInfo(ref q) != 0) return null;
                Marshal.Copy(p, data, 0, data.Length);
                return data;
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        public void Find()
        {
            foreach (Card c in cards)
            {
                uint h = c.Handle;
                try { Native.D3DKMTCloseAdapter(ref h); }
                catch (Exception) { }
            }
            cards = new List<Card>();
            main = null;
            var e = new Native.D3DKMT_ENUMADAPTERS2();
            if (Native.D3DKMTEnumAdapters2(ref e) != 0 || e.Count == 0) return;
            int size = Marshal.SizeOf(typeof(Native.D3DKMT_ADAPTERINFO));
            e.List = Marshal.AllocHGlobal(size * (int)e.Count);
            try
            {
                if (Native.D3DKMTEnumAdapters2(ref e) != 0) return;
                for (int i = 0; i < e.Count; i++)
                {
                    var a = (Native.D3DKMT_ADAPTERINFO)Marshal.PtrToStructure(
                        new IntPtr(e.List.ToInt64() + i * size), typeof(Native.D3DKMT_ADAPTERINFO));
                    byte[] kind = Ask(a.Handle, 15, new byte[4]), reg = Ask(a.Handle, 8, new byte[2080]),
                           seg = Ask(a.Handle, 3, new byte[24]);
                    uint flags = kind == null ? 0 : BitConverter.ToUInt32(kind, 0);
                    // програмні та віртуальні екрани пропускаємо
                    if ((flags & 4) != 0 || (flags & 64) != 0 || kind != null && (flags & 1) == 0)
                    {
                        uint h = a.Handle;
                        Native.D3DKMTCloseAdapter(ref h);
                        continue;
                    }
                    string name = reg == null ? "" : Encoding.Unicode.GetString(reg, 0, 520).Split('\0') [0].Trim();
                    cards.Add(new Card { Handle = a.Handle, Name = name, Memory = seg == null ? double.NaN : BitConverter.ToUInt64(seg, 0),
                        Luid = "luid_0x" + a.LuidHigh.ToString("X8") + "_0x" + a.LuidLow.ToString("X8"), Own = (flags & 32) == 0 });
                }
            }
            finally { Marshal.FreeHGlobal(e.List); }
            main = cards.OrderByDescending(c => double.IsNaN(c.Memory) ? 0 : c.Memory).FirstOrDefault();
            if (main != null)
            {
                if (main.Memory < 600e6) main.Own = false; // вбудована графіка ділить пам’ять із системою
                Log.Write("Відеокарта: " + main.Name + ", " + Math.Round(main.Memory / 1073741824.0, 1) + " ГБ");
            }
        }

        void Nvml()
        {
            nvTried = true;
            try
            {
                uint n;
                if (Native.nvmlInit_v2() != 0 || Native.nvmlDeviceGetCount_v2(out n) != 0) return;
                for (uint i = 0; i < n; i++)
                {
                    IntPtr d;
                    if (Native.nvmlDeviceGetHandleByIndex_v2(i, out d) != 0) continue;
                    var s = new StringBuilder(96);
                    Native.nvmlDeviceGetName(d, s, 96);
                    if (nv == IntPtr.Zero || main != null && string.Equals(s.ToString(), main.Name, StringComparison.OrdinalIgnoreCase))
                        nv = d;
                }
            }
            catch (Exception e) { Log.Error("Драйвер NVIDIA", e); }
        }

        public void Read()
        {
            Temp = Power = PowerPct = Clock = MemClock = Volt = Fan = FanPct = double.NaN;
            if (main == null) return;
            byte[] p = Ask(main.Handle, 62, new byte[64]); // ті самі дані, що показує Диспетчер завдань
            if (p != null)
            {
                double t = BitConverter.ToUInt32(p, 56) / 10.0, w = BitConverter.ToUInt32(p, 52) / 10.0, f = BitConverter.ToUInt32(p, 48),
                       m = BitConverter.ToUInt64(p, 8) / 1e6;
                if (t > 1 && t < 130) Temp = t;
                if (w > 0 && w < 300) PowerPct = w;
                if (f > 0 && f < 20000) Fan = f;
                if (m > 0) MemClock = m;
            }
            byte[] node = Ask(main.Handle, 61, new byte[56]);
            if (node != null)
            {
                double c = BitConverter.ToUInt64(node, 8) / 1e6, v = BitConverter.ToUInt32(node, 32) / 1000.0;
                if (c > 0 && c < 10000) Clock = c;
                if (v > .1 && v < 3) Volt = v;
            }
            if (main.Name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (!nvTried) Nvml();
            if (nv == IntPtr.Zero) return;
            uint x;
            if (Native.nvmlDeviceGetTemperature(nv, 0, out x) == 0 && x > 0) Temp = x;
            if (Native.nvmlDeviceGetPowerUsage(nv, out x) == 0 && x > 0) Power = x / 1000.0;
            if (Native.nvmlDeviceGetClockInfo(nv, 0, out x) == 0 && x > 0) Clock = x;
            if (Native.nvmlDeviceGetClockInfo(nv, 2, out x) == 0 && x > 0) MemClock = x;
            if (Native.nvmlDeviceGetFanSpeed(nv, out x) == 0) FanPct = x;
        }
    }

    // ───────────────────────── диски ─────────────────────────
    sealed class Volume
    {
        public string Letter, Model;
        public int Disk = -1;
        public double Total, Free, Temp = double.NaN, Warn = double.NaN, Crit = double.NaN;
    }

    static class Disks
    {
        static byte[] Ask(string path, uint code, byte[] inp, int outSize)
        {
            // доступ 0: достатньо для запитів, права адміністратора не потрібні
            using (SafeFileHandle h = Native.CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return null;
                var o = new byte[outSize];
                int got;
                return Native.DeviceIoControl(h, code, inp, inp == null ? 0 : inp.Length, o, o.Length, out got, IntPtr.Zero) ? o : null;
            }
        }

        static byte[] Property(int disk, uint id, int size)
        {
            var q = new byte[12];
            BitConverter.GetBytes(id).CopyTo(q, 0);
            return Ask(@"\\.\PhysicalDrive" + disk, 0x2D1400, q, size);
        }

        static string Text(byte[] b, int at)
        {
            uint o = BitConverter.ToUInt32(b, at);
            if (o == 0 || o >= b.Length) return "";
            int e = Array.IndexOf(b, (byte)0, (int)o);
            if (e < 0) e = b.Length;
            return Encoding.ASCII.GetString(b, (int)o, e - (int)o).Trim();
        }

        public static List<Volume> Read()
        {
            var list = new List<Volume>();
            var seen = new Dictionary<int, Volume>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady || d.TotalSize < 1e9) continue;
                    var v = new Volume { Letter = d.Name.TrimEnd('\\'), Total = d.TotalSize, Free = d.TotalFreeSpace };
                    byte[] x = Ask(@"\\.\" + v.Letter, 0x560000, null, 256);
                    if (x != null && BitConverter.ToInt32(x, 0) > 0) v.Disk = BitConverter.ToInt32(x, 8);
                    Volume same;
                    if (v.Disk >= 0 && seen.TryGetValue(v.Disk, out same))
                    {
                        v.Model = same.Model;
                        v.Temp = same.Temp;
                        v.Warn = same.Warn;
                        v.Crit = same.Crit;
                    }
                    else if (v.Disk >= 0)
                    {
                        byte[] m = Property(v.Disk, 0, 1024);
                        if (m != null) v.Model = Text(m, 16);
                        byte[] t = Property(v.Disk, 52, 1024); // температура, яку повідомляє сам накопичувач
                        if (t != null && BitConverter.ToUInt16(t, 12) > 0)
                        {
                            short c = BitConverter.ToInt16(t, 26), cr = BitConverter.ToInt16(t, 8), w = BitConverter.ToInt16(t, 10);
                            if (c > 0 && c < 120) v.Temp = c;
                            if (w > 40 && w < 120) v.Warn = w;
                            if (cr > 40 && cr < 130) v.Crit = cr;
                        }
                        seen[v.Disk] = v;
                    }
                    list.Add(v);
                }
                catch (Exception e) { Log.Once("Диск " + d.Name, e); }
            }
            return list;
        }
    }

    // ───────────────────────── збір показників ─────────────────────────
    sealed class Sensors
    {
        readonly Pdh pdh = new Pdh();
        readonly Gpu gpu = new Gpu();
        readonly string cpuName;
        readonly double nominal;
        List<Volume> volumes = new List<Volume>();
        List<NetworkInterface> nics = new List<NetworkInterface>();
        double rx = -1, tx = -1, rx0 = -1, tx0 = -1, clockMax;
        long lastNet;
        int turn;
        readonly Dictionary<string, double[]> range = new Dictionary<string, double[]>();
        readonly Dictionary<string, double> zoneFirst = new Dictionary<string, double>();
        readonly HashSet<string> zoneLive = new HashSet<string>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        List<object> groups;
        List<object> rows;
        string group;
        long[] idle0, busy0;
        readonly Dictionary<int, string> engines = new Dictionary<int, string>();

        public Sensors()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (k != null)
                    {
                        cpuName = (k.GetValue("ProcessorNameString") as string ?? "").Trim();
                        nominal = Convert.ToDouble(k.GetValue("~MHz") ?? 0);
                    }
                }
            }
            catch (Exception e) { Log.Error("Назва процесора", e); }
            Try("Лічильники", Count);
            Try("Пошук відеокарти", gpu.Find);
            // зони, які вже показали себе живими, пам’ятаємо: з наступного запуску температура є від першої секунди
            Try("Термозони", () =>
            {
                if (!File.Exists(ZoneFile)) return;
                foreach (string z in File.ReadAllLines(ZoneFile)) zoneLive.Add(z);
            });
            Try("Лічильники", pdh.Collect); // відносні лічильники потребують двох замірів
        }

        void Count()
        {
            pdh.Add("load", @"\Processor Information(*)\% Processor Utility", @"\Processor Information(*)\% Processor Time",
                @"\Processor(*)\% Processor Time");
            pdh.Add("perf", @"\Processor Information(*)\% Processor Performance");
            pdh.Add("freq", @"\Processor Information(*)\Processor Frequency");
            pdh.Add("zone", @"\Thermal Zone Information(*)\High Precision Temperature");
            pdh.Add("watt", @"\Energy Meter(*)\Power");
            pdh.Add("eng", @"\GPU Engine(*)\Utilization Percentage");
            pdh.Add("vram", @"\GPU Adapter Memory(*)\Dedicated Usage");
            pdh.Add("shared", @"\GPU Adapter Memory(*)\Shared Usage");
            pdh.Add("dr", @"\PhysicalDisk(*)\Disk Read Bytes/sec");
            pdh.Add("dw", @"\PhysicalDisk(*)\Disk Write Bytes/sec");
            pdh.Add("dt", @"\PhysicalDisk(*)\% Idle Time");
        }

        static string ZoneFile { get { return Path.Combine(Paths.Data, "zones.txt"); } }
        // чого комп’ютер не дає, того просто немає: решта датчиків від цього не залежить
        static void Try(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { Log.Once(what, e); }
        }

        // key не залежить від мови: за ним панель пам’ятає найменше й найбільше значення
        void Group(string key, string name)
        {
            group = key;
            rows = new List<object>();
            groups.Add(new Dictionary<string, object> { { "name", name }, { "s", rows } });
        }

        void Row(Word w, double v, string unit, string part = "")
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return;
            string id = group + "/" + w + part + "/" + unit, name = Words.Say(w, "n", part);
            double[] r;
            if (!range.TryGetValue(id, out r)) range[id] = r = new[] { v, v };
            if (v < r[0]) r[0] = v;
            if (v > r[1]) r[1] = v;
            rows.Add(new object[] { id, name, Json.Num(v, 3), unit, Json.Num(r[0], 3), Json.Num(r[1], 3) });
        }

        // лічильник, якому назву дала сама Windows
        void Raw(string name, double v, string unit)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return;
            string id = group + "/" + name + "/" + unit;
            double[] r;
            if (!range.TryGetValue(id, out r)) range[id] = r = new[] { v, v };
            r[0] = Math.Min(r[0], v);
            r[1] = Math.Max(r[1], v);
            rows.Add(new object[] { id, name, Json.Num(v, 3), unit, Json.Num(r[0], 3), Json.Num(r[1], 3) });
        }

        double Peak(string id, double v)
        {
            if (double.IsNaN(v)) return v;
            double[] r;
            if (!range.TryGetValue(id, out r)) range[id] = r = new[] { v, v };
            if (v > r[1]) r[1] = v;
            return r[1];
        }

        public Dictionary<string, object> Read()
        {
            Try("Лічильники", pdh.Collect);
            groups = new List<object>();
            var d = new Dictionary<string, object> { { "t", "data" } };
            Try("Процесор", delegate { d["cpu"] = Cpu(); });
            Try("Відеокарта", delegate { d["gpu"] = Video(); });
            Try("Пам’ять", delegate { d["ram"] = Memory(); });
            Try("Диски", delegate { d["disks"] = Storage(); });
            Try("Мережа", delegate { d["net"] = Net(); });
            Try("Система", delegate { Sys(d); });
            d["all"] = groups;
            turn++;
            return d;
        }

        // запасний шлях, якщо лічильники продуктивності у Windows пошкоджені
        void Direct(SortedDictionary<int, double> cores, ref double total)
        {
            int n = Environment.ProcessorCount, got;
            var b = new byte[n * 48];
            if (Native.NtQuerySystemInformation(8, b, b.Length, out got) != 0) return;
            var idle = new long[n];
            var busy = new long[n];
            double si = 0, sa = 0;
            for (int i = 0; i < n; i++)
            {
                idle[i] = BitConverter.ToInt64(b, i * 48);
                busy[i] = BitConverter.ToInt64(b, i * 48 + 8) + BitConverter.ToInt64(b, i * 48 + 16); // ядро разом із простоєм + програми
                if (idle0 == null) continue;
                double di = idle[i] - idle0[i], da = busy[i] - busy0[i];
                if (da <= 0) continue;
                cores[i] = Math.Max(0, Math.Min(100, 100 - di / da * 100));
                si += di;
                sa += da;
            }
            idle0 = idle;
            busy0 = busy;
            if (sa > 0) total = Math.Max(0, Math.Min(100, 100 - si / sa * 100));
        }

        object Cpu()
        {
            double total = double.NaN;
            var cores = new SortedDictionary<int, double>();
            pdh.Each("load", false, delegate(string n, double v) {
                v = Math.Min(100, Math.Max(0, v));
                if (n == "_Total")
                {
                    total = v;
                    return;
                }
                string[] p = n.Split(',');
                int a, b = 0;
                if (!int.TryParse(p[0], out a) || p.Length > 1 && !int.TryParse(p[1], out b)) return;
                cores[p.Length > 1 ? a * 1000 + b : a] = v;
            });
            if (double.IsNaN(total)) Direct(cores, ref total);
            double perf = pdh.One("perf", "_Total"), freq = pdh.One("freq", "_Total"), mhz = freq * perf / 100;
            if (double.IsNaN(mhz) || mhz < 100)
                mhz = double.NaN;
            else
                clockMax = Math.Max(clockMax, Math.Max(mhz, nominal * 1.2));
            double watt = double.NaN;
            var meters = new SortedDictionary<string, double>();
            pdh.Each("watt", true, delegate(string n, double v) {
                double w = v / 1000;
                if (w <= 0 || w > 2000) return;
                string u = n.ToUpperInvariant();
                if (u.StartsWith("RAPL_") && u.EndsWith("_PKG"))
                    watt = double.IsNaN(watt) ? w : watt + w;
                else if (u == "_TOTAL")
                    return;
                meters[n] = w;
            });
            // термозони плати: беремо лише ті, що справді змінюються
            double temp = double.NaN;
            var zones = new SortedDictionary<string, double>();
            pdh.Each("zone", true, delegate(string n, double v) {
                double c = v / 10 - 273.15;
                if (c < 5 || c > 120) return;
                string s = n.Substring(n.LastIndexOf('.') + 1);
                zones[s] = c;
                double f;
                if (!zoneFirst.TryGetValue(s, out f))
                {
                    zoneFirst[s] = c;
                }
                else if (Math.Abs(c - f) >= 1 && zoneLive.Add(s))
                {
                    Try("Термозони", () =>
                    {
                        Directory.CreateDirectory(Paths.Data);
                        File.WriteAllLines(ZoneFile, zoneLive.ToArray());
                    });
                }
                if (zoneLive.Contains(s) && (double.IsNaN(temp) || c > temp)) temp = c;
            });

            Group("cpu", string.IsNullOrEmpty(cpuName) ? Words.Say(Word.g_cpu) : cpuName);
            Row(Word.n_all_cores, total, "%");
            Row(Word.n_clock, mhz, "MHz");
            Row(Word.n_base, perf, "%");
            Row(Word.n_package, watt, "W");
            foreach (var m in meters)
            {
                string u = m.Key.ToUpperInvariant();
                if (u.EndsWith("_PKG")) continue;
                if (u.EndsWith("_PP0")) Row(Word.n_cores, m.Value, "W");
                else if (u.EndsWith("_PP1")) Row(Word.n_igpu, m.Value, "W");
                else if (u.EndsWith("_DRAM")) Row(Word.n_dram, m.Value, "W");
                else Raw(m.Key.Replace('_', ' '), m.Value, "W");
            }
            foreach (var z in zones) Row(Word.n_zone, z.Value, "C", z.Key);
            int i = 0;
            foreach (double c in cores.Values) Row(Word.n_thread, c, "%", (++i).ToString(CultureInfo.InvariantCulture));
            return new Dictionary<string, object>
            {
                { "name", cpuName },
                { "load", Json.Num(total) },
                { "clock", Json.Num(mhz, 0) },
                { "max", Json.Num(clockMax, 0) },
                { "power", Json.Num(watt) },
                { "temp", Json.Num(temp, 1) },
                { "peak", Json.Num(Peak("cpu", temp), 1) },
                { "lanes", cores.Values.Select(v => Math.Round(v / 100, 3)).ToArray() },
            };
        }

        object Video()
        {
            if (turn % 60 == 0 && turn > 0 && gpu.Luid == null) gpu.Find();
            string luid = gpu.Luid;
            if (luid == null) return null;
            var eng = new SortedDictionary<int, double>();
            var type = engines;
            foreach (int id in type.Keys) eng[id] = 0;
            pdh.Each("eng", turn > 3 && turn % 30 != 0, delegate(string n, double v) {
                if (n.IndexOf(luid, StringComparison.OrdinalIgnoreCase) < 0) return;
                int a = n.IndexOf("_eng_", StringComparison.Ordinal), b = n.IndexOf("_engtype_", StringComparison.Ordinal), id;
                if (a < 0 || b < a || !int.TryParse(n.Substring(a + 5, b - a - 5), out id)) return;
                double s;
                eng.TryGetValue(id, out s);
                eng[id] = s + v;
                type[id] = n.Substring(b + 9);
            });
            foreach (int id in eng.Keys.ToArray()) eng[id] = Math.Min(100, eng[id]);
            double used = double.NaN, shared = double.NaN;
            pdh.Each("vram", false, delegate(string n, double v) {
                if (n.IndexOf(luid, StringComparison.OrdinalIgnoreCase) >= 0) used = v;
            });
            pdh.Each("shared", false, delegate(string n, double v) {
                if (n.IndexOf(luid, StringComparison.OrdinalIgnoreCase) >= 0) shared = v;
            });
            gpu.Read();
            double load = eng.Count == 0 ? double.NaN : eng.Values.Max(); // як у Диспетчері завдань: найзайнятіший рушій

            Group("gpu " + luid, gpu.Name);
            Row(Word.n_load, load, "%");
            Row(Word.n_temp, gpu.Temp, "C");
            Row(Word.n_power, gpu.Power, "W");
            Row(Word.n_power_part, gpu.PowerPct, "%");
            Row(Word.n_gpu_clock, gpu.Clock, "MHz");
            Row(Word.n_mem_clock, gpu.MemClock, "MHz");
            Row(Word.n_gpu_volt, gpu.Volt, "V");
            Row(Word.n_fan, gpu.Fan, "RPM");
            Row(Word.n_fan_part, gpu.FanPct, "%");
            Row(Word.n_vram_used, used, "B");
            Row(Word.n_vram, gpu.Memory, "B");
            Row(Word.n_shared, shared, "B");
            foreach (var e in eng)
                Row(Word.n_engine, e.Value, "%", type[e.Key].Replace('_', ' ') + (type.Values.Count(t => t == type[e.Key]) > 1 ? " " + e.Key : ""));
            return new Dictionary<string, object>
            {
                { "name", gpu.Name },
                { "own", gpu.Own },
                { "load", Json.Num(load) },
                { "temp", Json.Num(gpu.Temp, 1) },
                { "peak", Json.Num(Peak("gpu", gpu.Temp), 1) },
                { "power", Json.Num(gpu.Power) },
                { "powerPct", Json.Num(gpu.PowerPct) },
                { "clock", Json.Num(gpu.Clock, 0) },
                { "volt", Json.Num(gpu.Volt, 3) },
                { "fan", Json.Num(gpu.Fan, 0) },
                { "fanPct", Json.Num(gpu.FanPct, 0) },
                { "used", Json.Num(used, 0) },
                { "total", Json.Num(gpu.Memory, 0) },
                { "lanes", eng.Values.Select(v => Math.Round(v / 100, 3)).Take(24).ToArray() },
            };
        }

        object Memory()
        {
            var m = new Native.MEMORYSTATUSEX();
            m.Length = (uint)Marshal.SizeOf(m);
            if (!Native.GlobalMemoryStatusEx(ref m)) return null;
            double total = m.TotalPhys, used = total - m.AvailPhys;
            Group("ram", Words.Say(Word.g_ram));
            Row(Word.n_used, used, "B");
            Row(Word.n_free, m.AvailPhys, "B");
            Row(Word.n_filled, used / total * 100, "%");
            Row(Word.n_commit, (double)m.TotalPage - m.AvailPage, "B");
            Row(Word.n_commit_max, m.TotalPage, "B");
            return new Dictionary<string, object> { { "used", used }, { "total", total }, { "load", Json.Num(used / total * 100) } };
        }

        object Storage()
        {
            if (turn % 10 == 0) volumes = Disks.Read();
            var rd = new Dictionary<int, double>();
            var wr = new Dictionary<int, double>();
            var idle = new Dictionary<int, double>();
            Action<string, Dictionary<int, double>> take = delegate(string key, Dictionary<int, double> to)
            {
                pdh.Each(key, false, delegate(string n, double v) {
                    int id;
                    if (int.TryParse(n.Split(' ')[0], out id)) to[id] = v;
                });
            };
            take("dr", rd);
            take("dw", wr);
            take("dt", idle);
            var res = new List<object>();
            var shown = new HashSet<int>();
            foreach (Volume v in volumes)
            {
                string title = v.Letter + (string.IsNullOrEmpty(v.Model) ? "" : " " + v.Model);
                double a, used = (v.Total - v.Free) / v.Total * 100;
                Group(title, title);
                Row(Word.n_used, used, "%");
                Row(Word.n_free, v.Free, "B");
                Row(Word.n_size, v.Total, "B");
                double act = double.NaN;
                if (idle.TryGetValue(v.Disk, out a)) act = Math.Max(0, Math.Min(100, 100 - a));
                if (v.Disk < 0 || shown.Add(v.Disk))
                {
                    Row(Word.n_temp, v.Temp, "C");
                    Row(Word.n_warn, v.Warn, "C");
                    Row(Word.n_crit, v.Crit, "C");
                    Row(Word.n_active, act, "%");
                    if (rd.TryGetValue(v.Disk, out a)) Row(Word.n_read, a, "B/s");
                    if (wr.TryGetValue(v.Disk, out a)) Row(Word.n_write, a, "B/s");
                }
                res.Add(new Dictionary<string, object> { { "name", title }, { "used", Json.Num(used) }, { "temp", Json.Num(v.Temp) },
                    { "warn", Json.Num(v.Warn) }, { "crit", Json.Num(v.Crit) }, { "act", Json.Num(act) } });
            }
            return res;
        }

        // мережева карта, через яку є вихід назовні
        static bool Online(NetworkInterface n)
        {
            if (n.OperationalStatus != OperationalStatus.Up) return false;
            if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                return false;
            try { return n.GetIPProperties().GatewayAddresses.Count > 0; }
            catch (Exception) { return false; }
        }

        object Net()
        {
            if (turn % 15 == 0) nics = NetworkInterface.GetAllNetworkInterfaces().Where(Online).ToList();
            if (nics.Count == 0) return null;
            double r = 0, t = 0, speed = 0;
            long now = clock.ElapsedMilliseconds;
            foreach (NetworkInterface n in nics)
            {
                IPv4InterfaceStatistics s = n.GetIPv4Statistics();
                r += s.BytesReceived;
                t += s.BytesSent;
                speed = Math.Max(speed, n.Speed);
            }
            double sec = Math.Max(.2, (now - lastNet) / 1000.0), down = double.NaN, up = double.NaN;
            if (rx >= 0 && r >= rx && t >= tx)
            {
                down = (r - rx) / sec;
                up = (t - tx) / sec;
            }
            rx = r;
            tx = t;
            lastNet = now;
            if (rx0 < 0 || r < rx0)
            {
                rx0 = r;
                tx0 = t;
            }
            Group("net", Words.Say(Word.g_net, "name", nics[0].Name));
            Row(Word.n_down, down, "B/s");
            Row(Word.n_up, up, "B/s");
            Row(Word.n_downed, r - rx0, "B");
            Row(Word.n_uped, t - tx0, "B");
            Row(Word.n_link, speed / 1e6, "Mb");
            return new Dictionary<string, object> { { "d", Json.Num(down, 0) }, { "u", Json.Num(up, 0) } };
        }

        void Sys(Dictionary<string, object> d)
        {
            Native.PERFORMANCE_INFORMATION p;
            bool okInfo = Native.GetPerformanceInfo(out p, (uint)Marshal.SizeOf(typeof(Native.PERFORMANCE_INFORMATION)));
            Group("sys", Words.Say(Word.g_sys));
            Row(Word.n_uptime, Native.GetTickCount64() / 1000.0, "s");
            if (okInfo)
            {
                Row(Word.n_procs, p.Processes, "n");
                Row(Word.n_threads, p.Threads, "n");
                Row(Word.n_handles, p.Handles, "n");
                d["proc"] = p.Processes;
                d["threads"] = p.Threads;
            }
            PowerStatus b = SystemInformation.PowerStatus;
            if ((b.BatteryChargeStatus & (BatteryChargeStatus.NoSystemBattery | BatteryChargeStatus.Unknown)) == 0
                && b.BatteryLifePercent <= 1)
            {
                Row(Word.n_battery, b.BatteryLifePercent * 100, "%");
                d["bat"] = Json.Num(b.BatteryLifePercent * 100, 0);
            }
        }
    }

    // ───────────────────────── шар під значками робочого столу ─────────────────────────
    static class Desktop
    {
        const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        const uint NoSize = 1, NoMove = 2, NoZ = 4, NoActivate = 16, ShowW = 64;
        const long WS_CHILD = 0x40000000, WS_POPUP = 0x80000000, EX_LAYERED = 0x80000, EX_NOREDIRECT = 0x200000;

        static string ClassOf(IntPtr h)
        {
            var s = new StringBuilder(64);
            Native.GetClassNameW(h, s, 64);
            return s.ToString();
        }

        static bool Raised(IntPtr progman) { return (Native.GetWindowLongPtr(progman, GWL_EXSTYLE).ToInt64() & EX_NOREDIRECT) != 0; }

        // Повертає вікно, до якого прикріплено панель, або нуль, якщо шар знайти не вдалося
        public static IntPtr Attach(IntPtr hwnd, Rectangle screen)
        {
            IntPtr progman = Native.FindWindowW("Progman", null), view = IntPtr.Zero, worker = IntPtr.Zero, res;
            if (progman == IntPtr.Zero) return IntPtr.Zero;
            // просимо Провідник відокремити шар шпалер від значків
            Native.SendMessageTimeoutW(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out res);
            bool raised = Raised(progman);
            if (raised) // Windows 11 24H2 і новіші: усе лежить усередині Progman
            {
                view = Native.FindWindowExW(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
                worker = Native.FindWindowExW(progman, IntPtr.Zero, "WorkerW", null);
            }
            else // старіші версії: потрібне вікно WorkerW одразу за тим, що тримає значки
            {
                for (int i = 0; i < 2 && worker == IntPtr.Zero; i++)
                {
                    if (i == 1) Native.SendMessageTimeoutW(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out res);
                    Native.EnumWindows(delegate(IntPtr h, IntPtr p) {
                        IntPtr v = Native.FindWindowExW(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                        if (v != IntPtr.Zero)
                        {
                            view = v;
                            worker = Native.FindWindowExW(IntPtr.Zero, h, "WorkerW", null);
                        }
                        return true;
                    }, IntPtr.Zero);
                }
                // деякі збірки Windows 11 тримають його всередині Progman
                if (worker == IntPtr.Zero) worker = Native.FindWindowExW(progman, IntPtr.Zero, "WorkerW", null);
            }
            IntPtr parent = raised && view != IntPtr.Zero ? progman : worker;
            if (parent == IntPtr.Zero) return IntPtr.Zero;

            long st = Native.GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            Native.SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr((st & ~WS_POPUP) | WS_CHILD));
            if (raised)
            {
                long ex = Native.GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                Native.SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | EX_LAYERED));
                Native.SetLayeredWindowAttributes(hwnd, 0, 255, 2);
            }
            Native.SetParent(hwnd, parent);
            if (Native.GetAncestor(hwnd, 1) != parent)
            {
                Native.SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(st));
                return IntPtr.Zero;
            }
            Place(hwnd, parent, raised ? view : IntPtr.Zero, screen);
            if (raised && worker != IntPtr.Zero) Native.SetWindowPos(worker, new IntPtr(1), 0, 0, 0, 0, NoSize | NoMove | NoActivate);
            return parent;
        }

        static void Place(IntPtr hwnd, IntPtr parent, IntPtr under, Rectangle s)
        {
            var r = new Native.RECT { L = s.Left, T = s.Top, R = s.Right, B = s.Bottom };
            Native.MapWindowPoints(IntPtr.Zero, parent, ref r, 2);
            Native.SetWindowPos(hwnd, under, r.L, r.T, r.R - r.L, r.B - r.T, NoActivate | ShowW | (under == IntPtr.Zero ? NoZ : 0));
        }

        // запасний варіант: звичайне вікно, найнижче з усіх
        public static void Bottom(IntPtr hwnd, Rectangle s)
        {
            Native.SetWindowPos(hwnd, new IntPtr(1), s.Left, s.Top, s.Width, s.Height, NoActivate | ShowW);
        }

        public static bool Holds(IntPtr hwnd, IntPtr parent)
        {
            return Native.IsWindow(hwnd) && (parent == IntPtr.Zero || Native.IsWindow(parent) && Native.GetAncestor(hwnd, 1) == parent);
        }

        // після зміни фону Провідник створює шар шпалер заново, і той може стати над панеллю
        public static bool Ordered(IntPtr hwnd) { return !Meets(hwnd, 3, "WorkerW") && !Meets(hwnd, 2, "SHELLDLL_DefView"); }
        static bool Meets(IntPtr h, uint dir, string cls)
        {
            for (int i = 0; i < 64 && (h = Native.GetWindow(h, dir)) != IntPtr.Zero; i++)
                if (ClassOf(h) == cls) return true;
            return false;
        }

        // повертає звичайний фон на місце панелі; у нових Windows 11 він і так лежить під нею
        public static void Refresh()
        {
            IntPtr p = Native.FindWindowW("Progman", null);
            if (p == IntPtr.Zero || !Raised(p)) Native.SystemParametersInfoW(0x14, 0, null, 1);
        }

        // гра чи розгорнуте вікно повністю закриває екран із панеллю
        public static bool Covered(Rectangle screen)
        {
            IntPtr h = Native.GetForegroundWindow();
            if (h == IntPtr.Zero) return false;
            string c = ClassOf(h);
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "XamlExplorerHostIslandWindow") return false;
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) return false;
            if (Native.IsZoomed(h)) return screen.Contains((r.L + r.R) / 2, (r.T + r.B) / 2);
            return r.L <= screen.Left && r.T <= screen.Top && r.R >= screen.Right && r.B >= screen.Bottom;
        }
    }

    // ───────────────────────── рушій сторінок ─────────────────────────
    /// <summary>
    /// Один на обидва вікна: панель і налаштування живуть у тому самому браузері. Браузер тримає свою теку, доки не закриється,
    /// а закривається він пізніше за програму. Тому тек кілька: зайняту чи пошкоджену минаємо, зайві згодом прибираємо.
    /// </summary>
    static class Engine
    {
        const int Folders = 4;
        static int at = -1; // котра з тек наша

        static string Folder(int n) { return Path.Combine(Paths.Data, n == 0 ? "engine" : "engine-" + (n + 1)); }

        // цей файл тримає браузер, який ще працює
        static bool Held(string folder)
        {
            string file = Path.Combine(folder, "EBWebView", "lockfile");
            try
            {
                if (!File.Exists(file)) return false;
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false;
            }
            catch (FileNotFoundException) { return false; } // закрився саме зараз
            catch (Exception) { return true; }
        }

        /// <summary>Переходить у наступну вільну теку. Так починаємо, і так само — коли з попередньою не вийшло.</summary>
        public static void Next()
        {
            for (int i = 0; i < Folders; i++)
            {
                at = (at + 1) % Folders;
                if (!Held(Folder(at))) return;
            }
        }

        /// <summary>Чекає не довше, ніж сказано: рушій, який мовчить, інакше зупинив би всю програму.</summary>
        public static async Task Answer(Task work, int seconds)
        {
            bool came = await Task.WhenAny(work, Task.Delay(seconds * 1000)) == work;
            await Ui.Home;
            if (!came)
            {
                Task late = work.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); // запізніла помилка вже нічого не змінить
                throw new TimeoutException(Words.Say(Word.no_engine));
            }
            await work;
        }

        /// <summary>Прибирає теки, які не знадобилися, і ту, якою користувалися попередні версії.</summary>
        public static void Tidy()
        {
            int mine = at;
            var t = new Thread(() =>
            {
                foreach (string f in Enumerable.Range(0, Folders).Where(n => n != mine).Select(Folder).Concat(new[] { Path.Combine(Paths.Data, "webview") }))
                {
                    if (Directory.Exists(f) && !Held(f)) Safe.Quietly(() => Directory.Delete(f, true));
                }
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.Lowest;
            t.Start();
        }

        /// <summary>Перед видаленням програми: прибирає все. Щойно закритий браузер ще якусь мить тримає свої файли.</summary>
        public static void Clear()
        {
            string[] all = Enumerable.Range(0, Folders).Select(Folder).Concat(new[] { Path.Combine(Paths.Data, "webview") }).ToArray();
            for (int i = 0; i < 20 && all.Any(Held); i++) Thread.Sleep(150);
            foreach (string f in all) Setup.Wipe(f);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Task<CoreWebView2Environment> Get()
        {
            if (at < 0) Next();
            Directory.CreateDirectory(Paths.Logo);
            // вікно панелі лежить під усіма іншими: без цих параметрів браузер вважав би його невидимим і зупинив би
            const string Flags = "--disable-features=CalculateNativeWinOcclusion,HardwareMediaKeyHandling --disable-backgrounding-occluded-windows";
            var options = new CoreWebView2EnvironmentOptions(Flags, null, null, false, null);
            return CoreWebView2Environment.CreateAsync(null, Folder(at), options);
        }

        /// <summary>Сторінка — це вікно програми, а не браузер: нічого зайвого, і нікуди, крім власних файлів, вона не ходить.</summary>
        public static void Plain(CoreWebView2 c)
        {
            Safe.Try("Параметри рушія", () =>
            {
                CoreWebView2Settings s = c.Settings;
                s.AreDefaultContextMenusEnabled = false;
                s.AreDevToolsEnabled = false;
                s.IsZoomControlEnabled = false;
                s.IsStatusBarEnabled = false;
                s.AreBrowserAcceleratorKeysEnabled = false; // старий рушій цього ще не вміє
            });
            c.SetVirtualHostNameToFolderMapping("panel.example", Paths.Web, CoreWebView2HostResourceAccessKind.Allow);
            c.SetVirtualHostNameToFolderMapping("logo.example", Paths.Logo, CoreWebView2HostResourceAccessKind.Allow);
            c.NewWindowRequested += delegate(object o, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
            c.NavigationStarting += delegate(object o, CoreWebView2NavigationStartingEventArgs e)
            {
                if (!e.Uri.StartsWith("https://panel.example/", StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
            };
        }
    }

    // ───────────────────────── вікно панелі ─────────────────────────
    sealed class PanelForm : Form
    {
        readonly WebView2 web = new WebView2();
        IntPtr parent;
        bool bottom, ready, docked;
        public bool Fallback { get { return bottom; } }
        public bool Docked { get { return docked; } }
        public bool Ready { get { return ready; } }
        public event Action PageReady, PageDrawn;
        Action<byte[]> fonTo;
        MemoryStream fonIn;
        System.Windows.Forms.Timer fonWait;
        public Rectangle Area;

        public PanelForm(Rectangle area)
        {
            Area = area;
            Text = "COCKPIT";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(2, 4, 10);
            Bounds = new Rectangle(-32000, -32000, area.Width, area.Height);
            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = BackColor;
            Controls.Add(web);
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80 | 0x08000000;
                return p;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x46 && bottom) // WM_WINDOWPOSCHANGING: лишаємося найнижчим вікном
            {
                var p = (Native.WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(Native.WINDOWPOS));
                p.after = new IntPtr(1);
                Marshal.StructureToPtr(p, m.LParam, false);
            }
            base.WndProc(ref m);
        }

        public void Dock2Desktop()
        {
            bool was = bottom;
            parent = IntPtr.Zero;
            Safe.Try("Місце під значками", () => parent = Desktop.Attach(Handle, Area));
            bottom = parent == IntPtr.Zero;
            if (bottom) Desktop.Bottom(Handle, Area);
            if (!docked || was != bottom)
                Log.Write(bottom ? "Шар під значками не знайдено, панель працює найнижчим вікном" : "Панель прикріплено під значки");
            docked = true;
        }

        public void MoveTo(Rectangle area)
        {
            Area = area;
            if (docked)
                Dock2Desktop();
            else
                Bounds = new Rectangle(-32000, -32000, area.Width, area.Height);
        }

        public bool InPlace
        {
            get
            {
                Native.RECT r;
                return Native.GetWindowRect(Handle, out r) && r.L == Area.Left && r.T == Area.Top && r.R == Area.Right
                    && r.B == Area.Bottom;
            }
        }

        public bool Ordered { get { return Desktop.Ordered(Handle); } }
        public bool Alive { get { return IsHandleCreated && !IsDisposed && Desktop.Holds(Handle, parent); } }

        /// <summary>Заводить рушій сторінки; на кожен крок він має стільки секунд.</summary>
        public async Task Start(int seconds)
        {
            Task<CoreWebView2Environment> engine = Engine.Get();
            await Engine.Answer(engine, seconds);
            await Engine.Answer(web.EnsureCoreWebView2Async(engine.Result), seconds);
            CoreWebView2 c = web.CoreWebView2;
            Engine.Plain(c);
            c.WebMessageReceived += delegate(object o, CoreWebView2WebMessageReceivedEventArgs e)
            {
                string m = e.TryGetWebMessageAsString();
                if (m.StartsWith("fon ", StringComparison.Ordinal))
                {
                    FonPart(m); // картинка для звичайного фону
                }
                else if (m == "ready") // сторінка завантажилася
                {
                    ready = true;
                    if (PageReady != null) PageReady();
                }
                else if (m == "drawn" && PageDrawn != null) // порожню панель намальовано
                {
                    PageDrawn();
                }
            };
            c.ProcessFailed += delegate(object o, CoreWebView2ProcessFailedEventArgs e)
            {
                Log.Write("Рушій сторінки зупинився: " + e.ProcessFailedKind);
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.UtilityProcessExited) return; // допоміжна частина заводиться знову сама
                ready = false;
                if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                {
                    BeginInvoke((Action)Dispose); // нове вікно відкриє сторож
                    return;
                }
                try { c.Reload(); }
                catch (Exception) { BeginInvoke((Action)Dispose); }
            };
            c.Navigate("https://panel.example/index.html?v=" + Paths.Stamp());
        }

        /// <summary>Просить у сторінки порожні прилади як PNG. Нуль у відповіді: картинки не буде.</summary>
        public void AskFon(Action<byte[]> to)
        {
            fonTo = to;
            fonIn = new MemoryStream();
            fonWait = new System.Windows.Forms.Timer { Interval = 15000 };
            fonWait.Tick += delegate
            {
                Log.Write("Фон: сторінка не відповіла");
                FonDone(null);
            };
            fonWait.Start();
            Send("{\"t\":\"fon\"}");
        }

        void FonPart(string m) // «fon <номер> <скільки всього> <base64>»
        {
            if (fonTo == null) return;
            try
            {
                string[] a = m.Split(new[] { ' ' }, 4);
                int i = int.Parse(a[1], CultureInfo.InvariantCulture), n = int.Parse(a[2], CultureInfo.InvariantCulture);
                if (n == 0)
                {
                    FonDone(null);
                    return;
                }
                byte[] b = Convert.FromBase64String(a[3]);
                fonIn.Write(b, 0, b.Length);
                if (i == n - 1) FonDone(fonIn.ToArray());
            }
            catch (Exception e)
            {
                Log.Error("Фон зі сторінки", e);
                FonDone(null);
            }
        }

        void FonDone(byte[] png)
        {
            Action<byte[]> to = fonTo;
            fonTo = null;
            fonIn = null;
            if (fonWait != null)
            {
                fonWait.Dispose();
                fonWait = null;
            }
            if (to != null) to(png);
        }

        public void Send(string json)
        {
            if (ready && !IsDisposed && web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(json);
        }
    }

    // ───────────────────────── програма ─────────────────────────
    sealed class App : ApplicationContext, Window.IOwner
    {
        sealed class Ear : NativeWindow // приховане вікно для системних повідомлень
        {
            readonly Action<uint> heard;
            public Ear(Action<uint> f)
            {
                heard = f;
                CreateHandle(new CreateParams { Caption = "PanelPK" });
            }
            protected override void WndProc(ref Message m)
            {
                heard((uint)m.Msg);
                base.WndProc(ref m);
            }
        }

        static readonly uint TaskbarMsg = Native.RegisterWindowMessageW("TaskbarCreated");

        readonly Settings s = Settings.Load();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Ear ear; // ear має жити, доки живе програма
        readonly System.Windows.Forms.Timer watch = new System.Windows.Forms.Timer { Interval = 1000 };
        PanelForm panel;
        Window dialog;
        volatile bool paused, closing, locked;
        volatile string last;
        bool building;
        PanelForm painting;
        int failures, rest, shifts, ticks, waits;
        Stopwatch born = Stopwatch.StartNew();
        // Скільки секунд рушій має на відповідь. Щоразу більше: комп’ютер може бути просто зайнятий, надто щойно після ввімкнення.
        static readonly int[] Patience = { 35, 45, 60, 90 };

        public App()
        {
            ear = new Ear(delegate(uint m) {
                if (m == Signal.Show)
                    OpenSettings();
                else if (m == Signal.Quit)
                    Quit();
                else if (m == TaskbarMsg && panel != null && !building && !panel.Alive)
                    Rebuild();
            });
            try { tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { tray.Icon = SystemIcons.Application; }
            tray.Text = "COCKPIT";
            tray.ContextMenu = Menu();
            tray.Visible = true;
            tray.DoubleClick += delegate { OpenSettings(); };
            SystemEvents.DisplaySettingsChanged += OnDisplay;
            SystemEvents.SessionSwitch += OnSession;
            if (Autostart.On) Autostart.On = true; // оновлює шлях, якщо папку перенесли
            watch.Tick += delegate { Watch(); };
            watch.Start();
            new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "sensors" }.Start();
            // вікна відкриваємо, коли потік уже слухає повідомлення: до того часу ні закритися, ні відповісти він не може
            Ui.Post("Запуск", () =>
            {
                Build();
                if (!s.fresh) return;
                s.Save();
                OpenSettings();
            });
        }

        // звичайне меню Windows, таке саме, як у SYNQ
        ContextMenu Menu()
        {
            var m = new ContextMenu { RightToLeft = Words.Mirrored ? RightToLeft.Yes : RightToLeft.No };
            m.MenuItems.Add(new MenuItem(Words.Say(Word.settings), delegate { OpenSettings(); }) { DefaultItem = true });
            var auto = m.MenuItems.Add(Words.Say(Word.autostart), delegate { Autostart.On = !Autostart.On; });
            var speech = m.MenuItems.Add(Words.Say(Word.language));
            for (int i = 0; i < Words.Names.Length; i++)
            {
                int n = i;
                speech.MenuItems.Add(new MenuItem(Words.Names[i], delegate
                {
                    Words.Language = n;
                    LanguageChanged();
                }) { RadioCheck = true, Checked = i == Words.Language });
            }
            m.MenuItems.Add("-");
            m.MenuItems.Add(Words.Say(Word.about), delegate { OpenSettings(true); });
            m.MenuItems.Add(Words.Say(Word.quit), delegate { Quit(); });
            m.Popup += delegate { auto.Checked = Autostart.On; };
            return m;
        }

        // ── що просить вікно налаштувань ──
        public Settings Options { get { return s; } }
        public void Leave() { Quit(); }
        public void Changed() { SettingsChanged(); }
        void Window.IOwner.WallToggled() { WallToggled(); }
        public void LanguageChanged()
        {
            ContextMenu old = tray.ContextMenu;
            tray.ContextMenu = Menu();
            if (old != null) Soon(1000, old.Dispose);
            SendSettings();
            if (dialog != null && !dialog.IsDisposed) dialog.Tell();
        }

        Rectangle Area { get { return Screen.AllScreens[Settings.MonitorIndex(s)].Bounds; } }

        async void Build()
        {
            if (building || closing) return;
            building = true;
            string why = null;
            try
            {
                var p = panel = new PanelForm(Area);
                waits = 0;
                p.PageReady += delegate
                {
                    SendSettings();
                    string j = last;
                    if (j != null) p.Send(j);
                };
                // Вікно чекає за межами екрана, доки сторінка намалює порожню панель: на робочому столі воно з’являється вже готовим.
                // Якщо треба оновити звичайний фон, то спершу він, а потім панель, інакше Провідник переставляв би свої шари вже над нею.
                p.PageDrawn += delegate
                {
                    if (p.Docked)
                    {
                        Reveal(p);
                        if (dialog == null || dialog.IsDisposed) Paint();
                    }
                    else if (painting != p && !Paint())
                    {
                        Reveal(p);
                    }
                };
                p.Show();
                await p.Start(Patience[Math.Min(failures, Patience.Length - 1)]);
            }
            catch (WebView2RuntimeNotFoundException e) // чекати нічого: рушія на цьому комп’ютері немає
            {
                Log.Error("WebView2", e);
                Tell(Words.Say(Word.no_webview));
                Quit();
            }
            catch (TimeoutException e)
            {
                Log.Error("Запуск панелі", e);
                why = e.Message;
            }
            catch (Exception e)
            {
                Log.Error("Запуск панелі", e);
                why = (e is COMException ? "Microsoft Edge WebView2: " : "") + e.Message.Trim() + " (0x" + e.HResult.ToString("X8") + ")";
            }
            finally { building = false; }
            if (why != null) Fail(why);
        }

        // Спроба не вдалася. Далі ще кілька, щоразу з новим рушієм; потім кажемо людині, що сталося, а самі пробуємо раз на хвилину.
        void Fail(string why)
        {
            if (closing) return;
            Engine.Next();
            Rebuild();
            if (++failures < Patience.Length) return;
            rest = 60;
            if (failures == Patience.Length) Tell(Words.Say(Word.no_start, "text", why) + "\n" + Path.Combine(Paths.Data, "panel.log"), why);
        }

        // якщо на панель чекає інсталятор, то скаже він: два вікна про одне й те саме ні до чого
        void Tell(string text, string brief = null)
        {
            Trouble.Say((brief ?? text).Split('\n')[0]);
            if (Signal.Awaited) return;
            watch.Stop();
            MessageBox.Show(text, "COCKPIT", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1,
                Words.Mirrored ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0);
            if (!closing) watch.Start();
        }

        // вікно стає під значки, сторінка засвічує цифри; інсталятор, якщо він чекає, дізнається, що все на місці
        void Reveal(PanelForm p)
        {
            if (closing || p != panel || p.IsDisposed) return;
            bool first = !p.Docked;
            if (first) p.Dock2Desktop();
            p.Send("{\"t\":\"show\"}");
            if (!first) return;
            Signal.Ring();
            Trouble.Clear();
            failures = 0;
            if (born != null) Log.Write("Панель на місці за " + (born.ElapsedMilliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " с");
            born = null;
            Soon(60000, Engine.Tidy);
        }

        // ── звичайний фон Windows ──
        /// <summary>Оновлює фон, якщо він увімкнений і застарів. Повертає «ні», коли робити нічого.</summary>
        bool Paint()
        {
            PanelForm p = panel;
            if (painting != null || closing || !s.wall || p == null || p.IsDisposed || !p.Ready) return false;
            painting = p;
            Rectangle area = p.Area;
            string key = Fon.Key(s, area);
            Fon.Need need = Fon.Need.Nothing;
            Aside(() => need = Fon.Check(key), () =>
            {
                if (need == Fon.Need.Foreign)
                {
                    s.wall = false;
                    s.Save();
                    Log.Write("Фон змінено у Windows, панель його більше не чіпає");
                }
                if (need == Fon.Need.Picture && p == panel && !p.IsDisposed) p.AskFon(png => Hang(p, png, key, area));
                else Painted(p);
            });
            return true;
        }

        // картинка від сторінки готова: віддаємо її Windows
        void Hang(PanelForm p, byte[] png, string key, Rectangle area)
        {
            if (!s.wall)
            {
                Painted(p); // поки сторінка малювала, фон вимкнули
                return;
            }
            bool docked = p.Docked;
            Aside(() =>
            {
                if (Fon.Put(png, key, area) && !docked) Thread.Sleep(1200); // новий фон проступає близько секунди
                if (!s.wall) Fon.Undo();
            }, () =>
            {
                Painted(p);
                bool stale = s.wall && key != Fon.Key(s, area); // за цей час змінили колір або вигляд
                if (stale && (dialog == null || dialog.IsDisposed)) Paint();
            });
        }

        void Painted(PanelForm p)
        {
            painting = null;
            Reveal(p);
        }

        // робота з Провідником іде окремим потоком: вікно панелі не має його чекати
        static void Aside(Action work, Action then)
        {
            var t = new Thread(() =>
            {
                Safe.Try("Фон", work);
                Ui.Post("Фон", then);
            });
            t.IsBackground = true;
            t.Name = "fon";
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        void Rebuild()
        {
            PanelForm p = panel;
            panel = null;
            try { if (p != null && !p.IsDisposed) p.Dispose(); }
            catch (Exception e) { Log.Error("Закриття вікна", e); }
        }

        void Watch()
        {
            if (closing || building) return;
            if (panel == null || !panel.Alive) // Провідник перезапустився або вікно зникло
            {
                Rebuild();
                if (rest > 0) rest--;
                else Build();
                return;
            }
            if (!panel.Docked)
            {
                waits++;
                if (!panel.Ready && waits >= 25) // порожнє вікно на робочому столі нікому не потрібне: починаємо спочатку
                {
                    Log.Write("Сторінка не відповіла");
                    Fail(Words.Say(Word.no_page));
                }
                else if (panel.Ready && waits >= 15 && painting == null || waits >= 40) Reveal(panel); // сторінка є, тільки малює довго
                return;
            }
            // Провідник міг запуститися пізніше за нас або переставити свої шари
            if (panel.Fallback ? ++ticks % 4 == 0 : !panel.Ordered || !panel.InPlace && ++shifts < 20) panel.Dock2Desktop();
            bool p = locked || Desktop.Covered(panel.Area);
            if (p != paused)
            {
                paused = p;
                panel.Send(Json.Write(new Dictionary<string, object> { { "t", "pause" }, { "v", p } }));
            }
        }

        void Work()
        {
            Sensors q;
            try { q = new Sensors(); }
            catch (Exception e)
            {
                Log.Error("Датчики", e);
                return;
            }
            var t = Stopwatch.StartNew();
            long next = 1000;
            while (!closing)
            {
                long wait = next - t.ElapsedMilliseconds;
                if (wait > 0)
                    Thread.Sleep((int)Math.Min(wait, 1000));
                else if (wait < -5000)
                    next = t.ElapsedMilliseconds;
                if (t.ElapsedMilliseconds < next) continue;
                next += 1000;
                if (paused) continue;
                try
                {
                    string j = last = Json.Write(q.Read());
                    PanelForm p = panel;
                    if (p == null || !p.IsHandleCreated || p.IsDisposed) continue;
                    p.BeginInvoke((Action)(() => Safe.Try("Передавання", () => p.Send(j))));
                }
                catch (Exception e) { Log.Error("Замір", e); }
            }
        }

        void SendSettings()
        {
            Dictionary<string, object> v = s.Values();
            v["t"] = "cfg";
            v["lang"] = Words.Tag;
            string file = Path.Combine(Paths.Logo, s.logo);
            v["logo"] = s.logo == "" || !File.Exists(file)
                ? ""
                : "https://logo.example/" + Uri.EscapeDataString(s.logo) + "?v=" + File.GetLastWriteTimeUtc(file).Ticks;
            if (panel != null) panel.Send(Json.Write(v));
        }

        void OpenSettings(bool about = false)
        {
            if (dialog != null && !dialog.IsDisposed)
            {
                if (dialog.WindowState == FormWindowState.Minimized) dialog.WindowState = FormWindowState.Normal;
                dialog.Activate();
                if (about) dialog.About();
                return;
            }
            dialog = new Window(this, about);
            dialog.FormClosed += delegate { Soon(1500, () => Paint()); }; // кольори й масштаб уже остаточні
            dialog.Open();
        }

        void SettingsChanged()
        {
            SendSettings();
            if (panel != null && !building && panel.Area != Area) panel.MoveTo(Area);
        }

        void WallToggled()
        {
            if (s.wall) Aside(Fon.Renew, () => Paint());
            else Aside(Fon.Undo, () => { });
        }

        void OnDisplay(object o, EventArgs e)
        {
            // після зміни екрана Провідник ще якусь мить переставляє свої вікна
            Soon(1200, () =>
            {
                if (panel != null && !building && panel.Alive) panel.MoveTo(Area);
                Soon(3000, () => Paint());
            });
        }

        static void Soon(int ms, Action f)
        {
            var t = new System.Windows.Forms.Timer { Interval = ms };
            t.Tick += delegate
            {
                t.Dispose();
                f();
            };
            t.Start();
        }

        void OnSession(object o, SessionSwitchEventArgs e)
        {
            locked = e.Reason == SessionSwitchReason.SessionLock || locked && e.Reason != SessionSwitchReason.SessionUnlock;
        }

        void Quit()
        {
            if (closing) return;
            closing = true;
            watch.Stop();
            tray.Visible = false;
            if (dialog != null && !dialog.IsDisposed) dialog.Close();
            SystemEvents.DisplaySettingsChanged -= OnDisplay;
            SystemEvents.SessionSwitch -= OnSession;
            bool attached = panel != null && !panel.Fallback;
            Rebuild();
            if (attached) Desktop.Refresh();
            ExitThread();
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e)
            {
                Log.Write("Збій: " + e.ExceptionObject);
                var what = e.ExceptionObject as Exception;
                Trouble.Say(what == null ? "" + e.ExceptionObject : what.GetType().Name + ": " + what.Message);
            };
            if (args.Length > 0 && args[0] == "--test")
            {
                return Test(args.Length > 1 ? args[1] : "test.json", args.Length > 2 ? int.Parse(args[2]) : 3);
            }

            // про це просить інсталятор
            switch (args.Length > 0 ? args[0] : "")
            {
                case "--quit": return Setup.Stop();
                case "--settle": return Setup.Settle(args.Contains("update"));
                case "--leave": return Setup.Leave(args.Contains("forget"));
            }
            return Panel();
        }

        [MethodImpl(MethodImplOptions.NoInlining)] // бібліотеки WebView2 потрібні лише тут
        static int Panel()
        {
            bool first;
            using (var one = new Mutex(true, "PanelPK-5f0c2f1e", out first))
            {
                // під час оновлення попередня панель може ще закриватися: чекаємо, доки вона піде
                if (!first && Signal.Awaited)
                {
                    try { first = one.WaitOne(10000); }
                    catch (AbandonedMutexException) { first = true; }
                }
                if (!first) // уже працює: відкриваємо налаштування
                {
                    Signal.Say(Signal.Show);
                    return 0;
                }
                Trouble.Clear();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); // помилка у вікні не закриває панель
                Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Log.Error("Вікно", e.Exception); };
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Ui.Begin();
                Log.Write("Запуск " + Setup.Version + ", Windows " + Environment.OSVersion.Version + ", екран "
                    + Screen.PrimaryScreen.Bounds.Size);
                Application.Run(new App());
            }
            return 0;
        }

        // самоперевірка: записує кілька замірів у файл
        static int Test(string file, int n)
        {
            var q = new Sensors();
            var b = new StringBuilder();
            var w = new Stopwatch();
            for (int i = 0; i < n; i++)
            {
                Thread.Sleep(1000);
                w.Start();
                b.AppendLine(Json.Write(q.Read()));
                w.Stop();
            }
            File.WriteAllText(file, b.ToString(), new UTF8Encoding(false));
            Log.Write("Самоперевірка: " + n + " замірів, у середньому " + w.ElapsedMilliseconds / n + " мс");
            return 0;
        }
    }
}
