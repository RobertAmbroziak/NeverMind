using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NeverMind.Data;

namespace NeverMind.Api.Account;

/// <summary>The signed-in user of the request, with their time zone.</summary>
public sealed class CurrentUser(IHttpContextAccessor http, AppDbContext db)
{
    private TimeZoneInfo? _zone;

    public Guid Id => Guid.Parse(http.HttpContext!.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    public async Task<TimeZoneInfo> ZoneAsync(CancellationToken ct = default)
    {
        if (_zone is not null) return _zone;
        var userId = Id;
        return _zone = UserTime.Zone(await db.Users.Where(u => u.Id == userId).Select(u => u.TimeZoneId).SingleOrDefaultAsync(ct));
    }

    public async Task<DateOnly> TodayAsync(CancellationToken ct = default) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, await ZoneAsync(ct)));
}

public static class UserTime
{
    public const string DefaultZone = "Europe/Warsaw";

    public static TimeZoneInfo Zone(string? id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id ?? DefaultZone, out var zone) ? zone : TimeZoneInfo.FindSystemTimeZoneById(DefaultZone);

    /// <summary>
    /// Local wall-clock time to UTC. A time skipped by the spring change moves forward by the gap;
    /// a time that happens twice in autumn means the first one.
    /// </summary>
    public static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            // The offset from before the change turns 02:30 into 03:30 of the new time.
            return DateTime.SpecifyKind(local - zone.GetUtcOffset(local.AddHours(-3)), DateTimeKind.Utc);
        }
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }
}
