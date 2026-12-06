using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ConnectivityManager;

/// <summary>Hosts the Windows RDP ActiveX control (mstscax.dll) - same control mstsc / RDCMan use.</summary>
internal class RdpHost : AxHost
{
    // Password setter lives on the non-scriptable interface; first vtable slot after IUnknown.
    [ComImport, Guid("c1e6743a-41c1-4a74-832a-0dd06c1c7a0e"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMsTscNonScriptable
    {
        void put_ClearTextPassword([MarshalAs(UnmanagedType.BStr)] string pw);
    }

    static readonly string[] ProgIds =
    {
        "MsRdpClient10NotSafeForScripting", "MsRdpClient9NotSafeForScripting",
        "MsRdpClient8NotSafeForScripting",  "MsRdpClient7NotSafeForScripting",
        "MsRdpClient6NotSafeForScripting",  "MsRdpClient5NotSafeForScripting"
    };

    // Known CLSIDs of the "NotSafeForScripting" RDP clients (last-resort fallback).
    static readonly string[] KnownClsids =
    {
        "{54D38BF7-B1EF-4479-9674-1BD6EA465258}",   // MsRdpClient9
        "{4EB5335B-6429-477D-B922-E06A28ECD8BF}",   // MsRdpClient7
        "{7CACBD7B-0D99-468F-AC33-22E495C0AFE5}"    // MsRdpClient6
    };

    static string FindClsid()
    {
        // 1. well-known ProgIDs, newest first
        foreach (var p in ProgIds)
        {
            try { var t = Type.GetTypeFromProgID(p); if (t != null) return t.GUID.ToString("B"); }
            catch { }
        }

        // 2. scan the registry for any MsRdpClient* / MsTscAx* ProgID
        try
        {
            using var hkcr = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, RegistryView.Default);
            var cands = hkcr.GetSubKeyNames()
                .Where(n => n.StartsWith("MsRdpClient", StringComparison.OrdinalIgnoreCase) ||
                            n.StartsWith("MsTscAx", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(n => n.Contains("NotSafe", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(n =>
                {
                    var m = Regex.Match(n, @"MsRdpClient(\d+)", RegexOptions.IgnoreCase);
                    return m.Success ? int.Parse(m.Groups[1].Value) : 0;
                })
                .ToList();
            foreach (var n in cands)
            {
                using var k = hkcr.OpenSubKey(n + "\\CLSID");
                if (k?.GetValue("") is string v && v.Length > 0) return v;
            }
        }
        catch { }

        // 3. known CLSIDs, if registered
        foreach (var c in KnownClsids)
        {
            using var k = Registry.ClassesRoot.OpenSubKey("CLSID\\" + c);
            if (k != null) return c;
        }

        string dll = Path.Combine(Environment.SystemDirectory, "mstscax.dll");
        throw new InvalidOperationException(
            "Remote Desktop ActiveX control is not registered.\n" +
            $"mstscax.dll present: {File.Exists(dll)}   64-bit process: {Environment.Is64BitProcess}\n" +
            "Try (as Administrator): regsvr32 mstscax.dll");
    }

    public RdpHost() : base(FindClsid()) { }

    /// <summary>0 = disconnected, 1 = connected, 2 = connecting</summary>
    public new int State
    {
        get { try { dynamic o = GetOcx(); return (int)o.Connected; } catch { return 0; } }
    }

    /// <summary>Ask the server to change the desktop size (Windows 8.1+/2012 R2+); ignored if unsupported.</summary>
    public void TryResize(int width, int height)
    {
        try
        {
            dynamic o = GetOcx();
            o.UpdateSessionDisplaySettings((uint)Math.Max(width, 200), (uint)Math.Max(height, 200), 0u, 0u, 0u, 100u, 100u);
        }
        catch { }
    }

    public void ConfigureAndConnect(ServerEntry e, int width, int height)
    {
        dynamic o = GetOcx();

        string server = e.Address.Trim();
        int port = e.Port > 0 ? e.Port : 3389;
        int idx = server.LastIndexOf(':');
        if (idx > 0 && int.TryParse(server[(idx + 1)..], out var p)) { port = p; server = server[..idx]; }

        o.Server = server;
        // split DOMAIN\user (or .\user) into Domain + UserName; UPNs (user@domain) stay as-is
        string user = e.EffectiveUser.Trim(), domain = "";
        int bs = user.IndexOf('\\');
        if (bs > 0) { domain = user[..bs]; user = user[(bs + 1)..]; }
        o.UserName = user;
        try { o.Domain = domain; } catch { }
        try { o.DesktopWidth = Math.Max(width, 800); o.DesktopHeight = Math.Max(height, 600); } catch { }
        try { o.ColorDepth = 24; } catch { }

        dynamic adv = null;
        try { adv = o.AdvancedSettings9; } catch { }
        if (adv == null) try { adv = o.AdvancedSettings2; } catch { }
        if (adv != null)
        {
            try { adv.RDPPort = port; } catch { }
            try { adv.EnableCredSspSupport = true; } catch { }
            try { adv.AuthenticationLevel = 0; } catch { }   // don't block on untrusted certificates
            try { adv.SmartSizing = true; } catch { }
            try { adv.RedirectClipboard = true; } catch { }
            try { adv.PromptForCredentials = false; } catch { }
            try { adv.PromptForCredsOnClient = false; } catch { }
            try { adv.EnableAutoReconnect = false; } catch { }
        }

        try { ((IMsTscNonScriptable)GetOcx()).put_ClearTextPassword(e.EffectivePassword); }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Could not hand the password to the RDP control: " + ex.Message, ex);
        }
        o.Connect();
    }

    public void Disconnect()
    {
        try { if (State != 0) { dynamic o = GetOcx(); o.Disconnect(); } } catch { }
    }
}
