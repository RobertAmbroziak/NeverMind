using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NeverMind.Data.Core;

// MCP integration (AI assistants such as ChatGPT, Claude, Codex). Secrets are never stored: only SHA-256 hashes.

/// <summary>Manual Bearer token created by the user in "Integracje AI" (for Claude Code, Codex and similar clients).</summary>
public class McpAccessToken
{
    public int Id { get; set; }

    /// <summary>Id shown to the user; the database id is never exposed.</summary>
    public Guid PublicId { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string TokenHash { get; set; } = string.Empty;

    public bool CanWrite { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }
}

/// <summary>
/// Idempotency record of one MCP write. Reserved before the change is made, so an interrupted operation is never
/// replayed blindly: the client must read the current state instead.
/// </summary>
public class McpOperation
{
    public int Id { get; set; }

    public Guid UserId { get; set; }

    public Guid OperationId { get; set; }

    public string Tool { get; set; } = string.Empty;

    public string Fingerprint { get; set; } = string.Empty;

    public bool Completed { get; set; }

    public string? ResultJson { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>OAuth client registered dynamically (RFC 7591) by an MCP client such as ChatGPT or Claude. Public PKCE clients only.</summary>
public class McpOAuthClient
{
    public int Id { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string ClientName { get; set; } = string.Empty;

    public string RedirectUrisJson { get; set; } = "[]";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Pending authorization request, waiting for the user's consent in the web app (5 minutes).</summary>
public class McpOAuthRequest
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string ClientId { get; set; } = string.Empty;

    public string RedirectUri { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;

    public string CodeChallenge { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    public string Resource { get; set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; set; }
}

/// <summary>One-time authorization code (2 minutes), bound to the client, redirect URI and PKCE challenge.</summary>
public class McpOAuthAuthorizationCode
{
    public int Id { get; set; }

    public string CodeHash { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string RedirectUri { get; set; } = string.Empty;

    public string CodeChallenge { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    public string Resource { get; set; } = string.Empty;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? ConsumedAtUtc { get; set; }
}

/// <summary>OAuth access (10 minutes) or refresh token (30 days, rotated). A reused refresh token revokes its whole family.</summary>
public class McpOAuthToken
{
    public int Id { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    /// <summary>"access" or "refresh".</summary>
    public string TokenType { get; set; } = string.Empty;

    public string ClientId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string Scope { get; set; } = string.Empty;

    public string Resource { get; set; } = string.Empty;

    public Guid FamilyId { get; set; }

    public DateTime? ConnectedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? RevokedAtUtc { get; set; }
}

internal sealed class McpAccessTokenConfiguration : IEntityTypeConfiguration<McpAccessToken>
{
    public void Configure(EntityTypeBuilder<McpAccessToken> e)
    {
        e.Property(x => x.Name).HasMaxLength(100).IsRequired();
        e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        e.HasIndex(x => x.TokenHash).IsUnique();
        e.HasIndex(x => x.PublicId).IsUnique();
        e.HasIndex(x => x.UserId);
        e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class McpOperationConfiguration : IEntityTypeConfiguration<McpOperation>
{
    public void Configure(EntityTypeBuilder<McpOperation> e)
    {
        e.Property(x => x.Tool).HasMaxLength(64).IsRequired();
        e.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
        e.HasIndex(x => new { x.UserId, x.OperationId }).IsUnique();
        e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class McpOAuthClientConfiguration : IEntityTypeConfiguration<McpOAuthClient>
{
    public void Configure(EntityTypeBuilder<McpOAuthClient> e)
    {
        e.Property(x => x.ClientId).HasMaxLength(80).IsRequired();
        e.HasIndex(x => x.ClientId).IsUnique();
        e.Property(x => x.ClientName).HasMaxLength(100).IsRequired();
        e.Property(x => x.RedirectUrisJson).HasMaxLength(8000).IsRequired();
    }
}

internal sealed class McpOAuthRequestConfiguration : IEntityTypeConfiguration<McpOAuthRequest>
{
    public void Configure(EntityTypeBuilder<McpOAuthRequest> e)
    {
        e.HasIndex(x => x.PublicId).IsUnique();
        e.Property(x => x.ClientId).HasMaxLength(80).IsRequired();
        e.Property(x => x.RedirectUri).HasMaxLength(1000).IsRequired();
        e.Property(x => x.State).HasMaxLength(512).IsRequired();
        e.Property(x => x.CodeChallenge).HasMaxLength(128).IsRequired();
        e.Property(x => x.Scope).HasMaxLength(200).IsRequired();
        e.Property(x => x.Resource).HasMaxLength(500).IsRequired();
        e.HasIndex(x => x.ExpiresAtUtc);
    }
}

internal sealed class McpOAuthAuthorizationCodeConfiguration : IEntityTypeConfiguration<McpOAuthAuthorizationCode>
{
    public void Configure(EntityTypeBuilder<McpOAuthAuthorizationCode> e)
    {
        e.Property(x => x.CodeHash).HasMaxLength(64).IsRequired();
        e.HasIndex(x => x.CodeHash).IsUnique();
        e.Property(x => x.ClientId).HasMaxLength(80).IsRequired();
        e.Property(x => x.RedirectUri).HasMaxLength(1000).IsRequired();
        e.Property(x => x.CodeChallenge).HasMaxLength(128).IsRequired();
        e.Property(x => x.Scope).HasMaxLength(200).IsRequired();
        e.Property(x => x.Resource).HasMaxLength(500).IsRequired();
        e.HasIndex(x => x.ExpiresAtUtc);
        e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class McpOAuthTokenConfiguration : IEntityTypeConfiguration<McpOAuthToken>
{
    public void Configure(EntityTypeBuilder<McpOAuthToken> e)
    {
        e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        e.HasIndex(x => x.TokenHash).IsUnique();
        e.Property(x => x.TokenType).HasMaxLength(16).IsRequired();
        e.Property(x => x.ClientId).HasMaxLength(80).IsRequired();
        e.Property(x => x.Scope).HasMaxLength(200).IsRequired();
        e.Property(x => x.Resource).HasMaxLength(500).IsRequired();
        e.HasIndex(x => new { x.FamilyId, x.TokenType });
        e.HasIndex(x => new { x.UserId, x.ClientId });
        e.HasIndex(x => x.ExpiresAtUtc);
        e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
