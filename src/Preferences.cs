// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Text;

static class Preferences
{
#if STORE
    [System.Runtime.InteropServices.DllImport("kernel32.dll", ExactSpelling = true)]
    static extern int GetCurrentPackageFamilyName(ref uint length, StringBuilder name);

    static string ResolveDataDirectory()
    {
        // Unpacked preview renders have no package identity.
        uint length = 0;
        if (GetCurrentPackageFamilyName(ref length, null) == 15700)
            return AppDomain.CurrentDomain.BaseDirectory;
        return Windows.Storage.ApplicationData.Current.LocalFolder.Path;
    }
    internal static readonly string DataDirectory = ResolveDataDirectory();
#else
    internal static readonly string DataDirectory = AppDomain.CurrentDomain.BaseDirectory;
#endif

    public static string Read(string path, string fallback, Predicate<string> valid)
    {
        foreach (var p in new[]
        {
            path,
            path + ".bak"
        }

        )
        {
            try
            {
                if (File.Exists(p))
                {
                    var s = File.ReadAllText(p).Trim();
                    if (valid(s))
                        return s;
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return fallback;
    }

    public static void Save(string path, string value)
    {
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (File.Exists(path) && File.ReadAllText(path).Trim() == value)
                return;
            using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(value);
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }

            if (File.Exists(path))
                File.Replace(tmp, path, path + ".bak");
            else
                File.Move(tmp, path);
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
    }
}

static class Bindings
{
    public static readonly int[] Defaults =
    {
        0x731,
        0x732,
        0x733,
        0x720
    };
    public static readonly string[] Labels =
    {
        "Gaming",
        "Creator",
        "Everyday",
        "Panel"
    };
    static readonly string FileName = Path.Combine(Preferences.DataDirectory, "Shortcuts.keys");
    public static bool Allowed(int code)
    {
        int k = code & 255, m = code >> 8;
        return m >= 0 && m <= 7 && (k >= 112 && k <= 135 && k != 123 || m != 0 && (k >= 48 && k <= 57 || k >= 65 && k <= 90 || k >= 96 && k <= 111 || k == 32 || k >= 33 && k <= 40 || k >= 186 && k <= 192 || k >= 219 && k <= 222));
    }

    public static string Format(int c)
    {
        int k = c & 255;
        return ((c & 512) != 0 ? "Ctrl + " : "") + ((c & 256) != 0 ? "Alt + " : "") + ((c & 1024) != 0 ? "Shift + " : "") + (k >= 48 && k <= 57 ? ((char)k).ToString() : ((System.Windows.Forms.Keys)k).ToString());
    }

    static bool Parse(string s)
    {
        var a = s.Split(',');
        if (a.Length != 4)
            return false;
        int[] v = new int[4];
        for (int i = 0; i < 4; i++)
            if (!int.TryParse(a[i], out v[i]) || !Allowed(v[i]) || Array.IndexOf(v, v[i]) != i)
                return false;
        return true;
    }

    public static int[] Read()
    {
        return Array.ConvertAll(Preferences.Read(FileName, String.Join(",", Defaults), Parse).Split(','), int.Parse);
    }

    public static void Save(int[] v)
    {
        Preferences.Save(FileName, String.Join(",", v));
    }
}
