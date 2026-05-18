using System.Security.Claims;
using AuthApp.Api.OpenApi;
using AuthApp.Api.Security;
using AuthApp.Api.Services;
using AuthApp.Common.Auth;
using AuthApp.Contracts;
using Grpc.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var signingKeyCache = new ServiceSigningKeyCache();

builder.Services.Configure<ServiceConnectionOptions>(
    builder.Configuration.GetSection(ServiceConnectionOptions.SectionName));

builder.Services.AddSingleton(signingKeyCache);
builder.Services.AddSingleton<ApiClientKeyMaterial>();
builder.Services.AddSingleton<ServiceGatewayClientFactory>();
builder.Services.AddSingleton<ServiceGatewayRegistration>();
builder.Services.AddHostedService<ServiceGatewayRegistrationWorker>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AuthApp API",
        Version = "v1",
        Description = "API boundary for PAT exchange, JWT refresh, and protected demo operations."
    });
    options.AddSecurityDefinition(OpenApiSecuritySchemes.JwtBearerScheme, new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Name = "Authorization",
        Description = "Paste a JWT access token from /auth/pat-login or /auth/refresh."
    });
    options.AddSecurityDefinition(OpenApiSecuritySchemes.PersonalAccessTokenScheme, new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = OpenApiSecuritySchemes.PersonalAccessTokenHeaderName,
        Description = "Paste a personal access token to call /auth/pat-login from Swagger UI."
    });
    options.OperationFilter<JwtAuthorizeOperationFilter>();
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.AuthenticatedUser, policy => policy.RequireAuthenticatedUser())
    .AddPolicy(AuthPolicies.AdminOnly, policy => policy.RequireRole(AuthRoles.Admin))
    .AddPolicy(AuthPolicies.ManagerOnly, policy => policy.RequireRole(AuthRoles.Manager))
    .AddPolicy(AuthPolicies.ReportsOnly, policy => policy.RequireRole(AuthRoles.Reports))
    .AddPolicy(AuthPolicies.ApiAccessOnly, policy => policy.RequireRole(AuthRoles.ApiAccess));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            IssuerValidator = (issuer, _, _) =>
                signingKeyCache.IsExpectedIssuer(issuer)
                    ? issuer
                    : throw new SecurityTokenInvalidIssuerException("Unexpected token issuer."),
            AudienceValidator = (audiences, _, _) => signingKeyCache.ContainsExpectedAudience(audiences ?? []),
            IssuerSigningKeyResolver = (_, _, keyId, _) => signingKeyCache.ResolveSigningKeys(keyId)
        };
    });

var app = builder.Build();

app.UseStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "AuthApp API v1");
        options.EnablePersistAuthorization();
        options.InjectJavascript("/swagger/swagger-auth-bridge.js");
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => "AuthApp.Api exposes PAT login, refresh, and role-protected demo endpoints.");

app.MapPost("/auth/pat-login",
    async (PatLoginRequest request, HttpRequest httpRequest, ServiceGatewayClientFactory factory) =>
    {
        var personalAccessToken = ResolvePersonalAccessToken(request, httpRequest);
        if (personalAccessToken is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(PatLoginRequest.Token)] =
                [
                    $"Provide a personal access token in the request body or the {OpenApiSecuritySchemes.PersonalAccessTokenHeaderName} header."
                ]
            });
        }

        try
        {
            var reply = await factory.CreateAuthGatewayClient()
                .ExchangePersonalAccessTokenAsync(new ExchangePersonalAccessTokenRequest
                {
                    ApiClientId = factory.Options.ClientId,
                    PersonalAccessToken = personalAccessToken
                });

            return Results.Ok(ToTokenResponse(reply));
        }
        catch (RpcException ex)
        {
            return MapRpcFailure(ex);
        }
    });

app.MapPost("/auth/refresh",
    async (RefreshLoginRequest request, ServiceGatewayClientFactory factory) =>
    {
        try
        {
            var reply = await factory.CreateAuthGatewayClient()
                .RefreshAccessTokenAsync(new RefreshAccessTokenRequest
                {
                    ApiClientId = factory.Options.ClientId,
                    RefreshToken = request.RefreshToken
                });

            return Results.Ok(ToTokenResponse(reply));
        }
        catch (RpcException ex)
        {
            return MapRpcFailure(ex);
        }
    });

app.MapGet("/me", [Authorize(Policy = AuthPolicies.AuthenticatedUser)] (ClaimsPrincipal user) =>
    Results.Ok(new
    {
        UserId = user.FindFirstValue(ClaimTypes.NameIdentifier),
        UserName = user.Identity?.Name,
        Roles = user.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray()
    }));

app.MapPost("/demo/jobs",
        [Authorize(Policy = AuthPolicies.ManagerOnly)] async (
            CreateJobApiRequest request,
            ClaimsPrincipal user,
            ServiceGatewayClientFactory factory) =>
        {
            try
            {
                var reply = await factory.CreateDemoOperationsClient()
                    .CreateJobAsync(new CreateJobRequest
                    {
                        RequestedByUserId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
                        Title = request.Title,
                        Description = request.Description
                    });

                return Results.Ok(reply);
            }
            catch (RpcException ex)
            {
                return MapRpcFailure(ex);
            }
        })
    .RequireAuthorization(AuthPolicies.ApiAccessOnly);

app.MapPost("/demo/requests/{requestId}/decision",
        [Authorize(Policy = AuthPolicies.ManagerOnly)] async (
            string requestId,
            ReviewApiRequest request,
            ClaimsPrincipal user,
            ServiceGatewayClientFactory factory) =>
        {
            try
            {
                var reply = await factory.CreateDemoOperationsClient()
                    .ReviewRequestAsync(new ReviewRequestRequest
                    {
                        RequestId = requestId,
                        ReviewedByUserId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
                        Approved = request.Approved
                    });

                return Results.Ok(reply);
            }
            catch (RpcException ex)
            {
                return MapRpcFailure(ex);
            }
        })
    .RequireAuthorization(AuthPolicies.ApiAccessOnly);

app.MapGet("/demo/reports/{reportName}",
        [Authorize(Policy = AuthPolicies.ReportsOnly)] async (
            string reportName,
            ClaimsPrincipal user,
            ServiceGatewayClientFactory factory) =>
        {
            try
            {
                var reply = await factory.CreateDemoOperationsClient()
                    .GetReportAsync(new GetReportRequest
                    {
                        RequestedByUserId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
                        ReportName = reportName
                    });

                return Results.Ok(reply);
            }
            catch (RpcException ex)
            {
                return MapRpcFailure(ex);
            }
        })
    .RequireAuthorization(AuthPolicies.ApiAccessOnly);

await app.RunAsync();
return;

static TokenResponse ToTokenResponse(TokenPairReply reply) =>
    new(
        reply.AccessToken,
        reply.RefreshToken,
        reply.AccessTokenExpiresUnixSeconds,
        reply.UserId,
        reply.UserName,
        reply.Roles.ToArray());

static IResult MapRpcFailure(RpcException exception)
{
    var statusCode = exception.StatusCode switch
    {
        StatusCode.InvalidArgument => StatusCodes.Status400BadRequest,
        StatusCode.Unauthenticated => StatusCodes.Status401Unauthorized,
        StatusCode.PermissionDenied => StatusCodes.Status403Forbidden,
        StatusCode.NotFound => StatusCodes.Status404NotFound,
        _ => StatusCodes.Status502BadGateway
    };

    return Results.Problem(exception.Status.Detail, statusCode: statusCode);
}

static string? ResolvePersonalAccessToken(PatLoginRequest request, HttpRequest httpRequest)
{
    var headerToken = httpRequest.Headers[OpenApiSecuritySchemes.PersonalAccessTokenHeaderName].ToString().Trim();
    if (!string.IsNullOrWhiteSpace(headerToken))
    {
        return headerToken;
    }

    var bodyToken = request.Token.Trim();
    return string.IsNullOrWhiteSpace(bodyToken) ? null : bodyToken;
}

public sealed record PatLoginRequest(string Token);

public sealed record RefreshLoginRequest(string RefreshToken);

public sealed record CreateJobApiRequest(string Title, string Description);

public sealed record ReviewApiRequest(bool Approved);

public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    long AccessTokenExpiresUnixSeconds,
    string UserId,
    string UserName,
    string[] Roles);