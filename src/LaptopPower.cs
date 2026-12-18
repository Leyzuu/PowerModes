// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Runtime.InteropServices;

public static class LaptopPower
{
    [DllImport("powrprof.dll")]
    static extern uint PowerGetUserConfiguredACPowerMode(out Guid g);
    [DllImport("powrprof.dll")]
    static extern uint PowerGetUserConfiguredDCPowerMode(out Guid g);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetUserConfiguredACPowerMode(ref Guid g);
    [DllImport("powrprof.dll")]
    static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid g);
    static void Check(uint value)
    {
        if (value != 0)
            throw new System.ComponentModel.Win32Exception((int)value);
    }

    public static Guid AC()
    {
        Guid g;
        Check(PowerGetUserConfiguredACPowerMode(out g));
        return g;
    }

    public static Guid DC()
    {
        Guid g;
        Check(PowerGetUserConfiguredDCPowerMode(out g));
        return g;
    }

    public static void Apply(Guid ac, Guid dc)
    {
        Guid oldAC = AC(), oldDC = DC();
        try
        {
            if (oldAC != ac)
                Check(PowerSetUserConfiguredACPowerMode(ref ac));
            if (oldDC != dc)
                Check(PowerSetUserConfiguredDCPowerMode(ref dc));
            if (AC() != ac || DC() != dc)
                throw new Exception("Windows did not confirm both settings.");
        }
        catch
        {
            PowerSetUserConfiguredACPowerMode(ref oldAC);
            PowerSetUserConfiguredDCPowerMode(ref oldDC);
            throw;
        }
    }
}
