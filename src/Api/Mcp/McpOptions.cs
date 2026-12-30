namespace NeverMind.Api.Mcp;

/// <summary>
/// MCP integration for AI assistants (ChatGPT, Claude). Off by default (Mcp__Enabled=false):
/// then /mcp, OAuth endpoints and token management answer 404.
/// </summary>
public sealed class McpOptions
{
    public const string Section = "Mcp";
    public const string AuthenticationScheme = "NeverMindMcp";
    public const string Policy = "NeverMindMcp";
    public const string ScopeClaim = "nm_mcp_scope";
    public const string ClientClaim = "nm_mcp_client";
    public const string ReadScope = "nevermind.read";
    public const string WriteScope = "nevermind.write";

    public bool Enabled { get; set; }
}
