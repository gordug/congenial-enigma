using Microsoft.AspNetCore.Identity;

namespace AuthApp.Data;

public class ApplicationRole : IdentityRole
{
    public string? Description { get; set; }
}
