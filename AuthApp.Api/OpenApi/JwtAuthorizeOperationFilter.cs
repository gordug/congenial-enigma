using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace AuthApp.Api.OpenApi;

public sealed class JwtAuthorizeOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata ?? [];
        operation.Responses ??= [];

        if (string.Equals(context.ApiDescription.RelativePath?.TrimEnd('/'), OpenApiSecuritySchemes.PatLoginRelativePath, StringComparison.OrdinalIgnoreCase))
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [
                    new OpenApiSecuritySchemeReference(OpenApiSecuritySchemes.PersonalAccessTokenScheme, hostDocument: null, externalResource: null)
                ] = []
            });
            operation.Responses.TryAdd(StatusCodes.Status400BadRequest.ToString(), new OpenApiResponse
            {
                Description = $"Bad Request - provide a PAT in the request body or the {OpenApiSecuritySchemes.PersonalAccessTokenHeaderName} header."
            });
            return;
        }

        if (metadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        if (!metadata.OfType<IAuthorizeData>().Any())
        {
            return;
        }

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [
                new OpenApiSecuritySchemeReference(OpenApiSecuritySchemes.JwtBearerScheme, hostDocument: null, externalResource: null)
            ] = []
        });
        operation.Responses.TryAdd(StatusCodes.Status401Unauthorized.ToString(), new OpenApiResponse
        {
            Description = "Unauthorized"
        });
        operation.Responses.TryAdd(StatusCodes.Status403Forbidden.ToString(), new OpenApiResponse
        {
            Description = "Forbidden"
        });
    }
}
