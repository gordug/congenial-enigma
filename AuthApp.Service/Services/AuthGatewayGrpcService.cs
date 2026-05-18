using AuthApp.Common.Auth;
using AuthApp.Contracts;
using AuthApp.Data;
using AuthApp.Service.Security;
using Grpc.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthApp.Service.Services;

public sealed class AuthGatewayGrpcService(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    TokenIssuer tokenIssuer,
    ServiceSigningKeyProvider signingKeyProvider,
    IOptions<ServiceAuthOptions> authOptions)
    : AuthGateway.AuthGatewayBase
{
    private readonly ServiceAuthOptions _authOptions = authOptions.Value;

    public override async Task<TokenPairReply> ExchangePersonalAccessToken(
        ExchangePersonalAccessTokenRequest request,
        ServerCallContext context)
    {
        var trustedClient = await GetTrustedClientAsync(request.ApiClientId, context.CancellationToken);
        _ = trustedClient;

        var tokenHash = TokenHasher.Hash(request.PersonalAccessToken);
        var now = DateTimeOffset.UtcNow;
        var personalAccessToken = await dbContext.ApiPersonalAccessTokens
            .Include(token => token.User)
            .SingleOrDefaultAsync(token =>
                token.TokenHash == tokenHash &&
                token.RevokedAtUtc == null,
                context.CancellationToken);

        if (personalAccessToken?.User is null ||
            !personalAccessToken.User.IsActive ||
            personalAccessToken.ExpiresAtUtc <= now)
        {
            throw new RpcException(new Status(StatusCode.Unauthenticated, "Personal access token is invalid."));
        }

        var roles = await userManager.GetRolesAsync(personalAccessToken.User);
        if (!roles.Contains(AuthRoles.ApiAccess))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "User is not allowed to access the API."));
        }

        var grantedRoles = GrantedRoleSet.IntersectWithCurrentRoles(personalAccessToken.GrantedRolesCsv, roles);
        if (!grantedRoles.Contains(AuthRoles.ApiAccess))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "Token is not allowed to access the API."));
        }

        personalAccessToken.LastUsedAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(context.CancellationToken);

        return await tokenIssuer.IssueTokenPairAsync(
            personalAccessToken.User,
            request.ApiClientId,
            grantedRoles,
            context.CancellationToken);
    }

    public override async Task<TokenPairReply> RefreshAccessToken(
        RefreshAccessTokenRequest request,
        ServerCallContext context)
    {
        await GetTrustedClientAsync(request.ApiClientId, context.CancellationToken);
        return await tokenIssuer.RefreshAsync(request.ApiClientId, request.RefreshToken, context.CancellationToken);
    }

    public override async Task<RegisterApiClientReply> RegisterApiClient(
        RegisterApiClientRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ClientId) ||
            string.IsNullOrWhiteSpace(request.DisplayName) ||
            string.IsNullOrWhiteSpace(request.BaseAddress) ||
            string.IsNullOrWhiteSpace(request.PublicKeyPem) ||
            string.IsNullOrWhiteSpace(request.KeyId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Client registration is incomplete."));
        }

        var trustedClient = await dbContext.TrustedApiClients
            .SingleOrDefaultAsync(client => client.ClientId == request.ClientId, context.CancellationToken);

        if (trustedClient is null)
        {
            trustedClient = new TrustedApiClient
            {
                ClientId = request.ClientId
            };

            dbContext.TrustedApiClients.Add(trustedClient);
        }

        trustedClient.DisplayName = request.DisplayName;
        trustedClient.BaseAddress = request.BaseAddress;
        trustedClient.PublicKeyPem = request.PublicKeyPem;
        trustedClient.KeyId = request.KeyId;
        trustedClient.IsActive = true;
        trustedClient.LastSeenAtUtc = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(context.CancellationToken);

        return new RegisterApiClientReply
        {
            Registered = true,
            SigningPublicKeyPem = signingKeyProvider.ExportPublicKeyPem(),
            SigningKeyId = signingKeyProvider.KeyId
        };
    }

    public override Task<SigningKeyReply> GetSigningKey(
        GetSigningKeyRequest request,
        ServerCallContext context)
    {
        return Task.FromResult(new SigningKeyReply
        {
            Issuer = _authOptions.Issuer,
            Audience = _authOptions.Audience,
            SigningPublicKeyPem = signingKeyProvider.ExportPublicKeyPem(),
            SigningKeyId = signingKeyProvider.KeyId
        });
    }

    private async Task<TrustedApiClient> GetTrustedClientAsync(string clientId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "API client ID is required."));
        }

        var trustedClient = await dbContext.TrustedApiClients
            .SingleOrDefaultAsync(client => client.ClientId == clientId && client.IsActive, cancellationToken);

        if (trustedClient is null)
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "API client is not registered."));
        }

        trustedClient.LastSeenAtUtc = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return trustedClient;
    }
}
