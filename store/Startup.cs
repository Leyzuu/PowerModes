// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;

// Only the optional Windows sign-in task uses this entry point.
static class Startup
{
    static void Main()
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PowerTray.exe");
        using (Process.Start(new ProcessStartInfo(path, "--startup") { UseShellExecute = false })) { }
    }
}
