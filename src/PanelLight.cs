// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Management;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public partial class PanelLight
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

    // GDI can enumerate a disconnected panel before the active monitor on the same source.
    // Use the active CCD paths for membership and GDI order only for physical handle indices.
    [StructLayout(LayoutKind.Sequential)]
    struct Adapter { public uint low, high; }

    [StructLayout(LayoutKind.Sequential)]
    struct Header { public uint type, size; public Adapter adapter; public uint id; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SourceName
    {
        public Header header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string display;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct TargetName
    {
        public Header header;
        public uint flags, technology;
        public ushort manufacturer, product;
        public uint connector;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string label;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string path;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DisplayPath
    {
        public Adapter source;
        public uint sourceId, sourceMode, sourceFlags;
        public Adapter target;
        public uint targetId, targetMode, technology, rotation, scaling;
        public uint numerator, denominator, scanLine, available, targetFlags, flags;
    }

    // Preserve the entire DISPLAYCONFIG_MODE_INFO union for rollback.
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    struct ModeInfo { public uint type, id; public Adapter adapter; public ulong c; public uint format; public int x, y; public uint pad; public ulong f, g, h; }

    [DllImport("user32.dll")]
    static extern int SetDisplayConfig(uint count, DisplayPath[] paths, uint modes, ModeInfo[] data, uint flags);

    internal sealed partial class Layout
    {
        DisplayPath[] paths;
        ModeInfo[] modes;
        uint n, m;
        internal int Mode { get; private set; }

        internal static int Classify(int sources, int targets, uint technology)
        {
            if (sources < 1 || targets < sources) return -1;
            if (sources > 1) return 2;
            if (targets > 1) return 1;
            if (technology == UInt32.MaxValue) return -1;
            return Embedded(technology) ? 0 : 3;
        }

        internal static Layout Read()
        {
            var s = new Layout();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (GetDisplayConfigBufferSizes(2, out s.n, out s.m) != 0) break;
                s.paths = new DisplayPath[s.n];
                s.modes = new ModeInfo[s.m];
                int rc = QueryDisplayConfig(2, ref s.n, s.paths, ref s.m, s.modes, IntPtr.Zero);
                if (rc == 122) continue;
                if (rc != 0 || s.n == 0 || s.m == 0) break;
                var first = s.paths[0];
                int sources = 1;
                for (int i = 1; i < s.n; i++)
                {
                    var p = s.paths[i];
                    if (p.sourceId != first.sourceId || !p.source.Equals(first.source)) { sources = 2; break; }
                }
                s.Mode = Classify(sources, (int)s.n, first.technology);
                return s;
            }
            return null;
        }

        internal static int Apply(int mode)
        {
            if (mode < 0 || mode > 3) return 87;
            // SDC_APPLY and exactly one of INTERNAL, CLONE, EXTEND, EXTERNAL.
            return SetDisplayConfig(0, null, 0, null, 0x80u | (1u << mode));
        }

        internal static bool SameRate(uint a, uint b, uint c, uint d)
        {
            return a != 0 && b != 0 && c != 0 && d != 0 && (ulong)a * d == (ulong)c * b;
        }

        // Extend can load a saved rate different from the active monitor's rate.
        // Carry over only that target's signal timing, never source positions or IDs.
        bool RetainRates(Layout before, bool repair)
        {
            if (Mode != 2) return false;
            bool changed = false;
            for (int i = 0; i < before.n; i++)
            {
                var old = before.paths[i];
                if (old.numerator == 0 || old.denominator == 0) continue;
                int j = Array.FindIndex(paths, 0, (int)n, p =>
                    p.targetId == old.targetId && p.target.Equals(old.target));
                if (j < 0) return false;
                var current = paths[j];
                if (SameRate(old.numerator, old.denominator, current.numerator, current.denominator)) continue;
                if (!repair || old.targetMode >= before.m || current.targetMode >= m ||
                    old.sourceMode >= before.m || current.sourceMode >= m ||
                    before.modes[old.sourceMode].c != modes[current.sourceMode].c ||
                    old.rotation != current.rotation || old.scanLine != current.scanLine) return false;
                modes[current.targetMode] = before.modes[old.targetMode];
                paths[j].numerator = old.numerator;
                paths[j].denominator = old.denominator;
                changed = true;
            }
            if (!changed) return true;
            if (SetDisplayConfig(n, paths, m, modes, 0x20 | 0x40) != 0 ||
                SetDisplayConfig(n, paths, m, modes, 0x20 | 0x80) != 0) return false;
            var actual = Read();
            return actual != null && actual.RetainRates(before, false);
        }

        internal string SwitchTo(int mode)
        {
            var before = Connected();
            if (before.Count == 0) return "Cannot verify connected displays.";
            Remember(before);
            if (Apply(mode) != 0) return "Mode unavailable. Check connected displays.";
            if (mode != 2) return "";
            var extended = Read();
            if (extended != null && (Mode == 1 || extended.RetainRates(this, true)) &&
                Align(before, null)) return "";
            if (!Output.SameHardware(before,Connected())) return Changed;
            return Restore() == 0 ? "Could not keep refresh rate. Layout restored." :
                "Could not restore displays. Use Win + P.";
        }

        internal int Restore()
        {
            // SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_SAVE_TO_DATABASE
            int rc = SetDisplayConfig(n, paths, m, modes, 0x80 | 0x20 | 0x200);
            return rc == 0 || Mode < 0 ? rc : Apply(Mode);
        }
    }

    static bool Embedded(uint tech)
    {
        return tech == 0x80000000 || tech == 6 || tech == 11 || tech == 13;
    }

    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] DisplayPath[] data,
        ref uint modes, [Out] ModeInfo[] modeData, IntPtr topology);
    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    static extern int ReadSource(ref SourceName name);
    [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
    static extern int ReadTarget(ref TargetName name);

    internal static string DeviceKey(string path)
    {
        if (String.IsNullOrEmpty(path)) return "";
        string[] fields = path.Split('#');
        return fields.Length > 2 && fields[1].Length != 0 && fields[2].Length != 0
            ? "DISPLAY\\" + fields[1] + "\\" + fields[2] : "";
    }

    internal sealed class Target
    {
        internal string Key, Label;
        internal bool? BuiltIn;
        internal int Slot = -1;
    }

    static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;
    static Dictionary<string, List<Target>> ActivePaths(bool strict = false)
    {
        const uint activeOnly = 2;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            uint n, m;
            if (GetDisplayConfigBufferSizes(activeOnly, out n, out m) != 0 || n == 0) break;
            var paths = new DisplayPath[n];
            int result = QueryDisplayConfig(activeOnly, ref n, paths, ref m, new ModeInfo[m], IntPtr.Zero);
            if (result == 122) continue; // topology changed during the query
            if (result != 0) break;
            var map = new Dictionary<string, List<Target>>(Same);
            for (int i = 0; i < n; i++)
            {
                var p = paths[i];
                var src = new SourceName { header = new Header { type = 1, size = (uint)Marshal.SizeOf(typeof(SourceName)), adapter = p.source, id = p.sourceId } };
                var dst = new TargetName { header = new Header { type = 2, size = (uint)Marshal.SizeOf(typeof(TargetName)), adapter = p.target, id = p.targetId } };
                if (ReadSource(ref src) != 0 || ReadTarget(ref dst) != 0 || String.IsNullOrEmpty(src.display)) { if (strict) return null; continue; }
                string key = DeviceKey(dst.path);
                if (key == "") { if (strict) return null; continue; }
                List<Target> group;
                if (!map.TryGetValue(src.display, out group)) map[src.display] = group = new List<Target>();
                uint tech = dst.technology;
                bool embedded = Embedded(tech);
                group.Add(new Target { Key = key, Label = dst.label, BuiltIn = tech == UInt32.MaxValue ? (bool?)null : embedded });
            }
            return map;
        }
        return null;
    }

    internal static List<Target> Match(List<Target> active, List<string> devices, int physicalCount)
    {
        var ordered = new List<Target>();
        var found = new HashSet<string>(Same);
        foreach (string key in devices)
        {
            if (String.IsNullOrEmpty(key) || !found.Add(key)) continue;
            Target target = active == null ? new Target { Key = key } : active.Find(x => Same.Equals(x.Key, key));
            if (target != null) ordered.Add(target);
        }
        int matched = ordered.Count;
        if (active != null)
            foreach (var target in active)
                if (found.Add(target.Key)) ordered.Add(target);
        // Do not guess the handle on partially enumerated mirrored displays.
        bool knownOrder = ordered.Count == physicalCount && (physicalCount == 1 || matched == physicalCount);
        for (int i = 0; i < ordered.Count; i++) ordered[i].Slot = knownOrder ? i : -1;
        return ordered;
    }

    static List<Target> Targets(string display, int count, Dictionary<string, List<Target>> paths)
    {
        List<Target> active = null;
        if (paths != null) paths.TryGetValue(display, out active);
        // Most sources have exactly one target. Avoid GDI device enumeration on slider writes.
        if (active != null && active.Count == 1 && count <= 1)
            return Match(active, new List<string>(), count);
        var names = new List<string>();
        for (int i = 0; display != ""; i++)
        {
            var d = new Device { size = Marshal.SizeOf(typeof(Device)) };
            if (!EnumDisplayDevices(display, i, ref d, 1)) break;
            if (active != null || (d.flags & 1) != 0) names.Add(DeviceKey(d.path));
        }
        return Match(active, names, count);
    }

    internal static bool UsesPanel(Target target, IDictionary<string, PanelLight> brightness)
    {
        return target.BuiltIn != false && brightness.ContainsKey(target.Key);
    }

    internal static string Key(string name)
    {
        if (String.IsNullOrEmpty(name)) return "";
        int i = name.LastIndexOf('_');
        int n;
        return i > 0 && Int32.TryParse(name.Substring(i + 1), out n) ? name.Substring(0, i) : name;
    }

    internal static bool CanWrite(List<Target> targets, int slot, string key)
    {
        return slot >= 0 && !String.IsNullOrEmpty(key) &&
            targets.Exists(x => x.Slot == slot && x.BuiltIn != true && Same.Equals(key, x.Key));
    }

    internal string Route;
    internal bool Mirrored;
    internal static string Independent(string display, List<Target> group)
    {
        if (String.IsNullOrEmpty(display) || group == null || group.Count != 1 ||
            group[0].BuiltIn != false || String.IsNullOrEmpty(group[0].Key)) return null;
        return (display + "|" + group[0].Key).ToUpperInvariant();
    }

    // Called by the tray on deliberate dimming input only. No DDC or WMI calls.
    internal static Dictionary<string, int[]> Regions()
    {
        var result = new Dictionary<string, int[]>();
        var paths = ActivePaths(true);
        if (paths == null) return result;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr h, IntPtr dc, IntPtr rect, IntPtr data)
        {
            var info = new Info { size = Marshal.SizeOf(typeof(Info)) };
            List<Target> group;
            if (!GetMonitorInfo(h, ref info) || !paths.TryGetValue(info.display, out group)) return true;
            string route = Independent(info.display, group);
            if (route != null && info.r > info.l && info.b > info.t)
                result[route] = result.ContainsKey(route) ? null : new int[] {info.l, info.t, info.r-info.l, info.b-info.t};
            return true;
        }, IntPtr.Zero);
        return result;
    }

    string instance;
    public string DisplayName;
    uint maximum;
    public bool Write(int value)
    {
        if (value < 0 || value > 100 || Percent < 0 || String.IsNullOrEmpty(instance))
            return false;
        lock (gate)
        {
            var paths = ActivePaths();
            if (Internal)
            {
                if (!Targets(DisplayName, 0, paths).Exists(x => x.BuiltIn != false && Same.Equals(x.Key, instance))) return false;
                using (var methods = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (var all = methods.Get())
                    foreach (ManagementObject m in all)
                        if (Same.Equals((string)m["InstanceName"], Id))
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
                var targets = Targets(DisplayName, (int)count, paths);
                var monitors = new Physical[count];
                if (!GetPhysicalMonitorsFromHMONITOR(h, count, monitors))
                    return false;
                try
                {
                    for (int i = 0; i < count; i++)
                        if (Id == h.ToString() + "-" + i + "-" + monitors[i].name && maximum > 0 && CanWrite(targets, i, instance))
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
            var brightness = new Dictionary<string, PanelLight>(Same);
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
                        brightness[Key(id)] = new PanelLight { Id = id, Name = "Laptop", Internal = true, Percent = Convert.ToInt32(o["CurrentBrightness"]) };
                    }
            }
            catch
            {
            }

            var paths = ActivePaths(true);
            var seen = new HashSet<string>(Same);
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr h, IntPtr dc, IntPtr r, IntPtr d)
            {
                string display = Display(h);
                if (String.IsNullOrEmpty(display)) return true;
                uint n;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(h, out n)) n = 0;
                var monitors = new Physical[n];
                bool ready = n > 0 && GetPhysicalMonitorsFromHMONITOR(h, n, monitors);
                try
                {
                    foreach (Target target in Targets(display, (int)n, paths))
                    {
                        string key = target.Key;
                        if (!seen.Add(key)) continue;
                        if (UsesPanel(target, brightness))
                        {
                            var panel = brightness[key];
                            panel.DisplayName = display;
                            panel.instance = key;
                            list.Add(panel);
                            continue;
                        }
                        int i = target.Slot;
                        bool available = ready && i >= 0;
                        string description = available ? monitors[i].name : "";
                        string label;
                        if (!labels.TryGetValue(key, out label)) label = target.Label;
                        bool builtIn = target.BuiltIn == true;
                        if (String.IsNullOrWhiteSpace(label))
                            label = String.IsNullOrWhiteSpace(description) || description.StartsWith("Generic", StringComparison.OrdinalIgnoreCase) ? "Monitor" : description;
                        var device = new PanelLight { Name = builtIn ? "Laptop" : label, Internal = builtIn,
                            Id = h.ToString() + "-" + i + "-" + description, instance = key, DisplayName = display };
                        List<Target> group;
                        if (!builtIn && paths != null && paths.TryGetValue(display, out group))
                        {
                            device.Mirrored = group.Count > 1;
                            if (n <= 1) device.Route = Independent(display, group);
                        }
                        uint v, max;
                        if (!builtIn && available && GetVCPFeatureAndVCPFeatureReply(monitors[i].handle, 16, IntPtr.Zero, out v, out max) && max > 0 && v <= max)
                        {
                            device.maximum = max;
                            device.Percent = (int)Math.Round(100.0 * v / max);
                        }
                        list.Add(device);
                    }
                }
                finally
                {
                    if (ready) DestroyPhysicalMonitors(n, monitors);
                }
                return true;
            }, IntPtr.Zero);
            NumberDuplicates(list);
            return list;
        }
    }

    internal static void NumberDuplicates(List<PanelLight> list)
    {
        var counts = new Dictionary<string, int>(Same);
        for (int i = 0; i < list.Count; i++)
        {
            string label = list[i].Name;
            if (!counts.ContainsKey(label))
                counts[label] = 0;
            counts[label]++;
        }

        // Stable order within the current set, even when enumeration reverses.
        var order = new List<PanelLight>(list);
        order.Sort((a,b) => Same.Compare(a.instance,b.instance));
        for (int i = 0; i < list.Count; i++)
            if (counts[list[i].Name] > 1 || list[i].Name == "Monitor")
                list[i].Name = (order.IndexOf(list[i]) + 1) + "  " + list[i].Name;
    }
}
