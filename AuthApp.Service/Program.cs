using AuthApp.Common.Auth;
using AuthApp.Data;
using AuthApp.Service.Security;
using AuthApp.Service.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ServiceAuthOptions>(
    builder.Configuration.GetSection(ServiceAuthOptions.SectionName));

var databasePath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "Data", "authapp.db"));
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite($"Data Source={databasePath};Cache=Shared"));

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddGrpc();
builder.Services.AddOpenApi();
builder.Services.AddSingleton<ServiceSigningKeyProvider>();
builder.Services.AddScoped<TokenIssuer>();
builder.Services.AddScoped<DemoSeedData>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await ApplicationDbContextInitializer.EnsureCreatedAndUpgradedAsync(dbContext);

    var seeder = scope.ServiceProvider.GetRequiredService<DemoSeedData>();
    await seeder.SeedAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGrpcService<AuthGatewayGrpcService>();
app.MapGrpcService<DemoOperationsGrpcService>();
app.MapGet("/",
    () =>
        "AuthApp.Service hosts the gRPC auth and demo business endpoints. Use AuthApp.Api or AuthApp.Web as clients.");

await app.RunAsync();