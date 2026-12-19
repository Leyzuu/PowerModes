// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Output = PanelLight.Output;
using Layout = PanelLight.Layout;

// Pure simulated workloads. No calls to Windows display configuration or real monitors.
static class DisplayStress
{
    static readonly int[] widths = {1080, 1920, 2560, 3840};
    static readonly int[] heights = {1920, 1080, 1440, 2160};
    static readonly uint[] rates = {60, 75, 100, 120, 144, 165};

    static Output Copy(Output d)
    {
        return new Output { Key=d.Key, Name=d.Name, Device=d.Device, X=d.X, Y=d.Y,
            Width=d.Width, Height=d.Height, Hz=d.Hz, Selected=d.Selected, Main=d.Main,
            Primary=d.Primary, Active=d.Active, Enabled=d.Enabled };
    }

    static void Place(List<Output> items, bool vertical, Random rng)
    {
        int distance=0;
        foreach(var d in items)
        {
            if(!d.Active) continue;
            int offset=rng.Next(-150,150);
            d.X=vertical ? offset : distance;
            d.Y=vertical ? distance : offset;
            distance+=vertical ? d.Height : d.Width;
        }
        var main=items.Single(d=>d.Primary);
        int x=main.X,y=main.Y;
        foreach(var d in items) {d.X-=x; d.Y-=y;}
    }

    internal static void Run(int seed, int iterations)
    {
        var rng=new Random(seed);
        int edits=0, stale=0;
        for(int test=0;test<iterations;test++)
        {
            int n=3+test%2, primary=rng.Next(n-1);
            var before=new List<Output>();
            for(int i=0;i<n;i++)
            {
                int dim=rng.Next(widths.Length);
                uint hz=rates[rng.Next(rates.Length)];
                var d=new Output {Key="GPU#"+i,Device="display"+i,Name="Same model",
                    Active=i<n-1,Enabled=i<n-1,Primary=i==primary,Main=i==primary,
                    Width=widths[dim],Height=heights[dim],Hz=hz,Selected=hz};
                for(int j=0;j<n;j++) d.Routes.Add("source"+((j+i)%n));
                before.Add(d);
            }
            Place(before,rng.Next(2)==0,rng);
            var saved=before.Select(Copy).OrderBy(d=>rng.Next()).ToList();
            foreach(var d in saved) d.Active=d.Enabled=true;
            Place(saved,rng.Next(2)==0,rng);
            var live=saved.Select(Copy).OrderBy(d=>rng.Next()).ToList();
            foreach(var d in live) d.Hz=d.Selected=59;
            if(!Layout.Arrange(before,live,saved,null) || !Layout.Reachable(live))
                throw new Exception("Unreachable desktop at "+test);
            foreach(var old in before.Where(d=>d.Active))
            {
                var actual=live.Single(d=>d.Key==old.Key);
                if(actual.X!=old.X || actual.Y!=old.Y || actual.Selected!=old.Hz)
                    throw new Exception("Changed origin, relative position or rate at "+test);
            }
            for(int step=0;step<12;step++)
            {
                var item=before[rng.Next(n)];
                bool choose=rng.Next(5)==0;
                bool allowed=choose ? item.Enabled : !item.Enabled || before.Count(d=>d.Enabled)>1;
                if(Output.Edit(before,item,choose)!=allowed || before.Count(d=>d.Main)!=1 ||
                    !before.Any(d=>d.Main && d.Enabled)) throw new Exception("Edit invariant at "+test);
                edits++;
            }
            var plan=Output.Plan(before);
            if(plan==null || plan.Values.Distinct().Count()!=before.Count(d=>d.Enabled))
                throw new Exception("Routing at "+test);
            var changed=live.Select(Copy).ToList();
            var victim=changed[rng.Next(n)];
            switch(test%5)
            {
                case 0: victim.Key+="swap";break;
                case 1: victim.Mirror=true;break;
                case 2: changed.Remove(victim);break;
                case 3: victim.Hz++;break;
                default: victim.Y++;break;
            }
            int writes=0;
            var result=Layout.Confirm(live,rng.Next(2)==0,()=>changed,()=>{writes++;return true;},()=>{writes++;return 0;});
            if(result!=Layout.Changed || writes!=0) throw new Exception("Stale write at "+test);
            stale++;
        }
        Console.WriteLine("PASS stress seed {0}: {1} layouts, {2} edit attempts, {3} stale confirmations blocked",seed,iterations,edits,stale);
    }
}
