// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Output = PanelLight.Output;

static class PanelTests
{
    [STAThread]
    static int Main()
    {
        try
        {
            Resident.ConfigureDpi(true);
            PowerTray.CheckPanel();
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}

sealed partial class PowerTray
{
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
    [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process, int flags);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    static void Verify(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException(what);
    }

    internal static void CheckPanel()
    {
        using (var panel = new PowerTray(null, null))
        {
            Verify(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(panel.Handle),new IntPtr(-4)),
                "Panel must be per-monitor v2 aware");
            panel.project = panel.managing = true;
            panel.displays.Add(new Output { Name="Laptop", Device="A", Enabled=true });
            panel.displays.Add(new Output { Name="Desk", Device="B", Active=true, Enabled=true, Main=true });
            panel.displays.Add(new Output { Name="Desk", Device="b\0", Active=true });
            panel.displays.Add(new Output { Name="Studio", Device="C", Active=true, Enabled=true });
            Verify(panel.DisplayNumbers("A").Count==0, "Pending activation has no number");
            Verify(String.Join(" / ",panel.DisplayNumbers("B\0"))=="2 / 3", "Clone and pending removal keep active row IDs");
            Verify(String.Join("",panel.DisplayNumbers("C"))=="4", "Independent display number");
            panel.CheckScale();
            panel.CheckBadges();
        }
    }

    void CheckScale()
    {
        int count=0;
        foreach (int theme in new[]{ 1,2 })
        foreach (int percent in new[]{ 100,125,150,175,200,100 })
        foreach (var area in new[]{ new Rectangle(-2560,-120,2560,1350), new Rectangle(0,0,1366,720),
            new Rectangle(1920,-1080,1080,1850) })
        {
            look=theme;
            anchor=new Point(area.Right-8,area.Bottom-1);
            LayoutPanel(area,percent/100f);
            Draw();
            Verify(area.Contains(new Rectangle(origin,bitmap.Size)),"Panel clipped at "+percent+"%");
            if (area.Height>=1350) Verify(bitmap.Width==392*percent/100,"Wrong surface width");
            var hit=At(new MouseEventArgs(MouseButtons.Left,1,Px(318),Px(43),0));
            Verify(hit!=null && hit.id==50, "Identify hit target drifted");
            ++count;
        }
        Console.WriteLine("PASS per-monitor V2, "+count+" scale, positioning and hit tests");
    }

    void CheckBadges()
    {
        var offscreen=new Rectangle(-30000,-30000,1920,1080);
        int activations=0, user=0, gdi=0;
        using (var process=Process.GetCurrentProcess())
        {
            for (int i=0;i<100;i++)
            {
                IntPtr before=GetActiveWindow();
                var badge=new DisplayBadge();
                badges.Add(badge);
                badge.Activated+=delegate { ++activations; };
                badge.ShowNumber(offscreen,DisplayNumbers(i%2==0 ? "B" : "C"));
                Application.DoEvents();
                IntPtr window=badge.Handle;
                Verify(GetActiveWindow()==before && activations==0, "Identify took activation from the panel");
                Verify((GetWindowLongW(window,-20)&0x080800A8)==0x080800A8, "Badge must be topmost, click-through and non-activating");
                Verify(badge.Visible && offscreen.Contains(badge.Bounds), "Badge not visible on target");
                if (i<2)
                {
                    using (var frame=new Bitmap(badge.Width,badge.Height))
                    {
                        badge.DrawToBitmap(frame,badge.ClientRectangle);
                        int bright=0;
                        for (int y=0;y<frame.Height;y++)
                        for (int x=0;x<frame.Width;x++) if (frame.GetPixel(x,y).R>200) ++bright;
                        Verify(bright>100 && bright<frame.Width*frame.Height/2, "Missing badge glyphs");
                    }
                }
                ManageClick(50);
                Verify(badges.Count==1 && badges[0].Handle==window, "Repeat click duplicated badge");
                if (i==0)
                {
                    long first=badgeUntil;
                    System.Threading.Thread.Sleep(200);
                    DisplayTick();
                    Verify(IsWindow(window) && badge.Visible, "Badge blinked");
                    long start=Now;
                    ManageClick(50);
                    Verify(badgeUntil>=start+3000 && badgeUntil>first, "Repeat click did not renew lifetime");
                    while (Now<badgeUntil) { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
                    DisplayTick();
                }
                else Dismiss();
                Verify(!IsWindow(window) && badges.Count==0 && badgeUntil==0, "Badge leaked after expiry or dismissal");
                if (i==9) { user=GetGuiResources(process.Handle,1); gdi=GetGuiResources(process.Handle,0); }
            }
            int deltaUser=GetGuiResources(process.Handle,1)-user, deltaGdi=GetGuiResources(process.Handle,0)-gdi;
            Verify(deltaUser<=3 && deltaGdi<=3, "Badge UI resources grew");
            Console.WriteLine("PASS 100 offscreen badges, 0 activation events, expiry and repeat clicks, USER/GDI delta "+deltaUser+"/"+deltaGdi);
        }
    }
}
