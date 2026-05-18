using Microsoft.AspNetCore.Identity;

namespace AuthApp.Data;

public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ApiPersonalAccessToken> ApiTokens { get; set; } = [];

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}
