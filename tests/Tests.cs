// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;

static class Tests
{
    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static bool Same(string first, string second)
    {
        return File.ReadAllBytes(first).SequenceEqual(File.ReadAllBytes(second));
    }

    static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL " + ex);
            return 1;
        }
    }

    static void Run(string[] args)
    {
        DisplayTests.Run();
        if (args.Length > 1 && args[1] == "True")
            foreach (int seed in new[] { 41, 223, 1920, 2026, 10001 })
                DisplayStress.Run(seed, 10000);
        string root = AppDomain.CurrentDomain.BaseDirectory;
        var installed = new Version(2,3,3,3);
        var released = AssemblyName.GetAssemblyName(Path.Combine(args[0],"PowerTray.exe")).Version;
        Check(Updates.ParseTag("v2.3.6") == released, "Desktop build matches release tag");
        Check(Updates.ParseTag("v2.3.3-build.3") == installed, "Previous build");
        Check(Updates.ParseTag("v2.3.3") < installed && Updates.ParseTag("v2.3.4") > installed, "Version ordering");
        Check(Updates.ParseTag("v2.3.4/../../") == null && Updates.ParseTag("v2.3.4?x") == null, "Reject invalid tags");
        string feed = "[{\"tag_name\":\"v4.0.0\",\"draft\":true},{\"tag_name\":\"v2.3.3-build.4\",\"prerelease\":true},{\"tag_name\":\"v2.3.1\"}]";
        using (var json = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(feed)))
        {
            Check(Updates.FindUpdate(json, installed) == "v2.3.3-build.4", "Ignore draft, select newer pre-release");
            json.Position=0;
            Check(Updates.FindUpdate(json, released) == null, "Do not offer build 4 to itself");
            json.Position=0;
            Check(Updates.FindUpdate(json, new Version(2,3,4,0)) == null, "Do not prompt for older versions");
        }
        using (var patch = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("[{\"tag_name\":\"v2.3.6\",\"prerelease\":true}]")))
        {
            Check(Updates.FindUpdate(patch, new Version(2,3,5,0)) == "v2.3.6", "Offer the panel patch to 2.3.5");
            patch.Position = 0;
            Check(Updates.FindUpdate(patch, released) == null, "Do not offer the current version again");
        }
        long now = DateTime.UtcNow.Ticks;
        Check(!Updates.Due(now, now-TimeSpan.TicksPerDay+1) && Updates.Due(now, now-TimeSpan.TicksPerDay), "24-hour reminder boundary");
        Check(Updates.Due(now, 0) && Updates.Due(now, now+1), "First check and clock recovery");
        Check(!Updates.FirstAfterUpgrade() && !Updates.FirstAfterUpgrade(), "No repeated welcome");
        File.WriteAllText(Path.Combine(root,"Updates.version"),"2.3.2.0");
        Check(Updates.FirstAfterUpgrade() && !Updates.FirstAfterUpgrade(), "One-time upgrade notice");
        File.WriteAllText(Path.Combine(root,"Updates.off"),"1");
        Check(!Updates.CheckDue(), "Opt out of background checks");
        string app = Path.Combine(root, "app");
        string path = Path.Combine(app, "Panel.appearance");
        Assembly installer = Assembly.LoadFile(Path.Combine(args[0], "PowerModes-Setup-x64.exe"));
        Type setup = installer.GetType("Setup", true);
        var install = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>),
            setup.GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic));
        install(app);
        var payload = installer.GetManifestResourceNames();
        Check(payload.Length == 8 && payload.All(x => File.Exists(Path.Combine(app, x))), "Installer manifest");
        Check(Same(Path.Combine(args[0], "PowerTray.exe"), Path.Combine(app, "PowerTray.exe")), "App bytes");
        Check(Same(Path.Combine(args[0], "ExplorerTAP.dll"), Path.Combine(app, "ExplorerTAP.dll")), "Taskbar dependency");
        Check(AssemblyName.GetAssemblyName(Path.Combine(app, "PowerTray.exe")).Version == installer.GetName().Version, "Version consistency");

        Preferences.Save(path, "Dark");
        Preferences.Save(path, "Light");
        install(app);
        Check(File.ReadAllText(path) == "Light", "Upgrade preserves settings");
        File.WriteAllText(path, "damaged");
        Check(Preferences.Read(path, "System", x => x == "Dark" || x == "Light") == "Dark", "Recover backup");
        Check(Preferences.Read(path, "System", x => false) == "System", "Recover default");
        Check(!Bindings.Allowed(0x41) && !Bindings.Allowed(0x77b) && Bindings.Allowed(0x641), "Shortcut validation");
        Check(Bindings.Format(0x641) == "Ctrl + Shift + A", "Shortcut label");
        int[] map = { 0x641, 0x642, 0x643, 0x720 };
        Bindings.Save(map);
        Check(Bindings.Read().SequenceEqual(map), "Custom shortcuts");
        File.WriteAllText(Path.Combine(root, "Shortcuts.keys"), "1601,1601,1603,1824");
        Check(Bindings.Read().SequenceEqual(Bindings.Defaults), "Duplicate fallback");
        string interrupted = Path.Combine(root, "interrupted");
        Directory.CreateDirectory(Path.Combine(interrupted, "PowerModes.ico"));
        string original = Path.Combine(interrupted, "PowerTray.exe");
        File.WriteAllText(original, "old");
        bool failed = false;
        try { install(interrupted); }
        catch (IOException) { failed = true; }
        catch (UnauthorizedAccessException) { failed = true; }
        Check(failed && File.ReadAllText(original) == "old" &&
            !File.Exists(Path.Combine(interrupted, "ExplorerTAP.dll")), "Rollback after partial install");
        Check(Directory.GetDirectories(interrupted, "Setup-*").Length == 0, "Clean staging after rollback");
    }
}
