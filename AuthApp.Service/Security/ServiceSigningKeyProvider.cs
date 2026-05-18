using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace AuthApp.Service.Security;

public sealed class ServiceSigningKeyProvider : IDisposable
{
    private readonly RSA _rsa = RSA.Create(2048);

    public ServiceSigningKeyProvider()
    {
        KeyId = $"service-{Guid.NewGuid():N}";
        PrivateKey = new RsaSecurityKey(_rsa) { KeyId = KeyId };
    }

    public string KeyId { get; }

    public RsaSecurityKey PrivateKey { get; }

    public string ExportPublicKeyPem() => _rsa.ExportSubjectPublicKeyInfoPem();

    public void Dispose()
    {
        _rsa.Dispose();
    }
}
