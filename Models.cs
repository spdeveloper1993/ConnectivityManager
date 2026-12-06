using System.ComponentModel;
using System.Text.Json.Serialization;

namespace ConnectivityManager;

public enum ConnType { RDP, URL }

public record SiteKey(string Group, string Site);

/// <summary>A named, reusable sign-in (Credential Manager). Several servers can share one.</summary>
public class Credential
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string UserName { get; set; } = "";       // user, DOMAIN\user or user@domain
    public string Password { get; set; } = "";
    public string Notes { get; set; } = "";

    public override string ToString() => string.IsNullOrWhiteSpace(UserName) ? Name : $"{Name}  ({UserName})";
}

public class ServerEntry
{
    public string Group { get; set; } = "";
    public string Site { get; set; } = "";
    public string Location { get; set; } = "";
    public string Role { get; set; } = "";          // PACS Server, EIS Server, ILO ...
    public ConnType Type { get; set; } = ConnType.RDP;
    public string HostName { get; set; } = "";
    public string Address { get; set; } = "";       // IP, IP:port, or URL
    public int Port { get; set; } = 3389;
    public string UserName { get; set; } = "";      // own sign-in, used when no credential is assigned
    [PasswordPropertyText(true)]
    public string Password { get; set; } = "";
    /// <summary>Assigned Credential Manager entry; overrides UserName / Password when set.</summary>
    [Browsable(false)]
    public Guid? CredentialId { get; set; }

    /// <summary>Looks up credentials by id (wired to the credential store at start-up).</summary>
    public static Func<Guid, Credential> CredentialLookup = _ => null;

    [Browsable(false), JsonIgnore]
    public Credential Credential => CredentialId is { } id ? CredentialLookup(id) : null;

    [Browsable(false), JsonIgnore]
    public string EffectiveUser => Credential?.UserName ?? UserName ?? "";

    [Browsable(false), JsonIgnore]
    public string EffectivePassword => Credential?.Password ?? Password ?? "";

    [Browsable(false), JsonIgnore]
    public string DisplayName
    {
        get
        {
            var r = Role ?? "";
            if (r.EndsWith(" Server", StringComparison.OrdinalIgnoreCase)) r = r[..^7];
            return string.IsNullOrWhiteSpace(r) ? HostName : r;
        }
    }
}
