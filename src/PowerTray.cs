// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.IO;
using System.Management;
using D = System.Drawing;
using Forms = System.Windows.Forms;

#if STORE
[assembly: System.Reflection.AssemblyVersion("2.3.6.0")]
#else
[assembly: System.Reflection.AssemblyVersion("2.3.6.0")]
#endif
sealed partial class PowerTray : Form
{
    static readonly string root = Preferences.DataDirectory;
    static readonly string log = Path.Combine(root, "PowerTray-status.txt");
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx(ref Mem data);
    [StructLayout(LayoutKind.Sequential)]
    struct Mem
    {
        public uint size, load;
        public ulong total, avail, swap, swapFree, virt, virtFree, more;
    }

    static readonly Guid fast = new Guid("ded574b5-45a0-4f42-8737-46345c09c238"), eco = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
    static readonly Guid[] ac =
    {
        fast,
        fast,
        Guid.Empty
    }, batteryModes =
    {
        fast,
        Guid.Empty,
        eco
    };
    readonly string[] names =
    {
        "Gaming",
        "Creator",
        "Everyday",
        "Custom"
    };
    readonly string[] hints =
    {
        "Maximum performance on AC and battery",
        "Full power on AC, balanced on battery",
        "Balanced on AC, efficient on battery"
    };
#if !STORE
    readonly string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Leyzu Power Modes.lnk");
#endif
    readonly string[] looks =
    {
        "System",
        "Light",
        "Dark",
        "Transparent",
        "Blur"
    };
    [StructLayout(LayoutKind.Sequential)]
    struct Margins
    {
        public int left, right, top, bottom;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")]
    static extern uint GetDpiForWindow(IntPtr hwnd);
    readonly string[] presets =
    {
        "Dynamic",
        "Clear",
        "Acrylic",
        "Blur",
        "Windows"
    };
    readonly string[] details =
    {
        "Clear desktop, acrylic when apps are open",
        "Transparent background",
        "Frosted glass with a soft tint",
        "Blur the wallpaper behind the taskbar",
        "Use the Windows taskbar background"
    };
    [StructLayout(LayoutKind.Sequential)]
    struct RectPx
    {
        public int left, top, right, bottom;
    }

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h, out RectPx r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr p, IntPtr prev, string cls, string title);
    [StructLayout(LayoutKind.Sequential)]
    struct AppBarData
    {
        public uint size;
        public IntPtr hwnd;
        public uint callback, edge;
        public int left, top, right, bottom;
        public IntPtr param;
    }

    [DllImport("shell32.dll")]
    static extern UIntPtr SHAppBarMessage(uint message, ref AppBarData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string type, string title);
    static bool SystemDark()
    {
        try
        {
            return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 0;
        }
        catch
        {
            return false;
        }
    }

    static bool ShellAutoHide(bool? target)
    {
        var d = new AppBarData
        {
            size = (uint)Marshal.SizeOf(typeof(AppBarData)),
            hwnd = FindWindow("Shell_TrayWnd", null)
        };
        if (d.hwnd == IntPtr.Zero)
            throw new InvalidOperationException();
        const uint get = 4, set = 10;
        long state = (long)SHAppBarMessage(get, ref d).ToUInt64();
        if (target.HasValue && target.Value != ((state & 1) != 0))
        {
            d.param = new IntPtr(target.Value ? state | 1L : state & ~1L);
            if (SHAppBarMessage(set, ref d) == UIntPtr.Zero)
                throw new InvalidOperationException();
            state = (long)SHAppBarMessage(get, ref d).ToUInt64();
        }

        return (state & 1) != 0;
    }

#if !STORE
    void Startup(bool on)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic entry = shell.CreateShortcut(link);
        if (File.Exists(link) && (File.GetAttributes(link) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked startup entry.");
        if (File.Exists(link) && !string.Equals((string)entry.TargetPath, Forms.Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Startup link already in use.");
        if (on)
        {
            entry.TargetPath = Forms.Application.ExecutablePath;
            entry.WorkingDirectory = root;
            entry.IconLocation = Path.Combine(root, "PowerModes.ico") + ",0";
            entry.Description = "Show the Power Modes tray icon";
            entry.Save();
        }
        else if (File.Exists(link))
            File.Delete(link);
    }
#endif

    static string ReadZone()
    {
        try
        {
            using (var s = new ManagementObjectSearcher("SELECT Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
            using (var rows = s.Get())
            {
                foreach (ManagementObject o in rows)
                {
                    double t = Convert.ToDouble(o["Temperature"]) - 273.15;
                    if (t > 0 && t < 130)
                        return Math.Round(t) + "\u00b0C";
                }
            }
        }
        catch
        {
        }

        return "N/A";
    }

    static int DockHeight(D.Rectangle bounds, double scale)
    {
        IntPtr h = FindWindow("Shell_TrayWnd", null), other = IntPtr.Zero;
        for (int i = 0; i < 16 && h != IntPtr.Zero; i++)
        {
            RectPx r;
            if (GetWindowRect(h, out r))
            {
                int height = r.bottom - r.top;
                if (height >= 22 * scale && height <= 160 * scale && r.right - r.left > bounds.Width / 2 && (r.left + r.right) / 2 >= bounds.Left && (r.left + r.right) / 2 < bounds.Right && Math.Abs(r.bottom - bounds.Bottom) <= height + 6)
                    return height;
            }

            other = FindWindowEx(IntPtr.Zero, other, "Shell_SecondaryTrayWnd", null);
            h = other;
        }

        return (int)Math.Round(48 * scale);
    }

    static float WindowScale(IntPtr window)
    {
        uint dpi = GetDpiForWindow(window);
        return dpi == 0 ? 1f : dpi / 96f;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo
    {
        public int size, width, height;
        public ushort planes, bits;
        public uint compression, image;
        public int x, y, used, important;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte op, flags, alpha, format;
    }

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo bmi, uint usage, out IntPtr ptr, IntPtr section, uint offset);
    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dc, ref Point dest, ref Size size, IntPtr source, ref Point start, uint color, ref Blend blend, uint flags);
    [DllImport("user32.dll")]
    static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80080;
            return p;
        }
    }

    IntPtr dc, dib, original;
    Bitmap bitmap;
    Graphics g;
    readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    readonly Dictionary<int, SolidBrush> brushes = new Dictionary<int, SolidBrush>();
    readonly StringFormat fmt = new StringFormat(StringFormat.GenericTypographic)
    {
        LineAlignment = StringAlignment.Center,
        Trimming = StringTrimming.EllipsisCharacter,
        FormatFlags = StringFormatFlags.NoWrap
    };
    readonly PanelLink bus;
    readonly Process host;
    readonly Timer tick = new Timer
    {
        Interval = 15
    };
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly ToolTip tip = new ToolTip
    {
        InitialDelay = 550,
        AutoPopDelay = 4000
    };
    readonly List<Hit> hits = new List<Hit>();
    readonly bool preview;
    readonly string lookFile = Path.Combine(root, "Panel.appearance"), tabFile = Path.Combine(root, "Panel.tab"), keyFile = Path.Combine(root, "Shortcuts.enabled");
    class Hit
    {
        public int id;
        public Rectangle rect;
        public string help;
    }

    class Light
    {
        public PanelLight device;
        public int value;
        public bool writing, error, dim, pending;
        public int seq;
    }

    List<Light> lights = new List<Light>();
    int active = 3, style, look, hover = -1, focus = -1, drag = -1, offset, rows = 2, high = 426, pressed = -1;
    int selectedKeys, scanId;
    int[] bindings = Bindings.Read();
    bool editKeys;
    int recording = -1;
    string feedback = "";
    void Record(int index)
    {
        recording = index;
        bus[PanelLink.Capture] = index < 0 ? 0 : 1;
        feedback = "";
    }

    void Assign(int id, int code)
    {
        if (bus[PanelLink.Assign] != 0)
            return;
        bus[PanelLink.Code] = code;
        bus[PanelLink.Result] = 0;
        bus[PanelLink.Assign] = id;
        recording = -1;
        feedback = "Checking...";
        Draw();
    }

    void KeyPage()
    {
        TextAt("Shortcuts", 31, 28, 220, 38, 18, ink, true);
        HitBox(30, 293, 31, 68, 32);
        Box(293, 31, 68, 32, 16, accent);
        TextAt("Back", 293, 31, 68, 32, 13, inverse, true, 1);
        TextAt(recording < 0 ? "Select an action to change its shortcut." : "Press a combination or Esc to cancel.", 32, 72, 330, 27, 13, sub);
        int step = high < 420 ? 39 : 48;
        for (int i = 0; i < 4; i++)
        {
            int y = 105 + i * step;
            bool hot = HitBox(31 + i, 31, y, 330, step - 4), pick = i == recording;
            Color c = pick ? inverse : ink;
            if (hot || pick)
                Box(31, y, 330, step - 4, 11, pick ? accent : line);
            TextAt(Bindings.Labels[i], 40, y, 87, step - 4, 13, c, true);
            TextAt(pick ? "Press keys..." : Bindings.Format(bindings[i]) + (shortcuts && (selectedKeys & (1 << i)) == 0 ? " !" : ""), 127, y, 224, step - 4, 12, c, false, 2);
        }

        int bottom = 105 + 4 * step;
        Box(31, bottom, 330, 1, 0, line);
        TextAt(feedback != "" ? feedback : (!shortcuts ? "Shortcuts are off in Settings." : selectedKeys != 15 ? "!  Already in use. Choose another combination." : "Use Ctrl, Alt or Shift with a key, or F1–F11."), 32, bottom + 4, 330, 28, 12, sub);
        if (HitBox(35, 31, bottom + 34, 330, 32))
            Box(31, bottom + 34, 330, 32, 10, line);
        TextAt("Reset defaults", 39, bottom + 34, 310, 32, 13, ink, true);
    }

    long lastStats = -2000, lastZone = -10000, hiddenAt, disconnectedAt, remapAt, animationStart;
    int motion;
#if STORE
    bool taskTab, options, shortcuts, dark, autoHide, online, charging, noBattery, working, opening = true, first = true, animations = true, scanning, quit;
#else
    bool taskTab, options, shortcuts, dark, autoHide, startup, online, charging, noBattery, working, opening = true, first = true, animations = true, scanning, quit;
#endif
    string cpu = "...", memory = "...", zone = "...", error = "";
    float pct, scale = 1;
    ulong lastIdle, lastTotal;
    Point origin;
    Screen screen;
    Point anchor;
    Color ink, sub, accent, inverse, line, card;
    static Color Gray(int n, int a = 255)
    {
        return Color.FromArgb(a, n, n, n);
    }

    SolidBrush Brush(Color c)
    {
        SolidBrush b;
        if (!brushes.TryGetValue(c.ToArgb(), out b))
            brushes[c.ToArgb()] = b = new SolidBrush(c);
        return b;
    }

    Font Face(int px, bool bold, bool symbol)
    {
        string key = px + (symbol ? "i" : bold ? "b" : "r");
        Font f;
        if (!fonts.TryGetValue(key, out f))
            fonts[key] = f = new Font(symbol ? "Segoe Fluent Icons" : bold ? "Segoe UI Semibold" : "Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel);
        return f;
    }

    void TextAt(string text, int x, int y, int w, int h, int size, Color color, bool bold = false, int align = 0, bool icon = false)
    {
        fmt.Alignment = (StringAlignment)align;
        g.DrawString(text, Face(size, bold, icon), Brush(color), new RectangleF(x, y, w, h), fmt);
    }

    void IconAt(string code, int x, int y, int w, int h, int px, Color c)
    {
        TextAt(code, x, y, w, h, px, c, false, 1, true);
    }

    static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        var path = new GraphicsPath();
        float d = Math.Min(Math.Min(w, h), r * 2);
        if (d <= 1)
        {
            path.AddRectangle(new RectangleF(x, y, w, h));
            return path;
        }

        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    void Box(float x, float y, float w, float h, float r, Color c)
    {
        if (w <= 0 || h <= 0)
            return;
        using (var path = Round(x, y, w, h, r))
            g.FillPath(Brush(c), path);
    }

    void Outline(int x, int y, int w, int h, int r, Color c)
    {
        using (var pen = new Pen(c, 1))
        using (var p = Round(x + .5f, y + .5f, w - 1, h - 1, r))
            g.DrawPath(pen, p);
    }

    bool HitBox(int id, int x, int y, int w, int h, string help = "")
    {
        hits.Add(new Hit { id = id, rect = new Rectangle(x, y, w, h), help = help });
        return hover == id || focus == id;
    }

    void ToggleAt(int x, int y, bool on)
    {
        Box(x, y, 36, 22, 11, on ? accent : Gray(136));
        Box(x + (on ? 16 : 2), y + 2, 18, 18, 9, on ? inverse : Color.White);
    }

    void FreeFrame()
    {
        if (g != null)
        {
            g.Dispose();
            g = null;
        }

        if (bitmap != null)
        {
            bitmap.Dispose();
            bitmap = null;
        }

        if (dc != IntPtr.Zero)
        {
            if (original != IntPtr.Zero)
                SelectObject(dc, original);
            if (dib != IntPtr.Zero)
                DeleteObject(dib);
            DeleteDC(dc);
        }

        dc = original = dib = IntPtr.Zero;
    }

    int Px(int v)
    {
        return (int)Math.Round(v * scale);
    }

    void Allocate()
    {
        int w = Px(392), h = Px(high);
        if (bitmap != null && bitmap.Width == w && bitmap.Height == h)
            return;
        FreeFrame();
        dc = CreateCompatibleDC(IntPtr.Zero);
        var info = new BitmapInfo
        {
            size = 40,
            width = w,
            height = -h,
            planes = 1,
            bits = 32
        };
        IntPtr pixels;
        dib = CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero)
            throw new InvalidOperationException("Could not allocate panel surface");
        original = SelectObject(dc, dib);
        bitmap = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, pixels);
        g = Graphics.FromImage(bitmap);
        g.ScaleTransform(scale, scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    }

    void Present(float opacity = 1, int dy = 0)
    {
        if (preview || bitmap == null)
            return;
        Point to = new Point(origin.X, origin.Y + Px(dy)), from = Point.Empty;
        Size size = bitmap.Size;
        var blend = new Blend
        {
            alpha = (byte)(255 * opacity),
            format = 1
        };
        if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref to, ref size, dc, ref from, 0, ref blend, 2))
            throw new System.ComponentModel.Win32Exception();
    }

    void Draw()
    {
        if (!preview && !Visible && !opening)
            return;
        Allocate();
        hits.Clear();
        g.Clear(Color.Transparent);
        dark = look == 2 || (look == 0 && SystemDark());
        ink = Gray(dark ? 248 : 25);
        sub = Gray(dark ? 202 : 80);
        accent = Gray(dark ? 244 : 32);
        inverse = Gray(dark ? 25 : 255);
        line = Gray(dark ? 255 : 0, dark ? 56 : 34);
        card = Gray(255, dark ? 22 : 170);
        int r = look == 4 ? 9 : 26;
        for (int i = 10; i >= 1; i--)
            Box(12 - i, 15 - i, 368 + 2 * i, high - 24 + 2 * i, r + i, Gray(0, 1 + (10 - i) / 2));
        Color a = dark ? Gray(33, 239) : Gray(251, 233), b = dark ? Gray(19, 235) : Gray(233, 227);
        if (look == 3)
        {
            a = Gray(255, 191);
            b = Gray(234, 169);
        }

        if (look == 4 && frost != null && frost.Visible)
        {
            a = Gray(255, 89);
            b = Gray(243, 63);
        }

        using (var bg = new LinearGradientBrush(new Rectangle(0, 0, 392, high), a, b, 60f))
        using (var frame = Round(12, 12, 368, high - 24, r))
            g.FillPath(bg, frame);
        Outline(12, 12, 368, high - 24, r, Gray(255, dark ? 56 : 218));
        if (project)
            ProjectPage();
        else if (editKeys)
            KeyPage();
        else if (options)
            Settings();
        else
            MainPage();
        var f = hits.Find(x => x.id == focus);
        if (f != null)
        {
            var q = f.rect;
            Outline(q.X - 1, q.Y - 1, q.Width + 2, q.Height + 2, 10, ink);
        }

        if (error.Length > 0 && !managing)
        {
            Box(25, high - 54, 342, 36, 12, accent);
            TextAt(error, 34, high - 54, 324, 36, 12, inverse, false, 1);
        }

        g.Flush(FlushIntention.Sync);
        if (motion == 0)
            Present();
    }

    static readonly PointF[] bolt =
    {
        new PointF(287, 39),
        new PointF(279, 48),
        new PointF(284, 48),
        new PointF(282, 55),
        new PointF(290, 45),
        new PointF(285, 45)
    };
    void Battery()
    {
        if (noBattery)
        {
            TextAt("AC power", 232, 29, 90, 36, 13, ink, true, 2);
            return;
        }

        bool valid = pct >= 0 && pct <= 1;
        TextAt(valid ? Math.Round(pct * 100) + "%" : "--", 222, 29, online ? 52 : 66, 36, 14, ink, true, 2);
        if (charging)
            g.FillPolygon(Brush(ink), bolt);
        else if (online)
        {
            Box(281, 40, 2, 5, 1, ink);
            Box(286, 40, 2, 5, 1, ink);
            Box(279.5f, 44, 10, 3, 1, ink);
            Box(280, 44, 9, 7, 3, ink);
            Box(283.5f, 50, 2, 4, 1, ink);
        }

        Outline(294, 40, 26, 14, 4, sub);
        Box(321, 44.5f, 2, 5, 1, sub);
        if (valid && pct > 0)
            Box(296.5f, 42.5f, Math.Max(2, 21 * pct), 9, 2, ink);
    }

    void MainPage()
    {
        Box(29, 28, 158, 38, 19, dark ? Gray(255, 24) : line);
        for (int i = 0; i < 2; i++)
        {
            int x = 32 + i * 76;
            bool hot = HitBox(i, x, 31, 76, 32);
            if (taskTab == (i == 1))
                Box(x, 31, 76, 32, 16, dark ? Gray(85) : Gray(255, 235));
            else if (hot)
                Box(x, 31, 76, 32, 16, Gray(255, 28));
            TextAt(i == 0 ? "Power" : "Taskbar", x, 31, 76, 32, 13, ink, true, 1);
        }

        Battery();
        if (HitBox(2, 331, 31, 32, 32, "Settings"))
            Box(331, 31, 32, 32, 16, line);
        for (int i = 0; i < 3; i++)
            Box(339 + i * 7, 46, 3, 3, 2, ink);
        TextAt(taskTab ? "Taskbar style" : "Power mode", 31, 74, 320, 34, 15, ink, true);
        string caption;
        if (!taskTab)
        {
            for (int i = 0; i < 3; i++)
            {
                int x = 31 + i * 112;
                bool on = active == i;
                bool hot = HitBox(3 + i, x, 117, 105, 72, hints[i] + (((selectedKeys & (1 << i)) != 0) ? "\n" + Bindings.Format(bindings[i]) : ""));
                Box(x, 117, 105, 72, 16, on ? accent : hot ? Gray(255, dark ? 53 : 250) : card);
                IconAt(new string[] { "\uE7FC", "\uE70F", "\uE708" }[i], x, 130, 105, 24, 21, on ? inverse : ink);
                TextAt(names[i], x, 154, 105, 23, 13, on ? inverse : ink, true, 1);
            }

            caption = active < 3 ? hints[active] : "Custom Windows power settings";
        }
        else
        {
            int x = 31;
            int[] widths =
            {
                68,
                49,
                60,
                44,
                93
            };
            for (int i = 0; i < 5; i++)
            {
                int w = widths[i];
                bool hot = HitBox(6 + i, x, 117, w, 34, details[i]);
                Box(x, 117, w, 34, 17, i == style ? accent : hot ? Gray(255, dark ? 53 : 250) : card);
                TextAt(presets[i], x, 117, w, 34, 12, i == style ? inverse : ink, true, 1);
                x += w + 4;
            }

            HitBox(11, 31, 154, 330, 36, "Show the taskbar by moving to the screen edge");
            TextAt("Auto-hide taskbar", 31, 154, 210, 36, 13, ink);
            TextAt(autoHide ? "On" : "Off", 266, 154, 42, 36, 13, sub, false, 2);
            ToggleAt(324, 161, autoHide);
            caption = style >= 0 && style < 5 ? details[style]
                : style == StyleQueue.Applying ? "Applying style... Other controls are available."
                : style == StyleQueue.TimedOut ? "Explorer timed out. Select a style to retry."
                : style == StyleQueue.Conflict ? "Close TranslucentTB, then select a style."
                : "Styles paused. Select a style to retry.";
        }

        TextAt(caption, 26, 188, 340, 25, 12, sub, false, 1);
        Brightness();
        int fy = high - 64;
        Box(31, fy, 330, 1, 0, line);
        Metric("CPU", cpu, 31, fy);
        Metric("RAM", memory, 140, fy);
        Metric("Thermal zone", zone, 247, fy);
    }

    void Metric(string name, string value, int x, int y)
    {
        int w = name == "Thermal zone" ? 75 : 31;
        TextAt(name, x, y + 1, w, 48, 12, sub);
        TextAt(value, x + w, y + 1, 48, 48, 12, ink, true);
    }

    bool project;
    int layoutMode = -1, seconds;
    long revertAt;
    PanelLight.Layout previous;
    List<PanelLight.Output> confirmation;
    static readonly string[] layouts = { "PC screen only", "Duplicate", "Extend", "Second screen only" };
    static readonly string[] descriptions = { "Use just the PC display", "Show the same picture on both screens", "Spread your desktop across displays", "Use only the external display" };

    void ProjectButton(int x, int y)
    {
        bool hot = HitBox(40, x, y, 96, 29, "Switch displays (Win + P)");
        Box(x, y, 96, 29, 14, hot ? line : card);
        IconAt("\uE7F4", x + 8, y, 20, 29, 14, ink);
        TextAt("Project", x + 32, y, 51, 29, 12, ink, true);
        IconAt("\uE76C", x + 77, y, 14, 29, 10, sub);
    }

    void ProjectPage()
    {
        if (previous != null || (preview && seconds > 0))
        {
            IconAt("\uE7F4", 31, 62, 330, 58, 40, ink);
            TextAt("Keep these display settings?", 31, 138, 330, 32, 18, ink, true, 1);
            TextAt("Reverting in " + seconds + " seconds", 31, 175, 330, 28, 14, sub, false, 1);
            Box(66, 222, 260, 4, 2, line);
            Box(66, 222, 260f * seconds / 15, 4, 2, accent);
            for (int i = 0; i < 2; i++)
            {
                int x = 31 + i * 170;
                bool hot = HitBox(46 + i, x, 258, 160, 44);
                Box(x, 258, 160, 44, 15, i == 1 ? accent : hot ? line : card);
                TextAt(i == 1 ? "Keep" : "Revert", x, 258, 160, 44, 14, i == 1 ? inverse : ink, true, 1);
            }
            return;
        }
        if (managing) { ManagePage(); return; }
        if (HitBox(41, 29, 28, 36, 36, "Back")) Box(29, 28, 36, 36, 18, line);
        IconAt("\uE72B", 29, 28, 36, 36, 16, ink);
        TextAt("Project", 74, 28, 180, 36, 18, ink, true);
        TextAt("Win + P", 254, 28, 98, 36, 12, sub, false, 2);
        int step = (high - 158) / 4;
        for (int i = 0; i < 4; i++)
        {
            int y = 76 + i * step;
            bool on = layoutMode == i, hot = HitBox(42 + i, 31, y, 330, step - 6);
            Color c = on ? inverse : ink;
            Box(31, y, 330, step - 6, 14, on ? accent : hot ? line : card);
            int mid = y + (step - 6) / 2;
            for (int j = 0; j < 2; j++)
            {
                int x = 44 + j * 19;
                bool enabled = j == 0 ? i != 3 : i != 0;
                Color stroke = enabled ? c : Color.FromArgb(90, c);
                Outline(x, mid - 7, 16, 12, 2, stroke);
                Box(x + 3, mid + 7, 10, 1, 0, stroke);
                if (enabled) TextAt(i == 2 && j == 1 ? "2" : "1", x, mid - 8, 16, 14, 9, c, true, 1);
            }
            TextAt(layouts[i], 94, mid - 21, 226, 22, 14, c, true);
            TextAt(descriptions[i], 94, mid, 234, 20, 11, on ? c : sub);
            if (on) IconAt("\uE73E", 327, y, 26, step - 6, 15, c);
        }
        ManageLink();
    }

    static int CurrentLayout()
    {
        var layout = PanelLight.Layout.Read();
        return layout == null ? -1 : layout.Mode;
    }

    void BeginConfirmation(PanelLight.Layout old)
    {
        confirmation = PanelLight.Layout.Connected();
        if (!PanelLight.Output.SameHardware(displays,confirmation))
        {
            confirmation = null;
            error = PanelLight.Layout.Changed;
            LoadDisplays();
            return;
        }
        previous = old;
        seconds = 15;
        revertAt = Now + 15000;
        focus = pressed = hover = -1;
        disconnectedAt = 0;
        InvalidateDisplays();
        screen = Screen.FromPoint(anchor);
        Reflow();
        pendingSensors = true;
    }

    void FinishLayout(bool keep, bool changed = false)
    {
        var old = previous;
        var expected = confirmation;
        previous = null;
        confirmation = null;
        focus = pressed = hover = -1;
        if (changed) error = PanelLight.Layout.Changed;
        else if (old != null)
            error = PanelLight.Layout.Confirm(expected, keep && Now < revertAt, PanelLight.Layout.Connected,
                () => (!managing && CurrentLayout() != 2) || PanelLight.Layout.SaveCurrent(expected), old.Restore);
        LoadDisplays();
        InvalidateDisplays();
        screen = Screen.FromPoint(anchor);
        Reflow();
        pendingSensors = true;
        remapAt = Now + 900;
    }

    void Settings()
    {
        TextAt("Settings", 31, 28, 200, 38, 18, ink, true);
        ProjectButton(186, 32);
        HitBox(20, 293, 31, 68, 32);
        Box(293, 31, 68, 32, 16, accent);
        TextAt("Done", 293, 31, 68, 32, 13, inverse, true, 1);
        TextAt("Appearance", 31, 69, 200, 24, 13, sub, true);
        int y = 94, step = high < 454 ? 27 : 34;
        for (int i = 0; i < 5; i++)
        {
            bool hot = HitBox(i + 21, 31, y, 330, step);
            Color c = i == look ? inverse : ink;
            if (i == look || hot)
                Box(31, y, 330, step, 12, i == look ? accent : line);
            IconAt(new string[] { "\uE7F4", "\uE706", "\uE708", "\uE91B", "\uE81E" }[i], 41, y, 20, step, 16, c);
            TextAt(looks[i], 73, y, 220, step, 14, c, i == look);
            if (look == i)
                IconAt("\uE73E", 325, y, 26, step, 14, c);
            y += step;
        }

        y += 4;
        Box(31, y, 330, 1, 0, line);
        y += 3;
        HitBox(26, 31, y, 330, 34);
#if STORE
        TextAt("Startup apps in Windows", 39, y, 239, 34, 13, ink);
        IconAt("\uE8A7", 322, y, 28, 34, 14, sub);
#else
        TextAt("Start at sign-in", 39, y, 239, 34, 13, ink);
        ToggleAt(317, y + 6, startup);
#endif
        y += 34;
        if (HitBox(29, 31, y, 270, 39))
            Box(31, y, 270, 39, 10, line);
        TextAt(shortcuts && selectedKeys != 15 ? "Keyboard shortcuts  (!)" : "Keyboard shortcuts", 39, y, 244, 21, 13, ink);
        TextAt("Customize keys", 39, y + 19, 235, 17, 11, sub);
        IconAt("\uE76C", 266, y, 26, 39, 12, sub);
        HitBox(27, 303, y, 58, 39, "Enable shortcuts");
        ToggleAt(317, y + 8, shortcuts);
        y += 42;
        HitBox(16,31,y,330,40,"Optional image dimming. Does not change the backlight.");
        TextAt("Software dimming",39,y,258,21,13,ink);
        TextAt("Dim screens when DDC/CI is unavailable.",39,y+19,270,17,11,sub);
        ToggleAt(317,y+8,software);
        y += 42;
        Box(31, y, 330, 1, 0, line);
        y += 4;
        if (HitBox(28, 31, y, 100, 31))
            Box(31, y, 100, 31, 9, line);
        TextAt("Exit tray", 39, y, 90, 31, 13, ink);
        if (HitBox(36, 143, y, 218, 31, "What's new and updates"))
            Box(143, y, 218, 31, 9, line);
        TextAt("Check for updates", 148, y, 180, 31, 13, ink, false, 2);
        IconAt("\uE72C", 331, y, 28, 31, 13, sub);
    }

    void Stats()
    {
        ulong idle, k, user;
        if (GetSystemTimes(out idle, out k, out user))
        {
            ulong total = k + user;
            if (lastTotal != 0 && total > lastTotal && idle >= lastIdle)
                cpu = Math.Max(0, Math.Round(100.0 * (1 - (double)(idle - lastIdle) / (total - lastTotal)))) + "%";
            lastTotal = total;
            lastIdle = idle;
        }

        Mem data = new Mem();
        data.size = (uint)Marshal.SizeOf(typeof(Mem));
        memory = GlobalMemoryStatusEx(ref data) ? data.load + "%" : "--";
        var ps = SystemInformation.PowerStatus;
        pct = ps.BatteryLifePercent;
        online = ps.PowerLineStatus == PowerLineStatus.Online;
        var status = ps.BatteryChargeStatus;
        noBattery = status != BatteryChargeStatus.Unknown && (status & BatteryChargeStatus.NoSystemBattery) != 0;
        charging = online && status != BatteryChargeStatus.Unknown && (status & BatteryChargeStatus.Charging) != 0;
        active = 3;
        try
        {
            var a = LaptopPower.AC();
            var d = LaptopPower.DC();
            for (int i = 0; i < 3; i++)
                if (ac[i] == a && batteryModes[i] == d)
                    active = i;
        }
        catch
        {
        }

        if (taskTab)
            try
            {
                autoHide = ShellAutoHide(null);
            }
            catch
            {
            }

#if !STORE
        startup = File.Exists(link);
#endif
    }

    async void Zone()
    {
        if (working)
            return;
        working = true;
        try
        {
            zone = await Task.Run(() => ReadZone());
        }
        catch
        {
            zone = "N/A";
        }
        finally
        {
            working = false;
        }
    }

    bool dpiRefreshQueued;
    void QueueDpiRefresh()
    {
        // A monitor change can arrive inside UpdateLayeredWindow. Finish that
        // frame before replacing the bitmap, and coalesce successive changes.
        if (dpiRefreshQueued || !IsHandleCreated || Disposing) return;
        dpiRefreshQueued = true;
        BeginInvoke(new Action(delegate
        {
            dpiRefreshQueued = false;
            if (IsDisposed || quit || !Visible || motion == 2) return;
            screen = Screen.FromPoint(anchor);
            Reflow();
            Draw();
        }));
    }

    void LayoutPanel(Rectangle area, float monitorScale)
    {
        int maxRows = Math.Max(1, Math.Min(4, (int)((area.Height / monitorScale - 410 - (Grouped ? 40 : 0)) / 40)));
        rows = Math.Max(1, Math.Min(maxRows, lights.Count == 0 && scanning ? rows : lights.Count));
        offset = Math.Max(0, Math.Min(lights.Count - rows, offset));
        high = HeightForRows();
        // Render directly at the target resolution, fitting even a one-row
        // panel to small work areas without resampling an existing bitmap.
        scale = Math.Min(monitorScale, Math.Min(area.Width / 392f, area.Height / (high + 4f)));
        origin = new Point(Math.Max(area.Left, Math.Min(anchor.X - Px(196), area.Right - Px(392))),
            Math.Max(area.Top, area.Bottom - Px(high + 4)));
    }

    void Reflow()
    {
        float monitorScale = WindowScale(Handle);
        var area = screen.WorkingArea;
        int dock = DockHeight(screen.Bounds, monitorScale);
        int bottom = screen.Bounds.Bottom - dock;
        if (bottom > area.Top && bottom < area.Bottom) area.Height = bottom - area.Top;
        LayoutPanel(area, monitorScale);
        if (Visible)
            Frost();
    }

    async void Scan()
    {
        if (reading) { scanAgain = true; return; }
        if (lights.Exists(v => v.writing)) { remapAt = Now + 350; scanning = false; return; }
        reading = true;
        int ticket = ++scanId;
        remapAt = 0;
        scanning = true;
        try
        {
            var devices = await Task.Run(() => PanelLight.Scan());
            while (!quit && motion == 1 && ticket == scanId)
                await Task.Delay(25);
            if (ticket != scanId || quit || IsDisposed)
                return;
            if (drag != -1 || lights.Exists(v => v.writing))
            {
                scanning = false;
                remapAt = clock.ElapsedMilliseconds + 350;
                return;
            }

            LoadLights(devices);
            scanning = false;
            Reflow();
            Draw();
        }
        catch
        {
            if (ticket == scanId)
            {
                scanning = false;
                error = "Could not read displays. Try Rescan.";
                Draw();
            }
        }
        finally
        {
            reading = false;
            if (scanAgain && !quit && !IsDisposed)
            {
                scanAgain = false;
                Scan();
            }
        }
    }

    async void Adjust(int index, int amount)
    {
        if (index < 0 || index >= lights.Count || preview)
            return;
        var v = lights[index];
        if (v.device.Percent < 0)
            return;
        int val = Math.Max(0, Math.Min(100, amount));
        if (v.value == val && !v.error)
            return;
        v.value = val;
        v.error = false;
        v.seq++;
        Draw();
        if (v.writing)
            return;
        v.writing = true;
        try
        {
            while (!quit && lights.Contains(v))
            {
                int rev = v.seq, target = v.value;
                bool ok = false;
                long began = clock.ElapsedMilliseconds;
                try
                {
                    ok = await Task.Run(() => v.device.Write(target));
                }
                catch
                {
                }

                int wait = (v.device.Internal ? 35 : 75) - (int)(clock.ElapsedMilliseconds - began);
                if (wait > 0)
                    await Task.Delay(wait);
                if (rev != v.seq)
                    continue;
                if (!ok)
                {
                    await Task.Delay(100);
                    if (rev != v.seq || !lights.Contains(v))
                        continue;
                    try
                    {
                        ok = await Task.Run(() => v.device.Write(target));
                    }
                    catch
                    {
                    }
                }

                if (rev != v.seq)
                    continue;
                if (!lights.Contains(v)) return;
                if (!ok && v.device.Route != null)
                {
                    failedRoutes.Add(v.device.Route);
                    attempts = 0;
                }
                v.error = !ok;
                remapAt = clock.ElapsedMilliseconds + 360;
                if (!ok)
                    Draw();
                break;
            }
        }
        finally
        {
            v.writing = false;
        }
    }

    void ScrollList(int shift)
    {
        offset = Math.Max(0, Math.Min(offset + shift, lights.Count - rows));
        focus = hover = -1;
        Draw();
    }

    void ClickItem(int id)
    {
        if (preview || motion == 2)
            return;
        error = "";
        try
        {
            if (previous != null)
                FinishLayout(id == 47);
            else if (project && (managing || id == 48))
                ManageClick(id);
            else if (id == 40 || id == 41)
            {
                project = id == 40;
                if (project) LoadDisplays();
                focus = -1;
                Animate(3);
            }
            else if (project && id >= 42 && id <= 45)
            {
                var old = PanelLight.Layout.Read();
                int mode = id - 42;
                if (old == null) error = "Cannot read this layout. Use Win + P.";
                else if (old.Mode == mode) layoutMode = mode;
                else
                {
                    error = old.SwitchTo(mode);
                    if (error == "") BeginConfirmation(old);
                    else layoutMode = CurrentLayout();
                }
            }
            else if (id >= 14 && id <= 17)
                BrightnessAction(id);
            else if (id == 0 || id == 1)
            {
                taskTab = id == 1;
                Preferences.Save(tabFile, taskTab ? "1" : "0");
                Stats();
            }
            else if (id == 2 || id == 20)
            {
                options = id == 2;
                focus = -1;
                Stats();
            }
            else if (id >= 3 && id <= 5)
            {
                int m = id - 3;
                LaptopPower.Apply(ac[m], batteryModes[m]);
                Stats();
                bus[PanelLink.Update] = 2;
                if (active != m)
                    error = "Windows did not confirm the mode.";
            }
            else if (id >= 6 && id <= 10)
            {
                style = StyleQueue.Applying;
                bus[PanelLink.Requested] = id - 5;
            }
            else if (id == 11)
            {
                autoHide = ShellAutoHide(!ShellAutoHide(null));
            }
            else if (id == 12 || id == 13)
            {
                ScrollList(id == 12 ? -1 : 1);
                return;
            }
            else if (id >= 21 && id <= 25)
            {
                Preferences.Save(lookFile, looks[id - 21]);
                look = id - 21;
                Frost();
            }
            else if (id == 26)
            {
#if STORE
                Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true });
#else
                Startup(!startup);
                startup = File.Exists(link);
#endif
            }
            else if (id == 27)
            {
                Preferences.Save(keyFile, shortcuts ? "0" : "1");
                shortcuts = !shortcuts;
                bus[PanelLink.KeyChange] = shortcuts ? 1 : 2;
            }
            else if (id >= 29 && id <= 35)
            {
                if (bus[PanelLink.Assign] != 0)
                    return;
                Record(-1);
                focus = -1;
                if (id <= 30)
                {
                    editKeys = id == 29;
                    Animate(3);
                }
                else if (id == 35)
                    Assign(5, 0);
                else
                    Record(id - 31);
            }
            else if (id == 36)
            {
                using (Updates.Start("updates")) { }
                Dismiss();
                return;
            }
            else if (id == 28)
            {
                bus[PanelLink.Exit] = 1;
                quit = true;
                Close();
                return;
            }

            if (id <= 2 || id == 20 || id >= 21 && id <= 25)
                Animate(3);
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        hover = -1;
        Draw();
    }

    Hit At(MouseEventArgs e)
    {
        var p = new Point((int)(e.X / scale), (int)(e.Y / scale));
        return hits.Find(h => h.rect.Contains(p));
    }

    void Slide(int x)
    {
        ChangeBrightness(drag, (int)Math.Round((x / scale - 161.5) * 100 / 147));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        var hit = At(e);
        if (hit == null)
            return;
        focus = -1;
        pressed = hit.id;
        if (pressed >= 100 && e.X / scale >= 145)
        {
            drag = pressed - 100;
            Capture = true;
            Slide(e.X);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
            return;
        int old = pressed;
        pressed = -1;
        if (drag >= 0)
        {
            Slide(e.X);
            drag = -1;
            Capture = false;
            return;
        }

        var hit = At(e);
        if (hit != null && old == hit.id)
            ClickItem(old);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
            drag = -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag >= 0 && e.Button == MouseButtons.Left)
        {
            Slide(e.X);
            return;
        }

        var item = At(e);
        int id = item == null ? -1 : item.id;
        if (id != hover)
        {
            hover = id;
            Cursor = id < 0 ? Cursors.Default : Cursors.Hand;
            tip.SetToolTip(this, item == null ? "" : item.help);
            Draw();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = -1;
        Draw();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (managing && previous == null && (picking == null ? displays.Count > 4 : choices.Count > 6))
            ClickItem(e.Delta > 0 ? 53 : 54);
        else if (!options && !project && lights.Count > rows)
            ScrollList(e.Delta > 0 ? -1 : 1);
        else
            base.OnMouseWheel(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (recording >= 0)
        {
            int k = (int)(key & Keys.KeyCode);
            if (k == 27)
            {
                Record(-1);
                Draw();
                return true;
            }

            if (k == 16 || k == 17 || k == 18 || k >= 160 && k <= 165)
                return true;
            int c = k | ((key & Keys.Control) != 0 ? 512 : 0) | ((key & Keys.Alt) != 0 ? 256 : 0) | ((key & Keys.Shift) != 0 ? 1024 : 0);
            int dupe = Array.IndexOf(bindings, c);
            if (!Bindings.Allowed(c))
                feedback = "Try Ctrl, Alt or Shift with a letter or number.";
            else if (dupe >= 0 && dupe != recording)
                feedback = "Already assigned to " + Bindings.Labels[dupe] + ".";
            else
                Assign(recording + 1, c);
            Draw();
            return true;
        }

        if (editKeys && key == Keys.Escape)
        {
            ClickItem(30);
            return true;
        }

        if (key == Keys.Escape)
        {
            if (project)
                ClickItem(previous != null ? 46 : managing ? 49 : 41);
            else if (options)
                ClickItem(20);
            else
                Dismiss();
            return true;
        }

        if (project && !managing && previous == null && (key == Keys.Up || key == Keys.Down))
        {
            int index = focus >= 42 && focus <= 45 ? focus - 42 : layoutMode;
            focus = 42 + (index + (key == Keys.Up ? 3 : 1)) % 4;
            Draw();
            return true;
        }
        if (hits.Count == 0)
            return base.ProcessCmdKey(ref msg, key);
        if (key == Keys.Tab || key == (Keys.Shift | Keys.Tab))
        {
            int i = hits.FindIndex(x => x.id == focus);
            bool back = key != Keys.Tab;
            if (i < 0)
                i = back ? 0 : -1;
            focus = hits[(i + (back ? -1 : 1) + hits.Count) % hits.Count].id;
            Draw();
            return true;
        }

        if (focus >= 100 && (key == Keys.Right || key == Keys.Left || key == Keys.Up || key == Keys.Down))
        {
            int index = focus - 100;
            var target = index == Shared ? lights.Find(x => x.value >= 0) : index < lights.Count ? lights[index] : null;
            if (target != null)
                ChangeBrightness(index, target.value + ((key == Keys.Right || key == Keys.Up) ? 1 : -1));
            return true;
        }

        if (focus >= 0 && (key == Keys.Enter || key == Keys.Space))
        {
            ClickItem(focus);
            return true;
        }

        return base.ProcessCmdKey(ref msg, key);
    }

    sealed class GlassWindow : Form
    {
        public GlassWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
        }

        protected override bool ShowWithoutActivation
        {
            get
            {
                return true;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x080000A0;
                return p;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Black);
        }
    }

    GlassWindow frost;
    void Frost()
    {
        if (preview || look != 4 || !Visible)
        {
            if (frost != null)
                frost.Hide();
            return;
        }

        try
        {
            bool restore = ContainsFocus && (frost == null || !frost.Visible);
            if (frost == null)
                frost = new GlassWindow();
            frost.Bounds = new Rectangle(origin.X + Px(12), origin.Y + Px(12), Px(368), Px(high - 24));
            var m = new Margins
            {
                left = -1,
                right = -1,
                top = -1,
                bottom = -1
            };
            int acrylic = 3, round = 2, light = 0;
            var h = frost.Handle;
            DwmSetWindowAttribute(h, 20, ref light, 4);
            DwmSetWindowAttribute(h, 33, ref round, 4);
            Marshal.ThrowExceptionForHR(DwmExtendFrameIntoClientArea(h, ref m));
            Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(h, 38, ref acrylic, 4));
            if (!frost.Visible)
                frost.Show();
            if (!SetWindowPos(h, Handle, 0, 0, 0, 0, 0x13))
                frost.Hide();
            if (restore)
            {
                Activate();
                SetForegroundWindow(Handle);
                disconnectedAt = 0;
            }
        }
        catch
        {
            if (frost != null)
                frost.Hide();
        }
    }

    long Now
    {
        get
        {
            return clock.ElapsedMilliseconds;
        }
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmFlush();
    bool pumping, pendingSensors;
    static void WaitFrame()
    {
        var time = Stopwatch.StartNew();
        try
        {
            DwmFlush();
        }
        catch
        {
        }

        if (time.ElapsedMilliseconds < 3)
            System.Threading.Thread.Sleep(7);
    }

    async void Play()
    {
        if (pumping || !animations || preview)
            return;
        pumping = true;
        try
        {
            while (!quit && motion != 0)
            {
                await Task.Run((Action)WaitFrame);
                if (quit || IsDisposed || !Visible)
                    break;
                Frame();
            }
        }
        finally
        {
            pumping = false;
        }
    }

    void Animate(int kind)
    {
        if (!animations)
        {
            motion = 0;
            return;
        }

        motion = kind;
        animationStart = Now;
        tick.Interval = 35;
        Play();
    }

    void Dismiss()
    {
        HideNumbers();
        if (previous != null) FinishLayout(false);
        if (!Visible || motion == 2)
            return;
        if (recording >= 0)
            Record(-1);
        bus[PanelLink.Shown] = 2;
        disconnectedAt = 0;
        tip.Hide(this);
        if (!animations)
            Conceal();
        else
            Animate(2);
    }

    void Conceal()
    {
        motion = 0;
        hiddenAt = Now;
        bus[PanelLink.Shown] = 0;
        disconnectedAt = 0;
        if (frost != null)
            frost.Hide();
        Hide();
        tick.Interval = 55;
    }

    void Frame()
    {
        if (motion == 0)
            return;
        float progress = Math.Min(1, (Now - animationStart) / (motion == 1 ? 165f : motion == 2 ? 110f : 125f));
        float t = 1 - (float)Math.Pow(1 - progress, 3);
        if (motion == 2)
            Present(1 - t, (int)(5 * t));
        else if (motion == 1)
            Present(.18f + .82f * t, (int)(8 * (1 - t)));
        else
            Present(.63f + .37f * t);
        if (progress >= 1)
        {
            if (motion == 2)
                Conceal();
            else
            {
                motion = 0;
                tick.Interval = 38;
            }
        }
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (Visible && motion != 2)
            disconnectedAt = Now + 135;
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        disconnectedAt = 0;
    }

    void InvalidateDisplays()
    {
        failedRoutes.Clear();
        attempts = 0;
        remapAt = 0;
        ++scanId; // An older scan may still be blocked on a slow DDC response.
        scanning = true;
        lights.Clear();
        offset = 0;
        if (drag >= 0)
        {
            drag = -1;
            Capture = false;
        }
        if (pressed >= 100) pressed = -1;
        if (focus >= 100) focus = -1;
        if (hover >= 100) hover = -1;
    }

    void OnDisplayChange(object sender, EventArgs e)
    {
        if (!IsHandleCreated || IsDisposed)
            return;
        try
        {
            BeginInvoke(new Action(delegate
            {
                if (IsDisposed || quit) return;
                if (project && Visible)
                {
                    if (previous == null) LoadDisplays();
                    else refreshAt = Now + 350;
                }
                InvalidateDisplays();
                if (Visible)
                {
                    screen = Screen.FromPoint(anchor);
                    pendingSensors = true;
                    remapAt = Now + 900; // retry once when waking monitors have settled
                    Reflow();
                    Draw();
                }
            }));
        }
        catch (InvalidOperationException)
        {
        }
    }

    void Reveal()
    {
        managing = false;
        picking = null;
        project = false;
        editKeys = false;
        opening = true;
        disconnectedAt = 0;
        pressed = hover = focus = drag = -1;
        options = false;
        error = "";
        InvalidateDisplays();
        remapAt = 0;
        if (waiting == 0 || epoch != bus[PanelLink.Epoch]) FetchLevels();
        anchor = Forms.Cursor.Position;
        screen = Screen.FromPoint(anchor);
        // Move the hidden window first so GetDpiForWindow sees the target
        // monitor on first open and when reusing the panel on another screen.
        Bounds = new Rectangle(screen.Bounds.Left + screen.Bounds.Width / 2,
            screen.Bounds.Top + screen.Bounds.Height / 2, 32, 32);
        int enabled;
        animations = !SystemParametersInfo(0x1042, 0, out enabled, 0) || enabled != 0;
        selectedKeys = bus[PanelLink.Keys];
        style = bus[PanelLink.Style];
        lastStats = Now;
        lastIdle = lastTotal = 0;
        cpu = "...";
        Stats();
        Reflow();
        Bounds = new Rectangle(origin, new Size(Px(392), Px(high)));
        motion = 1;
        Draw();
        Present(animations ? .18f : 1, animations ? 8 : 0);
        Show();
        Activate();
        SetForegroundWindow(Handle);
        if (look == 4)
        {
            Frost();
            Draw();
        }

        bus[PanelLink.Shown] = 1;
        opening = false;
        if (first)
        {
            first = false;
            try
            {
                File.WriteAllText(log, "Panel " + Updates.Current.ToString(3) + " - " + names[active] + " - " + looks[look] + " - display after " + unchecked((uint)(Environment.TickCount - bus[PanelLink.Timestamp])) + " ms - " + DateTime.Now.ToString("s"));
            }
            catch
            {
            }
        }

        pendingSensors = true;
        lastZone = Now;
        Animate(1);
        if (motion == 0)
        {
            Present();
            tick.Interval = 38;
        }
    }

    void Step()
    {
        DisplayTick();
        if (quit)
            return;
        if (bus[PanelLink.Online] == 0 || host.HasExited)
        {
            quit = true;
            Close();
            return;
        }

        int cmd = bus[PanelLink.Command];
        if (cmd != 0)
        {
            bus[PanelLink.Command] = 0;
            if (cmd == 2)
                Dismiss();
            else if (!Visible)
                Reveal();
            else if (motion == 2)
            {
                bus[PanelLink.Shown] = 1;
                disconnectedAt = 0;
                Animate(1);
                if (!animations)
                    Present();
                Activate();
                SetForegroundWindow(Handle);
            }
        }

        if (!Visible)
        {
            if (bus[PanelLink.Command] == 0 && Now - hiddenAt >= 5000 && !lights.Exists(x => x.writing))
            {
                bus[PanelLink.Shown] = -1;
                quit = true;
                Close();
            }

            return;
        }

        if (previous != null)
        {
            int left = (int)Math.Max(0, (revertAt - Now + 999) / 1000);
            if (seconds != left)
            {
                seconds = left;
                if (left == 0) FinishLayout(false);
                Draw();
            }
            disconnectedAt = 0;
        }
        if (disconnectedAt > 0 && Now >= disconnectedAt && Forms.Control.MouseButtons == MouseButtons.None)
        {
            disconnectedAt = 0;
            if (!ContainsFocus)
                Dismiss();
        }

        if (!Visible)
            return;
        PollLevels();
        if (pendingSensors && motion == 0)
        {
            pendingSensors = false;
            Scan();
            Zone();
            lastZone = Now;
        }

        bool repaint = false;
        int result = bus[PanelLink.Result];
        if (result != 0 && bus[PanelLink.Assign] == 0)
        {
            bus[PanelLink.Result] = 0;
            bindings = Bindings.Read();
            feedback = result == 1 ? "Saved." : result == -2 ? "In use by another app. Previous keys kept." : result == -1 ? "Duplicate or invalid shortcut." : "Could not save. Previous keys kept.";
            repaint = true;
        }

        if (bus[PanelLink.Update] == 1)
        {
            bus[PanelLink.Update] = 0;
            Stats();
            repaint = true;
        }

        if (bus[PanelLink.Requested] == 0 && style != bus[PanelLink.Style])
        {
            style = bus[PanelLink.Style];
            repaint = taskTab || repaint;
        }

        if (selectedKeys != bus[PanelLink.Keys])
        {
            selectedKeys = bus[PanelLink.Keys];
            repaint = true;
        }

        if (remapAt != 0 && Now >= remapAt && drag < 0 && !scanning)
        {
            remapAt = 0;
            Scan();
        }

        if (Now - lastStats >= 1000)
        {
            lastStats = Now;
            Stats();
            repaint = !options || repaint;
            if (!options && Now - lastZone >= 5000)
            {
                lastZone = Now;
                Zone();
            }
        }

        if (repaint)
            Draw();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!quit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Dismiss();
            return;
        }

        base.OnFormClosing(e);
        if (!e.Cancel && previous != null) FinishLayout(false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            quit = true;
            if (!preview)
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChange;
            tick.Dispose();
            HideNumbers();
            tip.Dispose();
            if (frost != null)
                frost.Dispose();
            FreeFrame();
            foreach (var f in fonts.Values)
                f.Dispose();
            foreach (var b in brushes.Values)
                b.Dispose();
            fmt.Dispose();
        }

        base.Dispose(disposing);
    }

    PowerTray(PanelLink linkData, Process parent)
    {
        bus = linkData;
        host = parent;
        preview = bus == null;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Text = "Power Modes";
        software = !preview && Preferences.Read(dimFile,"0",x=>x=="0" || x=="1")=="1";
        sync = !preview && Preferences.Read(syncFile,"0",x=>x=="0" || x=="1")=="1";
        look = Array.IndexOf(looks, Preferences.Read(lookFile, "System", x => Array.IndexOf(looks, x) >= 0));
        shortcuts = Preferences.Read(keyFile, "1", x => x == "0" || x == "1") == "1";
        taskTab = Preferences.Read(tabFile, "0", x => x == "0" || x == "1") == "1";
        if (!preview)
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChange;
            tick.Tick += delegate
            {
                Step();
            };
        }
    }

    // Fixed samples keep device names, personal shortcuts and live statistics out of screenshots.
    void Preview(string[] args)
    {
        string mode = String.Join(" ", args);
        scale = 2;
        look = mode.Contains("dark") ? 2 : 1;
        options = mode.Contains("menu");
        project = mode.Contains("project");
        managing = mode.Contains("manage");
        if (project)
        {
            for (int i=0; i<(mode.Contains("four") ? 4 : mode.Contains("three") ? 3 : 2); i++)
            {
                bool on = i<3;
                uint hz = i==0 ? 60u : i==1 ? 100u : 144u;
                displays.Add(new PanelLight.Output { Name = new[]{"Laptop","Desk display","Studio display","Studio display"}[i],
                    Active=on, Enabled=on, Primary=i==1, Main=i==1, Width=1920, Height=1080, Hz=hz, Selected=i==2 ? 120u : hz });
            }
            if (mode.Contains("rates"))
            {
                picking = displays[1];
                choices = new List<uint> { 50,59,60,85,100 };
            }
        }
        layoutMode = 3;
        seconds = mode.Contains("confirm") ? 12 : 0;
        editKeys = mode.Contains("edit");
        taskTab = mode.Contains("styles");
        style = 1;
        bindings = (int[])Bindings.Defaults.Clone();
        selectedKeys = 15;
        shortcuts = true;
        active = 1;
        cpu = "12%";
        memory = "48%";
        zone = "46\u00b0C";
        pct = .82f;
        charging = online = true;
        rows = mode.Contains("four") ? 4 : 2;
        high = HeightForRows();
        for (int i = 0; i < rows; i++)
        {
            int level = 78 - 14 * i;
            lights.Add(new Light { device = new PanelLight { Name = i == 0 ? "Laptop" : "Display " + (i + 1), Internal = i == 0, Percent = level }, value = level });
        }

        if (mode.Contains("dim") || mode.Contains("blocked"))
        {
            software = mode.Contains("dim");
            sync = mode.Contains("sync");
            var sample = lights[1];
            sample.device.Percent = -1;
            sample.dim = software;
            sample.value = software ? 62 : -1;
            if (software) desired["sample"] = 62;
        }
        high = HeightForRows();
        Draw();
        string screenName = picking != null ? "Rates" : managing ? "Manage" + displays.Count : project ? seconds > 0 ? "Confirm" : "Project" : editKeys ? "Keys" : options ? "Menu" : taskTab ? "Taskbar" : rows == 4 ? "Four" : "";
        if (mode.Contains("dim") || mode.Contains("blocked")) screenName = sync ? "Sync" : software ? "Dim" : "Blocked";
        bitmap.Save(Path.Combine(root, "Preview" + (dark ? "Dark" : "Light") + screenName + ".png"), ImageFormat.Png);
    }

    public static int RunPanel(string[] args)
    {
        bool test = args[0] == "preview";
        if (!test && (args.Length != 3 || !args[1].StartsWith(@"Local\PowerModes_", StringComparison.Ordinal)))
            return 2;
        using (var parent = test ? null : Process.GetProcessById(int.Parse(args[2])))
        using (var link = test ? null : new PanelLink(args[1]))
        {
            if (!test && (!String.Equals(parent.MainModule.FileName, Forms.Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) || link[PanelLink.Online] != 1))
                return 2;
            using (var panel = new PowerTray(link, parent))
            {
                if (test)
                {
                    panel.Preview(args);
                    return 0;
                }

                System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                bool owner;
                using (var single = new System.Threading.Mutex(false, @"Local\PowerModes_Panel_" + Forms.Application.ExecutablePath.Replace('\\', '_').ToUpperInvariant(), out owner))
                {
                    if (!owner)
                        return 3;
                    panel.Reveal();
                    panel.tick.Start();
                    Application.Run(new ApplicationContext(panel));
                }
            }
        }

        return 0;
    }
}
