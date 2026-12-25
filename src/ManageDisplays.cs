// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Output = PanelLight.Output;

sealed partial class PowerTray
{
    bool managing;
    int page, ratePage;
    List<Output> displays = new List<Output>();
    Output picking;
    List<uint> choices;
    long badgeUntil, refreshAt;
    readonly List<DisplayBadge> badges = new List<DisplayBadge>();

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x02E0 && !preview && Visible && !opening && !IsDisposed)
            QueueDpiRefresh();
        if (m.Msg == 0x219 && m.WParam.ToInt64() == 7 && project && Visible && !preview)
            refreshAt = Now + 700;
    }

    void LoadDisplays()
    {
        HideNumbers();
        displays = PanelLight.Layout.Connected();
        page = 0;
        picking = null;
        focus = hover = pressed = -1;
        layoutMode = CurrentLayout();
    }

    void DisplayTick()
    {
        if (badgeUntil != 0 && Now >= badgeUntil) HideNumbers();
        if (refreshAt == 0 || Now < refreshAt) return;
        refreshAt = 0;
        if (!Visible || !project) return;
        var live = PanelLight.Layout.Connected();
        if (previous != null)
        {
            if (!Output.Same(confirmation,live))
            {
                FinishLayout(false,true);
                Draw();
            }
            return;
        }
        if (Output.Same(displays,live)) return;
        LoadDisplays();
        InvalidateDisplays();
        pendingSensors = true;
        Draw();
    }

    void ManageLink()
    {
        int y = high - 79;
        if (HitBox(48,31,y,330,51)) Box(31,y,330,51,13,line);
        IconAt("\uE7F4",40,y,42,51,20,ink);
        TextAt("Manage displays",94,y+4,225,22,14,ink,true);
        TextAt(displays.Count + " connected  ·  " + displays.FindAll(d => d.Active).Count + " active",94,y+25,221,19,12,sub);
        IconAt("\uE76C",324,y,28,51,13,sub);
    }

    void Pager(int index,int count,int size)
    {
        if (count <= size) return;
        for (int i=0; i<2; i++)
        {
            int x=297+i*32;
            bool available = i==0 ? index>0 : (index+1)*size<count;
            if (available && HitBox(53+i,x,63,31,26)) Box(x,63,31,26,10,line);
            IconAt(i==0 ? "\uE70E" : "\uE70D",x,63,31,26,13,available ? ink : sub);
        }
    }

    void ManagePage()
    {
        if (HitBox(49,26,25,36,36,"Back")) Box(26,25,36,36,18,line);
        IconAt("\uE72B",26,25,36,36,16,ink);
        TextAt(picking == null ? "Manage displays" : "Refresh rate",68,25,206,36,18,ink,true);
        if (picking != null) { RatePage(); return; }
        bool hot=HitBox(50,278,27,83,32,"Show numbers on active screens");
        Box(278,27,83,32,16,hot ? line : card);
        TextAt("Identify",278,27,83,32,13,ink,true,1);
        int first=page*4, count=Math.Min(4,displays.Count-first);
        int step=Math.Min(83,(high-164)/Math.Max(1,count));
        bool dirty=displays.Exists(d=>d.Dirty);
        string info=displays.Count==0 ? "No displays available" : displays.FindAll(d=>d.Enabled).Count+" of "+displays.Count+" selected";
        if (dirty) info+="   ·   Pending changes";
        TextAt(error=="" ? info : error,32,63,displays.Count>4 ? 263 : 330,26,12,error=="" ? sub : ink);
        Pager(page,displays.Count,4);
        for(int i=0;i<count;i++)
        {
            var d=displays[first+i];
            int y=92+i*step, h=step-6, mid=y+h/2;
            bool showHz=d.Active && d.Enabled && !d.Mirror && d.Hz>1;
            bool pick=d.Enabled && !d.Main && HitBox(60+i,31,y,showHz ? 180 : 262,h,"Set as main display");
            bool toggle=HitBox(64+i,296,y,65,h,d.Enabled ? "Disable display" : "Enable display");
            Box(31,y,330,h,14,pick||toggle ? line : card);
            if (d.Dirty) Outline(31,y,330,h,14,sub);
            Color c=d.Enabled ? ink : sub;
            if (d.Main) Box(44,mid-12,31,22,5,accent);
            else Outline(44,mid-12,31,22,5,c);
            Box(53,mid+12,13,2,1,c);
            TextAt((first+i+1).ToString(),44,mid-12,31,22,12,d.Main ? inverse : c,true,1);
            int w=showHz ? 122 : 201;
            TextAt(d.Name,86,mid-20,w,22,13,c,true);
            string status=!d.Enabled ? "Off" : d.Main ? "Main display" : "Set as main";
            TextAt(status,86,mid+1,w,18,12,sub);
            if (showHz)
            {
                bool over=HitBox(68+i,212,mid-16,80,32,"Refresh rate for "+d.Name);
                bool changed=d.Selected!=d.Hz;
                Box(212,mid-15,80,30,15,changed ? accent : over ? line : card);
                TextAt(d.Selected+" Hz",215,mid-15,57,30,12,changed ? inverse : ink,true,1);
                IconAt("\uE70D",270,mid-15,16,30,10,changed ? inverse : sub);
            }
            ToggleAt(310,mid-11,d.Enabled);
        }
        int bottom=high-63;
        if(bottom-92-count*step>=30 && count>0)
            TextAt(displays.Exists(d=>d.Mirror) ? "Use Extend to change individual refresh rates." :
                "Select a display to make it main, or tap Hz to adjust.",31,bottom-33,330,25,12,sub,false,1);
        if(HitBox(51,31,bottom,112,38)) Box(31,bottom,112,38,16,line);
        TextAt("Cancel",31,bottom,112,38,13,ink,true,1);
        if(dirty) HitBox(52,153,bottom,208,38);
        Box(153,bottom,208,38,17,dirty ? accent : card);
        TextAt("Apply changes",153,bottom,208,38,13,dirty ? inverse : sub,true,1);
    }

    void RatePage()
    {
        TextAt(picking.Name,32,63,254,26,13,sub,true);
        Pager(ratePage,choices.Count,6);
        TextAt(picking.Width+" × "+picking.Height+"   ·   "+picking.Hz+" Hz now",32,90,330,24,13,sub);
        int step=Math.Min(49,(high-164)/Math.Max(1,Math.Min(6,choices.Count)));
        for(int i=0;i<6 && i+ratePage*6<choices.Count;i++)
        {
            uint hz=choices[ratePage*6+i];
            int y=123+i*step;
            bool selected=hz==picking.Selected, hot=HitBox(72+i,31,y,330,step-4);
            Box(31,y,330,step-4,12,selected ? accent : hot ? line : card);
            TextAt(hz+" Hz",47,y,212,step-4,14,selected ? inverse : ink,true);
            if(selected) IconAt("\uE73E",316,y,31,step-4,15,inverse);
        }
        TextAt("Only rates supported at this resolution are shown.",31,high-46,330,25,12,sub,false,1);
    }

    void ManageClick(int id)
    {
        focus=-1;
        if(id==49 && picking!=null) { picking=null; Animate(3); }
        else if(id==48 || id==49 || id==51)
        {
            managing=id==48;
            LoadDisplays();
            Animate(3);
        }
        else if(id==50) Identify();
        else if(id==53 || id==54)
        {
            int delta=id==53 ? -1 : 1;
            if(picking!=null) ratePage=Math.Max(0,Math.Min((choices.Count-1)/6,ratePage+delta));
            else page=Math.Max(0,Math.Min((displays.Count-1)/4,page+delta));
        }
        else if(id>=72 && id<78 && picking!=null)
        {
            int pos=ratePage*6+id-72;
            if(pos<choices.Count) picking.Selected=choices[pos];
            picking=null;
            Animate(3);
        }
        else if(id>=60 && id<72)
        {
            int pos=page*4+(id-60)%4;
            if(pos>=displays.Count) return;
            var d=displays[pos];
            if(id>=68)
            {
                choices=d.Rates();
                if(choices.Count==0) { error="Refresh rates unavailable."; return; }
                picking=d;
                ratePage=Math.Max(0,choices.IndexOf(d.Selected)/6);
                Animate(3);
            }
            else if(!Output.Edit(displays,d,id<64)) error="Keep at least one screen on.";
        }
        else if(id==52 && displays.Exists(d=>d.Dirty))
        {
            HideNumbers();
            var old=PanelLight.Layout.Read();
            if(old==null || !Output.Same(displays,PanelLight.Layout.Connected()))
            {
                LoadDisplays();
                error="Displays changed. Review and try again.";
                return;
            }
            try
            {
                if(!old.Configure(displays))
                {
                    CancelApply(old);
                }
                else BeginConfirmation(old);
            }
            catch { CancelApply(old); throw; }
        }
    }

    void CancelApply(PanelLight.Layout old)
    {
        if (!Output.SameHardware(displays,PanelLight.Layout.Connected())) error=PanelLight.Layout.Changed;
        else error=old.Restore()==0 ? "Unsupported combination. Changes reverted." :
            "Could not restore displays. Use Win + P.";
        LoadDisplays();
        InvalidateDisplays();
        pendingSensors=true;
    }

    sealed class DisplayBadge : Form
    {
        internal DisplayBadge()
        {
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            BackColor=Color.FromArgb(32,32,32);
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            // A layered window with WS_EX_TRANSPARENT passes mouse input through.
            Opacity=.98;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var p=base.CreateParams; p.ExStyle|=0x080000A0; return p; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using(var f=new Font("Segoe UI",ClientSize.Height/2f,FontStyle.Bold,GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics,Text,f,ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }

        internal void ShowNumber(Rectangle area, List<string> ids)
        {
            Text=String.Join(" / ",ids);
            Bounds=new Rectangle(area.Left+32,area.Top+32,124,96);
            float factor=WindowScale(Handle);
            int width=124+72*(ids.Count-1);
            factor=Math.Min(factor,Math.Min(area.Width/(width+64f),area.Height/160f));
            int margin=(int)Math.Round(32*factor);
            Bounds=new Rectangle(area.Left+margin,area.Top+margin,
                (int)Math.Round(width*factor),(int)Math.Round(96*factor));
            // WinForms TopMost=true during Show activates the badge even with
            // ShowWithoutActivation. Raise it separately with SWP_NOACTIVATE.
            Show();
            if (!SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13))
                throw new InvalidOperationException("Could not show display numbers.");
            Update();
        }
    }

    List<string> DisplayNumbers(string device)
    {
        var ids=new List<string>();
        device=device.TrimEnd('\0');
        for(int i=0;i<displays.Count;i++)
        {
            var d=displays[i];
            if(d.Active && !String.IsNullOrEmpty(d.Device) &&
                String.Equals(d.Device.TrimEnd('\0'),device,StringComparison.OrdinalIgnoreCase))
                ids.Add((i+1).ToString());
        }
        return ids;
    }

    void Identify()
    {
        // A second click extends the display time without tearing down the windows.
        if (badges.Count==0)
        {
            try
            {
                foreach(var monitor in Screen.AllScreens)
                {
                    var ids=DisplayNumbers(monitor.DeviceName);
                    if(ids.Count==0) continue;
                    var badge=new DisplayBadge();
                    badges.Add(badge);
                    badge.ShowNumber(monitor.Bounds,ids);
                }
            }
            catch
            {
                HideNumbers();
                throw;
            }
        }
        if (badges.Count==0) { error="No active displays found. Try again."; return; }
        badgeUntil=Now+3000;
    }

    void HideNumbers()
    {
        foreach(var b in badges) b.Dispose();
        badges.Clear();
        badgeUntil=0;
    }
}
