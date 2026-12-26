using System.Data.Common;

namespace SharedKit.Data;

/// <summary>
/// 迁移日志 ScriptType 词表。常量值与各业务项目原枚举（MigrationScriptType.ToString()）逐字一致，
/// 保证切换引用后 __MigrationLogs 写入的字符串不变、后台发布页等读取方无需改动。
/// </summary>
public static class MigrationScriptType
{
    public const string Init = "Init";
    public const string Seed = "Seed";
    public const string Once = "Once";
    public const string Schema = "Schema";
    public const string Legacy = "Legacy";
}

/// <summary>迁移日志 Status 词表，取值同样与各项目原枚举逐字一致。</summary>
public static class MigrationStatus
{
    public const string Applied = "Applied";
    public const string Failed = "Failed";
    public const string Legacy = "Legacy";
}

/// <summary>批次号生成模式。</summary>
public enum MigrationBatchIdMode
{
    /// <summary>优先使用部署注入的 git ref，非法/缺失时回退 nogit- 前缀随机串。</summary>
    GitRef = 0,
    /// <summary>始终生成 12 位随机串（ledger 原行为）。</summary>
    Random = 1,
    /// <summary>始终生成 32 位无连字符 GUID（sso 原行为）。</summary>
    Guid = 2,
}

/// <summary>
/// 各宿主项目日志表 ScriptType 词表。默认值对应 agent-pilot / quant-hub / workspace 共同形态。
/// sso 使用 Tables / Seeds / Once / OnceApplied。
/// </summary>
public sealed record MigrationScriptTypes
{
    /// <summary>Tables 目录脚本写入的 ScriptType（默认 Init）。</summary>
    public string Table { get; init; } = MigrationScriptType.Init;

    /// <summary>Seeds 目录脚本写入的 ScriptType（默认 Seed）。</summary>
    public string Seed { get; init; } = MigrationScriptType.Seed;

    /// <summary>once 脚本执行记录写入的 ScriptType（默认 Once）。</summary>
    public string Once { get; init; } = MigrationScriptType.Once;

    /// <summary>SchemaSync 写入的 ScriptType（仅提供 SchemaSync 回调时使用）。</summary>
    public string Schema { get; init; } = MigrationScriptType.Schema;

    /// <summary>旧脚本日志导入写入的 ScriptType（仅提供 LegacyLogTable 时使用）。</summary>
    public string Legacy { get; init; } = MigrationScriptType.Legacy;

    /// <summary>
    /// 可选：设置后表示宿主项目额外用独立 ScriptType 记录「已执行的 once」（sso 为 OnceApplied）：
    /// 每个 once 脚本成功后追加一条 ScriptName=文件名 的记录，启动时按该类型判断是否已执行。
    /// 为空时沿用默认形态（ScriptType=Once + Status=Applied，按 once/文件名 判断）。
    /// </summary>
    public string? OnceApplied { get; init; }
}

/// <summary>日志表 Status 词表（sso 等若使用不同文案可覆盖）。</summary>
public sealed record MigrationStatuses
{
    public string Applied { get; init; } = MigrationStatus.Applied;
    public string Failed { get; init; } = MigrationStatus.Failed;
    public string Legacy { get; init; } = MigrationStatus.Legacy;
}

/// <summary>
/// 迁移日志表的表名与列布局。默认值对应公共库标准布局
/// （BatchId / ScriptType / Name / Checksum / Status / DurationMs / Message / AppliedAt）；
/// sso 等既有表可通过本选项映射到原列名与类型，保证写库内容不破坏现有读取方。
/// </summary>
public sealed record MigrationLogTable
{
    public string TableName { get; init; } = "__MigrationLogs";
    public string BatchId { get; init; } = "BatchId";
    public string ScriptType { get; init; } = "ScriptType";
    public string Name { get; init; } = "Name";
    public string Checksum { get; init; } = "Checksum";
    public string Status { get; init; } = "Status";
    public string DurationMs { get; init; } = "DurationMs";
    public string Message { get; init; } = "Message";
    public string AppliedAt { get; init; } = "AppliedAt";

    /// <summary>为 true 时时间列写入 ISO-8601 字符串（对应 NVARCHAR 列，sso 形态）。</summary>
    public bool AppliedAtAsIsoString { get; init; }

    /// <summary>
    /// 可选：原因列名（sso 为 Reason）。设置后数据库使用 Reason/Error 双列布局，原因值写入该列（当前实现写 NULL）。
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// 可选：错误列名（sso 为 Error）。设置后执行失败的错误信息写入该列，成功写 NULL。
    /// </summary>
    public string? Error { get; init; }

    /// <summary>是否使用 Reason/Error 双列布局（sso 形态）。</summary>
    public bool UsesReasonAndErrorColumns => !string.IsNullOrEmpty(Reason) || !string.IsNullOrEmpty(Error);
}

/// <summary>
/// 各宿主项目原有行为差异的开关。默认值对应 agent-pilot / quant-hub / workspace 共同形态。
/// </summary>
public sealed record MigrationOptions
{
    /// <summary>部署时注入的 git ref（configuration["Release:Ref"]）。</summary>
    public string? ReleaseRef { get; init; }

    /// <summary>批次号模式。</summary>
    public MigrationBatchIdMode BatchId { get; init; } = MigrationBatchIdMode.GitRef;

    /// <summary>旧脚本日志表名（如 QdcDataScriptLog / WorkspaceScriptLog）；为空则跳过旧日志导入。</summary>
    public string? LegacyLogTable { get; init; }

    /// <summary>ScriptType 词表（默认公共库标准值；sso 可覆盖）。</summary>
    public MigrationScriptTypes ScriptTypes { get; init; } = new();

    /// <summary>Status 词表（默认公共库标准值）。</summary>
    public MigrationStatuses Statuses { get; init; } = new();

    /// <summary>日志表的表名与列布局（默认公共库标准表）。</summary>
    public MigrationLogTable LogTable { get; init; } = new();

    /// <summary>
    /// schema 对齐回调（各项目自带 SchemaSynchronizer.SynchronizeAsync 的方法组可直接赋值）；
    /// 为空则跳过对齐阶段。writeLog 参数签名：(connection, batchId, scriptType, name, message, ct)。
    /// </summary>
    public Func<
        DbConnection,
        string,
        Func<DbConnection, string, string, string, string, CancellationToken, Task>,
        string,
        CancellationToken,
        Task>? SchemaSync { get; init; }
}
