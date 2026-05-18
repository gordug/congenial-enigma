using AuthApp.Common.Auth;
using AuthApp.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AuthApp.Service.Services;

public sealed class DemoSeedData(
    ApplicationDbContext dbContext,
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager)
{
    public async Task SeedAsync()
    {
        foreach (var roleName in AuthRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new ApplicationRole
                {
                    Name = roleName,
                    Description = $"Demo role for {roleName} access."
                });
            }
        }

        await EnsureUserAsync(
            "admin@authapp.demo",
            "AuthApp Admin",
            [AuthRoles.Admin, AuthRoles.ApiAccess],
            "demo-admin-token");

        await EnsureUserAsync(
            "manager@authapp.demo",
            "Team Manager",
            [AuthRoles.Manager, AuthRoles.ApiAccess],
            "demo-manager-token");

        await EnsureUserAsync(
            "reports@authapp.demo",
            "Report Analyst",
            [AuthRoles.Reports, AuthRoles.ApiAccess],
            "demo-reports-token");

        await EnsureUserAsync(
            "user@authapp.demo",
            "General User",
            [],
            null);

        if (!await dbContext.TrustedApiClients.AnyAsync(client => client.ClientId == "demo-api"))
        {
            dbContext.TrustedApiClients.Add(new TrustedApiClient
            {
                ClientId = "demo-api",
                DisplayName = "Demo API",
                BaseAddress = "https://localhost:7181",
                PublicKeyPem = "pending-registration",
                KeyId = "pending-registration"
            });
        }

        await dbContext.SaveChangesAsync();
    }

    private async Task EnsureUserAsync(
        string email,
        string displayName,
        IReadOnlyCollection<string> roles,
        string? personalAccessToken)
    {
        var user = await userManager.Users
            .SingleOrDefaultAsync(candidate => candidate.Email == email);

        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName
            };

            var createResult = await userManager.CreateAsync(user, "Passw0rd!");
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Unable to seed user '{email}': {string.Join(", ", createResult.Errors.Select(error => error.Description))}");
            }
        }
        else
        {
            user.DisplayName = displayName;
            user.EmailConfirmed = true;
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Unable to update user '{email}': {string.Join(", ", updateResult.Errors.Select(error => error.Description))}");
            }
        }

        var existingRoles = await userManager.GetRolesAsync(user);
        var missingRoles = roles.Except(existingRoles).ToArray();
        if (missingRoles.Length > 0)
        {
            var roleResult = await userManager.AddToRolesAsync(user, missingRoles);
            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Unable to assign roles to '{email}': {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
            }
        }

        var redundantRoles = existingRoles.Except(roles).ToArray();
        if (redundantRoles.Length > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, redundantRoles);
            if (!removeResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Unable to trim roles for '{email}': {string.Join(", ", removeResult.Errors.Select(error => error.Description))}");
            }
        }

        var hasSeededToken = await dbContext.ApiPersonalAccessTokens
            .AnyAsync(token => token.UserId == user.Id && token.Name == "Seeded Demo Token");

        if (personalAccessToken is not null && !hasSeededToken)
        {
            dbContext.ApiPersonalAccessTokens.Add(new ApiPersonalAccessToken
            {
                UserId = user.Id,
                Name = "Seeded Demo Token",
                TokenHash = TokenHasher.Hash(personalAccessToken),
                TokenPrefix = personalAccessToken[..Math.Min(8, personalAccessToken.Length)],
                GrantedRolesCsv = GrantedRoleSet.Serialize(roles),
                CreatedByUserId = user.Id
            });
        }
    }
}
