// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Management;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public class PanelLight
{
    public string Id, Name;
    public int Percent = -1;
    public bool Internal;
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Physical
    {
        public IntPtr handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string name;
    }

    delegate bool Visit(IntPtr h, IntPtr dc, IntPtr rect, IntPtr data);
    [DllImport("user32.dll")]
    static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, Visit visitor, IntPtr data);
    [DllImport("dxva2.dll")]
    static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h, out uint count);
    [DllImport("dxva2.dll")]
    static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h, uint count, [Out] Physical[] monitors);
    [DllImport("dxva2.dll")]
    static extern bool DestroyPhysicalMonitors(uint count, Physical[] monitors);
    [DllImport("dxva2.dll")]
    static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint value, out uint max);
    [DllImport("dxva2.dll")]
    static extern bool SetVCPFeature(IntPtr h, byte code, uint value);
    static readonly object gate = new object ();
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Info
    {
        public int size, l, t, r, b, wl, wt, wr, wb, flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string display;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Device
    {
        public int size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string description;
        public int flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string path;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorInfo(IntPtr h, ref Info info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string name, int index, ref Device device, int flags);
    static string Display(IntPtr h)
    {
        var info = new Info
        {
            size = Marshal.SizeOf(typeof(Info))
        };
        return GetMonitorInfo(h, ref info) ? info.display : "";
    }

    static string Instance(string display, int index)
    {
        var d = new Device
        {
            size = Marshal.SizeOf(typeof(Device))
        };
        if (display == "" || !EnumDisplayDevices(display, index, ref d, 1) || String.IsNullOrEmpty(d.path))
            return "";
        var fields = d.path.Split('#');
        return fields.Length > 2 ? "DISPLAY\\" + fields[1] + "\\" + fields[2] : "";
    }

    static string Key(string name)
    {
        int i = name.LastIndexOf('_');
        int n;
        return i > 0 && Int32.TryParse(name.Substring(i + 1), out n) ? name.Substring(0, i) : name;
    }

    string instance;
    public string DisplayName;
    uint maximum;
    public bool Write(int value)
    {
        if (value < 0 || value > 100)
            return false;
        lock (gate)
        {
            if (Internal)
            {
                using (var methods = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (var all = methods.Get())
                    foreach (ManagementObject m in all)
                        if ((string)m["InstanceName"] == Id)
                        {
                            using (var input = m.GetMethodParameters("WmiSetBrightness"))
                            {
                                input["Timeout"] = (uint)0;
                                input["Brightness"] = (byte)value;
                                using (var output = m.InvokeMethod("WmiSetBrightness", input, null))
                                    return output == null || Convert.ToUInt32(output["ReturnValue"]) == 0;
                            }
                        }

                return false;
            }

            bool success = false;
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr h, IntPtr dc, IntPtr r, IntPtr d)
            {
                if (!Id.StartsWith(h.ToString() + "-", StringComparison.Ordinal))
                    return true;
                if (!String.Equals(Display(h), DisplayName, StringComparison.OrdinalIgnoreCase))
                    return true;
                uint count;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(h, out count) || count == 0)
                    return false;
                var monitors = new Physical[count];
                if (!GetPhysicalMonitorsFromHMONITOR(h, count, monitors))
                    return false;
                try
                {
                    for (int i = 0; i < count; i++)
                        if (Id == h.ToString() + "-" + i + "-" + monitors[i].name && maximum > 0 && String.Equals(instance, Instance(DisplayName, i), StringComparison.OrdinalIgnoreCase))
                            success = SetVCPFeature(monitors[i].handle, 16, (uint)Math.Round(maximum * (double)value / 100));
                }
                finally
                {
                    DestroyPhysicalMonitors(count, monitors);
                }

                return false;
            }, IntPtr.Zero);
            return success;
        }
    }

    public static List<PanelLight> Scan()
    {
        lock (gate)
        {
            var list = new List<PanelLight>();
            var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var internalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorID WHERE Active = TRUE"))
                using (var rows = s.Get())
                    foreach (ManagementObject o in rows)
                    {
                        var chars = o["UserFriendlyName"] as ushort[];
                        if (chars != null)
                        {
                            string label = new string (Array.ConvertAll(chars, v => (char)v)).Trim('\0', ' ');
                            if (label.Length > 0)
                                labels[Key((string)o["InstanceName"])] = label;
                        }
                    }
            }
            catch
            {
            }

            try
            {
                using (var s = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightness WHERE Active = TRUE"))
                using (var rows = s.Get())
                    foreach (ManagementObject o in rows)
                    {
                        string id = (string)o["InstanceName"];
                        internalKeys.Add(Key(id));
                        list.Add(new PanelLight { Id = id, Name = "Laptop", Internal = true, Percent = Convert.ToInt32(o["CurrentBrightness"]) });
                    }
            }
            catch
            {
            }

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr h, IntPtr dc, IntPtr r, IntPtr d)
            {
                string display = Display(h);
                uint n;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(h, out n) || n == 0)
                    return true;
                var a = new Physical[n];
                if (!GetPhysicalMonitorsFromHMONITOR(h, n, a))
                    return true;
                try
                {
                    for (int i = 0; i < n; i++)
                    {
                        var p = a[i];
                        string id = h.ToString() + "-" + i + "-" + p.name;
                        string key = Instance(display, i);
                        if (internalKeys.Contains(key))
                            continue;
                        string label;
                        if (!labels.TryGetValue(key, out label))
                            label = (String.IsNullOrWhiteSpace(p.name) || p.name.StartsWith("Generic", StringComparison.OrdinalIgnoreCase)) ? "Monitor" : p.name;
                        uint v, max;
                        if (!GetVCPFeatureAndVCPFeatureReply(p.handle, 16, IntPtr.Zero, out v, out max) || max == 0 || v > max)
                        {
                            if (key != "" && !internalKeys.Contains(key))
                                list.Add(new PanelLight { Id = id, Name = label, DisplayName = display, instance = key });
                            continue;
                        }

                        list.Add(new PanelLight { Id = id, Name = label, instance = key, DisplayName = display, maximum = max, Percent = (int)Math.Round(100.0 * v / max) });
                    }
                }
                finally
                {
                    DestroyPhysicalMonitors(n, a);
                }

                return true;
            }, IntPtr.Zero);
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                string label = list[i].Name;
                if (!counts.ContainsKey(label))
                    counts[label] = 0;
                counts[label]++;
            }

            for (int i = 0; i < list.Count; i++)
                if (counts[list[i].Name] > 1 || list[i].Name == "Monitor")
                    list[i].Name = (i + 1) + "  " + list[i].Name;
            return list;
        }
    }
}
