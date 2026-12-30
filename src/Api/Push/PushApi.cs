using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NeverMind.Api.Account;
using NeverMind.Api.Auth;
using NeverMind.Data;
using NeverMind.Data.Core;

namespace NeverMind.Api.Push;

public sealed record PushKeyResponse(string PublicKey);

public sealed record PushSubscribeRequest(string? Endpoint, string? P256dh, string? Auth);

public sealed record PushUnsubscribeRequest(string? Endpoint);

public static class PushApi
{
    public static IServiceCollection AddPush(this IServiceCollection services, IConfiguration config, string frontendUrl)
    {
        services.AddOptions<PushOptions>().Bind(config.GetSection(PushOptions.Section))
            .PostConfigure(o => { if (string.IsNullOrWhiteSpace(o.Subject)) o.Subject = frontendUrl; });
        services.AddSingleton<VapidKeyStore>();
        services.AddHttpClient<PushService>(c => c.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        return services;
    }

    public static void MapPush(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/push").RequireAuthorization();

        group.MapGet("/key", async (VapidKeyStore vapid, CancellationToken ct) =>
            new PushKeyResponse((await vapid.GetAsync(ct)).PublicKey));

        group.MapPost("/devices", async (PushSubscribeRequest request, CurrentUser me, AppDbContext db, IOptions<PushOptions> options, CancellationToken ct) =>
        {
            if (!PushEndpoints.IsAllowed(request.Endpoint, options.Value.ExtraHosts)
                || !WebPushCrypto.AreValidDeviceKeys(request.P256dh, request.Auth))
            {
                return AuthEndpoints.Error(400, "invalid_device", L.T("Ta przeglądarka podała nieobsługiwany adres powiadomień.", "This browser gave an unsupported notification address."));
            }

            // The same browser may have belonged to another account: the newest sign-in wins.
            var hash = SessionService.Hash(request.Endpoint!);
            var device = await db.PushDevices.SingleOrDefaultAsync(d => d.EndpointHash == hash, ct);
            if (device is null)
            {
                device = new PushDevice { Id = Guid.NewGuid(), Endpoint = request.Endpoint!, EndpointHash = hash, CreatedAtUtc = DateTime.UtcNow };
                db.PushDevices.Add(device);
            }
            device.UserId = me.Id;
            device.P256dh = request.P256dh!;
            device.Auth = request.Auth!;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapPost("/devices/remove", async (PushUnsubscribeRequest request, CurrentUser me, AppDbContext db, CancellationToken ct) =>
        {
            var hash = SessionService.Hash(request.Endpoint ?? string.Empty);
            await db.PushDevices.Where(d => d.UserId == me.Id && d.EndpointHash == hash).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });

        group.MapPost("/test", async (CurrentUser me, PushService push, CancellationToken ct) =>
        {
            var result = await push.SendAsync(me.Id, new PushMessage(
                "NeverMind", L.T("Powiadomienia działają na tym koncie.", "Notifications work on this account."), "/ustawienia", "test"), ct);
            return result == PushResult.Sent
                ? Results.NoContent()
                : AuthEndpoints.Error(502, "push_failed", L.T("Nie udało się wysłać powiadomienia. Wyłącz je i włącz ponownie.", "Could not send the notification. Turn notifications off and on again."));
        }).RequireRateLimiting("auth");
    }
}
