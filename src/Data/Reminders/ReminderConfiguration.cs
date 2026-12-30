using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NeverMind.Data.Core;

namespace NeverMind.Data.Reminders;

internal sealed class ReminderConfiguration : IEntityTypeConfiguration<Reminder>
{
    public void Configure(EntityTypeBuilder<Reminder> e)
    {
        e.Property(x => x.Title).HasMaxLength(200).IsRequired();
        e.Property(x => x.Note).HasMaxLength(2000);
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.Alerts).HasMinuteList();
        e.HasIndex(x => x.UserId);
        e.HasIndex(x => x.NextAlertAtUtc);
        e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ReminderOccurrenceConfiguration : IEntityTypeConfiguration<ReminderOccurrence>
{
    public void Configure(EntityTypeBuilder<ReminderOccurrence> e)
    {
        e.HasIndex(x => new { x.ReminderId, x.Date }).IsUnique();
        e.HasIndex(x => x.SnoozedUntilUtc);
        e.HasOne(x => x.Reminder).WithMany(r => r.Occurrences).HasForeignKey(x => x.ReminderId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ReminderSettingsConfiguration : IEntityTypeConfiguration<ReminderSettings>
{
    public void Configure(EntityTypeBuilder<ReminderSettings> e)
    {
        e.HasKey(x => x.UserId);
        e.Property(x => x.DefaultAlerts).HasMinuteList();
        e.HasOne<ApplicationUser>().WithOne().HasForeignKey<ReminderSettings>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal static class MinuteList
{
    /// <summary>Stores a short list of numbers as "1440,0", the same way in both databases.</summary>
    public static void HasMinuteList(this PropertyBuilder<List<int>> property) => property
        .HasMaxLength(200)
        .HasConversion(
            new ValueConverter<List<int>, string>(v => string.Join(',', v), v => Parse(v)),
            new ValueComparer<List<int>>((a, b) => a!.SequenceEqual(b!), v => string.Join(',', v).GetHashCode(), v => v.ToList()));

    private static List<int> Parse(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
}
