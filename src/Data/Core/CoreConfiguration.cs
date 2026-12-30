using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace NeverMind.Data.Core;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> e)
    {
        e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
        e.Property(x => x.PictureUrl).HasMaxLength(500);
        e.Property(x => x.TimeZoneId).HasMaxLength(64);
        e.Property(x => x.Language).HasMaxLength(2).IsRequired();
        e.Property(x => x.McpInstructions).HasMaxLength(2000).IsRequired().HasDefaultValue(string.Empty);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> e)
    {
        e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        e.Property(x => x.ReplacedByTokenHash).HasMaxLength(64);
        e.HasIndex(x => x.TokenHash).IsUnique();
        e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PushDeviceConfiguration : IEntityTypeConfiguration<PushDevice>
{
    public void Configure(EntityTypeBuilder<PushDevice> e)
    {
        e.Property(x => x.Endpoint).HasMaxLength(1000).IsRequired();
        e.Property(x => x.EndpointHash).HasMaxLength(64).IsRequired();
        e.Property(x => x.P256dh).HasMaxLength(200).IsRequired();
        e.Property(x => x.Auth).HasMaxLength(100).IsRequired();
        e.HasIndex(x => x.EndpointHash).IsUnique();
        e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> e)
    {
        e.HasKey(x => x.Key);
        e.Property(x => x.Key).HasMaxLength(100);
        e.Property(x => x.ProtectedValue).HasMaxLength(4000).IsRequired();
    }
}
