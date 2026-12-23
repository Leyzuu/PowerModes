// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;

sealed partial class PowerTray
{
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window,int index);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    static void Require(bool condition,string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }
    [STAThread]
    public static int TestMain()
    {
        try
        {
            var external = new PanelLight.Target { Key = "DISPLAY\\A", BuiltIn = false };
            var group = new List<PanelLight.Target> { external };
            string route = PanelLight.Independent("one",group);
            Require(route != null && route != PanelLight.Independent("two",group),"Independent route");
            group.Add(new PanelLight.Target {Key="DISPLAY\\B",BuiltIn=false});
            Require(PanelLight.Independent("one",group)==null,"Reject clone");
            group.RemoveAt(1);
            external.BuiltIn = true;
            Require(PanelLight.Independent("one",group)==null,"Reject built-in");
            external.BuiltIn = null;
            Require(PanelLight.Independent("one",group)==null,"Reject unknown");
            using (var app = new PowerTray(null,null))
            {
                var d = new PanelLight {Name="External",Route=route};
                var inputs = new List<PanelLight> {new PanelLight {Name="Laptop",Internal=true,Percent=0},d};
                for(int i=0;i<4;i++)
                {
                    app.LoadLights(inputs);
                    Require(app.lights[0].value == 0 && !app.lights[0].dim,"Zero is a hardware reading");
                    Require(app.lights[1].pending == (i<3) && app.lights[1].value==-1,"Bounded retries, default off");
                }
                app.software = true;
                app.LoadLights(inputs);
                Require(app.lights[1].value==100 && app.lights[1].dim && app.desired.Count==0,"No automatic dimming");
                app.desired[route]=36;
                d.Percent=85;
                app.LoadLights(inputs);
                Require(app.lights[1].dim && app.lights[1].value==36,"Keep active layer on recovery");
                app.desired.Clear();
                app.LoadLights(inputs);
                Require(!app.lights[1].dim && app.lights[1].value==85,"Clear returns control to DDC");
                app.failedRoutes.Add(route);
                app.LoadLights(inputs);
                Require(app.lights[1].dim && app.lights[1].value==100,"Read-only display");
                app.InvalidateDisplays();
                Require(app.failedRoutes.Count==0 && app.lights.Count==0 && app.attempts==0,"Reset on change");
            }
            using (var host=new PanelLink(null))
            using (var client=new PanelLink(host.Name))
            {
                host[PanelLink.Epoch]=1;
                var levels = new Dictionary<string,int>();
                int n=0;
                for (int i=0;i<10000;i++)
                {
                    levels["device"+(i%4)]=i%100;
                    n=client.Publish(PanelLink.Desired,1,levels);
                    if (i%19==0) Require(host.ReadLevels(PanelLink.Desired,n,1).Count==levels.Count,"Snapshot");
                }
                var snapshot=host.ReadLevels(PanelLink.Desired,n,1);
                foreach (var pair in levels) Require(snapshot[pair.Key]==pair.Value,"Last value wins");
                Require(host.ReadLevels(PanelLink.Desired,n-2,1)==null,"Reject stale sequence");
                host[PanelLink.Epoch]=2;
                Require(host.ReadLevels(PanelLink.Desired,n,1)==null,"Reject stale topology");
                Require(host.ReadLevels(PanelLink.Desired,n,2)==null,"Reject previous commands");
            }
            Require(DimLayer.Alpha(-1)==204 && DimLayer.Alpha(100)==0,"Alpha cap");
            using (var process=Process.GetCurrentProcess())
            {
                int baseline=process.HandleCount;
                for(int i=0;i<100;i++)
                {
                    using(var layer=new DimLayer())
                    {
                        IntPtr active=GetForegroundWindow();
                        int[] rect={-30000,-30000,8,8};
                        Require(layer.Set(rect,5),"Create offscreen test layer");
                        IntPtr window=layer.Handle;
                        Require((GetWindowLongW(window,-20)&0x080800A8)==0x080800A8,"Non-activating click-through layer");
                        Require(layer.Set(rect,99) && layer.Handle==window,"Reuse one layer");
                        Require(GetForegroundWindow()!=window || active==window,"No focus change");
                        layer.Dispose();
                        Require(!IsWindow(window),"Destroy layer");
                    }
                    if (i==9) { process.Refresh(); baseline=process.HandleCount; }
                }
                process.Refresh();
                Require(process.HandleCount <= baseline+5,"Unexpected handle growth");
                Console.WriteLine("PASS 100 offscreen layer cycles, handle delta after warmup: "+(process.HandleCount-baseline));
            }
            Console.WriteLine("PASS routes, fallback, recovery, 10000 shared-memory updates, topology invalidation");
            return 0;
        }
        catch(Exception e) {Console.Error.WriteLine(e); return 1;}
    }
}
static class BrightnessTests
{
    [STAThread] static int Main() {return PowerTray.TestMain();}
}
