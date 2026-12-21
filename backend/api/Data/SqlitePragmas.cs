using Microsoft.EntityFrameworkCore;

namespace Sso.Api.Data;

public static class SqlitePragmas
{
    public static async Task<string> EnableWalAsync(DbContext db)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL;";
        return (await command.ExecuteScalarAsync())?.ToString() ?? "unknown";
    }
}
