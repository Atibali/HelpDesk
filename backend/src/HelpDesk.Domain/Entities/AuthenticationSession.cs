namespace HelpDesk.Domain.Entities;

/// <summary>Encrypted ASP.NET Core authentication ticket keyed by a hash of the opaque browser session id.</summary>
public sealed class AuthenticationSession
{
    public string SessionKeyHash { get; set; } = string.Empty;
    public byte[] ProtectedTicket { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
    public DateTime IdleExpiresAtUtc { get; set; }
    public DateTime AbsoluteExpiresAtUtc { get; set; }
    public byte[] Version { get; set; } = [];
}
