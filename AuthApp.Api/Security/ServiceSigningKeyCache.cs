using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace AuthApp.Api.Security;

public sealed class ServiceSigningKeyCache
{
    private readonly object _sync = new();

    private string? _audience;
    private string? _issuer;
    private RsaSecurityKey? _signingKey;

    public void Update(string issuer, string audience, string publicKeyPem, string keyId)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(publicKeyPem);

        lock (_sync)
        {
            _issuer = issuer;
            _audience = audience;
            _signingKey = new RsaSecurityKey(rsa) { KeyId = keyId };
        }
    }

    public bool IsExpectedIssuer(string issuer)
    {
        lock (_sync)
        {
            return string.Equals(_issuer, issuer, StringComparison.Ordinal);
        }
    }

    public bool ContainsExpectedAudience(IEnumerable<string> audiences)
    {
        lock (_sync)
        {
            return _audience is not null && audiences.Contains(_audience, StringComparer.Ordinal);
        }
    }

    public IEnumerable<SecurityKey> ResolveSigningKeys(string? keyId)
    {
        lock (_sync)
        {
            if (_signingKey is null)
            {
                return [];
            }

            if (string.IsNullOrWhiteSpace(keyId) || string.Equals(_signingKey.KeyId, keyId, StringComparison.Ordinal))
            {
                return [_signingKey];
            }

            return [];
        }
    }
}
