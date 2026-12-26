using System.Data.Common;
using SharedKit.Data;

namespace Sso.Api.Data;

/// <summary>
/// 薄包装：真正的迁移逻辑在公共组件库 <c>SharedKit.Data.MigrationRunner</c>（SHAREDKIT-2）。
/// 通过 <see cref="MigrationOptions"/> 保留 SSO 原有的写库形态，调用点与 Program.Startup 无需改动：
/// 日志表 <c>__MigrationLogs</c>（列 BatchId / ScriptType / ScriptName / Checksum / Status / ElapsedMs / Reason / Error / ExecutedAtUtc），
/// ScriptType 词表 Tables / Seeds / Once / OnceApplied，32 位 GUID 批次号，时间列为 ISO-8601 字符串。
/// </summary>
public static class MigrationRunner
{
    private static readonly MigrationOptions Options = new()
    {
        BatchId = MigrationBatchIdMode.Guid,
        ScriptTypes = new MigrationScriptTypes
        {
            Table = "Tables",
            Seed = "Seeds",
            Once = "Once",
            OnceApplied = "OnceApplied"
        },
        LogTable = new MigrationLogTable
        {
            TableName = "__MigrationLogs",
            BatchId = "BatchId",
            ScriptType = "ScriptType",
            Name = "ScriptName",
            Checksum = "Checksum",
            Status = "Status",
            DurationMs = "ElapsedMs",
            AppliedAt = "ExecutedAtUtc",
            AppliedAtAsIsoString = true,
            Reason = "Reason",
            Error = "Error"
        }
    };

    public static Task ApplyAsync(
        DbConnection connection,
        string migrationsRoot,
        CancellationToken cancellationToken = default)
        => SharedKit.Data.MigrationRunner.ApplyAsync(connection, migrationsRoot, Options, cancellationToken);
}
