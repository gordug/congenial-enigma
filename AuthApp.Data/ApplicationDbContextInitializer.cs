using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AuthApp.Data;

public static class ApplicationDbContextInitializer
{
    public static async Task EnsureCreatedAndUpgradedAsync(
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);

        if (!dbContext.Database.IsSqlite())
        {
            return;
        }

        await AddColumnIfMissingAsync(
            dbContext,
            "ApiPersonalAccessTokens",
            "GrantedRolesCsv",
            "TEXT NOT NULL DEFAULT ''",
            cancellationToken);

        await AddColumnIfMissingAsync(
            dbContext,
            "RefreshTokens",
            "GrantedRolesCsv",
            "TEXT NOT NULL DEFAULT ''",
            cancellationToken);
    }

    private static async Task AddColumnIfMissingAsync(
        ApplicationDbContext dbContext,
        string tableName,
        string columnName,
        string columnDefinition,
        CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection();
        var shouldCloseConnection = connection.State == ConnectionState.Closed;

        if (shouldCloseConnection)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            if (await ColumnExistsAsync(connection, tableName, columnName, cancellationToken))
            {
                return;
            }

            await using var command = connection.CreateCommand();
            command.CommandText = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {columnDefinition};";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (shouldCloseConnection)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task<bool> ColumnExistsAsync(
        System.Data.Common.DbConnection connection,
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info(\"{tableName}\");";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
