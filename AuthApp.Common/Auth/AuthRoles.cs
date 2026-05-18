namespace AuthApp.Common.Auth;

public static class AuthRoles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Reports = "Reports";
    public const string ApiAccess = "ApiAccess";

    public static readonly string[] All =
    [
        Admin,
        Manager,
        Reports,
        ApiAccess
    ];
}
