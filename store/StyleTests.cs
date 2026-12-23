// SPDX-License-Identifier: GPL-3.0-only
// Replaces only Connect in a temporary copy of TaskbarStyles.cs.
    sealed class Recorder : ITaskbarAppearanceService
    {
        public int clear, acrylic, blur, restores, borders;
        public bool fail, failRestore;
        public void SetTaskbarAppearance(IntPtr h, int brush, uint color)
        {
            if (fail) throw new InvalidOperationException();
            clear++;
        }
        public void SetTaskbarBlur(IntPtr h, uint color, float radius)
        {
            if (radius == 10f) acrylic++;
            if (radius == 6f) blur++;
        }
        public void SetTaskbarBorderVisibility(IntPtr h, int state) { borders++; }
        public void ReturnTaskbarToDefaultAppearance(IntPtr h) {}
        public void RestoreAllTaskbarsToDefaultWhenProcessDies(uint pid) {}
        public void RestoreAllTaskbarsToDefault()
        {
            restores++;
            if (failRestore) throw new InvalidOperationException();
        }
    }
    static int connects;
    static readonly ManualResetEvent entered = new ManualResetEvent(false);
    static readonly ManualResetEvent release = new ManualResetEvent(false);
    static volatile bool delay, failConnect;
    static Recorder mock;
    void Connect(IntPtr bar, uint owner)
    {
        connects++;
        if (File.ReadAllText(prefs) != "active") throw new InvalidOperationException();
        if (delay)
        {
            entered.Set();
            if (!release.WaitOne(6000)) throw new TimeoutException("Test guard");
            if (failConnect) throw new COMException("Test timeout", unchecked((int)0x80070102));
        }
        service = mock = new Recorder();
        main = bar;
        shell = owner;
    }
    static void Check(bool value, string label)
    {
        if (!value) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }
    static void Await(StyleQueue q, int target)
    {
        var sw = Stopwatch.StartNew();
        while (q.Status != target && sw.ElapsedMilliseconds < 3000) Thread.Sleep(5);
        if (q.Status != target) throw new Exception("Expected " + target + ", got " + q.Status);
    }
    static void TestQueue()
    {
        File.WriteAllText(prefs, "Windows");
        using (var q = new StyleQueue())
        {
            int count = connects;
            for (int i = 0; i < 100; i++) q.Refresh();
            Check(q.Status == 4 && connects == count, "No connection while using Windows defaults");
            for (int round = 1; round <= 3; round++)
            {
                entered.Reset(); release.Reset();
                delay = failConnect = true;
                var sw = Stopwatch.StartNew();
                q.Refresh(1);
                Check(entered.WaitOne(2000), "Worker started " + round);
                for (int i = 0; i < 1000; i++)
                {
                    q.PanelPid = (uint)i;
                    q.Refresh(i % 4);
                    q.Refresh();
                    if (q.Status != StyleQueue.Applying) throw new Exception("False success");
                }
                Check(sw.ElapsedMilliseconds < 1500 && connects == count + round,
                    "Tray responsive with 1000 clicks while blocked " + round + " (" + sw.ElapsedMilliseconds + " ms)");
                release.Set();
                Await(q, StyleQueue.TimedOut);
                for (int i = 0; i < 100; ++i) q.Refresh();
                Check(File.ReadAllText(prefs) == "paused" && connects == count + round, "Timeout stays paused " + round);
            }
            entered.Reset(); release.Reset(); failConnect = false;
            q.Refresh(1);
            Check(entered.WaitOne(2000), "Manual retry");
            q.Refresh(2); q.Refresh(3);
            release.Set();
            Await(q, 3);
            Check(mock.blur > 0 && mock.acrylic == 0, "Latest click wins");
            q.Refresh(4); Await(q, 4);
            entered.Reset(); release.Reset(); failConnect = true;
            q.Refresh(1);
            Check(entered.WaitOne(2000), "Pending reset");
            q.Refresh(4);
            release.Set(); Await(q, 4);
            Check(File.ReadAllText(prefs) == "Windows", "Windows reset survives failed connection");
            delay = failConnect = false;
            q.Refresh(2); Await(q, 2);
            q.EndSession();
            Check(new TaskbarStyles().Mode == 2, "Worker saves confirmed selection on shutdown");
        }
        File.WriteAllText(prefs, "Windows");
        using (var q = new StyleQueue())
        {
            entered.Reset(); release.Reset(); delay = failConnect = true;
            q.Refresh(1);
            Check(entered.WaitOne(2000), "Shutdown during blocked connection");
            var sw = Stopwatch.StartNew();
            q.EndSession();
            Check(sw.ElapsedMilliseconds < 1500 && File.ReadAllText(prefs) == "active", "Bounded shutdown without false resume");
            release.Set();
            Await(q, StyleQueue.TimedOut);
        }
        bool rejected = false;
        try { VerifyComponent(new MemoryStream(new byte[50])); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, "Reject modified taskbar component");
    }
    static int Main()
    {
        try
        {
            var t = new TaskbarStyles();
            t.Refresh();
            Check(t.Mode == 4 && t.Ready && connects == 0, "Default without connection");
            t.Refresh(0);
            int count = t.previous.Count;
            Check(t.Ready && count > 0 && mock.clear + mock.acrylic == count, "Dynamic on " + count + " taskbar(s)");
            int c = mock.clear, a = mock.acrylic;
            t.Refresh(1);
            Check(mock.clear == c + count, "Clear");
            t.Refresh(2);
            Check(mock.acrylic == a + count, "Acrylic");
            t.Refresh(3);
            Check(mock.blur == count && mock.borders == count * 4, "Blur and border handling");
            t.Refresh(4);
            Check(mock.restores == 1 && t.service == null && t.Mode == 4, "Windows reset");
            t.Refresh(1);
            t.Dispose();
            Check(mock.restores == 1 && new TaskbarStyles().Mode == 1, "Restore on exit and resume after clean exit");
            t = new TaskbarStyles();
            t.Refresh();
            Check(t.Ready && t.Mode == 1, "Automatic resume");
            t.shell++;
            t.Refresh();
            int before = connects;
            for (int i = 0; i < 60; i++) t.Refresh();
            Check(!t.Ready && t.Mode == 4 && connects == before && mock.restores == 1, "Explorer restart pauses automatic refresh");
            t.Refresh(2);
            Check(t.Ready && connects == before + 1, "Explicit retry");
            mock.fail = true;
            t.Refresh(1);
            Check(!t.Ready && t.Mode == 4 && mock.restores == 1, "Failure restores and pauses");
            t.Refresh(1);
            mock.failRestore = true;
            t.Dispose();
            Check(new TaskbarStyles().Mode == 4, "Failed cleanup cannot resume");
            for (int mode = 0; mode <= 4; mode++)
            {
                t = new TaskbarStyles();
                t.Refresh(mode);
                Check(t.Ready && t.Mode == mode, "Selected style " + mode);
                t.EndSession();
                t.Refresh((mode + 1) % 5);
                t.Dispose();
                t = new TaskbarStyles();
                Check(t.Mode == mode, "Confirmed shutdown persisted style " + mode);
                if (mode != 4)
                {
                    Check(t.WaitingForShell(0, 1) && t.WaitingForShell(1, 0)
                        && !t.WaitingForShell(1, 2), "Wait only for missing handles");
                    for (int i = 2; i < 30; ++i)
                        if (!t.WaitingForShell(0, 0)) throw new Exception("Early timeout");
                    Check(!t.WaitingForShell(0, 0), "Bounded startup wait");
                }
                t.Refresh();
                Check(t.Ready && t.Mode == mode, "Sign-in restored style " + mode);
                t.Dispose();
            }
            t = new TaskbarStyles();
            t.Refresh(1);
            t.Refresh(3);
            t.EndSession();
            Check(new TaskbarStyles().Mode == 3, "Last selection survives without Dispose");
            t.Dispose();
            t = new TaskbarStyles();
            t.Refresh();
            t.shell++;
            t.Refresh();
            t.EndSession();
            Check(File.ReadAllText(prefs) == "paused", "Session end preserves crash protection");
            t.Dispose();
            foreach (var value in new[] { "1|old-build", "active", "bad", "paused" })
            {
                File.WriteAllText(prefs, value);
                File.WriteAllText(prefs + ".bak", "1|" + t.version);
                before = connects;
                t = new TaskbarStyles();
                t.Refresh();
                Check(t.Mode == 4 && !t.Ready && connects == before, "Safe startup for " + value);
            }
            TestQueue();
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }
