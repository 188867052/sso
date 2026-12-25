using System.Data.Common;
using System.Security.Cryptography;
using System.Text;

namespace Sso.Api.Data;

/// <summary>
/// 启动即执行的脚本式迁移：Tables（建表，幂等）→ Seeds（每次执行，幂等）→ once（校验和锁定，只执行一次）。
/// 与 jira / quant 保持相同的目录约定，便于统一维护。
/// </summary>
public static class MigrationRunner
{
    private const string LogTable = "__MigrationLogs";

    public static async Task ApplyAsync(
        DbConnection connection,
        string migrationsRoot,
        CancellationToken cancellationToken = default)
    {
        var tablesDirectory = Path.Combine(migrationsRoot, "Tables");
        var seedsDirectory = Path.Combine(migrationsRoot, "Seeds");
        var onceDirectory = Path.Combine(migrationsRoot, "once");
        var logScript = Path.Combine(tablesDirectory, $"{LogTable}.sql");

        if (!Directory.Exists(tablesDirectory) || !File.Exists(logScript))
            throw new DirectoryNotFoundException($"SSO 数据库迁移脚本缺失：'{migrationsRoot}'。");

        var closeConnection = connection.State != System.Data.ConnectionState.Open;
        if (closeConnection)
            await connection.OpenAsync(cancellationToken);

        try
        {
            var batchId = Guid.NewGuid().ToString("N");
            await ExecuteScriptAsync(connection, File.ReadAllText(logScript), cancellationToken);

            foreach (var file in OrderedSql(tablesDirectory))
                await ExecuteLoggedAsync(connection, batchId, "Tables", file, cancellationToken);

            if (Directory.Exists(seedsDirectory))
                foreach (var file in OrderedSql(seedsDirectory))
                    await ExecuteLoggedAsync(connection, batchId, "Seeds", file, cancellationToken);

            if (Directory.Exists(onceDirectory))
            {
                var applied = await LoadAppliedOnceAsync(connection, cancellationToken);
                foreach (var file in OrderedSql(onceDirectory))
                {
                    var name = Path.GetFileName(file);
                    var checksum = Checksum(file);
                    if (applied.TryGetValue(name, out var previous))
                    {
                        if (!string.Equals(previous, checksum, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException(
                                $"一次性脚本 '{name}' 执行后被修改；请新增脚本而不是修改已执行脚本。");
                        continue;
                    }
                    await ExecuteLoggedAsync(connection, batchId, "Once", file, cancellationToken);
                    await InsertLogAsync(connection, batchId, "OnceApplied", name, checksum,
                        "Applied", 0, null, null, cancellationToken);
                }
            }
        }
        finally
        {
            if (closeConnection)
                await connection.CloseAsync();
        }
    }

    private static IEnumerable<string> OrderedSql(string directory)
    {
        if (!Directory.Exists(directory))
            yield break;
        var orderFile = Path.Combine(directory, "_Order.txt");
        var files = Directory.GetFiles(directory, "*.sql");
        if (!File.Exists(orderFile))
        {
            foreach (var file in files.OrderBy(Path.GetFileName, StringComparer.Ordinal))
                yield return file;
            yield break;
        }

        var names = File.ReadAllLines(orderFile)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToList();
        var byName = files.ToDictionary(file => Path.GetFileName(file)!, StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
            if (byName.TryGetValue(name, out var file))
                yield return file;
        foreach (var file in files)
            if (!names.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase))
                yield return file;
    }

    private static async Task ExecuteLoggedAsync(
        DbConnection connection, string batchId, string type, string file, CancellationToken cancellationToken)
    {
        var started = DateTime.UtcNow;
        var name = $"{type}/{Path.GetFileName(file)}";
        var checksum = Checksum(file);
        try
        {
            await ExecuteScriptAsync(connection, File.ReadAllText(file), cancellationToken);
            var elapsed = (long)(DateTime.UtcNow - started).TotalMilliseconds;
            await InsertLogAsync(connection, batchId, type, name, checksum, "Applied", elapsed, null, null, cancellationToken);
        }
        catch (Exception ex)
        {
            var elapsed = (long)(DateTime.UtcNow - started).TotalMilliseconds;
            await InsertLogAsync(connection, batchId, type, name, checksum, "Failed", elapsed, null, ex.Message, cancellationToken);
            throw;
        }
    }

    private static async Task ExecuteScriptAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        // 简单拆分：SSO 脚本均为单行语句，不含触发器中的分号。
        foreach (var statement in sql.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.IsNullOrWhiteSpace(statement))
                continue;
            using var command = connection.CreateCommand();
            command.CommandText = statement;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<Dictionary<string, string>> LoadAppliedOnceAsync(
        DbConnection connection, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT [ScriptName], [Checksum] FROM [{LogTable}] WHERE [ScriptType]='OnceApplied';";
        using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result[reader.GetString(0)] = reader.GetString(1);
        return result;
    }

    private static async Task InsertLogAsync(
        DbConnection connection, string batchId, string type, string name, string checksum,
        string status, long elapsed, string? reason, string? error, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        // 参数用 @ 前缀：SQL Server 仅支持 @，SQLite 同时支持 @/$，两种 provider 通用。
        command.CommandText = $"""
            INSERT INTO [{LogTable}] ([BatchId],[ScriptType],[ScriptName],[Checksum],[Status],[ElapsedMs],[Reason],[Error],[ExecutedAtUtc])
            VALUES (@batch,@type,@name,@checksum,@status,@elapsed,@reason,@error,@at);
            """;
        AddParameter(command, "@batch", batchId);
        AddParameter(command, "@type", type);
        AddParameter(command, "@name", name);
        AddParameter(command, "@checksum", checksum);
        AddParameter(command, "@status", status);
        AddParameter(command, "@elapsed", elapsed);
        AddParameter(command, "@reason", (object?)reason ?? DBNull.Value);
        AddParameter(command, "@error", (object?)error ?? DBNull.Value);
        AddParameter(command, "@at", DateTime.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static string Checksum(string file)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(File.ReadAllText(file))));
}
