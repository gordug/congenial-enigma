namespace AuthApp.Data;

public class TrustedApiClient
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string ClientId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string BaseAddress { get; set; } = string.Empty;

    public string PublicKeyPem { get; set; } = string.Empty;

    public string KeyId { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTimeOffset RegisteredAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? LastSeenAtUtc { get; set; }
}
