using System.Security.Cryptography;

namespace AuthApp.Api.Security;

public sealed class ApiClientKeyMaterial : IDisposable
{
    private readonly RSA _rsa = RSA.Create(2048);

    public ApiClientKeyMaterial()
    {
        KeyId = $"api-{Guid.NewGuid():N}";
    }

    public string KeyId { get; }

    public string ExportPublicKeyPem() => _rsa.ExportSubjectPublicKeyInfoPem();

    public void Dispose()
    {
        _rsa.Dispose();
    }
}
