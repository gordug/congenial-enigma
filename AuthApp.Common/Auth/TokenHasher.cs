using System.Security.Cryptography;
using System.Text;

namespace AuthApp.Common.Auth;

public static class TokenHasher
{
    public static string Hash(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }
}
