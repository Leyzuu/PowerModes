// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Updates
{
    internal static readonly Version Current = typeof(Updates).Assembly.GetName().Version;
    static readonly string data = Preferences.DataDirectory;
    static readonly string stamp = Path.Combine(data,"UpdateCheck.utc");
    static readonly string disabled = Path.Combine(data,"Updates.off");
    static readonly string seen = Path.Combine(data,"Updates.version");
    const string changes = "Daily update alerts and manual checks are here. Custom taskbar styles pause after Explorer restarts or errors. Select a style again to resume.";
#if STORE
    const string channel = "Microsoft Store";
    const string destination = "ms-windows-store://pdp/?ProductId=9NJZ099HBR0C";
    static Task<bool> Query()
    {
        var completion = new TaskCompletionSource<bool>();
        var operation = Windows.Services.Store.StoreContext.GetDefault().GetAppAndOptionalStorePackageUpdatesAsync();
        operation.Completed = (result, state) => {
            try { completion.TrySetResult(result.GetResults().Count > 0); }
            catch (Exception ex) { completion.TrySetException(ex); }
        };
        return completion.Task;
    }
#else
    const string channel = "GitHub";
    static string destination;
    const int BuildNumber = 2;
    static bool previewRelease;

    [System.Runtime.Serialization.DataContract]
    sealed class Release
    {
        [System.Runtime.Serialization.DataMember(Name="tag_name")] public string Tag {get; set;}
        [System.Runtime.Serialization.DataMember(Name="draft")] public bool Draft {get; set;}
        [System.Runtime.Serialization.DataMember(Name="prerelease")] public bool Preview {get; set;}
    }

    internal static Version ParseTag(string tag)
    {
        if (String.IsNullOrEmpty(tag)) return null;
        var match=System.Text.RegularExpressions.Regex.Match(tag,@"\Av([0-9]{1,5})\.([0-9]{1,5})\.([0-9]{1,5})(?:-build\.([0-9]{1,5}))?\z");
        if (!match.Success) return null;
        return new Version(int.Parse(match.Groups[1].Value),int.Parse(match.Groups[2].Value),
            int.Parse(match.Groups[3].Value), match.Groups[4].Success ? int.Parse(match.Groups[4].Value) : 0);
    }

    internal static string FindUpdate(Stream json,Version installed)
    {
        var serializer=new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Release[]));
        var releases=(Release[])serializer.ReadObject(json);
        previewRelease=false;
        string tag=null;
        foreach (var release in releases)
        {
            if (release==null || release.Draft) continue;
            Version candidate=ParseTag(release.Tag);
            if (candidate==null || candidate<=installed) continue;
            installed=candidate;
            previewRelease=release.Preview;
            tag=release.Tag;
        }
        return tag;
    }

    static Task<bool> Query()
    {
        return Task.Run(delegate {
            var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/Leyzuu/PowerModes/releases?per_page=20");
            request.UserAgent = "PowerModes/" + Current.ToString(3);
            request.AllowAutoRedirect = false;
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            using (var response = (System.Net.HttpWebResponse)request.GetResponse())
            using (var stream = response.GetResponseStream())
            {
                if (response.StatusCode!=System.Net.HttpStatusCode.OK) throw new InvalidDataException();
                string tag=FindUpdate(stream,new Version(Current.Major,Current.Minor,Current.Build,BuildNumber));
                if (tag==null) return false;
                destination = "https://github.com/Leyzuu/PowerModes/releases/tag/"+tag;
                return true;
            }
        });
    }
#endif
    internal static bool Due(long now, long previous)
    {
        return previous <= 0 || previous > now || now - previous >= TimeSpan.TicksPerDay;
    }
    static bool DueNow()
    {
        long last;
        return !File.Exists(disabled) && (!long.TryParse(Preferences.Read(stamp,"0",s=>true),out last)
            || Due(DateTime.UtcNow.Ticks,last));
    }
    static void Mark()
    {
        Preferences.Save(stamp,DateTime.UtcNow.Ticks.ToString());
    }
    internal static Process Start(string mode)
    {
        return Process.Start(new ProcessStartInfo(Application.ExecutablePath,mode) { UseShellExecute=false });
    }
    // A short-lived process keeps networking and Store libraries out of the tray.
    internal static int Run(bool silent)
    {
        bool first;
        using (var gate = new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PowerModesUpdateWindow",out first))
        {
            if (!first)
            {
                if (!silent) gate.Set();
                return 0;
            }
            if (silent)
            {
                try
                {
                    if (!DueNow()) return 0;
                    Mark();
                    var pending = Query();
                    bool found = pending.Wait(15000) && pending.Result;
                    if (!gate.WaitOne(0)) return found ? 10 : 0;
                }
                catch { if (!gate.WaitOne(0)) return 0; }
            }
            Application.EnableVisualStyles();
            using (var form = new Form())
            using (var poll = new System.Windows.Forms.Timer { Interval=300 })
            {
                form.Text="Power Modes";
                form.Font=new Font("Segoe UI",10);
                form.AutoScaleMode=AutoScaleMode.Dpi;
                form.ClientSize=new Size(426,315);
                form.FormBorderStyle=FormBorderStyle.FixedDialog;
                form.MaximizeBox=false;
                form.MinimizeBox=false;
                form.StartPosition=FormStartPosition.CenterScreen;
                form.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                var title=new Label { Text="What's new in "+Current.ToString(3), Font=new Font("Segoe UI",15,FontStyle.Bold), Location=new Point(22,16), Size=new Size(385,35) };
                var notes=new Label { Text=changes, Location=new Point(24,59),Size=new Size(380,82) };
                var status=new Label { Text="Checking "+channel+"...", Location=new Point(24,150),Size=new Size(380,49) };
                var daily=new CheckBox { Text="Check "+channel+" daily for updates",Checked=!File.Exists(disabled),Location=new Point(22,206),Size=new Size(383,30) };
                var later=new Button { Text="Close",Location=new Point(140,253),Size=new Size(132,39),DialogResult=DialogResult.Cancel };
                var action=new Button { Text="Checking...",Enabled=false,Location=new Point(280,253),Size=new Size(123,39) };
                form.Controls.AddRange(new Control[]{title,notes,status,daily,later,action});
                form.CancelButton=later;
                bool available=false;
                daily.CheckedChanged+=delegate {
                    try { if (daily.Checked) File.Delete(disabled); else Preferences.Save(disabled,"1"); }
                    catch { status.Text="Could not save update preferences."; daily.Enabled=false; }
                };
                later.Click+=delegate { if (available) try { Mark(); } catch { } };
                EventHandler check=async delegate {
                    if (available)
                    {
                        try { Process.Start(new ProcessStartInfo(destination){UseShellExecute=true}); form.Close(); }
                        catch { status.Text="Could not open "+channel+"."; }
                        return;
                    }
                    action.Enabled=false;
                    status.Text="Checking "+channel+"...";
                    try
                    {
                        Mark();
                        var task=Query();
                        if (await Task.WhenAny(task,Task.Delay(15000))!=task) throw new TimeoutException();
                        available=await task;
                        if (form.IsDisposed) return;
#if !STORE
                        if (available && previewRelease) status.Text="Pre-release available. Review it on GitHub before installing.";
                        else
#endif
                        status.Text=available ? "Update available. Open "+channel+" to install it." : "No newer release found on "+channel+".";
                    }
                    catch { if (!form.IsDisposed) status.Text="Could not check "+channel+". Try again later."; }
                    if (form.IsDisposed) return;
                    action.Text=available ? "Update now" : "Check again";
                    later.Text=available ? "Remind me later" : "Close";
                    action.Enabled=true;
                };
                action.Click+=check;
                form.Shown+=check;
                poll.Tick+=delegate { if (gate.WaitOne(0)) form.Activate(); };
                poll.Start();
                Application.Run(form);
            }
            return 0;
        }
    }
    internal static bool FirstAfterUpgrade()
    {
        string current=Current.ToString();
        string old=Preferences.Read(seen,"",s=>true);
        if (old==current) return false;
        bool upgrade=old!="" || File.Exists(Path.Combine(data,"PowerTray-status.txt"));
        Preferences.Save(seen,current);
        return upgrade;
    }
    internal static bool CheckDue() { return DueNow(); }
}
