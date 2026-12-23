// SPDX-License-Identifier: GPL-3.0-only
// Power Modes. Taskbar-only client for the signed ExplorerTAP 2026.4 component.
// Interface: https://github.com/TranslucentTB/TranslucentTB/tree/2026.4/ExplorerTAP
using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

// The shell service may take 35 seconds to answer. Never run its COM calls
// on the tray's message pump, and never let two workers own the service.
sealed class StyleQueue : IDisposable
{
    public const int Paused = -1, Applying = -2, TimedOut = -3, Conflict = -4;
    readonly TaskbarStyles engine = new TaskbarStyles();
    readonly object gate = new object();
    Thread worker;
    const int Idle = -2, Poll = -1;
    int pending = Idle, status;
    bool running, stopping, endSession;
    public uint PanelPid { set { engine.PanelPid = value; } }
    public int Status { get { lock (gate) return status; } }

    public StyleQueue()
    {
        status = engine.Ready ? engine.Mode : engine.Mode == 4 ? Paused : Applying;
    }

    public void Refresh(int request = Poll)
    {
        if (request < Poll || request > 4) return;
        lock (gate)
        {
            if (stopping) return;
            if (request == Poll)
            {
                if (running || pending != Idle || status == 4 || (status < 0 && status != Applying)) return;
            }
            else
            {
                // Keep only the last click. Never acknowledge the style before it succeeds.
                status = Applying;
            }
            pending = request;
            if (worker == null)
            {
                worker = new Thread(Run) { IsBackground = true, Name = "Power Modes taskbar" };
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
            }
            Monitor.Pulse(gate);
        }
    }

    void Run()
    {
        try
        {
            for (;;)
            {
                int request;
                lock (gate)
                {
                    while (!stopping && pending == Idle) Monitor.Wait(gate);
                    if (stopping) break;
                    request = pending;
                    pending = Idle;
                    running = true;
                }
                engine.Refresh(request);
                lock (gate)
                {
                    running = false;
                    // A failed connection cancels queued retries, not a Windows reset.
                    if (!engine.Ready && engine.Mode == 4 && pending != 4) pending = Idle;
                    if (pending == Idle)
                        status = engine.Ready ? engine.Mode : engine.Mode == 4 ? engine.Failure : Applying;
                }
            }
            if (endSession) engine.EndSession();
        }
        finally { engine.Dispose(); }
    }

    void Stop(bool ending)
    {
        Thread thread;
        lock (gate)
        {
            if (stopping) return;
            stopping = true;
            endSession = ending;
            thread = worker;
            Monitor.Pulse(gate);
        }
        // A blocked native call cannot be cancelled safely. The background
        // thread must not hold up sign-out. An incomplete session stays paused.
        if (thread != null) thread.Join(400);
        else engine.Dispose();
    }
    public void EndSession() { Stop(true); }
    public void Dispose() { Stop(false); }
}

sealed class TaskbarStyles : IDisposable
{
    [ComImport, Guid("5bcf9150-c28a-4ef2-913c-4c3ea2f5ead0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarAppearanceService
    {
        void SetTaskbarAppearance(IntPtr bar, int brush, uint abgr);
        void SetTaskbarBlur(IntPtr bar, uint abgr, float amount);
        void ReturnTaskbarToDefaultAppearance(IntPtr bar);
        void SetTaskbarBorderVisibility(IntPtr bar, int visible);
        void RestoreAllTaskbarsToDefault();
        void RestoreAllTaskbarsToDefaultWhenProcessDies(uint pid);
    }

    [DllImport("ExplorerTAP.dll", EntryPoint = "InjectExplorerTAP", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]
    static extern int ConnectTaskbar(IntPtr shellTaskbar, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out ITaskbarAppearanceService service);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string type, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string name);
    [DllImport("user32.dll")]
    static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int Long(IntPtr hwnd, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
    delegate bool Visitor(IntPtr h, IntPtr p);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(Visitor cb, IntPtr p);
    static readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string prefs = Path.Combine(Preferences.DataDirectory, "Taskbar.session");
    readonly string version;
    bool armed, ending;
    int startupWait;

    // Only a clean exit on the same Explorer build permits automatic reuse.
    // Never read a backup here: it could resurrect an older opt-in.
    static int Resume(string path, string build)
    {
        if (!File.Exists(path)) return 4;
        string value = File.ReadAllText(path);
        if (value == "Windows") return 4;
        if (value.Length > 0 && value[0] >= '0' && value[0] <= '3'
            && value == value[0] + "|" + build) return value[0] - '0';
        return -1;
    }

    void Pause()
    {
        Mode = 4;
        Ready = false;
        armed = false;
        try { Preferences.Save(prefs, "paused"); }
        catch (Exception e) { Report("Pause: " + e.GetType().Name); }
    }
    static readonly string status = Path.Combine(Preferences.DataDirectory, "Taskbar-status.txt");
    readonly uint pid = (uint)Process.GetCurrentProcess().Id;
    static uint Owner(IntPtr h)
    {
        uint p;
        GetWindowThreadProcessId(h, out p);
        return p;
    }

    ITaskbarAppearanceService service;
    IntPtr main;
    uint shell;
    Dictionary<IntPtr, int> previous = new Dictionary<IntPtr, int>();
    public volatile uint PanelPid;
    public int Failure = StyleQueue.Paused;
    public int Mode { get; private set; }

    public string Note = "Starting taskbar styles...";
    public bool Ready { get; private set; }

    bool busy;
    string last = "";
    public TaskbarStyles()
    {
        Mode = 4;
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            version = FileVersionInfo.GetVersionInfo(path).FileVersion;
            if (String.IsNullOrEmpty(version)) throw new InvalidDataException();
            int saved = Resume(prefs, version);
            if (saved < 0) { Pause(); return; }
            Mode = saved;
            Ready = saved == 4;
        }
        catch (Exception e) { Pause(); Report(e.GetType().Name); }
    }

    void Report(string msg)
    {
        if (last == msg)
            return;
        last = msg;
        try
        {
            File.WriteAllText(status, DateTime.Now.ToString("s") + " " + msg);
        }
        catch
        {
        }
    }

    const string ComponentHash = "EE4051D9E1805DC9B940CAA77816423F9CBA31A9F9B5EA51DB840405D365D19C";
    static void VerifyComponent(Stream file)
    {
        using (var sha = SHA256.Create())
            if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != ComponentHash)
                throw new InvalidDataException("Taskbar component integrity check failed.");
        file.Position = 0;
    }

#if STORE
    // Like TranslucentTB 2026.4, account for WindowsApps being private to
    // the package. Use only the bundled, pinned dependency and private cache.
    // Do not change permissions, search paths or the installed package.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern uint GetModuleFileName(IntPtr module, StringBuilder name, int size);
    static IntPtr packageLibrary;
    static void PrepareComponent(Stream source)
    {
        if (packageLibrary != IntPtr.Zero) return;
        string cache = Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path;
        if ((File.GetAttributes(cache) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
        string folder = Path.Combine(cache, "Taskbar-" + ComponentHash.Substring(0, 16));
        Directory.CreateDirectory(folder);
        if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
        string path = Path.Combine(folder, "ExplorerTAP.dll");
        if (!File.Exists(path))
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                source.CopyTo(output);
                output.Flush(true);
            }
            File.Move(temp, path);
        }
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
        using (var cached = File.OpenRead(path))
        {
            if (cached.Length != source.Length) throw new InvalidDataException();
            VerifyComponent(cached);
            // Keep the validated module resident for the lifetime of the tray.
            const uint System32Only = 0x800;
            IntPtr module = LoadLibraryEx(path, IntPtr.Zero, System32Only);
            if (module == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            var loaded = new StringBuilder(32768);
            if (GetModuleFileName(module, loaded, loaded.Capacity) == 0 ||
                !String.Equals(path, loaded.ToString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            packageLibrary = module;
        }
    }
#endif

    void Connect(IntPtr bar, uint owner)
    {
        using (var e = Process.GetProcessById((int)owner))
        {
            if (!String.Equals(e.MainModule.FileName, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Shell");
        }

        foreach (var process in Process.GetProcessesByName("TranslucentTB"))
            using (process)
            {
                if (process.SessionId == Process.GetCurrentProcess().SessionId)
                    throw new InvalidOperationException("Conflict");
            }

        using (var f = File.OpenRead(Path.Combine(root, "ExplorerTAP.dll")))
        {
            VerifyComponent(f);
#if STORE
            PrepareComponent(f);
#endif
            Guid iid = typeof(ITaskbarAppearanceService).GUID;
            ITaskbarAppearanceService client;
            Marshal.ThrowExceptionForHR(ConnectTaskbar(bar, ref iid, out client));
            client.RestoreAllTaskbarsToDefaultWhenProcessDies(pid);
            service = client;
            main = bar;
            shell = owner;
        }
    }

    HashSet<IntPtr> Occupied()
    {
        var used = new HashSet<IntPtr>();
        var name = new StringBuilder(256);
        EnumWindows(delegate (IntPtr h, IntPtr data)
        {
            uint process = Owner(h);
            if (!IsWindowVisible(h) || IsIconic(h) || process == pid || process == PanelPid || (Long(h, -20) & 0x08000080) != 0)
                return true;
            int hidden;
            if (DwmGetWindowAttribute(h, 14, out hidden, 4) == 0 && hidden != 0)
                return true;
            GetClassName(h, name, 256);
            switch (name.ToString())
            {
                case "Progman":
                case "WorkerW":
                case "Shell_TrayWnd":
                case "Shell_SecondaryTrayWnd":
                case "Windows.UI.Core.CoreWindow":
                case "XamlExplorerHostIslandWindow":
                case "MultitaskingViewFrame":
                    return true;
            }

            if ((Long(h, -16) & 0x00C00000) == 0 && (Long(h, -20) & 0x40000) == 0 && h != GetForegroundWindow())
                return true;
            used.Add(MonitorFromWindow(h, 0));
            return true;
        }, IntPtr.Zero);
        return used;
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    // The tray pumps once per second. Only defer the initial automatic
    // connection while Windows is still creating the desktop or taskbar.
    bool WaitingForShell(uint owner, uint desktop)
    {
        if (armed || Ready || (owner != 0 && desktop != 0) || startupWait >= 30)
            return false;
        startupWait++;
        return true;
    }

    public void Refresh(int request = -1)
    {
        if (busy || ending)
            return;
        if (request < 0 && Mode == 4) return;
        if (request > 4 || request < -1) return;
        busy = true;
        try
        {
            int style = request < 0 ? Mode : request;
            if (style == 4)
            {
                Failure = StyleQueue.Paused;
                bool restored = Release(true);
                armed = false;
                Mode = 4;
                Preferences.Save(prefs, "Windows");
                Ready = restored;
                Report(restored ? "Windows default" : "Restore failed");
                return;
            }
            if (String.IsNullOrEmpty(version)) throw new InvalidDataException();
            IntPtr bar = FindWindow("Shell_TrayWnd", null);
            uint owner = Owner(bar);
            uint desktop = Owner(GetShellWindow());
            if (request < 0 && WaitingForShell(owner, desktop))
                return;
            if (owner == 0 || owner != desktop)
                throw new InvalidOperationException("Shell");
            if (!armed)
            {
                // Write before contacting Explorer, even on automatic resume.
                Preferences.Save(prefs, "active");
                armed = true;
            }
            if (shell != 0 && (shell != owner || main != bar))
                throw new InvalidOperationException("Explorer restarted");
            if (main != bar || shell != owner)
                Release(false);
            if (service == null)
            {
                Report("Connecting | Mode " + style + " | Explorer " + owner);
                Connect(bar, owner);
            }
            var bars = new List<IntPtr>
            {
                bar
            };
            IntPtr second = IntPtr.Zero;
            while (bars.Count < 16 && (second = FindWindowEx(IntPtr.Zero, second, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            {
                if (Owner(second) == owner)
                    bars.Add(second);
            }

            if (request < 0 && style != 0 && Ready && service != null && bars.Count == previous.Count && bars.TrueForAll(h => previous.ContainsKey(h)))
                return;
            var used = style == 0 ? Occupied() : null;
            bool changed = bars.Count != previous.Count;
            var next = new Dictionary<IntPtr, int>();
            var summary = new StringBuilder("Mode " + style + " | Explorer " + owner);
            foreach (var h in bars)
            {
                int action = style == 0 ? (used.Contains(MonitorFromWindow(h, 2)) ? 2 : 1) : style;
                int prev;
                if (changed || request >= 0 || !previous.TryGetValue(h, out prev) || prev != action)
                {
                    if (action == 4)
                    {
                        if (service != null)
                            service.ReturnTaskbarToDefaultAppearance(h);
                    }
                    else
                    {
                        // Frosted preset uses a tinted blur: the stock acrylic brush can render clear on 26H2.
                        if (action == 2)
                            service.SetTaskbarBlur(h, 0x63412D20U, 10f);
                        else if (action == 3)
                            service.SetTaskbarBlur(h, 0x24433022U, 6f);
                        else
                            service.SetTaskbarAppearance(h, 1, 0U);
                        service.SetTaskbarBorderVisibility(h, 0);
                    }
                }

                next[h] = action;
                summary.Append(" | " + h + "=" + action);
            }

            previous = next;
            Mode = style;
            Ready = true;
            Note = bars.Count == 1 ? "1 taskbar" : "All " + bars.Count + " taskbars";
            Note += "  \u00b7  " + (style == 4 ? "Windows default" : "Power Modes");
            Report(summary.ToString());
        }
        catch (Exception e)
        {
            Ready = false;
            Pause();
            Failure = e.HResult == unchecked((int)0x80070102) ? StyleQueue.TimedOut
                : e.Message == "Conflict" ? StyleQueue.Conflict : StyleQueue.Paused;
            Note = e.Message == "Conflict" ? "Close TranslucentTB, then retry." : "Style unavailable. Click a style to retry.";
            Report(e.GetType().Name + " " + e.HResult.ToString("X"));
            Release(true);
        }
        finally
        {
            busy = false;
        }
    }

    bool Release(bool restore)
    {
        bool restored = true;
        if (service != null)
        {
            if (restore)
                try
                {
                    service.RestoreAllTaskbarsToDefault();
                }
                catch
                {
                    restored = false;
                }

            try
            {
                Marshal.ReleaseComObject(service);
            }
            catch
            {
            }

            service = null;
        }

        previous.Clear();
        main = IntPtr.Zero;
        shell = 0;
        return restored;
    }

    // WM_ENDSESSION is the last reliable opportunity to persist a confirmed
    // preference. Avoid calling a potentially shutting-down Explorer here.
    public void EndSession()
    {
        ending = true;
        if (busy || !Ready || !armed) return;
        SaveSelection();
    }

    void SaveSelection()
    {
        armed = false;
        try { Preferences.Save(prefs, Mode + "|" + version); }
        catch (Exception e) { Pause(); Report(e.GetType().Name); }
    }

    public void Dispose()
    {
        if (ending) { Release(false); return; }
        if (!Release(true)) { Pause(); return; }
        if (armed) SaveSelection();
    }
}
