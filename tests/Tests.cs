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

    static void Main(string[] args)
    {
        string root = AppDomain.CurrentDomain.BaseDirectory;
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
