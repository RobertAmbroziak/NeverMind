using System.Security.Claims;
using System.Text.RegularExpressions;
using NeverMind.Api.Account;
using NeverMind.Api.Configuration;
using NeverMind.Data.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace NeverMind.Api.Auth;

/// <summary>Which OAuth providers are configured (a provider without credentials is not registered).</summary>
public sealed record ExternalProviders(bool Google, bool Facebook);

/// <summary>
/// Google / Facebook sign-in performed entirely by the backend (authorization code flow).
/// The SPA never sees provider secrets or provider tokens; it only receives our refresh cookie.
/// </summary>
public static class ExternalAuthEndpoints
{
    public const string GoogleScheme = "Google";
    public const string FacebookScheme = "Facebook";
    private const string GuestItem = "nm.guest";
    public const string PictureClaim = "urn:nevermind:picture";

    public static IEndpointRouteBuilder MapExternalAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth/external");

        group.MapGet("/{provider}", async (
            string provider,
            string? returnPath,
            HttpContext http,
            SignInManager<ApplicationUser> signIn,
            SessionService sessions,
            ExternalProviders enabled,
            CancellationToken ct) =>
        {
            var scheme = ResolveScheme(provider);
            if (scheme is null || !IsEnabled(scheme, enabled))
            {
                return Results.NotFound();
            }

            var safeReturn = SafeReturnPath(returnPath);
            var redirect = $"/api/auth/external/callback?returnPath={Uri.EscapeDataString(safeReturn)}";
            var properties = signIn.ConfigureExternalAuthenticationProperties(scheme, redirect);
            // On the way back from the provider the browser does not send our SameSite=Strict cookie,
            // so the guest is remembered in the encrypted OAuth state.
            if (await sessions.CurrentGuestAsync(http, ct) is { } guest) properties.Items[GuestItem] = guest.Id.ToString();
            return Results.Challenge(properties, [scheme]);
        });

        group.MapGet("/callback", async (
            string? returnPath,
            HttpContext http,
            SignInManager<ApplicationUser> signIn,
            UserManager<ApplicationUser> users,
            SessionService sessions,
            GuestService guests,
            IOptions<AppUrlOptions> urls,
            ILogger<SignInManager<ApplicationUser>> logger,
            CancellationToken ct) =>
        {
            var frontend = urls.Value.FrontendUrl.TrimEnd('/');
            var info = await signIn.GetExternalLoginInfoAsync();
            if (info is null)
            {
                return Results.Redirect($"{frontend}/logowanie?blad=zewnetrzne");
            }

            return await SignInWithProviderAsync(info, http, users, sessions, guests, logger, frontend, SafeReturnPath(returnPath), ct);
        });

        return app;
    }

    private static async Task<IResult> SignInWithProviderAsync(
        ExternalLoginInfo info,
        HttpContext http,
        UserManager<ApplicationUser> users,
        SessionService sessions,
        GuestService guests,
        ILogger logger,
        string frontend,
        string next,
        CancellationToken ct)
    {
        var user = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (user is null)
        {
            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrWhiteSpace(email))
            {
                await http.SignOutAsync(IdentityConstants.ExternalScheme);
                return Results.Redirect($"{frontend}/logowanie?blad=brak-email");
            }

            var byEmail = await users.FindByEmailAsync(email);
            if (byEmail is not null)
            {
                // Link only to an account whose address is confirmed. Otherwise someone could pre-register
                // the address with their own password and keep access after the owner signs in with a provider.
                if (!byEmail.EmailConfirmed)
                {
                    await http.SignOutAsync(IdentityConstants.ExternalScheme);
                    return Results.Redirect($"{frontend}/logowanie?blad=niepotwierdzone");
                }
                user = byEmail;
            }
            else
            {
                user = await CreateUserAsync(info, email, users, logger);
                if (user is null)
                {
                    await http.SignOutAsync(IdentityConstants.ExternalScheme);
                    return Results.Redirect($"{frontend}/logowanie?blad=zewnetrzne");
                }
            }

            var link = await users.AddLoginAsync(user, info);
            if (!link.Succeeded)
            {
                await http.SignOutAsync(IdentityConstants.ExternalScheme);
                return Results.Redirect($"{frontend}/logowanie?blad=zewnetrzne");
            }
        }

        var picture = info.Principal.FindFirstValue(PictureClaim);
        if (string.IsNullOrEmpty(user.PictureUrl) && !string.IsNullOrEmpty(picture))
        {
            user.PictureUrl = picture;
            await users.UpdateAsync(user);
        }

        if (info.AuthenticationProperties?.Items.TryGetValue(GuestItem, out var guestId) == true && guestId is not null)
        {
            await guests.MergeIntoAsync(await users.FindByIdAsync(guestId), user, ct);
        }

        await http.SignOutAsync(IdentityConstants.ExternalScheme);
        await sessions.IssueRefreshTokenAsync(user, http, ct);
        return Results.Redirect($"{frontend}/logowanie/sukces?next={Uri.EscapeDataString(next)}");
    }

    /// <summary>Registers Google / Facebook handlers only when credentials are present.</summary>
    public static IServiceCollection AddExternalProviders(this IServiceCollection services, IConfiguration config, AppUrlOptions urls, out ExternalProviders enabled)
    {
        var builder = services.AddAuthentication();

        var googleId = config["Authentication:Google:ClientId"];
        var googleSecret = config["Authentication:Google:ClientSecret"];
        var google = !string.IsNullOrWhiteSpace(googleId) && !string.IsNullOrWhiteSpace(googleSecret);
        if (google)
        {
            builder.AddGoogle(GoogleScheme, options =>
            {
                options.ClientId = googleId!;
                options.ClientSecret = googleSecret!;
                options.SignInScheme = IdentityConstants.ExternalScheme;
                options.CallbackPath = "/signin-google";
                options.SaveTokens = false;
                options.ClaimActions.MapJsonKey(PictureClaim, "picture");
                options.Events.OnRemoteFailure = ctx => RedirectOnFailure(ctx, urls);
            });
        }

        var facebookId = config["Authentication:Facebook:AppId"];
        var facebookSecret = config["Authentication:Facebook:AppSecret"];
        var facebook = !string.IsNullOrWhiteSpace(facebookId) && !string.IsNullOrWhiteSpace(facebookSecret);
        if (facebook)
        {
            builder.AddFacebook(FacebookScheme, options =>
            {
                options.AppId = facebookId!;
                options.AppSecret = facebookSecret!;
                options.SignInScheme = IdentityConstants.ExternalScheme;
                options.CallbackPath = "/signin-facebook";
                options.SaveTokens = false;
                options.Fields.Add("picture.type(large)");
                options.ClaimActions.MapCustomJson(PictureClaim, json =>
                    json.TryGetProperty("picture", out var p) && p.TryGetProperty("data", out var d) && d.TryGetProperty("url", out var u)
                        ? u.GetString() ?? string.Empty
                        : string.Empty);
                options.Events.OnRemoteFailure = ctx => RedirectOnFailure(ctx, urls);
            });
        }

        enabled = new ExternalProviders(google, facebook);
        services.AddSingleton(enabled);
        return services;
    }

    private static Task RedirectOnFailure(RemoteFailureContext ctx, AppUrlOptions urls)
    {
        ctx.Response.Redirect($"{urls.FrontendUrl.TrimEnd('/')}/logowanie?blad=zewnetrzne");
        ctx.HandleResponse();
        return Task.CompletedTask;
    }

    private static async Task<ApplicationUser?> CreateUserAsync(
        ExternalLoginInfo info, string email, UserManager<ApplicationUser> users, ILogger logger)
    {
        var name = info.Principal.FindFirstValue(ClaimTypes.Name);
        var displayName = string.IsNullOrWhiteSpace(name) ? email.Split('@')[0] : name;
        if (displayName.Length > 60) displayName = displayName[..60];

        var user = new ApplicationUser
        {
            Email = email,
            EmailConfirmed = true,
            DisplayName = displayName,
            PictureUrl = info.Principal.FindFirstValue(PictureClaim) is { Length: > 0 } p ? p : null,
        };

        var baseName = Regex.Replace(email.Split('@')[0], "[^A-Za-z0-9._-]", "");
        if (baseName.Length < 3) baseName = "user";
        if (baseName.Length > 24) baseName = baseName[..24];

        for (var attempt = 0; attempt < 5; attempt++)
        {
            user.UserName = attempt == 0 ? baseName : $"{baseName}{Random.Shared.Next(1000, 9999)}";
            var result = await users.CreateAsync(user);
            if (result.Succeeded)
            {
                return user;
            }
            if (!result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.DuplicateUserName)))
            {
                logger.LogWarning("Nie udało się utworzyć konta z logowania zewnętrznego: {Errors}",
                    string.Join(", ", result.Errors.Select(e => e.Code)));
                return null;
            }
            user.Id = Guid.NewGuid();
        }
        return null;
    }

    private static string? ResolveScheme(string provider) => provider.ToLowerInvariant() switch
    {
        "google" => GoogleScheme,
        "facebook" => FacebookScheme,
        _ => null
    };

    private static bool IsEnabled(string scheme, ExternalProviders enabled) => scheme switch
    {
        GoogleScheme => enabled.Google,
        FacebookScheme => enabled.Facebook,
        _ => false
    };

    /// <summary>Only same-site relative paths are accepted (prevents open redirects).</summary>
    internal static string SafeReturnPath(string? returnPath)
    {
        if (string.IsNullOrWhiteSpace(returnPath)) return "/";
        if (!returnPath.StartsWith('/') || returnPath.StartsWith("//") || returnPath.StartsWith("/\\")) return "/";
        if (returnPath.Length > 200 || returnPath.Contains('\r') || returnPath.Contains('\n')) return "/";
        return returnPath;
    }
}
