using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AuthApp.Client.Services;

public sealed class DemoApiClient(HttpClient httpClient, IOptions<ClientApiOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ClientApiOptions _options = options.Value;

    public async Task<TokenResponse> LoginWithPatAsync(string personalAccessToken, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync(
            BuildUri("/auth/pat-login"),
            new PatLoginRequest(personalAccessToken),
            cancellationToken);

        return await ReadResponseAsync<TokenResponse>(response, cancellationToken);
    }

    public async Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync(
            BuildUri("/auth/refresh"),
            new RefreshLoginRequest(refreshToken),
            cancellationToken);

        return await ReadResponseAsync<TokenResponse>(response, cancellationToken);
    }

    public async Task<MeResponse> GetMeAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Get, "/me", accessToken);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        return await ReadResponseAsync<MeResponse>(response, cancellationToken);
    }

    public async Task<JobResponse> CreateJobAsync(string accessToken, CreateJobRequest request, CancellationToken cancellationToken = default)
    {
        using var message = CreateAuthorizedRequest(HttpMethod.Post, "/demo/jobs", accessToken);
        message.Content = JsonContent.Create(request);

        using var response = await httpClient.SendAsync(message, cancellationToken);
        return await ReadResponseAsync<JobResponse>(response, cancellationToken);
    }

    public async Task<ReviewResponse> ReviewRequestAsync(string accessToken, string requestId, ReviewRequest request, CancellationToken cancellationToken = default)
    {
        using var message = CreateAuthorizedRequest(HttpMethod.Post, $"/demo/requests/{Uri.EscapeDataString(requestId)}/decision", accessToken);
        message.Content = JsonContent.Create(request);

        using var response = await httpClient.SendAsync(message, cancellationToken);
        return await ReadResponseAsync<ReviewResponse>(response, cancellationToken);
    }

    public async Task<ReportResponse> GetReportAsync(string accessToken, string reportName, CancellationToken cancellationToken = default)
    {
        using var request = CreateAuthorizedRequest(HttpMethod.Get, $"/demo/reports/{Uri.EscapeDataString(reportName)}", accessToken);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        return await ReadResponseAsync<ReportResponse>(response, cancellationToken);
    }

    private HttpRequestMessage CreateAuthorizedRequest(HttpMethod method, string relativePath, string accessToken)
    {
        var request = new HttpRequestMessage(method, BuildUri(relativePath));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    private Uri BuildUri(string relativePath) =>
        new(new Uri(_options.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute), relativePath.TrimStart('/'));

    private static async Task<T> ReadResponseAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(ReadErrorMessage(response, content));
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("API returned an empty response.");
        }

        var result = JsonSerializer.Deserialize<T>(content, JsonOptions);
        return result ?? throw new InvalidOperationException("API returned an empty response.");
    }

    private static string ReadErrorMessage(HttpResponseMessage response, string content)
    {
        if (!string.IsNullOrWhiteSpace(content))
        {
            try
            {
                var problem = JsonSerializer.Deserialize<ProblemResponse>(content, JsonOptions);
                if (!string.IsNullOrWhiteSpace(problem?.Detail))
                {
                    return problem.Detail;
                }

                if (!string.IsNullOrWhiteSpace(problem?.Title))
                {
                    return problem.Title;
                }
            }
            catch (JsonException)
            {
            }

            return content.Trim();
        }

        return response.ReasonPhrase is { Length: > 0 }
            ? $"Request failed with status code {(int)response.StatusCode} ({response.ReasonPhrase})."
            : $"Request failed with status code {(int)response.StatusCode}.";
    }
}

public sealed record PatLoginRequest(string Token);

public sealed record RefreshLoginRequest(string RefreshToken);

public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    long AccessTokenExpiresUnixSeconds,
    string UserId,
    string UserName,
    string[] Roles);

public sealed record MeResponse(
    string UserId,
    string UserName,
    string[] Roles);

public sealed record CreateJobRequest(
    string Title,
    string Description);

public sealed record JobResponse(
    string JobId,
    string Title,
    string Status);

public sealed record ReviewRequest(
    bool Approved);

public sealed record ReviewResponse(
    string RequestId,
    string Status,
    string ReviewedBy);

public sealed record ReportResponse(
    string ReportName,
    string Summary,
    string[] Lines);

public sealed record ProblemResponse(
    string? Type,
    string? Title,
    int? Status,
    string? Detail,
    string? Instance);
