using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NeverMind.Data.Core;

namespace NeverMind.Data;

/// <summary>
/// Core tables have DbSets here. Modules keep their entities and IEntityTypeConfiguration classes in their own
/// folder (Data/Reminders, Data/Kanban…) and use db.Set&lt;T&gt;(), so a new module does not change this file.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<PushDevice> PushDevices => Set<PushDevice>();

    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    public DbSet<McpAccessToken> McpAccessTokens => Set<McpAccessToken>();

    public DbSet<McpOperation> McpOperations => Set<McpOperation>();

    public DbSet<McpOAuthClient> McpOAuthClients => Set<McpOAuthClient>();

    public DbSet<McpOAuthRequest> McpOAuthRequests => Set<McpOAuthRequest>();

    public DbSet<McpOAuthAuthorizationCode> McpOAuthAuthorizationCodes => Set<McpOAuthAuthorizationCode>();

    public DbSet<McpOAuthToken> McpOAuthTokens => Set<McpOAuthToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder conventions)
    {
        // Every DateTime in the database is UTC. SQL Server forgets the kind, PostgreSQL insists on it.
        conventions.Properties<DateTime>().HaveConversion<UtcConverter>();
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
