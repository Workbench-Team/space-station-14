using Content.Shared.Database;
using Content.Shared.Roles;

namespace Content.Shared.GameTicking;

public sealed class JobBanEvent : EntityEventArgs
{
    public string Username { get; }
    public DateTimeOffset? Expires { get; }
    public IReadOnlyList<BanRoleDef> Roles { get; }
    public string Reason { get; }
    public NoteSeverity Severity { get; }
    public string AdminUsername { get; }

    public JobBanEvent(string username, DateTimeOffset? expires, IReadOnlyList<BanRoleDef> roles,
        string reason, NoteSeverity severity, string adminUsername)
    {
        Username = username;
        Expires = expires;
        Roles = roles;
        Reason = reason;
        Severity = severity;
        AdminUsername = adminUsername;
    }
}
