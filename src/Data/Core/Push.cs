namespace NeverMind.Data.Core;

/// <summary>One browser or phone that receives Web Push messages of a user.</summary>
public class PushDevice
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Endpoint { get; set; } = string.Empty;

    /// <summary>SHA-256 of the endpoint; the endpoint itself is too long for a unique index on SQL Server.</summary>
    public string EndpointHash { get; set; } = string.Empty;

    public string P256dh { get; set; } = string.Empty;

    public string Auth { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Values the application generates for itself (e.g. VAPID keys). Protected with Data Protection.</summary>
public class AppSetting
{
    public string Key { get; set; } = string.Empty;

    public string ProtectedValue { get; set; } = string.Empty;
}
