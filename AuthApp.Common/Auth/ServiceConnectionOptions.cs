namespace AuthApp.Common.Auth;

public sealed class ServiceConnectionOptions
{
    public const string SectionName = "ServiceConnection";

    public string Address { get; set; } = "https://localhost:7178";

    public string ClientId { get; set; } = "demo-api";

    public string ClientDisplayName { get; set; } = "Demo API";

    public string ClientBaseAddress { get; set; } = "https://localhost:7181";
}
