using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AuthApp.Api.Services;

public sealed class ServiceGatewayRegistrationWorker(
    ServiceGatewayRegistration registration,
    ILogger<ServiceGatewayRegistrationWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await registration.RegisterAsync(stoppingToken);
                logger.LogInformation("Connected to AuthApp.Service and registered API client successfully.");
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "AuthApp.Api is running, but registration with AuthApp.Service is not ready yet. Retrying in {RetryDelaySeconds} seconds.",
                    RetryDelay.TotalSeconds);

                await Task.Delay(RetryDelay, stoppingToken);
            }
        }
    }
}
