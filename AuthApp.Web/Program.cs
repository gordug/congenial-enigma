using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using AuthApp.Common.Auth;
using AuthApp.Data;
using AuthApp.Web.Components;
using AuthApp.Web.Components.Account;
using AuthApp.Web.Services;

var builder = WebApplication.CreateBuilder(args);
var databasePath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "AuthApp.Service", "Data", "authapp.db"));
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.AuthenticatedUser, policy => policy.RequireAuthenticatedUser())
    .AddPolicy(AuthPolicies.AdminOnly, policy => policy.RequireRole(AuthRoles.Admin))
    .AddPolicy(AuthPolicies.ManagerOnly, policy => policy.RequireRole(AuthRoles.Manager))
    .AddPolicy(AuthPolicies.ReportsOnly, policy => policy.RequireRole(AuthRoles.Reports))
    .AddPolicy(AuthPolicies.ApiAccessOnly, policy => policy.RequireRole(AuthRoles.ApiAccess));

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath};Cache=Shared"));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();
builder.Services.AddScoped<WebDemoSeedData>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await ApplicationDbContextInitializer.EnsureCreatedAndUpgradedAsync(dbContext);

    var seeder = scope.ServiceProvider.GetRequiredService<WebDemoSeedData>();
    await seeder.SeedAsync();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

app.Run();