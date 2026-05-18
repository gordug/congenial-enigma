namespace AuthApp.Common.Auth;

public static class AuthPolicies
{
    public const string AuthenticatedUser = "AuthenticatedUser";
    public const string AdminOnly = "AdminOnly";
    public const string ManagerOnly = "ManagerOnly";
    public const string ReportsOnly = "ReportsOnly";
    public const string ApiAccessOnly = "ApiAccessOnly";
}
