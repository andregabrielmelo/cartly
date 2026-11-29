using System.Security.Claims;
using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cartly.Infrastructure.Identity;

/// <summary>
/// Signs HS256 JWTs (ADR 018).
/// The claims come from the session's own factory (<see cref="ApplicationClaimsPrincipalFactory"/>),
/// so a token authorizes exactly what the cookie does, minus the security stamp, which nothing
/// checks in a token and which a readable token shouldn't reveal. Times come from
/// <see cref="TimeProvider"/>, which the JwtBearer options in <c>AddInfrastructureServices</c> also check them with.
/// </summary>
public sealed class IdentityTokenClaimService(
    UserManager<ApplicationUser> userManager,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> identityOptions,
    IOptions<JwtSettings> jwtSettings,
    TimeProvider time
) : ITokenClaimsService
{
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly IUserClaimsPrincipalFactory<ApplicationUser> _claimsFactory = claimsFactory;
    private readonly IOptions<IdentityOptions> _identityOptions = identityOptions;
    private readonly IOptions<JwtSettings> _jwtSettings = jwtSettings;
    private readonly TimeProvider _time = time;

    private static readonly JsonWebTokenHandler TokenHandler = new();

    public async Task<AccessToken> GetTokenAsync(UserId userId, CancellationToken cancellationToken)
    {
        var account = Guard.Against.NotFound(
            userId,
            await _userManager.Users.SingleOrDefaultAsync(
                account => account.ProfileId == userId,
                cancellationToken
            )
        );
        var principal = await _claimsFactory.CreateAsync(account);
        var stampClaimType = _identityOptions.Value.ClaimsIdentity.SecurityStampClaimType;

        var settings = _jwtSettings.Value;
        var now = _time.GetUtcNow();
        var expiresAt = now + settings.TokenLifetime;
        var token = TokenHandler.CreateToken(
            new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(
                    principal.Claims.Where(claim => claim.Type != stampClaimType)
                ),
                Issuer = settings.Issuer,
                Audience = settings.Audience,
                IssuedAt = now.UtcDateTime,
                NotBefore = now.UtcDateTime,
                Expires = expiresAt.UtcDateTime,
                SigningCredentials = new SigningCredentials(
                    settings.SecurityKey(),
                    SecurityAlgorithms.HmacSha256
                ),
            }
        );
        return new AccessToken(token, expiresAt);
    }
}
