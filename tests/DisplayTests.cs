// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Target = PanelLight.Target;
using Output = PanelLight.Output;
using Layout = PanelLight.Layout;

static class DisplayTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static List<Output> Screens(int n, int mask, bool fallback)
    {
        var list = new List<Output>();
        int slot = 0;
        for (int i=0;i<n;i++)
        {
            bool on = (mask & (1<<i)) != 0;
            uint hz = fallback ? 59u : new uint[]{60,100,144,165}[i];
            var d = new Output { Key = "GPU:"+i, Name="Same model", Device = "DISPLAY"+i,
                Active=on, Enabled=on, Primary=on && slot==0, Main=on && slot==0,
                X=slot*1920, Width=1920, Height=1080, Hz=hz, Selected=hz };
            d.Routes.Add("src"+i);
            for (int j=0;j<n;j++) if(j!=i) d.Routes.Add("src"+j);
            if (on) slot++;
            list.Add(d);
        }
        return list;
    }

    static void Simulate(int n)
    {
        int total=0, full=(1<<n)-1;
        var saved=Screens(n,full,false);
        foreach(var d in saved) d.X-=1920;
        saved[0].Y=100;
        for(int initial=1;initial<=full;initial++)
        for(int target=1;target<=full;target++)
        for(int main=0;main<n;main++)
        {
            if((target & (1<<main))==0) continue;
            var items=Screens(n,initial,false);
            for(int i=0;i<n;i++)
                if(!items[i].Enabled && (target & (1<<i))!=0) Output.Edit(items,items[i],false);
            for(int i=0;i<n;i++)
                if(items[i].Enabled && (target & (1<<i))==0) Output.Edit(items,items[i],false);
            if(items.Count(d=>d.Enabled && d.Main)!=1) throw new Exception("Lost main screen");
            Output.Edit(items,items[main],true);
            var plan=Output.Plan(items);
            if(plan==null || plan.Values.Distinct().Count()!=items.Count(d=>d.Enabled)) throw new Exception("Source collision");
            if(plan.Count==1 && Output.Edit(items,items[main],false)) throw new Exception("Disabled last screen");
            foreach(var d in items) if(d.Active && d.Enabled) {d.Selected=85;break;}
            var live=Screens(n,target,true);
            bool restoring=target==full && initial!=full;
            if(!Layout.Arrange(items,live,restoring ? saved : new List<Output>(),items[main].Key))
                throw new Exception("Invalid arrangement "+initial+" to "+target);
            if(live[main].X!=0 || live[main].Y!=0) throw new Exception("Wrong primary");
            for(int i=0;i<n;i++)
            {
                if(plan.ContainsKey(items[i])!=live[i].Active) throw new Exception("Target mismatch");
                if(!live[i].Active) continue;
                uint expected=items[i].Active ? items[i].Selected : restoring ? saved[i].Hz : 59u;
                if(live[i].Selected!=expected) throw new Exception("Rate mismatch");
                // A saved full layout must never supersede two already active displays.
                if(restoring && items.Count(d=>d.Active)==1 &&
                    (live[i].X!=saved[i].X-saved[main].X || live[i].Y!=saved[i].Y-saved[main].Y))
                    throw new Exception("Layout changed on extend");
                if (restoring && items[i].Active)
                    for(int j=0;j<n;j++)
                        if(items[j].Active && (live[i].X-live[j].X!=items[i].X-items[j].X ||
                            live[i].Y-live[j].Y!=items[i].Y-items[j].Y))
                            throw new Exception("Existing screen moved relative to its neighbor");
            }
            total++;
        }
        Check(total==(n==3 ? 84 : 480),n+" displays, "+total+" layout and rate simulations");
    }

    static void DisplayRegressions()
    {
        foreach(int n in new[]{3,4})
        {
            int all=(1<<n)-1;
            var current=Screens(n,3,false);
            current[0].X=-1920; current[1].X=0;
            current[0].Primary=current[0].Main=false;
            current[1].Primary=current[1].Main=true;
            var saved=Screens(n,all,false);
            saved[0].X=1920; saved[1].X=0;
            var target=Screens(n,all,true);
            Check(Layout.Arrange(current,target,saved,null) && target[0].X==-1920 &&
                target[1].X==0 && target[0].Selected==60 && target[1].Selected==100 &&
                Layout.Reachable(target),"PM-01 preserve current order against stale "+n+"-screen layout");
        }
        var items=Screens(3,7,false);
        Output.Edit(items,items[0],false);
        Output.Edit(items,items[0],false);
        Check(!items.Exists(d=>d.Dirty),"PM-03 no pending edit after undo");
        Output.Edit(items,items[0],false);
        Output.Edit(items,items[2],true);
        Output.Edit(items,items[0],false);
        Check(items[2].Main && !items[0].Main,"PM-03 honor explicit new primary");
        var expected=Screens(3,7,false);
        var live=Screens(3,7,false);
        live[1].Mirror=true;
        Check(!Output.Same(expected,live),"PM-04 detect mirror change alone");
        int saves=0,restores=0;
        Func<bool> save=()=>{saves++;return true;};
        Func<int> restore=()=>{restores++;return 0;};
        foreach(bool keep in new[]{true,false})
        foreach(Action<List<Output>> change in new Action<List<Output>>[]{
            v=>v[1].Mirror=true, v=>v[1].Key="different panel",v=>v.RemoveAt(1),
            v=>v.Clear(),v=>v[1].X++,v=>v[1].Width++,v=>v[1].Num++,v=>v[1].Hz++,
            v=>v[1].Device="new source",v=>v[1].Primary=true,v=>v[1].Active=false})
        {
            live=Screens(3,7,false);
            change(live);
            if(Layout.Confirm(expected,keep,()=>live,save,restore)!=Layout.Changed || saves!=0 || restores!=0)
                throw new Exception("Stale layout written");
        }
        Check(saves==0 && restores==0,"PM-02 cancel stale Keep and Revert across 22 cases");
        live=Screens(3,7,false);
        live.Reverse();
        Check(Layout.Confirm(expected,true,()=>live,save,restore)=="" && saves==1 && restores==0,"Keep once after reorder");
        Check(Layout.Confirm(expected,false,()=>live,save,restore)=="" && saves==1 && restores==1,"Manual or timeout revert once");
        Check(Layout.Confirm(expected,true,()=>live,()=>false,restore)!="" && restores==2,"Save failure restores safely");
        Check(Layout.Confirm(expected,true,()=>live,()=>{live.RemoveAt(0);return false;},restore)==Layout.Changed &&
            restores==2,"PM-02 disconnect during save prevents stale rollback");
    }

    internal static void Run()
    {
        DisplayRegressions();
        Simulate(3);
        Simulate(4);
        var a=Screens(4,15,false);
        var b=Screens(4,15,false);
        b.Reverse();
        Check(Output.Same(a,b),"Reordered monitors");
        b[1].Key="new device";
        Check(!Output.Same(a,b),"Reject hot swap");
        a[2].X+=20;
        Check(!Layout.Reachable(a),"Reject cursor gap or overlap");
        foreach(var d in a) { d.Routes.Clear(); d.Routes.Add("only"); }
        Check(Output.Plan(a)==null,"Reject insufficient GPU sources");
        var mode=new Output.DevMode {width=1920,height=1080,hz=100,depth=32};
        var other=mode;
        other.hz=60;
        Check(Output.Compatible(mode,other),"Same resolution 60 Hz");
        other.width=1280;
        Check(!Output.Compatible(mode,other),"Exclude other resolution");
        other=mode; other.flags=2;
        Check(!Output.Compatible(mode,other),"Exclude interlaced modes");
        Check(PanelLight.Layout.Classify(1, 1, 11) == 0, "PC panel");
        Check(PanelLight.Layout.Classify(1, 2, 11) == 1, "Duplicate");
        Check(PanelLight.Layout.Classify(2, 4, 5) == 2, "Extended with four targets");
        Check(PanelLight.Layout.Classify(1, 1, 5) == 3, "HDMI only");
        Check(PanelLight.Layout.Classify(1, 1, uint.MaxValue) == -1, "Unknown panel");
        Check(PanelLight.Layout.Apply(-1) == 87 && PanelLight.Layout.Apply(4) == 87, "Reject invalid modes");
        Check(!PanelLight.Layout.SameRate(100, 1, 60000, 1001), "Detect 100 to 59.94 Hz drop");
        Check(PanelLight.Layout.SameRate(100, 1, 100000, 1000), "Equivalent refresh fractions");
        Check(!PanelLight.Layout.SameRate(60, 1, 60000, 1001), "Preserve fractional rates");
        Check(!PanelLight.Layout.SameRate(0, 0, 100, 1), "Ignore invalid refresh fraction");
        const string laptop = @"DISPLAY\ABC0001\5&00000001&0&UID256";
        const string external = @"DISPLAY\DEF0002\5&00000001&0&UID257";
        string twin = external.Replace("257", "258");
        var wmi = new Dictionary<string, PanelLight>(StringComparer.OrdinalIgnoreCase);
        wmi.Add(PanelLight.Key(laptop + "_0"), new PanelLight { Internal = true });
        var panel = new Target { Key = laptop, BuiltIn = true };
        var msi = new Target { Key = external, BuiltIn = false };
        var replacement = new Target { Key = twin, BuiltIn = false };
        var devices = new List<string> { laptop, external, twin };
        Check(PanelLight.DeviceKey(@"\\?\DISPLAY#DEF0002#5&00000001&0&UID257#{guid}") == external &&
            PanelLight.DeviceKey("no-id") == "", "Device interface to WMI identity");

        var single = PanelLight.Match(new List<Target> { msi }, devices, 1);
        Check(single.Count == 1 && single[0].Key == external && !PanelLight.UsesPanel(single[0], wmi) &&
            PanelLight.CanWrite(single, 0, external), "External only, stale laptop WMI and first GDI entry");
        var internalOnly = PanelLight.Match(new List<Target> { panel }, devices, 0);
        Check(internalOnly.Count == 1 && PanelLight.UsesPanel(internalOnly[0], wmi),
            "Laptop only without a physical DDC handle");
        Check(!PanelLight.CanWrite(internalOnly, 0, external), "Old external slider rejected after switching");
        var replaced = PanelLight.Match(new List<Target> { replacement }, devices, 1);
        Check(!PanelLight.CanWrite(replaced, 0, external) && PanelLight.CanWrite(replaced, 0, twin),
            "Same-model hot swap cannot inherit old control");
        var clone = PanelLight.Match(new List<Target> { msi, panel }, devices, 2);
        Check(clone.Count == 2 && PanelLight.UsesPanel(clone[0], wmi) &&
            !PanelLight.CanWrite(clone, 0, laptop) && PanelLight.CanWrite(clone, 1, external),
            "Mirrored pair, GDI order differs from CCD");
        var mismatch = PanelLight.Match(new List<Target> { msi, panel }, devices, 1);
        Check(mismatch.All(t => t.Slot < 0) && !PanelLight.CanWrite(mismatch, 0, external),
            "Ambiguous clone handles disabled");
        Check(PanelLight.Match(null, new List<string> { "", external, external.ToLowerInvariant() }, 1).Count == 1,
            "Fallback deduplicates case variants and drops missing IDs");
        Check(PanelLight.Match(new List<Target>(), devices, 1).Count == 0, "No active targets");
        wmi[external] = new PanelLight();
        Check(!PanelLight.UsesPanel(msi, wmi), "External target cannot become Laptop via WMI");
        for (int count = 1; count <= 4; count++)
        {
            foreach (bool withPanel in new[] { true, false })
            {
                var rows = new List<PanelLight>();
                for (int i = 0; i < count; i++)
                {
                    bool builtIn = withPanel && i == count - 1;
                    var target = new Target { BuiltIn = builtIn, Key = builtIn ? laptop : external + i };
                    var active = PanelLight.Match(new List<Target> { target }, devices, 1);
                    Check(active.Count == 1 && PanelLight.UsesPanel(active[0], wmi) == builtIn &&
                        PanelLight.CanWrite(active, 0, target.Key) != builtIn, "Target route " + i + " of " + count);
                    rows.Add(new PanelLight { Name = builtIn ? "Laptop" : "Desk display", Internal = builtIn });
                }
                PanelLight.NumberDuplicates(rows);
                Check(rows.Select(x => x.Name).Distinct().Count() == count &&
                    rows.Count(x => x.Internal) == (withPanel ? 1 : 0),
                    count + " displays, same model, laptop active=" + withPanel);
            }
        }
    }
}
