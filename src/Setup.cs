// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.Drawing;

[assembly: AssemblyTitle("Power Modes Setup")]
[assembly: AssemblyVersion("2.3.3.4")]
class Setup
{
    internal static readonly string[] files =
    {
        "PowerTray.exe",
        "ExplorerTAP.dll",
        "PowerModes.ico",
        "Pulse48.png",
        "LICENSE",
        "THIRD-PARTY.md",
        "README.md",
        "PRIVACY.md"
    };
    static string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LeyzuPowerModes");
    static void Check(string path)
    {
        if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Cannot update a linked file or directory.");
    }

    internal static void Install(string destination)
    {
        Check(destination);
        Directory.CreateDirectory(destination);
        string staging = Path.Combine(destination, "Setup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var written = new List<string>();
        try
        {
            foreach (string f in files)
            {
                Check(Path.Combine(destination, f));
                using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream(f))
                {
                    if (source == null)
                        throw new IOException("Missing file: " + f);
                    using (var output = new FileStream(Path.Combine(staging, f), FileMode.CreateNew, FileAccess.Write))
                        source.CopyTo(output);
                }
            }

            foreach (string f in files)
            {
                string path = Path.Combine(destination, f), next = Path.Combine(staging, f);
                if (File.Exists(path))
                {
                    if (f == "ExplorerTAP.dll" && Convert.ToBase64String(File.ReadAllBytes(path)) == Convert.ToBase64String(File.ReadAllBytes(next)))
                        continue;
                    File.Replace(next, path, next + ".old");
                }
                else
                    File.Move(next, path);
                written.Add(f);
            }
        }
        catch
        {
            written.Reverse();
            foreach (string f in written)
            {
                string path = Path.Combine(destination, f), old = Path.Combine(staging, f + ".old");
                if (File.Exists(old))
                    File.Replace(old, path, null);
                else
                    File.Delete(path);
            }

            // Keep backups intact if rollback itself throws.
            CleanStage(staging);
            throw;
        }

        CleanStage(staging);
    }

    static void CleanStage(string staging)
    {
        foreach (string file in files)
        {
            File.Delete(Path.Combine(staging, file));
            File.Delete(Path.Combine(staging, file + ".old"));
        }
        Directory.Delete(staging);
    }

    static void Link(Environment.SpecialFolder folder, string name, string exe)
    {
        string path = Path.Combine(Environment.GetFolderPath(folder), name + ".lnk");
        Check(path);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic entry = shell.CreateShortcut(path);
        if (File.Exists(path) && !String.Equals((string)entry.TargetPath, exe, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Shortcut already in use: " + name);
        entry.Arguments = "";
        entry.TargetPath = exe;
        entry.IconLocation = Path.Combine(Path.GetDirectoryName(exe), "PowerModes.ico") + ",0";
        entry.WorkingDirectory = root;
        entry.Save();
    }

    static bool RunningHere()
    {
        string target = Path.Combine(root, "PowerTray.exe");
        foreach (var p in Process.GetProcessesByName("PowerTray"))
            using (p)
            {
                try
                {
                    if (String.Equals(p.MainModule.FileName, target, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch (InvalidOperationException)
                {
                }
                catch (System.ComponentModel.Win32Exception)
                {
                }
            }

        return false;
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        var form = new Form
        {
            Text = "Power Modes Setup",
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(432, 266),
            BackColor = Color.White,
            Font = new Font("Segoe UI", 10),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            AutoScaleMode = AutoScaleMode.Dpi
        };
        form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var mark = new PictureBox
        {
            Location = new Point(26, 15),
            Size = new Size(48, 48),
            SizeMode = PictureBoxSizeMode.Zoom
        };
        using (var stream = typeof(Setup).Assembly.GetManifestResourceStream("Pulse48.png"))
        using (var bitmap = new Bitmap(stream))
            mark.Image = new Bitmap(bitmap);
        form.Controls.Add(mark);
        form.Controls.Add(new Label { Text = "Power Modes", Font = new Font("Segoe UI Semibold", 18), Location = new Point(84, 10), AutoSize = true });
        form.Controls.Add(new Label { Text = "Windows 11 x64   /   2.3.3 Build 4", Font = new Font("Segoe UI", 9), ForeColor = Color.DimGray, Location = new Point(87, 44), AutoSize = true });
        form.Controls.Add(new Label { Text = "Installs for your account and adds a Start menu shortcut.\nYour settings are kept when updating.", Location = new Point(24, 82), Size = new Size(394, 53) });
        var startup = new CheckBox
        {
            Text = "Start at sign-in",
            Location = new Point(24, 140),
            AutoSize = true,
            Checked = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Leyzu Power Modes.lnk"))
        };
        if (startup.Checked)
            startup.Enabled = false;
        form.Controls.Add(startup);
        var launch = new CheckBox
        {
            Text = "Open Power Modes after setup",
            Location = new Point(24, 169),
            AutoSize = true,
            Checked = true
        };
        form.Controls.Add(launch);
        var cancel = new Button
        {
            Text = "Cancel",
            Location = new Point(198, 212),
            Size = new Size(92, 34),
            DialogResult = DialogResult.Cancel
        };
        var install = new Button
        {
            Text = File.Exists(Path.Combine(root, "PowerTray.exe")) ? "Update" : "Install",
            Location = new Point(300, 212),
            Size = new Size(108, 34),
            BackColor = Color.FromArgb(30, 30, 30),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        form.Controls.Add(cancel);
        form.Controls.Add(install);
        form.CancelButton = cancel;
        install.Click += delegate
        {
            try
            {
                string exe = Path.Combine(root, "PowerTray.exe");
                if (RunningHere())
                {
                    MessageBox.Show("Close Power Modes from Settings > Exit tray, then try again.");
                    return;
                }

                Install(root);
                Link(Environment.SpecialFolder.Programs, "Leyzu Power Modes", exe);
                if (startup.Checked)
                    Link(Environment.SpecialFolder.Startup, "Leyzu Power Modes", exe);
                if (launch.Checked)
                    Process.Start(new ProcessStartInfo(exe, "show") { WorkingDirectory = root });
                else
                    MessageBox.Show("Installed. Search for Leyzu Power Modes in Start.");
                form.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Power Modes Setup");
            }
        };
        Application.Run(form);
    }
}
