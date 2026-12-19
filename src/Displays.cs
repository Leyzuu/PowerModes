// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public partial class PanelLight
{
    internal sealed class Output
    {
        internal string Key, Name, Device;
        internal bool Active, Primary, Enabled, Main, Mirror;
        bool preferred;
        internal int X, Y, Width, Height;
        internal uint Hz, Selected, Num, Den;
        internal readonly List<string> Routes = new List<string>();
        internal bool Dirty { get { return Active != Enabled || Main != Primary || (Enabled && Hz != Selected); } }

        internal static bool Edit(List<Output> items, Output item, bool makeMain)
        {
            if (makeMain)
            {
                if (!item.Enabled) return false;
                foreach (var d in items) d.Main = d.preferred = d == item;
            }
            else
            {
                if (item.Enabled && !items.Exists(d => d.Enabled && d != item)) return false;
                item.Enabled = !item.Enabled;
                if (!item.Enabled) item.Selected = item.Hz;
                // An automatic fallback must not replace the user's choice.
                var main = items.Find(d => d.Enabled && d.preferred) ??
                    items.Find(d => d.Enabled && d.Primary) ??
                    items.Find(d => d.Enabled && d.Main) ?? items.Find(d => d.Enabled);
                foreach (var d in items) d.Main = d == main;
            }
            return true;
        }

        internal static bool SameHardware(List<Output> a, List<Output> b)
        {
            if (a == null || b == null || a.Count == 0 || a.Count != b.Count) return false;
            var keys = new HashSet<string>();
            return a.TrueForAll(d => !String.IsNullOrEmpty(d.Key) && keys.Add(d.Key)) &&
                b.TrueForAll(d => keys.Remove(d.Key));
        }

        internal static bool Same(List<Output> a, List<Output> b)
        {
            return SameHardware(a,b) && a.TrueForAll(x => b.Exists(y => x.Key == y.Key && x.Active == y.Active &&
                x.Mirror == y.Mirror &&
                x.Device == y.Device && x.X == y.X && x.Y == y.Y && x.Width == y.Width && x.Height == y.Height &&
                x.Num == y.Num && x.Den == y.Den && x.Hz == y.Hz && x.Primary == y.Primary));
        }

        static bool Assign(Output d, Dictionary<string,Output> assigned, HashSet<string> seen)
        {
            foreach (string key in d.Routes)
            {
                if (!seen.Add(key)) continue;
                Output other;
                if (!assigned.TryGetValue(key, out other) || Assign(other, assigned, seen))
                {
                    assigned[key] = d;
                    return true;
                }
            }
            return false;
        }

        internal static Dictionary<Output,string> Plan(List<Output> items)
        {
            if (items.FindAll(d => d.Main).Count != 1 || items.Exists(d => d.Main && !d.Enabled)) return null;
            var assigned = new Dictionary<string,Output>();
            foreach (bool active in new[]{false,true})
                foreach (var d in items)
                    if (d.Enabled && d.Active == active && !Assign(d, assigned, new HashSet<string>())) return null;
            var plan = new Dictionary<Output,string>();
            foreach (var pair in assigned) plan.Add(pair.Value, pair.Key);
            return plan;
        }

        // Use the Windows display name only for a live, unmirrored source.
        [StructLayout(LayoutKind.Explicit, Size = 220)]
        internal struct DevMode
        {
            [FieldOffset(68)] public ushort size;
            [FieldOffset(72)] public uint fields;
            [FieldOffset(84)] public uint orientation;
            [FieldOffset(168)] public uint depth;
            [FieldOffset(172)] public uint width;
            [FieldOffset(176)] public uint height;
            [FieldOffset(180)] public uint flags;
            [FieldOffset(184)] public uint hz;
        }
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern bool EnumDisplaySettingsEx(string name, int index, ref DevMode mode, uint flags);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern int ChangeDisplaySettingsEx(string name, ref DevMode mode, IntPtr hwnd, uint flags, IntPtr data);

        internal bool ReadMode(int index, out DevMode m)
        {
            m = new DevMode { size = 220 };
            return !String.IsNullOrEmpty(Device) && EnumDisplaySettingsEx(Device, index, ref m, 0);
        }

        internal static bool Compatible(DevMode a, DevMode b)
        {
            return b.hz > 1 && a.width == b.width && a.height == b.height && a.depth == b.depth &&
                a.orientation == b.orientation && (a.flags & 2) == (b.flags & 2);
        }

        bool Request(DevMode m, uint hz, uint flags)
        {
            m.fields = 0x400000; // DM_DISPLAYFREQUENCY only
            m.hz = hz;
            return ChangeDisplaySettingsEx(Device, ref m, IntPtr.Zero, flags, IntPtr.Zero) == 0;
        }

        internal List<uint> Rates()
        {
            var values = new List<uint>();
            DevMode current, next;
            if (!Active || Mirror || !ReadMode(-1, out current) || current.hz <= 1) return values;
            values.Add(current.hz);
            for (int i = 0; ReadMode(i, out next); i++)
                if (Compatible(current, next) && !values.Contains(next.hz) && Request(current, next.hz, 2))
                    values.Add(next.hz);
            values.Sort();
            return values;
        }

        internal bool ApplyRate(uint hz)
        {
            DevMode m;
            return Rates().Contains(hz) && ReadMode(-1, out m) && Request(m, hz, 0) &&
                ReadMode(-1, out m) && m.hz == hz;
        }
    }

    internal sealed partial class Layout
    {
        static string Route(Adapter a, uint id) { return a.high + ":" + a.low + ":" + id; }
        static string Source(DisplayPath p) { return Route(p.source, p.sourceId); }
        static string Endpoint(DisplayPath p) { return Route(p.target, p.targetId); }

        internal static List<Output> Connected()
        {
            Dictionary<string,DisplayPath> unused;
            return Inventory(out unused);
        }

        static List<Output> Inventory(out Dictionary<string,DisplayPath> routes)
        {
            routes = new Dictionary<string,DisplayPath>();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint count, size;
                if (GetDisplayConfigBufferSizes(1, out count, out size) != 0) break;
                var all = new DisplayPath[count];
                var info = new ModeInfo[size];
                int rc = QueryDisplayConfig(1, ref count, all, ref size, info, IntPtr.Zero);
                if (rc == 122) continue;
                if (rc != 0) break;
                var byId = new Dictionary<string,Output>();
                var list = new List<Output>();
                for (int i = 0; i < count; i++)
                {
                    var p = all[i];
                    bool active = (p.flags & 1) != 0;
                    if (!active && p.available == 0) continue;
                    Output d;
                    if (!byId.TryGetValue(Endpoint(p), out d))
                    {
                        var dst = new TargetName { header = new Header { type = 2, size = (uint)Marshal.SizeOf(typeof(TargetName)), adapter = p.target, id = p.targetId } };
                        if (ReadTarget(ref dst) != 0) return new List<Output>();
                        d = new Output { Key = Endpoint(p) + "|" + dst.path, Name = Embedded(dst.technology) ?
                            "Laptop" : String.IsNullOrWhiteSpace(dst.label) ? "External display" : dst.label };
                        list.Add(d);
                        byId.Add(Endpoint(p), d);
                    }
                    routes[d.Key + "|" + Source(p)] = p;
                    if (!active) { d.Routes.Add(Source(p)); continue; }
                    d.Routes.Insert(0, Source(p));
                    if (p.sourceMode >= size || info[p.sourceMode].type != 1) return new List<Output>();
                    var mode = info[p.sourceMode];
                    d.Active = d.Enabled = true;
                    d.X = mode.x; d.Y = mode.y;
                    d.Width = (int)mode.c; d.Height = (int)(mode.c >> 32);
                    d.Num = p.numerator; d.Den = p.denominator;
                    d.Primary = d.Main = d.X == 0 && d.Y == 0 && !list.Exists(x => x.Main);
                    var src = new SourceName { header = new Header { type = 1, size = (uint)Marshal.SizeOf(typeof(SourceName)), adapter = p.source, id = p.sourceId } };
                    if (ReadSource(ref src) == 0) d.Device = src.display;
                    Output.DevMode dm;
                    if (d.ReadMode(-1, out dm)) d.Hz = d.Selected = dm.hz;
                }
                foreach (var d in list)
                    d.Mirror = d.Active && list.Exists(x => x != d && x.Active && x.Device == d.Device);
                list.Sort((a,b) => String.CompareOrdinal(a.Key,b.Key));
                if (list.Exists(d => d.Primary)) return list;
                break;
            }
            return new List<Output>();
        }

        // Keep separate layouts for subsets, so disabling one screen cannot overwrite
        // the positions to restore when all screens are enabled again.
        static readonly string cache = Path.Combine(Preferences.DataDirectory, "Extended.layout");
        internal static void Remember(List<Output> list)
        {
            if (list.FindAll(d => d.Active).Count < 2 || list.Exists(d => d.Mirror)) return;
            var lines = new List<string>();
            foreach (var d in list)
                if (d.Active) lines.Add(String.Join("\t", d.Key,d.X,d.Y,d.Width,d.Height,d.Hz));
            var history = new List<string> { String.Join("\n",lines) };
            foreach (var block in History())
            {
                var old = Parse(block);
                if (old.Count == 0 || (old.Count == lines.Count && old.TrueForAll(s => list.Exists(d => d.Active && d.Key == s.Key)))) continue;
                history.Add(block);
                if (history.Count == 16) break;
            }
            try { Preferences.Save(cache, String.Join("\n\n",history)); }
            catch (IOException) {}
            catch (UnauthorizedAccessException) {}
        }

        static string[] History()
        {
            return Preferences.Read(cache,"",s => s.Length < 131072).Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries);
        }

        static List<Output> Saved(List<Output> live)
        {
            var active = live.FindAll(d => d.Active);
            foreach (var block in History())
            {
                var saved = Parse(block);
                if (active.Count == saved.Count && active.TrueForAll(d => saved.Exists(s => s.Key == d.Key))) return saved;
            }
            return new List<Output>();
        }

        static List<Output> Parse(string block)
        {
            var list = new List<Output>();
            foreach (var line in block.Split('\n'))
            {
                var f = line.Split('\t');
                var d = new Output();
                if (f.Length != 6 || !Int32.TryParse(f[1],out d.X) || !Int32.TryParse(f[2],out d.Y) ||
                    !Int32.TryParse(f[3],out d.Width) || !Int32.TryParse(f[4],out d.Height) ||
                    !UInt32.TryParse(f[5],out d.Hz) || d.X < -100000 || d.X > 100000 || d.Y < -100000 || d.Y > 100000)
                    return new List<Output>();
                d.Key = f[0];
                list.Add(d);
            }
            return list;
        }

        internal static bool Arrange(List<Output> before, List<Output> after, List<Output> saved, string main)
        {
            var active = after.FindAll(d => d.Active);
            if (active.Count == 0 || active.Exists(d => d.Mirror)) return false;
            bool known = active.TrueForAll(d => saved.Exists(s => s.Key == d.Key && s.Width == d.Width && s.Height == d.Height));
            bool removed = before.Exists(b => b.Active && !active.Exists(d => d.Key == b.Key));
            // If removing a middle monitor would leave a gap, use the contiguous
            // Windows layout for the remaining screens. The full layout stays saved.
            bool gap = removed && !Reachable(before.FindAll(b => b.Active && active.Exists(d => d.Key == b.Key)));
            var shared = active.FindAll(d => before.Exists(b => b.Key == d.Key && b.Active && !b.Mirror));
            var anchor = shared.Find(d => before.Exists(b => b.Key == d.Key && b.Primary)) ??
                (shared.Count > 0 ? shared[0] : null);
            int dx = 0, dy = 0;
            if (anchor != null)
            {
                var origin = before.Find(b => b.Key == anchor.Key);
                var reference = known ? saved.Find(s => s.Key == anchor.Key) : anchor;
                dx = reference.X - origin.X; dy = reference.Y - origin.Y;
            }
            foreach (var d in active)
            {
                var b = before.Find(x => x.Key == d.Key);
                if (b == null) return false;
                if (b.Active && !b.Mirror && (d.Width != b.Width || d.Height != b.Height)) return false;
                if (b.Active && !b.Mirror && !gap)
                {
                    d.X = b.X + dx; d.Y = b.Y + dy;
                }
                else if (known)
                {
                    var s = saved.Find(x => x.Key == d.Key);
                    d.X = s.X; d.Y = s.Y;
                    if (s.Hz > 1) d.Selected = s.Hz;
                }
                if (b.Active && !b.Mirror && b.Selected > 1) d.Selected = b.Selected;
            }
            // A new Windows layout may insert a monitor in the middle of a row.
            // Keep the existing group fixed and attach only the new outputs.
            if (!gap && shared.Count != 0 && !Reachable(active))
            {
                var placed = new List<Output>(shared);
                var remaining = active.FindAll(d => !shared.Contains(d));
                while (remaining.Count > 0)
                {
                    // Keep each compatible saved position, including vertical stacks.
                    var next = remaining.Find(output => {
                        var candidate = new List<Output>(placed) { output };
                        return Reachable(candidate);
                    });
                    if (next != null)
                    {
                        placed.Add(next);
                        remaining.Remove(next);
                        continue;
                    }
                    var d = remaining[0];
                    remaining.RemoveAt(0);
                    var edge = placed[0];
                    foreach (var e in placed)
                        if (e.X + e.Width > edge.X + edge.Width) edge = e;
                    d.X = edge.X + edge.Width;
                    d.Y = edge.Y;
                    placed.Add(d);
                }
            }
            var primary = main == null ? (shared.Count > 1 ? anchor : active.Find(d => d.X == 0 && d.Y == 0)) : active.Find(d => d.Key == main);
            if (primary == null) primary = active.Find(d => d.Primary);
            if (primary == null) return false;
            int ox = primary.X, oy = primary.Y;
            foreach (var d in active) { d.X -= ox; d.Y -= oy; }
            return Reachable(active);
        }

        internal static bool Reachable(List<Output> active)
        {
            if (active.Count == 0) return false;
            var seen = new HashSet<Output> { active[0] };
            var queue = new Queue<Output>(seen);
            while (queue.Count > 0)
            {
                var a = queue.Dequeue();
                foreach (var b in active)
                {
                    if (a == b) continue;
                    int w = Math.Min(a.X+a.Width,b.X+b.Width)-Math.Max(a.X,b.X);
                    int h = Math.Min(a.Y+a.Height,b.Y+b.Height)-Math.Max(a.Y,b.Y);
                    if (w > 0 && h > 0) return false;
                    if (((w == 0 && h > 0) || (h == 0 && w > 0)) && seen.Add(b)) queue.Enqueue(b);
                }
            }
            return seen.Count == active.Count;
        }

        static bool Align(List<Output> before, string main)
        {
            var desired = Connected();
            if (!Arrange(before, desired, Saved(desired), main)) return false;
            foreach (var d in desired)
                if (d.Active && d.Selected > 1 && d.Selected != d.Hz)
                {
                    var live = Connected().Find(x => x.Active && x.Key == d.Key && x.Device == d.Device);
                    if (live == null || !live.ApplyRate(d.Selected)) return false;
                }
            var now = Read();
            if (now == null) return false;
            bool changed = false;
            for (int i = 0; i < now.n; i++)
            {
                var path = now.paths[i];
                var d = desired.Find(x => x.Active && x.Key.StartsWith(Endpoint(path) + "|", StringComparison.Ordinal));
                if (d == null || path.sourceMode >= now.m) return false;
                var s = now.modes[path.sourceMode];
                if (s.x != d.X || s.y != d.Y)
                {
                    now.modes[path.sourceMode].x = d.X;
                    now.modes[path.sourceMode].y = d.Y;
                    changed = true;
                }
            }
            if (changed && (SetDisplayConfig(now.n, now.paths, now.m, now.modes, 0x60) != 0 ||
                SetDisplayConfig(now.n, now.paths, now.m, now.modes, 0xA0) != 0)) return false;
            var actual = Connected();
            return actual.Count == desired.Count && desired.TrueForAll(d => actual.Exists(x => x.Key == d.Key &&
                x.Active == d.Active && (!x.Active || (x.X == d.X && x.Y == d.Y && x.Width == d.Width &&
                x.Height == d.Height && x.Hz == d.Selected))));
        }

        internal const string Changed = "Displays changed. Review the new layout.";

        internal static string Confirm(List<Output> expected, bool keep, Func<List<Output>> read,
            Func<bool> save, Func<int> restore)
        {
            if (!Output.Same(expected,read())) return Changed;
            if (keep && save()) return "";
            // The driver may have been disconnected during a failed save.
            if (!Output.Same(expected,read())) return Changed;
            if (restore() != 0) return "Could not restore displays. Use Win + P.";
            return keep ? "Could not save. Changes reverted." : "";
        }

        internal static bool SaveCurrent(List<Output> expected)
        {
            var current = Read();
            if (current == null || !Output.Same(expected,Connected()) ||
                SetDisplayConfig(current.n,current.paths,current.m,current.modes,0x2A0) != 0 ||
                !Output.Same(expected,Connected())) return false;
            Remember(expected);
            return true;
        }

        internal bool Configure(List<Output> items)
        {
            Dictionary<string,DisplayPath> routes;
            var live = Inventory(out routes);
            if (!Output.Same(items,live)) return false;
            var plan = Output.Plan(items);
            if (plan == null) return false;
            Remember(live);
            if (items.Exists(d => d.Active != d.Enabled))
            {
                var data = new List<DisplayPath>();
                foreach (var pair in plan)
                {
                    DisplayPath p;
                    if (!routes.TryGetValue(pair.Key.Key + "|" + pair.Value, out p)) return false;
                    p.flags = 1;
                    p.sourceMode = p.targetMode = UInt32.MaxValue;
                    p.numerator = p.denominator = p.scanLine = 0;
                    if (pair.Key.Main) data.Insert(0,p); else data.Add(p);
                }
                var selected = data.ToArray();
                // Prefer Windows' saved topology. Only ask for best modes for a new combination.
                uint flags = 0x2010;
                if (SetDisplayConfig((uint)data.Count,selected,0,null,flags | 0x40) != 0)
                    flags = 0x420;
                if (SetDisplayConfig((uint)data.Count,selected,0,null,flags | 0x40) != 0 ||
                    SetDisplayConfig((uint)data.Count,selected,0,null,flags | 0x80) != 0) return false;
            }
            var applied = Connected();
            if (items.Count != applied.Count || !items.TrueForAll(d => applied.Exists(x => x.Key == d.Key && x.Active == d.Enabled))) return false;
            return Align(items,items.Find(d => d.Main).Key);
        }
    }
}
