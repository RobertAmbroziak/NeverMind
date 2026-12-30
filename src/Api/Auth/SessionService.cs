using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using NeverMind.Api.Configuration;
using NeverMind.Data;
using NeverMind.Data.Core;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace NeverMind.Api.Auth;

/// <summary>
/// Access tokens are short-lived JWTs returned in the body (kept in memory by the SPA).
/// Refresh tokens are random, stored hashed, rotated on every use and sent only in an httpOnly cookie.
/// </summary>
public sealed class SessionService(
    AppDbContext db,
    IOptions<JwtOptions> jwtOptions,
    IOptions<AuthOptions> authOptions)
{
    public const string RefreshCookieName = "nm_rt";
    public const string RefreshCookiePath = "/api/auth";

    private readonly JwtOptions _jwt = jwtOptions.Value;
    private readonly AuthOptions _auth = authOptions.Value;

    public (string Token, int ExpiresInSeconds) CreateAccessToken(ApplicationUser user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new("name", user.DisplayName),
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key));
        var expires = DateTime.UtcNow.AddMinutes(_jwt.AccessTokenMinutes);
        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), _jwt.AccessTokenMinutes * 60);
    }

    /// <summary>Creates a new refresh token row and writes the cookie to the response.</summary>
    public async Task IssueRefreshTokenAsync(ApplicationUser user, HttpContext http, CancellationToken ct = default)
    {
        var raw = NewRawToken();
        var now = DateTime.UtcNow;
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = Hash(raw),
            CreatedAtUtc = now,
            ExpiresAtUtc = Expiry(user, now),
        });
        await db.SaveChangesAsync(ct);
        WriteCookie(http, raw, Expiry(user, now));
    }

    /// <summary>The guest signed in with the refresh cookie of this request, if any.</summary>
    public async Task<ApplicationUser?> CurrentGuestAsync(HttpContext http, CancellationToken ct = default)
    {
        if (!http.Request.Cookies.TryGetValue(RefreshCookieName, out var raw) || string.IsNullOrEmpty(raw)) return null;
        var hash = Hash(raw);
        var stored = await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        return stored is { IsActive: true, User.IsGuest: true } ? stored.User : null;
    }

    /// <summary>The cookie is the only key to a guest's data, so it lasts a year and is extended on every use.</summary>
    private DateTime Expiry(ApplicationUser user, DateTime now) => now.AddDays(user.IsGuest ? 365 : _jwt.RefreshTokenDays);

    /// <summary>
    /// Validates the refresh cookie, rotates it and returns the owning user.
    /// Reuse of an already revoked token revokes every session of that user (token theft signal).
    /// </summary>
    public async Task<ApplicationUser?> RotateAsync(HttpContext http, CancellationToken ct = default)
    {
        if (!http.Request.Cookies.TryGetValue(RefreshCookieName, out var raw) || string.IsNullOrEmpty(raw))
        {
            return null;
        }

        var hash = Hash(raw);
        var stored = await db.RefreshTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null)
        {
            ClearCookie(http);
            return null;
        }

        // Two tabs refreshing at once, or a phone that lost the connection before the new cookie arrived, present
        // a token that has just been replaced. That is not theft. Guests get a day, because revoking their
        // sessions would cut them off from their data for good.
        var grace = stored.User.IsGuest ? TimeSpan.FromDays(1) : TimeSpan.FromMinutes(1);
        var justReplaced = stored.ReplacedByTokenHash is not null && stored.RevokedAtUtc > DateTime.UtcNow - grace;

        if (stored.RevokedAtUtc is not null && !justReplaced)
        {
            // Old token presented again: revoke all sessions of this user.
            await RevokeAllForUserAsync(stored.UserId, ct);
            ClearCookie(http);
            return null;
        }

        if (stored.ExpiresAtUtc <= DateTime.UtcNow)
        {
            ClearCookie(http);
            return null;
        }

        var newRaw = NewRawToken();
        var newHash = Hash(newRaw);
        var now = DateTime.UtcNow;

        stored.RevokedAtUtc ??= now;
        stored.ReplacedByTokenHash ??= newHash;
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = stored.UserId,
            TokenHash = newHash,
            CreatedAtUtc = now,
            ExpiresAtUtc = Expiry(stored.User, now),
        });
        await db.SaveChangesAsync(ct);

        WriteCookie(http, newRaw, Expiry(stored.User, now));
        return stored.User;
    }

    public async Task RevokeCurrentAsync(HttpContext http, CancellationToken ct = default)
    {
        if (http.Request.Cookies.TryGetValue(RefreshCookieName, out var raw) && !string.IsNullOrEmpty(raw))
        {
            var hash = Hash(raw);
            var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
            if (stored is not null && stored.RevokedAtUtc is null)
            {
                stored.RevokedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
            }
        }
        ClearCookie(http);
    }

    public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var active = await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(ct);
        foreach (var token in active)
        {
            token.RevokedAtUtc = now;
        }
        // Tokens replaced a moment ago must not come back through the grace period either.
        foreach (var token in await db.RefreshTokens.Where(t => t.UserId == userId && t.ReplacedByTokenHash != null).ToListAsync(ct))
        {
            token.ReplacedByTokenHash = null;
        }
        await db.SaveChangesAsync(ct);
    }

    public void WriteCookie(HttpContext http, string raw, DateTime expiresUtc)
    {
        http.Response.Cookies.Append(RefreshCookieName, raw, new CookieOptions
        {
            HttpOnly = true,
            Secure = _auth.SecureCookies,
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath,
            Expires = expiresUtc,
            IsEssential = true,
        });
    }

    public void ClearCookie(HttpContext http)
    {
        http.Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = _auth.SecureCookies,
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath,
        });
    }

    private static string NewRawToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(64));

    public static string Hash(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
}
