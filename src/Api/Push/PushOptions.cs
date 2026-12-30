namespace NeverMind.Api.Push;

public sealed class PushOptions
{
    public const string Section = "Push";

    /// <summary>Contact for push services: "mailto:…" or an https address. Apple rejects anything else.</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Additional push hosts, for tests only. May use plain http.</summary>
    public string[] ExtraHosts { get; set; } = [];
}

/// <summary>
/// The endpoint address comes from the browser and the server sends requests to it, so only the real push
/// services are allowed. Otherwise anyone could make the server call addresses inside its own network.
/// </summary>
public static class PushEndpoints
{
    private static readonly string[] Hosts = ["fcm.googleapis.com", "web.push.apple.com"];
    private static readonly string[] Suffixes = [".push.services.mozilla.com", ".push.apple.com", ".notify.windows.com"];

    public static bool IsAllowed(string? endpoint, string[] extraHosts)
    {
        if (endpoint is null || endpoint.Length > 1000 || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)) return false;
        if (extraHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)) return true;
        return uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort
            && (Hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)
                || Suffixes.Any(s => uri.Host.EndsWith(s, StringComparison.OrdinalIgnoreCase)));
    }
}
