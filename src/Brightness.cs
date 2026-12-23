// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;

sealed partial class PowerTray
{
    const int Shared = 1000;
    readonly string dimFile = Path.Combine(root,"Brightness.software");
    readonly string syncFile = Path.Combine(root,"Brightness.sync");
    Dictionary<string,int> desired = new Dictionary<string,int>();
    readonly HashSet<string> failedRoutes = new HashSet<string>();
    bool software, sync, reading, scanAgain;
    int epoch, waiting, attempts;
    static readonly int[] delays = {1000,2000,5000};
    bool Grouped { get { return sync && lights.Count > 1; } }
    int HeightForRows() { return 380 + 40 * rows + (Grouped ? 40 : 0); }

    void FetchLevels()
    {
        epoch = bus[PanelLink.Epoch];
        var data = bus.ReadLevels(PanelLink.Applied, bus[PanelLink.Applied], epoch);
        if (data != null) desired = data;
    }
    void SendLevels()
    {
        if (epoch == bus[PanelLink.Epoch])
            waiting = bus.Publish(PanelLink.Desired, epoch, desired);
    }
    void PollLevels()
    {
        if (epoch != bus[PanelLink.Epoch])
        {
            waiting = 0;
            desired.Clear();
            FetchLevels();
            InvalidateDisplays();
            pendingSensors = true;
            Draw();
        }
        if (waiting == 0 || waiting != bus[PanelLink.Ack]) return;
        var actual = bus.ReadLevels(PanelLink.Applied, bus[PanelLink.Applied], epoch);
        if (actual == null) return;
        waiting = 0;
        if (actual.Count != desired.Count)
        {
            desired = actual;
            error = "Dimming unavailable. Rescan displays.";
            InvalidateDisplays();
            pendingSensors = true;
            Draw();
        }
    }
    void BrightnessAction(int id)
    {
        if (id == 15)
        {
            Preferences.Save(syncFile,sync ? "0" : "1");
            sync = !sync;
            Reflow();
            return;
        }
        if (id == 16)
        {
            Preferences.Save(dimFile,software ? "0" : "1");
            software = !software;
        }
        if (id == 17 || !software)
        {
            desired.Clear();
            SendLevels();
        }
        InvalidateDisplays();
        Scan();
    }
    void LoadLights(List<PanelLight> devices)
    {
        lights.Clear();
        foreach (var device in devices)
            if (device.Route != null && failedRoutes.Contains(device.Route)) device.Percent = -1;
        bool retry = attempts < delays.Length && (devices.Count == 0 ||
            devices.Exists(d => d.Percent < 0 && (d.Route == null || !desired.ContainsKey(d.Route))));
        if (retry) remapAt = Now + delays[attempts++];
        foreach (var d in devices)
        {
            int level = 100;
            bool active = d.Route != null && desired.TryGetValue(d.Route,out level);
            bool pending = d.Percent < 0 && retry && !active;
            bool dim = active || (software && d.Route != null && !pending && d.Percent < 0);
            lights.Add(new Light { device = d, dim = dim, pending = pending, value = active ? level : dim ? 100 : d.Percent });
        }
    }
    void ChangeBrightness(int index, int amount)
    {
        if (preview || epoch != bus[PanelLink.Epoch]) return;
        if (index == Shared && !Grouped) return;
        int value = Math.Max(0,Math.Min(100,amount));
        bool changed = false, recovered = false;
        for (int i=0; i<lights.Count; i++)
        {
            var light = lights[i];
            if ((index != Shared && index != i) || light.value < 0) continue;
            if (!light.dim) { Adjust(i,value); continue; }
            string route = light.device.Route;
            if (value == 100)
            {
                desired.Remove(route);
                recovered |= light.device.Percent >= 0;
            }
            else
            {
                if (desired.Count >= PanelLink.Limit && !desired.ContainsKey(route)) continue;
                desired[route] = value;
            }
            light.value = value;
            changed = true;
        }
        if (changed)
        {
            SendLevels();
            if (recovered) remapAt = Now + 360;
            Draw();
        }
    }
    void Slider(int index,int y,string name,int value,bool mixed,bool failed)
    {
        bool hot = HitBox(100+index,148,y-13,213,36,name);
        int dx = (int)Math.Round(value * 1.47);
        Box(153,y+1,164,8,4,line);
        if (!mixed)
        {
            if (value > 0) Box(153,y+1,dx+9,8,4,accent);
            Box(152+dx,y-3,19,19,10,Gray(0,36));
            Box(153+dx,y-4,17,17,9,Color.White);
            Outline(153+dx,y-4,17,17,9,hot ? ink : Gray(0,38));
        }
        TextAt(failed ? "Retry" : mixed ? "Mixed" : value+"%",317,y-10,44,30,mixed ? 11 : 13,ink,true,2);
    }
    void Brightness()
    {
        TextAt("Brightness",31,223,98,34,15,ink,true);
        if (desired.Count > 0)
        {
            HitBox(17,125,225,54,29,"Clear dimming on all displays");
            TextAt("Clear",125,225,54,29,12,ink,true,1);
        }
        bool hot = HitBox(14,181,225,76,29,"Refresh displays and brightness");
        Box(181,225,76,29,14,hot ? accent : line);
        IconAt("\uE72C",187,225,17,29,12,hot ? inverse : ink);
        TextAt(scanning ? "Scan..." : "Rescan",204,225,50,29,12,hot ? inverse : ink,true,1);
        ProjectButton(265,225);
        if (lights.Count > 1)
        {
            HitBox(15,31,259,330,36,"Use one slider for supported displays");
            TextAt("Sync all displays",31,258,168,36,13,ink);
            ToggleAt(317,265,sync);
        }
        else TextAt(lights.Count == 0 ? (scanning || remapAt != 0 ? "Reading displays..." : "No active displays found.") :
            "1 display detected",31,258,328,36,12,sub);
        Box(31,296,330,1,0,line);
        int y = 312;
        if (Grouped)
        {
            int count = lights.FindAll(x=>x.value >= 0).Count;
            TextAt(count+" of "+lights.Count+" displays",31,y-10,117,30,13,ink,true);
            if (count > 0)
            {
                int first = lights.Find(x=>x.value>=0).value;
                Slider(Shared,y,"Synced brightness",first,lights.Exists(x=>x.value>=0 && x.value!=first),false);
            }
            else TextAt("Unavailable",163,y-10,198,30,12,sub,false,2);
            y += 40;
        }
        for (int j=0; j<rows && j+offset<lights.Count; j++,y+=40)
        {
            int i = offset+j;
            Light v = lights[i];
            PanelLight d = v.device;
            bool available = v.value >= 0;
            string state = v.pending ? "Checking..." : v.error ? "Retry" : v.dim ? "Software dimming" :
                available ? "Hardware" : d.Mirrored ? "Shared desktop" : "Brightness unavailable";
            IconAt(d.Internal ? "\uE770" : "\uE7F4",30,y-10,17,30,15,sub);
            bool stacked = !Grouped && (v.dim || !available);
            TextAt(d.Name,53,y-(stacked ? 15 : 10),Grouped ? 128 : 96,stacked ? 20 : 30,13,ink);
            if (stacked) TextAt(v.dim ? "Software dimming" : "Detected",53,y+4,98,17,10,sub);
            if (Grouped || !available)
                TextAt(state+(Grouped && available && !v.error ? "   "+v.value+"%" : ""),Grouped ? 181 : 151,y-10,Grouped ? 180 : 210,30,12,sub,false,2);
            else Slider(i,y,d.Name+" "+d.DisplayName,v.value,false,v.error);
        }
        if (lights.Count > rows)
        {
            TextAt((offset+1)+"-"+(offset+rows)+" of "+lights.Count,172,258,72,36,11,sub,false,1);
            for (int i=0;i<2;i++)
            {
                int x = 245+i*30;
                if (HitBox(12+i,x,261,28,28)) Box(x,261,28,28,10,line);
                IconAt(i==0 ? "\uE70E" : "\uE70D",x,261,28,28,13,ink);
            }
        }
    }
}
