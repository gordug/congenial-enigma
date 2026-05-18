namespace AuthApp.Api.OpenApi;

public static class OpenApiSecuritySchemes
{
    public const string JwtBearerScheme = "Bearer";
    public const string PersonalAccessTokenScheme = "PersonalAccessToken";
    public const string PersonalAccessTokenHeaderName = "X-Personal-Access-Token";
    public const string PatLoginRelativePath = "auth/pat-login";
}
