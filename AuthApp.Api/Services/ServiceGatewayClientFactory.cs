using AuthApp.Common.Auth;
using AuthApp.Contracts;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;

namespace AuthApp.Api.Services;

public sealed class ServiceGatewayClientFactory(IOptions<ServiceConnectionOptions> options) : IDisposable
{
#if DEBUG
    private static readonly GrpcChannelOptions ChannelOptions = new()
    {
        HttpHandler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
            ClientCertificateOptions = ClientCertificateOption.Automatic
        }
    };
#else
    private static readonly GrpcChannelOptions ChannelOptions = new();
#endif
    private readonly Lazy<GrpcChannel> _channel = new(() => GrpcChannel.ForAddress(options.Value.Address, ChannelOptions));

    public ServiceConnectionOptions Options => options.Value;

    public AuthGateway.AuthGatewayClient CreateAuthGatewayClient() => new(_channel.Value);

    public DemoOperations.DemoOperationsClient CreateDemoOperationsClient() => new(_channel.Value);

    public void Dispose()
    {
        if (_channel.IsValueCreated)
        {
            _channel.Value.Dispose();
        }
    }
}
