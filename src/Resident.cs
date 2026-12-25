// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using Forms = System.Windows.Forms;
using D = System.Drawing;

// The tray and its child exchange status flags, shortcut codes and requests in a session-local mailbox.
sealed partial class PanelLink : IDisposable
{
    public const int Shown = 0, Command = 4, Style = 8, Requested = 12, Keys = 16, KeyChange = 20, Exit = 24, Update = 28, Online = 32, Timestamp = 36, Capture = 40, Assign = 44, Code = 48, Result = 52;
    public string Name;
    readonly MemoryMappedFile map;
    readonly MemoryMappedViewAccessor view;
    public PanelLink(string name)
    {
        Name = name ?? (@"Local\PowerModes_" + Guid.NewGuid().ToString("N"));
        map = name == null ? MemoryMappedFile.CreateNew(Name, Capacity) : MemoryMappedFile.OpenExisting(Name);
        view = map.CreateViewAccessor();
    }

    public int this[int offset]
    {
        get
        {
            return view.ReadInt32(offset);
        }

        set
        {
            view.Write(offset, value);
        }
    }

    public void Dispose()
    {
        view.Dispose();
        map.Dispose();
    }
}

sealed partial class Resident : Forms.NativeWindow, IDisposable
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr context);

    internal static void ConfigureDpi(bool panel)
    {
        // The panel has its own process and draws its layered surface in physical pixels.
        var perMonitorV2 = new IntPtr(-4);
        if (panel && (SetProcessDpiAwarenessContext(perMonitorV2) ||
            SetThreadDpiAwarenessContext(perMonitorV2) != IntPtr.Zero)) return;
        SetProcessDPIAware();
    }
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int pid);
    readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    readonly Forms.Timer timer = new Forms.Timer();
    readonly StyleQueue styles = new StyleQueue();
    readonly EventWaitHandle open;
    readonly string root = Preferences.DataDirectory;
    int[] codes = Bindings.Read();
    bool suspended, enabled;
    readonly string[] names =
    {
        "Gaming",
        "Creator",
        "Everyday",
        "Custom"
    };
    readonly bool[] registered = new bool[4];
    int mask, active = -1, lastStyle, lastDetect;
    Process panel;
    PanelLink link;
    bool downVisible;
    static readonly Guid fast = new Guid("ded574b5-45a0-4f42-8737-46345c09c238"), eco = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
    static readonly Guid[] ac =
    {
        fast,
        fast,
        Guid.Empty
    }, dc =
    {
        fast,
        Guid.Empty,
        eco
    };
    static D.Icon PulseIcon()
    {
        using (var data = typeof(Resident).Assembly.GetManifestResourceStream(Forms.SystemInformation.SmallIconSize.Width > 16 ? "Pulse48.png" : "Pulse16.png"))
        using (var image = new D.Bitmap(data))
        {
            IntPtr h = image.GetHicon();
            try
            {
                return (D.Icon)D.Icon.FromHandle(h).Clone();
            }
            finally
            {
                DestroyIcon(h);
            }
        }
    }

    void ReleaseKeys()
    {
        for (int i = 0; i < 4; i++)
            if (registered[i])
            {
                UnregisterHotKey(Handle, 700 + i);
                registered[i] = false;
            }
    }

    void Keys(bool on)
    {
        enabled = on;
        ReleaseKeys();
        mask = 0;
        string status = on ? "Enabled" : "Off";
        for (int i = 0; i < 4; i++)
        {
            registered[i] = on && RegisterHotKey(Handle, 700 + i, (uint)(0x4000 | (codes[i] >> 8)), (uint)(codes[i] & 255));
            if (registered[i])
                mask |= 1 << i;
            status += "\r\n" + Bindings.Labels[i] + "   " + Bindings.Format(codes[i]) + (on && !registered[i] ? " (in use)" : "");
        }

        if (link != null)
            link[PanelLink.Keys] = mask;
        try
        {
            File.WriteAllText(Path.Combine(root, "Shortcuts-status.txt"), status);
        }
        catch
        {
        }
    }

    void EditKeys()
    {
        int request = link[PanelLink.Assign];
        bool capture = linkCapture() && link[PanelLink.Shown] == 1;
        if (request == 0)
        {
            if (suspended != capture)
            {
                suspended = capture;
                if (capture)
                    ReleaseKeys();
                else
                    Keys(enabled);
            }

            return;
        }

        ReleaseKeys();
        suspended = false;
        int result = 1;
        try
        {
            int[] next = (int[])codes.Clone();
            if (request == 5)
                next = (int[])Bindings.Defaults.Clone();
            else if (request >= 1 && request <= 4)
                next[request - 1] = link[PanelLink.Code];
            else
                result = -1;
            for (int i = 0; i < 4 && result == 1; i++)
            {
                int c = next[i];
                if (!Bindings.Allowed(c) || Array.IndexOf(next, c) != i)
                {
                    result = -1;
                    break;
                }

                if (request == 5 || request == i + 1)
                {
                    if (!RegisterHotKey(Handle, 720, (uint)(0x4000 | (c >> 8)), (uint)(c & 255)))
                    {
                        result = -2;
                        break;
                    }

                    UnregisterHotKey(Handle, 720);
                }
            }

            if (result == 1)
            {
                Bindings.Save(next);
                codes = next;
            }
        }
        catch
        {
            result = -3;
        }

        link[PanelLink.Capture] = 0;
        Keys(enabled);
        link[PanelLink.Result] = result;
        link[PanelLink.Assign] = 0;
    }

    void Detect()
    {
        lastDetect = Environment.TickCount;
        int m = 3;
        try
        {
            var a = LaptopPower.AC();
            var d = LaptopPower.DC();
            for (int i = 0; i < 3; i++)
                if (ac[i] == a && dc[i] == d)
                    m = i;
        }
        catch
        {
        }

        if (active == m)
            return;
        active = m;
        tray.Text = "Power modes  |  " + names[m] + "  -  Click to switch";
    }

    protected override void WndProc(ref Forms.Message msg)
    {
        // Explorer can disappear before the tray's normal Dispose runs.
        const int WM_QUERYENDSESSION = 0x0011, WM_ENDSESSION = 0x0016;
        int eventCode = unchecked((int)msg.WParam.ToInt64());
        if (msg.Msg == 0x7e || (msg.Msg == 0x219 && eventCode == 7) ||
            (msg.Msg == 0x218 && (eventCode == 4 || eventCode == 7 || eventCode == 18)))
            ResetLevels();
        if (msg.Msg == WM_QUERYENDSESSION)
        {
            timer.Stop();
            msg.Result = new IntPtr(1);
            return;
        }
        if (msg.Msg == WM_ENDSESSION)
        {
            if (msg.WParam != IntPtr.Zero)
            {
                timer.Stop();
                ResetLevels();
                styles.EndSession();
            }
            else timer.Start(); // Shutdown was cancelled.
            msg.Result = IntPtr.Zero;
            return;
        }
        if (msg.Msg == 0x312)
        {
            int i = msg.WParam.ToInt32() - 700;
            if (i >= 0 && i < 4 && registered[i] && linkCapture() == false)
            {
                if (i == 3)
                    Toggle(false);
                else
                    try
                    {
                        LaptopPower.Apply(ac[i], dc[i]);
                        Detect();
                        if (link != null)
                            link[PanelLink.Update] = 1;
                    }
                    catch (Exception ex)
                    {
                        Forms.MessageBox.Show(ex.Message, "Power modes");
                    }

                return;
            }
        }

        base.WndProc(ref msg);
    }

    bool linkCapture()
    {
        return link != null && link[PanelLink.Capture] != 0;
    }

    void Disconnect()
    {
        if (suspended)
        {
            suspended = false;
            Keys(enabled);
        }

        if (link != null)
        {
            link[PanelLink.Online] = 0;
            link.Dispose();
            link = null;
        }

        if (panel != null)
        {
            panel.Dispose();
            panel = null;
        }

        styles.PanelPid = 0;
        timer.Interval = 250;
    }

    void StyleStatus()
    {
        if (link != null)
            link[PanelLink.Style] = styles.Status;
    }

    void Toggle(bool onlyOpen)
    {
        try
        {
            if (panel != null && panel.HasExited)
                Disconnect();
            if (panel != null)
            {
                int state = link[PanelLink.Shown];
                int pending = link[PanelLink.Command];
                bool shown = pending == 1 || pending == 0 && (state == 1 || state == 3);
                if (onlyOpen && shown)
                    return;
                AllowSetForegroundWindow(panel.Id);
                link[PanelLink.Command] = !onlyOpen && shown ? 2 : 1;
                return;
            }

            link = new PanelLink(null);
            ReportLevels();
            link[PanelLink.Shown] = 3;
            link[PanelLink.Online] = 1;
            link[PanelLink.Keys] = mask;
            StyleStatus();
            link[PanelLink.Timestamp] = Environment.TickCount;
            panel = Process.Start(new ProcessStartInfo(Forms.Application.ExecutablePath, "panel " + link.Name + " " + Process.GetCurrentProcess().Id) { UseShellExecute = false, WorkingDirectory = root });
            styles.PanelPid = (uint)panel.Id;
            AllowSetForegroundWindow(panel.Id);
            timer.Interval = 80;
        }
        catch (Exception ex)
        {
            Disconnect();
            Forms.MessageBox.Show(ex.Message, "Power Modes");
        }
    }

    Process updateWorker;
    DateTime nextCheck = DateTime.UtcNow.AddSeconds(30);
    void CheckUpdates()
    {
        try
        {
            if (updateWorker != null)
            {
                if (!updateWorker.HasExited) return;
                using (var finished = updateWorker)
                {
                    updateWorker = null;
                    if (finished.ExitCode == 10)
                        tray.ShowBalloonTip(8000,"Power Modes update available","Click to update or set a reminder.",Forms.ToolTipIcon.Info);
                }
            }
            if (DateTime.UtcNow < nextCheck) return;
            nextCheck = DateTime.UtcNow.AddMinutes(5);
            if (Updates.CheckDue()) updateWorker = Updates.Start("updates-silent");
        }
        catch { nextCheck = DateTime.UtcNow.AddMinutes(5); }
    }

    void Pump()
    {
        CheckUpdates();
        if (open.WaitOne(0))
            Toggle(true);
        int now = Environment.TickCount;
        if (link != null)
        {
            ApplyLevels();
            if (link[PanelLink.Exit] == 1)
            {
                Forms.Application.ExitThread();
                return;
            }

            if (panel.HasExited)
            {
                bool pending = link[PanelLink.Command] == 1;
                Disconnect();
                if (pending)
                    Toggle(true);
            }
            else
            {
                int change = link[PanelLink.KeyChange];
                if (change != 0)
                {
                    link[PanelLink.KeyChange] = 0;
                    Keys(change == 1);
                }

                EditKeys();
                int request = link[PanelLink.Requested];
                if (request >= 1 && request <= 5)
                {
                    styles.Refresh(request - 1);
                    StyleStatus();
                    if (link[PanelLink.Requested] == request)
                        link[PanelLink.Requested] = 0;
                }

                if (link[PanelLink.Update] == 2)
                {
                    Detect();
                    link[PanelLink.Update] = 0;
                }
            }
        }

        // Publish worker completion on the next panel tick, even when a
        // different panel was opened while Explorer was busy.
        if (link != null && link[PanelLink.Style] != styles.Status) StyleStatus();
        if (unchecked((uint)(now - lastStyle)) >= 1000)
        {
            styles.Refresh();
            StyleStatus();
            lastStyle = now;
        }

        if (unchecked((uint)(now - lastDetect)) >= 5000)
            Detect();
    }

    Resident(EventWaitHandle request)
    {
        open = request;
        // A message-only window misses session broadcasts. Keep this top-level window hidden.
        CreateHandle(new Forms.CreateParams { Caption = "Power Modes tray" });
        tray.Icon = PulseIcon();
        Detect();
        tray.MouseDown += delegate
        {
            downVisible = link != null && link[PanelLink.Shown] == 1;
        };
        tray.MouseUp += delegate (object sender, Forms.MouseEventArgs e)
        {
            if (e.Button != Forms.MouseButtons.Left && e.Button != Forms.MouseButtons.Right)
                return;
            if (downVisible && link != null)
            {
                link[PanelLink.Command] = 2;
                downVisible = false;
                return;
            }

            Toggle(false);
        };
        tray.Visible = true;
        tray.BalloonTipClicked += delegate { try { using (Updates.Start("updates")) { } } catch { } };
        try
        {
            if (Updates.FirstAfterUpgrade())
                tray.ShowBalloonTip(8000,"What's new in Power Modes " + Updates.Current.ToString(3),"Rescan displays, sync brightness and try optional software dimming.",Forms.ToolTipIcon.Info);
        }
        catch { }
        Keys(Preferences.Read(Path.Combine(root, "Shortcuts.enabled"), "1", s => s == "0" || s == "1") == "1");
        lastStyle = unchecked(Environment.TickCount - 1200);
        timer.Interval = 250;
        timer.Tick += delegate
        {
            Pump();
        };
        timer.Start();
    }

    public void Dispose()
    {
        ResetLevels();
        timer.Dispose();
        if (updateWorker != null) updateWorker.Dispose();
        Disconnect();
        styles.Dispose();
        for (int i = 0; i < 4; i++)
            if (registered[i])
                UnregisterHotKey(Handle, 700 + i);
        tray.Visible = false;
        var icon = tray.Icon;
        tray.Dispose();
        if (icon != null)
            icon.Dispose();
        DestroyHandle();
    }

    [STAThread]
    public static int Main(string[] args)
    {
        ConfigureDpi(args.Length > 0 && args[0] == "panel");
        try
        {
            if (args.Length == 1 && (args[0] == "updates" || args[0] == "updates-silent"))
                return Updates.Run(args[0] == "updates-silent");
            if (args.Length > 0 && (args[0] == "preview" || args[0] == "panel"))
                return PanelMain(args);
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LeyzuPowerTray_v1", out first))
            {
                if (!first)
                {
#if STORE
                    if (Array.IndexOf(args, "--startup") < 0) signal.Set();
#else
                    signal.Set();
#endif
                    return 0;
                }

                using (var host = new Resident(signal))
                {
#if STORE
                    if (Array.IndexOf(args, "--startup") < 0)
#else
                    if (Array.IndexOf(args, "show") >= 0)
#endif
                        signal.Set();
                    try
                    {
                        File.WriteAllText(Path.Combine(host.root, "PowerTray-status.txt"), "Tray " + Updates.Current.ToString(3) + " ready " + DateTime.Now.ToString("s"));
                    }
                    catch
                    {
                    }

                    Forms.Application.Run();
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(Preferences.DataDirectory, "PowerTray-status.txt"), ex.GetType().Name + " " + ex.HResult.ToString("X"));
            return 1;
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int PanelMain(string[] args)
    {
        return PowerTray.RunPanel(args);
    }
}
