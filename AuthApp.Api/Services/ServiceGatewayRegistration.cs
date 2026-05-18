using AuthApp.Api.Security;
using AuthApp.Contracts;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace AuthApp.Api.Services;

public sealed class ServiceGatewayRegistration(
    ServiceGatewayClientFactory gatewayClientFactory,
    ApiClientKeyMaterial apiClientKeyMaterial,
    ServiceSigningKeyCache signingKeyCache,
    ILogger<ServiceGatewayRegistration> logger)
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    public async Task RegisterAsync(CancellationToken cancellationToken = default)
    {
        var authClient = gatewayClientFactory.CreateAuthGatewayClient();
        var registrationRequest = new RegisterApiClientRequest
        {
            ClientId = gatewayClientFactory.Options.ClientId,
            DisplayName = gatewayClientFactory.Options.ClientDisplayName,
            BaseAddress = gatewayClientFactory.Options.ClientBaseAddress,
            PublicKeyPem = apiClientKeyMaterial.ExportPublicKeyPem(),
            KeyId = apiClientKeyMaterial.KeyId
        };

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await authClient.RegisterApiClientAsync(registrationRequest, cancellationToken: cancellationToken);

                var signingKey = await authClient.GetSigningKeyAsync(new GetSigningKeyRequest(), cancellationToken: cancellationToken);
                signingKeyCache.Update(
                    signingKey.Issuer,
                    signingKey.Audience,
                    signingKey.SigningPublicKeyPem,
                    signingKey.SigningKeyId);

                return;
            }
            catch (RpcException ex) when (IsTransientConnectivityFailure(ex) && attempt < MaxAttempts)
            {
                logger.LogWarning(
                    ex,
                    "Unable to connect to AuthApp.Service at {ServiceAddress} while registering API client {ClientId}. Retrying in {RetryDelaySeconds} seconds (attempt {Attempt}/{MaxAttempts}).",
                    gatewayClientFactory.Options.Address,
                    gatewayClientFactory.Options.ClientId,
                    RetryDelay.TotalSeconds,
                    attempt,
                    MaxAttempts);

                await Task.Delay(RetryDelay, cancellationToken);
            }
            catch (RpcException ex) when (IsTransientConnectivityFailure(ex))
            {
                throw new InvalidOperationException(
                    $"Unable to connect to AuthApp.Service at '{gatewayClientFactory.Options.Address}'. Start AuthApp.Service or update ServiceConnection:Address before starting AuthApp.Api.",
                    ex);
            }
        }
    }

    private static bool IsTransientConnectivityFailure(RpcException exception) =>
        exception.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded;
}
