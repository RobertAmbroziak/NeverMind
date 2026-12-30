using Microsoft.AspNetCore.Identity;

namespace NeverMind.Data.Core;

public class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;

    public string? PictureUrl { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Guest account: no password and no real email, reachable only through the cookie of one browser.</summary>
    public bool IsGuest { get; set; }

    /// <summary>IANA time zone, e.g. "Europe/Warsaw". Null until the browser reports it.</summary>
    public string? TimeZoneId { get; set; }

    /// <summary>Language of notifications: "pl" or "en".</summary>
    public string Language { get; set; } = "pl";

    /// <summary>The user's own rules for AI assistants connected through MCP.</summary>
    public string McpInstructions { get; set; } = string.Empty;
}
