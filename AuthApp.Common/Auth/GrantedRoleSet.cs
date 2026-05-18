namespace AuthApp.Common.Auth;

public static class GrantedRoleSet
{
    public static string Serialize(IEnumerable<string> roles) =>
        string.Join(',', Normalize(roles));

    public static IReadOnlyList<string> Deserialize(string? serializedRoles) =>
        Normalize((serializedRoles ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    public static IReadOnlyList<string> IntersectWithCurrentRoles(string? serializedRoles, IEnumerable<string> currentRoles)
    {
        var normalizedCurrentRoles = Normalize(currentRoles);
        if (string.IsNullOrWhiteSpace(serializedRoles))
        {
            return normalizedCurrentRoles;
        }

        var currentRoleSet = normalizedCurrentRoles.ToHashSet(StringComparer.Ordinal);
        return Normalize(Deserialize(serializedRoles).Where(currentRoleSet.Contains));
    }

    private static string[] Normalize(IEnumerable<string> roles)
    {
        var distinctRoles = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            if (!string.IsNullOrWhiteSpace(role))
            {
                distinctRoles.Add(role.Trim());
            }
        }

        return
        [
            .. AuthRoles.All.Where(distinctRoles.Contains),
            .. distinctRoles
                .Where(role => !AuthRoles.All.Contains(role, StringComparer.Ordinal))
                .OrderBy(role => role, StringComparer.Ordinal)
        ];
    }
}
