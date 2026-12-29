// Вікно налаштувань і «Про програму».
//
// Усе, що в ньому видно, — сторінка web/settings, складена з тих самих частин, що й вікна решти програм Gamer Centre
// (її код у теці ui). Тут лише рамка без заголовка, вибір файлу і розмова зі сторінкою.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Cockpit
{
    sealed class Window : Form
    {
        const int W = 560, H = 720; // розмір для масштабу 100 %

        /// <summary>Що вікно може попросити в програми.</summary>
        public interface IOwner
        {
            Settings Options { get; }
            void Changed();
            void WallToggled();
            void LanguageChanged();
            void Leave();
        }

        readonly IOwner owner;
        readonly WebView2 web = new WebView2();
        readonly Timer save = new Timer { Interval = 150 };
        bool ready, about;

        public Window(IOwner owner, bool about)
        {
            this.owner = owner;
            this.about = about;
            Text = "COCKPIT";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(7, 15, 43);
            web.Dock = DockStyle.Fill;
            web.DefaultBackgroundColor = BackColor;
            Controls.Add(web);
            save.Tick += delegate
            {
                save.Stop();
                Apply();
            };
        }

        // ── рамка ──

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // тінь лишається від Windows, кути прямі, а край кобальтовий, як у решти програм
            var m = new Native.MARGINS { Bottom = 1 };
            Safe.Quietly(() => Native.DwmExtendFrameIntoClientArea(Handle, ref m));
            foreach (var x in new[] { new[] { 20, 1 }, new[] { 33, 1 }, new[] { 34, 0x623C2C } })
            {
                int v = x[1];
                Safe.Quietly(() => Native.DwmSetWindowAttribute(Handle, x[0], ref v, 4));
            }
            Fit();
        }

        /// <summary>На екрані з мишею, посередині, і ніколи не вище за нього.</summary>
        void Fit()
        {
            Rectangle a = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = a.Location; // спершу переходимо на той екран: звідти відомий його масштаб
            float k = Math.Max(1, Native.GetDpiForWindow(Handle) / 96f);
            int w = Math.Min((int)(W * k), a.Width), h = Math.Min((int)(H * k), a.Height * 9 / 10);
            Native.SetWindowPos(Handle, IntPtr.Zero, a.Left + (a.Width - w) / 2, a.Top + (a.Height - h) / 2, w, h, 4 | 16 | 32);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case 0x83: // WM_NCCALCSIZE: заголовка немає, його малює сторінка
                    if (m.WParam != IntPtr.Zero)
                    {
                        m.Result = IntPtr.Zero;
                        return;
                    }
                    break;
                case 0x2E0: // WM_DPICHANGED: вікно перетягли на екран з іншим масштабом
                    var r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT));
                    float k = (m.WParam.ToInt64() & 0xFFFF) / 96f;
                    Native.SetWindowPos(Handle, IntPtr.Zero, r.L, r.T, (int)(W * k), Math.Min((int)(H * k), Screen.FromRectangle(Rectangle.FromLTRB(r.L, r.T, r.R, r.B)).WorkingArea.Height * 9 / 10), 4 | 16);
                    return;
            }
            base.WndProc(ref m);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            web.Focus();
            Send(new Dictionary<string, object> { { "t", "focus" }, { "on", true } });
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Send(new Dictionary<string, object> { { "t", "focus" }, { "on", false } });
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (save.Enabled)
            {
                save.Stop();
                Apply();
            }
            save.Dispose();
            base.OnFormClosed(e);
        }

        // ── сторінка ──

        /// <summary>Вікно з’являється вже намальованим.</summary>
        public async void Open()
        {
            try
            {
                CreateHandle();
                Task<CoreWebView2Environment> engine = Engine.Get();
                await Engine.Answer(engine, 60);
                await Engine.Answer(web.EnsureCoreWebView2Async(engine.Result), 60);
                if (IsDisposed) return;
                CoreWebView2 c = web.CoreWebView2;
                Engine.Plain(c);
                Safe.Quietly(() => c.Settings.IsNonClientRegionSupportEnabled = true); // смуга заголовка на сторінці рухає вікно
                c.WebMessageReceived += (o, m) =>
                {
                    // Відповідаємо, вийшовши з обробника: у ньому не можна ні чекати на вибір файлу, ні тягнути вікно, ні закривати його,
                    // бо доти рушій не віддасть жодної іншої події.
                    string said = m.WebMessageAsJson;
                    Later(() => Hear(Json.Read(said)));
                };
                c.ProcessFailed += (o, m) =>
                {
                    Log.Write("Рушій налаштувань зупинився: " + m.ProcessFailedKind);
                    BeginInvoke((Action)Close);
                };
                c.Navigate("https://panel.example/settings/index.html?v=" + Setup.Version);
            }
            catch (Exception e)
            {
                Log.Error("Вікно налаштувань", e);
                if (IsDisposed) return;
                Close();
                MessageBox.Show(e.Message, "COCKPIT", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public void About()
        {
            about = true;
            if (ready) TellAbout();
        }

        void Later(Action work)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)delegate { if (!IsDisposed) Safe.Try("Налаштування", work); });
        }

        void TellAbout()
        {
            about = false;
            Send(new Dictionary<string, object> { { "t", "about" } });
        }

        void Send(object o)
        {
            if (!ready || IsDisposed || Disposing || web.IsDisposed) return;
            Safe.Try("Налаштування", () => { if (web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(Json.Write(o)); });
        }

        /// <summary>Усе, що сторінка має показати.</summary>
        public void Tell()
        {
            Dictionary<string, object> d = owner.Options.Values();
            d["t"] = "state";
            d["lang"] = Words.Tag;
            d["autostart"] = Autostart.On;
            d["version"] = Setup.Version;
            d["monitor"] = Settings.MonitorIndex(owner.Options);
            d["monitors"] = Screen.AllScreens
                                .Select(x => new Dictionary<string, object> { { "w", x.Bounds.Width }, { "h", x.Bounds.Height }, { "main", x.Primary } })
                                .ToArray();
            Send(d);
        }

        void Hear(Dictionary<string, object> m)
        {
            object v;
            m.TryGetValue("value", out v);
            switch (m["do"] as string)
            {
                case "ready":
                    ready = true;
                    Tell();
                    if (about) TellAbout();
                    if (!Visible)
                    {
                        Show();
                        Native.SetForegroundWindow(Handle);
                        Activate();
                    }
                    break;
                case "set": Set(m["key"] as string, v); break;
                case "autostart": Autostart.On = v is bool && (bool)v; break;
                case "language":
                    Words.Language = Array.IndexOf(Words.Tags, v as string);
                    Tell();
                    owner.LanguageChanged();
                    break;
                case "pick": Pick(); break;
                case "drop":
                    owner.Options.logo = "";
                    Apply();
                    Tell();
                    break;
                case "visit": Setup.Visit(v as string == "site" ? "https://logo.ua" : "https://t.me/Gamer_Centre"); break;
                case "licenses": Setup.Visit(Path.Combine(Paths.App, "licenses.txt")); break;
                case "minimize": WindowState = FormWindowState.Minimized; break;
                case "close": Close(); break;
                case "quit": owner.Leave(); break;
                case "drag": // лише там, де рушій ще не вміє рухати вікно сам
                    if (Control.MouseButtons != MouseButtons.Left) break;
                    Native.ReleaseCapture();
                    Native.SendMessageW(Handle, 0xA1, new IntPtr(2), IntPtr.Zero);
                    break;
            }
        }

        void Set(string key, object v)
        {
            Settings s = owner.Options;
            switch (key)
            {
                case "city": s.city = v as string ?? ""; break;
                case "accent": s.accent = v as string ?? s.accent; break;
                case "detail": s.detail = v is bool && (bool)v; break;
                case "wall":
                    s.wall = v is bool && (bool)v;
                    s.Save();
                    owner.WallToggled();
                    return;
                case "logoSize": s.logoSize = Number(v, 40, 200); break;
                case "hero": s.hero = Number(v, 0, 4); break;
                case "pace": s.pace = Number(v, 1, 60); break;
                case "smooth": s.smooth = Number(v, 0, 2); break;
                case "scale": s.scale = Number(v, 70, 100); break;
                case "icons": s.icons = Number(v, 0, 20); break;
                case "monitor": s.monitor = Number(v, 0, 99) + 1; break;
                default: return;
            }
            // повзунок сипле значеннями: панель бере останнє
            save.Stop();
            save.Start();
        }

        static int Number(object v, int min, int max) { return Math.Min(max, Math.Max(min, Convert.ToInt32(v, CultureInfo.InvariantCulture))); }

        void Apply()
        {
            owner.Options.Save();
            owner.Changed();
        }

        void Pick()
        {
            using (var d = new OpenFileDialog { Title = Words.Say(Word.s_logo), Filter = Words.Say(Word.s_images) + "|*.png;*.svg;*.jpg;*.jpeg;*.webp" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Directory.CreateDirectory(Paths.Logo);
                    string name = Path.GetFileName(d.FileName), to = Path.Combine(Paths.Logo, name);
                    if (!string.Equals(Path.GetFullPath(d.FileName), Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase))
                        File.Copy(d.FileName, to, true);
                    owner.Options.logo = name;
                    owner.Options.logoShow = true;
                    Apply();
                    Tell();
                    Send(new Dictionary<string, object> { { "t", "error" }, { "text", "" } });
                }
                catch (Exception e)
                {
                    Log.Error("Логотип", e);
                    Send(new Dictionary<string, object> { { "t", "error" }, { "text", e.Message } });
                }
            }
        }
    }
}
