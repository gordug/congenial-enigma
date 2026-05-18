namespace AuthApp.Client.Services;

public sealed class ClientApiOptions
{
    public const string SectionName = "Api";

    public string BaseUrl { get; set; } = "https://localhost:7181";
}
