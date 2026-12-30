using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NeverMind.Data;
using NeverMind.Data.Core;

namespace NeverMind.Api.Push;

/// <summary>What the service worker (src/web/src/sw.ts) shows. Without a token there are no action buttons.</summary>
public sealed record PushMessage(string Title, string Body, string Url, string Tag, string? Token = null)
{
    public string Lang { get; } = L.Lang;
}

public enum PushResult
{
    /// <summary>At least one device got the message.</summary>
    Sent,

    NoDevices,

    /// <summary>Every device failed for a reason that may pass (network, overloaded push service).</summary>
    TemporaryFailure,

    Rejected,
}

/// <summary>Keeps the VAPID keys. They are generated on first use and stored encrypted in the database.</summary>
public sealed class VapidKeyStore(IServiceScopeFactory scopes, IDataProtectionProvider protection)
{
    private const string SettingKey = "vapid";
    private readonly IDataProtector _protector = protection.CreateProtector("vapid-keys");
    private readonly SemaphoreSlim _lock = new(1, 1);
    private VapidKeys? _keys;

    public async Task<VapidKeys> GetAsync(CancellationToken ct = default)
    {
        if (_keys is not null) return _keys;
        await _lock.WaitAsync(ct);
        try
        {
            if (_keys is not null) return _keys;
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.AppSettings.FindAsync([SettingKey], ct);
            if (stored is not null)
            {
                return _keys = JsonSerializer.Deserialize<VapidKeys>(_protector.Unprotect(stored.ProtectedValue))!;
            }

            var keys = WebPushCrypto.GenerateVapidKeys();
            db.AppSettings.Add(new AppSetting { Key = SettingKey, ProtectedValue = _protector.Protect(JsonSerializer.Serialize(keys)) });
            await db.SaveChangesAsync(ct);
            return _keys = keys;
        }
        finally
        {
            _lock.Release();
        }
    }
}

public sealed class PushService(
    AppDbContext db, HttpClient http, VapidKeyStore vapid, IOptions<PushOptions> options, ILogger<PushService> logger)
{
    public async Task<PushResult> SendAsync(Guid userId, PushMessage message, CancellationToken ct = default)
    {
        var devices = await db.PushDevices.Where(d => d.UserId == userId).ToListAsync(ct);
        if (devices.Count == 0) return PushResult.NoDevices;

        var keys = await vapid.GetAsync(ct);
        var payload = JsonSerializer.SerializeToUtf8Bytes(message, JsonSerializerOptions.Web);
        var statuses = await Task.WhenAll(devices.Select(d => SendAsync(d, payload, keys, ct)));

        // 404 and 410 mean that the browser has unsubscribed.
        var gone = devices.Where((_, i) => statuses[i] is HttpStatusCode.NotFound or HttpStatusCode.Gone).ToList();
        if (gone.Count > 0)
        {
            var ids = gone.Select(d => d.Id).ToList();
            await db.PushDevices.Where(d => ids.Contains(d.Id)).ExecuteDeleteAsync(ct);
        }

        if (statuses.Any(s => s is { } code && (int)code is >= 200 and < 300)) return PushResult.Sent;
        if (gone.Count == devices.Count) return PushResult.NoDevices;
        return statuses.Any(s => s is null or HttpStatusCode.TooManyRequests || (int)s >= 500)
            ? PushResult.TemporaryFailure
            : PushResult.Rejected;
    }

    private async Task<HttpStatusCode?> SendAsync(PushDevice device, byte[] payload, VapidKeys keys, CancellationToken ct)
    {
        try
        {
            var endpoint = new Uri(device.Endpoint);
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new ByteArrayContent(WebPushCrypto.Encrypt(payload, device.P256dh, device.Auth)),
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            request.Content.Headers.ContentEncoding.Add("aes128gcm");
            request.Headers.TryAddWithoutValidation("Authorization",
                WebPushCrypto.VapidAuthorization(endpoint, options.Value.Subject, keys, DateTimeOffset.UtcNow));
            request.Headers.Add("TTL", "86400"); // a phone that is off gets the message within a day
            request.Headers.Add("Urgency", "high"); // delivered also while the phone is dozing

            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Push service {Host} answered {Status} for device {Device}", endpoint.Host, (int)response.StatusCode, device.Id);
            }
            return response.StatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Push to device {Device} failed", device.Id);
            return null;
        }
    }
}
