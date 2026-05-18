using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using AuthApp.Common.Auth;
using AuthApp.Contracts;
using AuthApp.Data;
using AuthApp.Service.Security;
using Grpc.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace AuthApp.Service.Services;

public sealed class TokenIssuer(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    ServiceSigningKeyProvider signingKeyProvider,
    IOptions<ServiceAuthOptions> authOptions)
{
    private readonly ServiceAuthOptions _authOptions = authOptions.Value;

    public async Task<TokenPairReply> IssueTokenPairAsync(
        ApplicationUser user,
        string apiClientId,
        IReadOnlyCollection<string> grantedRoles,
        CancellationToken cancellationToken)
    {
        var normalizedGrantedRoles = GrantedRoleSet.Deserialize(GrantedRoleSet.Serialize(grantedRoles)).ToArray();
        var issuedAt = DateTimeOffset.UtcNow;
        var accessTokenExpiresAt = issuedAt.AddMinutes(_authOptions.AccessTokenMinutes);
        var refreshToken = GenerateOpaqueToken();
        var refreshTokenEntity = new RefreshToken
        {
            UserId = user.Id,
            ApiClientId = apiClientId,
            TokenHash = TokenHasher.Hash(refreshToken),
            GrantedRolesCsv = GrantedRoleSet.Serialize(normalizedGrantedRoles),
            ExpiresAtUtc = issuedAt.AddDays(_authOptions.RefreshTokenDays)
        };

        var jwtId = Guid.NewGuid().ToString("N");
        refreshTokenEntity.JwtId = jwtId;

        dbContext.RefreshTokens.Add(refreshTokenEntity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.UniqueName, user.UserName ?? user.Email ?? user.Id),
            new(JwtRegisteredClaimNames.Jti, jwtId),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.DisplayName ?? user.UserName ?? user.Email ?? user.Id),
            new(AuthClaimTypes.ApiClientId, apiClientId),
            new(AuthClaimTypes.TokenType, "access")
        };

        claims.AddRange(normalizedGrantedRoles.Select(role => new Claim(ClaimTypes.Role, role)));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = accessTokenExpiresAt.UtcDateTime,
            IssuedAt = issuedAt.UtcDateTime,
            Issuer = _authOptions.Issuer,
            Audience = _authOptions.Audience,
            SigningCredentials = new SigningCredentials(signingKeyProvider.PrivateKey, SecurityAlgorithms.RsaSha256)
        };

        var handler = new JwtSecurityTokenHandler();
        var accessToken = handler.WriteToken(handler.CreateToken(descriptor));

        return new TokenPairReply
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            AccessTokenExpiresUnixSeconds = accessTokenExpiresAt.ToUnixTimeSeconds(),
            UserId = user.Id,
            UserName = user.DisplayName ?? user.UserName ?? user.Email ?? user.Id,
            Roles = { normalizedGrantedRoles }
        };
    }

    public async Task<TokenPairReply> RefreshAsync(
        string apiClientId,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        var refreshTokenHash = TokenHasher.Hash(refreshToken);
        var now = DateTimeOffset.UtcNow;
        var existingToken = await dbContext.RefreshTokens
            .Where(token =>
                token.ApiClientId == apiClientId &&
                token.TokenHash == refreshTokenHash &&
                token.RevokedAtUtc == null)
            .SingleOrDefaultAsync(cancellationToken);

        if (existingToken is null || existingToken.ExpiresAtUtc <= now)
        {
            throw new RpcException(new Status(StatusCode.Unauthenticated, "Refresh token is invalid."));
        }

        var user = await userManager.FindByIdAsync(existingToken.UserId);
        if (user is null || !user.IsActive)
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "User is inactive."));
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        var grantedRoles = GrantedRoleSet.IntersectWithCurrentRoles(existingToken.GrantedRolesCsv, currentRoles);
        if (!grantedRoles.Contains(AuthRoles.ApiAccess))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "User is not allowed to access the API."));
        }

        existingToken.RevokedAtUtc = DateTimeOffset.UtcNow;
        var replacement = await IssueTokenPairAsync(user, apiClientId, grantedRoles, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return replacement;
    }

    private static string GenerateOpaqueToken()
    {
        Span<byte> bytes = stackalloc byte[48];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes);
    }
}
