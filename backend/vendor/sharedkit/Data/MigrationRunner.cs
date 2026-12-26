using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SharedKit.Data;

/// <summary>
/// 脚本式数据库迁移运行器（agent-pilot / quant-hub / workspace / ledger / sso / cloud 共用实现）。
/// 流程：日志表就绪 →（可选）旧日志导入 → Tables →（可选）schema 对齐 → Seeds → once（校验和锁定）。
/// 通过 <see cref="MigrationOptions"/> 承接各项目原有的行为差异，切换引用后写库内容保持逐字一致。
/// </summary>
public static class MigrationRunner
{
    /// <summary>旧日志表里脚本名所在列，各项目一致。</summary>
    private const string LegacyScriptNameColumn = "ScriptName";

    public static async Task ApplyAsync(
        DbConnection connection,
        string migrationsRoot,
        MigrationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new MigrationOptions();
        var log = options.LogTable;
        var types = options.ScriptTypes;
        var statuses = options.Statuses;

        var tablesDirectory = Path.Combine(migrationsRoot, "Tables");
        var onceDirectory = Path.Combine(migrationsRoot, "once");
        var logScript = Path.Combine(tablesDirectory, $"{log.TableName}.sql");

        if (!Directory.Exists(tablesDirectory) || !Directory.Exists(onceDirectory) || !File.Exists(logScript))
            throw new DirectoryNotFoundException($"Database migrations are missing from '{migrationsRoot}'.");

        var closeConnection = connection.State != System.Data.ConnectionState.Open;
        if (closeConnection)
            await connection.OpenAsync(cancellationToken);

        try
        {
            var batchId = ResolveBatchId(options);
            await EnsureLogTableAsync(connection, logScript, options, cancellationToken);

            if (options.LegacyLogTable is { Length: > 0 } legacyTable)
                await ImportLegacyLogAsync(connection, legacyTable, batchId, options, cancellationToken);

            var tableFiles = OrderedSql(tablesDirectory);
            foreach (var file in tableFiles)
            {
                var name = "Tables/" + Path.GetFileName(file);
                await ExecuteAsync(connection, types.Table, name, file, batchId, options, cancellationToken);
            }

            // 以表脚本为唯一 schema 来源，自动对齐线上库：新增列、索引增删/重建。
            // 对齐器由各宿主项目自带（表脚本方言不同），这里只在提供回调时执行。
            if (options.SchemaSync is { } schemaSync)
            {
                await schemaSync(
                    connection, tablesDirectory,
                    (conn, batch, type, name, reason, ct) =>
                        InsertLogAsync(conn, options, batch, type, name, string.Empty, statuses.Applied,
                            0, reason, null, null, ct),
                    batchId, cancellationToken);
            }

            // Seeds 每次启动执行、不校验和锁定，脚本本身必须幂等（通常先 DELETE 再 INSERT）。
            var seedsDirectory = Path.Combine(migrationsRoot, "Seeds");
            var appliedSeeds = 0;
            if (Directory.Exists(seedsDirectory))
            {
                foreach (var file in OrderedSql(seedsDirectory))
                {
                    var name = "Seeds/" + Path.GetFileName(file);
                    await ExecuteAsync(connection, types.Seed, name, file, batchId, options, cancellationToken);
                    appliedSeeds++;
                }
            }

            var appliedOnce = await LoadAppliedOnceAsync(connection, options, cancellationToken);
            var newlyApplied = 0;
            foreach (var file in OrderedSql(onceDirectory))
            {
                var fileName = Path.GetFileName(file);
                var name = "once/" + fileName;
                // sso 形态：按独立 ScriptType（OnceApplied）+ 文件名登记已执行脚本；其余项目按 once/文件名。
                var appliedKey = types.OnceApplied is null ? name : fileName;
                var checksum = Checksum(file);
                if (appliedOnce.TryGetValue(appliedKey, out var previousChecksum))
                {
                    if (!string.Equals(previousChecksum, checksum, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(
                            $"One-time script '{name}' has changed after execution. Add a new script instead of editing it.");
                    continue;
                }

                await ExecuteAsync(connection, types.Once, name, file, batchId, options, cancellationToken);
                if (types.OnceApplied is not null)
                {
                    await InsertLogAsync(
                        connection, options, batchId, types.OnceApplied, fileName, checksum, statuses.Applied,
                        0, null, null, null, cancellationToken);
                }
                appliedOnce[appliedKey] = checksum;
                newlyApplied++;
            }

            Console.WriteLine(
                $"[migrate] Applied {tableFiles.Count} table scripts; {appliedSeeds} seed scripts; {newlyApplied} new once scripts; batch {batchId}.");
        }
        finally
        {
            if (closeConnection)
                await connection.CloseAsync();
        }
    }

    /// <summary>
    /// 批次号优先使用部署时注入的 git ref（commit sha / tag / 分支名），后台发布页据此跳转 GitHub 查看代码变更。
    /// 未注入时：git ref 模式回退 nogit- 前缀随机串，避免前端误判为可定位的 ref；
    /// 随机模式（ledger）直接生成 12 位随机串；GUID 模式（sso）生成 32 位无连字符 GUID。
    /// </summary>
    private static string ResolveBatchId(MigrationOptions options)
    {
        if (options.BatchId == MigrationBatchIdMode.Random)
            return Guid.NewGuid().ToString("N")[..12];
        if (options.BatchId == MigrationBatchIdMode.Guid)
            return Guid.NewGuid().ToString("N");

        var trimmed = (options.ReleaseRef ?? string.Empty).Trim();
        return GitRefPattern.IsMatch(trimmed) ? trimmed : $"nogit-{Guid.NewGuid().ToString("N")[..12]}";
    }

    private static async Task EnsureLogTableAsync(
        DbConnection connection, string logScript, MigrationOptions options, CancellationToken cancellationToken)
    {
        if (await TableExistsAsync(connection, options.LogTable.TableName, cancellationToken))
            return;

        await using var command = connection.CreateCommand();
        command.CommandText = await File.ReadAllTextAsync(logScript, cancellationToken);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ImportLegacyLogAsync(
        DbConnection connection, string legacyTable, string batchId, MigrationOptions options, CancellationToken cancellationToken)
    {
        var log = options.LogTable;
        if (!await TableExistsAsync(connection, legacyTable, cancellationToken))
            return;

        var legacyNames = new List<string>();
        await using (var select = connection.CreateCommand())
        {
            select.CommandText = $"SELECT [{LegacyScriptNameColumn}] FROM [{legacyTable}];";
            await using var reader = await select.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                legacyNames.Add(reader.GetString(0));
        }

        foreach (var legacyName in legacyNames)
        {
            await using var exists = connection.CreateCommand();
            exists.CommandText = $"SELECT COUNT(*) FROM [{log.TableName}] WHERE [{log.ScriptType}] = @ScriptType AND [{log.Name}] = @Name;";
            AddParameter(exists, "@ScriptType", options.ScriptTypes.Legacy);
            AddParameter(exists, "@Name", $"{legacyTable}/{legacyName}");
            if (Convert.ToInt64(await exists.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0)
                continue;

            await InsertLogAsync(
                connection, options, batchId, options.ScriptTypes.Legacy, $"{legacyTable}/{legacyName}",
                string.Empty, options.Statuses.Legacy, 0,
                "Imported from the previous script log.", null, null, cancellationToken);
        }
    }

    private static async Task ExecuteAsync(
        DbConnection connection,
        string scriptType,
        string name,
        string path,
        string batchId,
        MigrationOptions options,
        CancellationToken cancellationToken)
    {
        var statuses = options.Statuses;
        var checksum = Checksum(path);
        var rawSql = await File.ReadAllTextAsync(path, cancellationToken);
        var stopwatch = Stopwatch.StartNew();
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            // 基表脚本已包含当前全部列；once 脚本里的 ADD COLUMN 在全新库上会重复。
            // 按列存在性跳过这些语句（其余 UPDATE / CREATE INDEX 照常执行）。
            var sql = scriptType == options.ScriptTypes.Once
                ? await SkipExistingAddColumnAsync(connection, rawSql, transaction, cancellationToken)
                : rawSql;
            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = sql;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            stopwatch.Stop();
            await InsertLogAsync(
                connection, options, batchId, scriptType, name, checksum, statuses.Applied,
                stopwatch.ElapsedMilliseconds, null, null, transaction, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            Console.WriteLine($"[migrate] {scriptType} {name} applied ({stopwatch.ElapsedMilliseconds} ms).");
        }
        catch (Exception exception)
        {
            stopwatch.Stop();
            await transaction.RollbackAsync(cancellationToken);
            await InsertLogAsync(
                connection, options, batchId, scriptType, name, checksum, statuses.Failed,
                stopwatch.ElapsedMilliseconds, null, exception.Message, null, cancellationToken);
            Console.Error.WriteLine($"[migrate] {scriptType} {name} failed: {exception.Message}");
            throw;
        }
    }

    private static async Task InsertLogAsync(
        DbConnection connection,
        MigrationOptions options,
        string batchId,
        string scriptType,
        string name,
        string checksum,
        string status,
        long durationMs,
        string? reason,
        string? error,
        DbTransaction? transaction,
        CancellationToken cancellationToken)
    {
        var log = options.LogTable;
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (log.UsesReasonAndErrorColumns)
        {
            // sso 形态：Reason / Error 独立双列（成功时均为 NULL，失败时错误写入 Error 列）。
            var reasonColumn = log.Reason ?? "Reason";
            var errorColumn = log.Error ?? "Error";
            command.CommandText = $"""
                INSERT INTO [{log.TableName}]
                    ([{log.BatchId}], [{log.ScriptType}], [{log.Name}], [{log.Checksum}], [{log.Status}], [{log.DurationMs}], [{reasonColumn}], [{errorColumn}], [{log.AppliedAt}])
                VALUES
                    (@BatchId, @ScriptType, @Name, @Checksum, @Status, @DurationMs, @Reason, @Error, @AppliedAt);
                """;
            AddParameter(command, "@Reason", (object?)reason ?? DBNull.Value);
            AddParameter(command, "@Error", (object?)error ?? DBNull.Value);
        }
        else
        {
            command.CommandText = $"""
                INSERT INTO [{log.TableName}]
                    ([{log.BatchId}], [{log.ScriptType}], [{log.Name}], [{log.Checksum}], [{log.Status}], [{log.DurationMs}], [{log.Message}], [{log.AppliedAt}])
                VALUES
                    (@BatchId, @ScriptType, @Name, @Checksum, @Status, @DurationMs, @Message, @AppliedAt);
                """;
            AddParameter(command, "@Message", error ?? reason ?? string.Empty);
        }
        AddParameter(command, "@BatchId", batchId);
        AddParameter(command, "@ScriptType", scriptType);
        AddParameter(command, "@Name", name);
        AddParameter(command, "@Checksum", checksum);
        AddParameter(command, "@Status", status);
        AddParameter(command, "@DurationMs", durationMs);
        object appliedAt = log.AppliedAtAsIsoString
            ? DateTime.UtcNow.ToString("O")
            : DateTime.UtcNow;
        AddParameter(command, "@AppliedAt", appliedAt);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<Dictionary<string, string>> LoadAppliedOnceAsync(
        DbConnection connection, MigrationOptions options, CancellationToken cancellationToken)
    {
        var log = options.LogTable;
        var types = options.ScriptTypes;
        var applied = new Dictionary<string, string>(types.OnceApplied is null ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        if (types.OnceApplied is not null)
        {
            command.CommandText = $"""
                SELECT [{log.Name}], [{log.Checksum}]
                FROM [{log.TableName}]
                WHERE [{log.ScriptType}] = @ScriptType;
                """;
            AddParameter(command, "@ScriptType", types.OnceApplied);
        }
        else
        {
            command.CommandText = $"""
                SELECT [{log.Name}], [{log.Checksum}]
                FROM [{log.TableName}]
                WHERE [{log.ScriptType}] = @ScriptType AND [{log.Status}] = @Status;
                """;
            AddParameter(command, "@ScriptType", types.Once);
            AddParameter(command, "@Status", options.Statuses.Applied);
        }
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            applied[reader.GetString(0)] = reader.GetString(1);
        return applied;
    }

    private static async Task<bool> TableExistsAsync(
        DbConnection connection, string tableName, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = IsSqlite(connection)
            ? "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @Name;"
            : "SELECT CASE WHEN OBJECT_ID(@Name, N'U') IS NULL THEN 0 ELSE 1 END;";
        AddParameter(command, "@Name", IsSqlite(connection) ? tableName : $"[dbo].[{tableName}]");

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }

    /// <summary>git ref 允许的字符集：commit sha、tag、分支名（含 feature/x-1.2 这类）。</summary>
    private static readonly Regex GitRefPattern = new(
        @"^[A-Za-z0-9][A-Za-z0-9._/-]{0,119}$",
        RegexOptions.Compiled);

    // 取各项目原正则的并集：schema 前缀可选、COLUMN 关键字可选。
    private static readonly Regex AddColumnStatement = new(
        @"(?im)^[ \t]*ALTER\s+TABLE\s+(?:\[[^\]]+\]\.)?\[([^\]]+)\]\s+ADD\s+(?:COLUMN\s+)?\[([^\]]+)\][^;]*;",
        RegexOptions.Compiled);

    /// <summary>
    /// 一次性补列脚本的兼容处理：基表脚本已经是当前结构的完整快照，
    /// 全新库执行 once 脚本时这些列已存在，ADD 会报错。
    /// 这里只跳过已存在的列，脚本中的回填 UPDATE 与 CREATE INDEX 仍然执行。
    /// </summary>
    private static async Task<string> SkipExistingAddColumnAsync(
        DbConnection connection,
        string sql,
        DbTransaction transaction,
        CancellationToken cancellationToken)
    {
        var matches = AddColumnStatement.Matches(sql);
        if (matches.Count == 0) return sql;

        var result = new StringBuilder();
        var position = 0;
        foreach (Match match in matches)
        {
            result.Append(sql, position, match.Index - position);
            var table = match.Groups[1].Value;
            var column = match.Groups[2].Value;
            if (await ColumnExistsAsync(connection, table, column, transaction, cancellationToken))
                result.Append("-- [migrate] skipped existing column [").Append(column).Append("];");
            else
                result.Append(match.Value);
            position = match.Index + match.Length;
        }
        result.Append(sql, position, sql.Length - position);
        return result.ToString();
    }

    private static async Task<bool> ColumnExistsAsync(
        DbConnection connection,
        string table,
        string column,
        DbTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = IsSqlite(connection)
            ? "SELECT COUNT(*) FROM pragma_table_info(@Table) WHERE [name] = @Column;"
            : """
              SELECT COUNT(*) FROM sys.columns
              WHERE [object_id] = OBJECT_ID(@Table, N'U') AND [name] = @Column;
              """;
        AddParameter(command, "@Table", IsSqlite(connection) ? table : $"[dbo].[{table}]");
        AddParameter(command, "@Column", column);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }

    private static bool IsSqlite(DbConnection connection)
        => connection.GetType().FullName!.Contains("Sqlite", StringComparison.OrdinalIgnoreCase);

    private static List<string> OrderedSql(string directory)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.GetFiles(directory, "*.sql"))
        {
            var fileName = Path.GetFileName(path)
                ?? throw new InvalidOperationException($"Could not determine SQL file name for '{path}'.");
            files.Add(fileName, path);
        }
        var ordered = new List<string>();
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var orderFile = Path.Combine(directory, "_Order.txt");

        if (File.Exists(orderFile))
        {
            foreach (var rawLine in File.ReadAllLines(orderFile))
            {
                var fileName = rawLine.Trim();
                if (fileName.Length == 0 || fileName.StartsWith('#'))
                    continue;
                if (files.TryGetValue(fileName, out var path) && listed.Add(fileName))
                    ordered.Add(path);
                else if (!files.ContainsKey(fileName))
                    Console.Error.WriteLine($"[migrate] {Path.GetFileName(directory)}/_Order.txt references missing file '{fileName}'.");
            }
        }
        else
        {
            Console.Error.WriteLine($"[migrate] {Path.GetFileName(directory)}/_Order.txt missing; using file name order.");
        }

        foreach (var fileName in files.Keys.Where(name => !listed.Contains(name)).OrderBy(name => name, StringComparer.Ordinal))
        {
            Console.Error.WriteLine($"[migrate] {fileName} is not listed in {Path.GetFileName(directory)}/_Order.txt; appending it.");
            ordered.Add(files[fileName]);
        }

        return ordered;
    }

    private static string Checksum(string path)
        => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
