namespace AuthApp.Common.Auth;

public sealed class ServiceAuthOptions
{
    public const string SectionName = "ServiceAuth";

    public string Issuer { get; set; } = "AuthApp.Service";

    public string Audience { get; set; } = "AuthApp.Api";

    public int AccessTokenMinutes { get; set; } = 30;

    public int RefreshTokenDays { get; set; } = 14;
}
