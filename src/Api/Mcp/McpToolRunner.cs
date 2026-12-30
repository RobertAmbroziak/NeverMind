using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using NeverMind.Api.Account;
using NeverMind.Api.Modules;
using NeverMind.Data;

namespace NeverMind.Api.Mcp;

/// <summary>
/// Runs every MCP tool: checks the scope, sets the user's language, makes writes idempotent and turns refusals
/// into messages. Tools of the modules contain only their own logic.
/// </summary>
public sealed class McpToolRunner(CurrentUser me, AppDbContext db, McpWriteStore writes, McpOAuthService oauth, IHttpContextAccessor http, ILogger<McpToolRunner> logger)
{
    /// <summary>For [McpMeta("securitySchemes", JsonValue = …)]: ChatGPT reads there which access a tool needs.</summary>
    public const string ReadSecurity = "[{\"type\":\"oauth2\",\"scopes\":[\"nevermind.read\"]}]";
    public const string WriteSecurity = "[{\"type\":\"oauth2\",\"scopes\":[\"nevermind.read\",\"nevermind.write\"]}]";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        // Results are read by a model, never put into HTML: keep Polish letters readable.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public Task<CallToolResult> ReadAsync(Func<Task<object>> operation, CancellationToken ct) =>
        RunAsync(async () => JsonSerializer.SerializeToNode(await operation(), Json), ct);

    /// <param name="input">Everything that defines the change; the same operationId with another input is refused.</param>
    public Task<CallToolResult> WriteAsync(Guid operationId, string tool, object input, Func<Task<object>> operation, CancellationToken ct)
    {
        if (!http.HttpContext!.User.HasClaim(McpOptions.ScopeClaim, McpOptions.WriteScope)) return Task.FromResult(ReadOnlyConnection());
        if (operationId == Guid.Empty) throw new McpException("Supply a non-empty operationId UUID for this intended change.");

        var userId = me.Id;
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input, Json)));
        return RunAsync(async () =>
        {
            try
            {
                return await writes.ExecuteAsync(userId, operationId, tool, fingerprint,
                    async () => JsonSerializer.SerializeToNode(await operation(), Json), ct);
            }
            catch (ModuleException)
            {
                // Refused before anything was saved: the same operationId may be used again with corrected input.
                await writes.ReleaseAsync(userId, operationId, ct);
                throw;
            }
        }, ct);
    }

    private async Task<CallToolResult> RunAsync(Func<Task<JsonNode?>> operation, CancellationToken ct)
    {
        try
        {
            // Assistants send no language; messages and default names follow the user's setting.
            var userId = me.Id;
            CultureInfo.CurrentUICulture = new CultureInfo(await db.Users.Where(u => u.Id == userId).Select(u => u.Language).SingleAsync(ct));
            return Text((await operation())?.ToJsonString(Json) ?? "null");
        }
        catch (ModuleException ex)
        {
            return Text(ex.Message, isError: true);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or McpException))
        {
            logger.LogError(ex, "MCP operation failed");
            throw new McpException("The operation failed. Read the current state before retrying; reuse the same operationId only for an identical retry.");
        }
    }

    private CallToolResult ReadOnlyConnection()
    {
        const string message = "This connection has read-only access. Reconnect with write access or create a token with write access.";
        var result = Text(message, isError: true);
        // ChatGPT starts a new authorization when it finds this challenge.
        result.Meta = new JsonObject
        {
            ["mcp/www_authenticate"] = new JsonArray(
                $"Bearer resource_metadata=\"{oauth.Origin}/.well-known/oauth-protected-resource\", error=\"insufficient_scope\", "
                + $"error_description=\"{message}\", scope=\"{McpOptions.ReadScope} {McpOptions.WriteScope}\""),
        };
        return result;
    }

    private static CallToolResult Text(string text, bool isError = false) =>
        new() { IsError = isError, Content = [new TextContentBlock { Text = text }] };
}
