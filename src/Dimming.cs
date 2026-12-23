// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

// Two single-writer snapshots. A new panel inherits only the active session's
// confirmed levels. Monitor paths never go into a preference file.
sealed partial class PanelLink
{
    internal const int Epoch = 56, Ack = 60, Desired = 64, Applied = 16448, Capacity = 32832;
    internal const int Limit = 32;
    internal int Publish(int start, int epoch, Dictionary<string,int> levels)
    {
        if (levels.Count > Limit) throw new ArgumentOutOfRangeException("levels");
        int serial = (this[start] & ~1) + 2;
        this[start] = serial - 1;
        Thread.MemoryBarrier();
        this[start+4] = epoch;
        this[start+8] = levels.Count;
        int pos = start+12;
        foreach (var item in levels)
        {
            byte[] data = System.Text.Encoding.UTF8.GetBytes(item.Key);
            if (data.Length < 1 || data.Length > 500 || item.Value < 0 || item.Value >= 100)
                throw new ArgumentException("Invalid dimming target");
            this[pos] = data.Length;
            this[pos+4] = item.Value;
            view.WriteArray(pos+8, data, 0, data.Length);
            pos += 508;
        }
        Thread.MemoryBarrier();
        this[start] = serial;
        return serial;
    }

    internal Dictionary<string,int> ReadLevels(int start, int serial, int epoch)
    {
        if ((serial & 1) != 0) return null;
        Thread.MemoryBarrier();
        int count = this[start+8];
        if (count < 0 || count > Limit || epoch != this[start+4]) return null;
        var values = new Dictionary<string,int>();
        for (int i=0; i<count; ++i)
        {
            int pos = start+12+i*508, length = this[pos], level = this[pos+4];
            if (length < 1 || length > 500 || level < 0 || level >= 100) return null;
            var data = new byte[length];
            view.ReadArray(pos+8, data, 0, length);
            values[System.Text.Encoding.UTF8.GetString(data)] = level;
        }
        Thread.MemoryBarrier();
        return serial == this[start] && epoch == this[Epoch] ? values : null;
    }
}

sealed class DimLayer : IDisposable
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(uint ex, string cls, string caption, uint style, int x, int y,
        int width, int height, IntPtr parent, IntPtr menu, IntPtr module, IntPtr data);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr handle);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr order, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint color, byte alpha, uint flags);
    internal IntPtr Handle { get; private set; }
    internal int Level { get; private set; }
    internal static byte Alpha(int percent)
    {
        return (byte)Math.Round((100 - Math.Max(0, Math.Min(100, percent))) * 2.04);
    }
    internal bool Set(int[] area, int level)
    {
        if (area == null || area.Length != 4 || area[2] <= 0 || area[3] <= 0 || level < 0 || level >= 100) return false;
        // STATIC / SS_BLACKRECT, layered, transparent to input, tool window, no activation.
        if (Handle == IntPtr.Zero)
            Handle = CreateWindowEx(0x080800A8, "STATIC", "", 0x80000004, area[0], area[1], area[2], area[3],
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (Handle == IntPtr.Zero || !SetLayeredWindowAttributes(Handle, 0, Alpha(level), 2) ||
            !SetWindowPos(Handle, new IntPtr(-1), area[0], area[1], area[2], area[3], 0x50))
        {
            Dispose();
            return false;
        }
        Level = level;
        return true;
    }
    public void Dispose()
    {
        if (Handle != IntPtr.Zero) DestroyWindow(Handle);
        Handle = IntPtr.Zero;
    }
}

sealed partial class Resident
{
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    readonly Dictionary<string,DimLayer> layers = new Dictionary<string,DimLayer>();
    int generation = 1;
    void ReportLevels()
    {
        if (link == null) return;
        var levels = new Dictionary<string,int>();
        foreach (var pair in layers) levels.Add(pair.Key, pair.Value.Level);
        link.Publish(PanelLink.Applied, generation, levels);
        link[PanelLink.Epoch] = generation;
    }
    void ResetLevels()
    {
        foreach (var layer in layers.Values) layer.Dispose();
        layers.Clear();
        ++generation;
        if (link != null)
        {
            link[PanelLink.Ack] = link[PanelLink.Desired];
            ReportLevels();
        }
    }
    void ApplyLevels()
    {
        int serial = link[PanelLink.Desired];
        if (serial == link[PanelLink.Ack] || (serial & 1) != 0) return;
        int epoch = generation;
        var levels = link.ReadLevels(PanelLink.Desired, serial, epoch);
        if (levels == null) return;
        IntPtr previousDpi = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try
        {
            foreach (string route in new List<string>(layers.Keys))
                if (!levels.ContainsKey(route))
                {
                    layers[route].Dispose();
                    layers.Remove(route);
                }
            if (levels.Count != 0)
            {
                var regions = PanelLight.Regions();
                if (epoch != generation) return;
                foreach (var pair in levels)
                {
                    DimLayer layer;
                    int[] area;
                    if (!layers.TryGetValue(pair.Key, out layer)) layer = new DimLayer();
                    if (previousDpi != IntPtr.Zero && regions.TryGetValue(pair.Key, out area) && layer.Set(area, pair.Value))
                        layers[pair.Key] = layer;
                    else
                    {
                        layer.Dispose();
                        layers.Remove(pair.Key);
                    }
                }
            }
            ReportLevels();
            link[PanelLink.Ack] = serial;
        }
        catch { ResetLevels(); }
        finally { if (previousDpi != IntPtr.Zero) SetThreadDpiAwarenessContext(previousDpi); }
    }
}
