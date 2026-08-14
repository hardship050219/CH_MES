using System.IO;
using System.Reflection;
using NLog;
using SqlSugar;
using ZC.DB;
using ZC.Mvvm;

namespace AppZC.Services;

/// <summary>
/// 统一管理 SqlSugarClient 生命周期，作为 Singleton 注册到 IoC。
/// 所有需要数据库访问的 VM 应通过此服务获取共享的 Client 实例。
/// 连接保持打开（IsAutoCloseConnection=false），以便 PRAGMA 设置持久生效。
/// </summary>
[AddToIOC(Lifetime = LifetimeType.Singleton)]
public class DatabaseService : IDisposable
{
	private static readonly Logger Logger = LogManager.GetLogger("Startup");

	private System.Threading.Timer? _midnightTimer;
	private bool _disposed;

	public SqlSugarClient Client { get; }

	public DatabaseService(AppConfig config)
	{
		var dbType = (DbType)config.Database.DbType;
		var connStr = NormalizeSqliteConnectionStringIfNeeded(dbType, config.Database.ConnectionString);

		// 强制 IsAutoCloseConnection=false：保活连接让 PRAGMA 设置不丢失，
		// 同时避免高频 open/close 的连接开销
		Client = new SqlSugarClient(new ConnectionConfig
		{
			ConnectionString = connStr,
			DbType = dbType,
			IsAutoCloseConnection = false,
		});

		ApplySqlitePragmas(dbType);
	}

	/// <summary>
	/// SQLite 高性能 PRAGMA 调优（通过 Ado.ExecuteCommand 执行）。
	/// journal_mode=WAL 是文件级持久化；其余是连接级，依赖 IsAutoCloseConnection=false 保持。
	/// </summary>
	private void ApplySqlitePragmas(DbType dbType)
	{
		if (dbType != DbType.Sqlite) return;

		try
		{
			Client.Ado.ExecuteCommand("PRAGMA journal_mode=WAL;");
			Client.Ado.ExecuteCommand("PRAGMA synchronous=NORMAL;");
			Client.Ado.ExecuteCommand("PRAGMA cache_size=-8000;");
			Client.Ado.ExecuteCommand("PRAGMA temp_store=MEMORY;");
			Client.Ado.ExecuteCommand("PRAGMA busy_timeout=5000;");

			Logger.Info("SQLite 高性能模式已启用 (WAL + synchronous=NORMAL + cache_size=8MB)");
		}
		catch (Exception ex)
		{
			Logger.Warn(ex, "SQLite PRAGMA 调优失败，将使用默认设置");
		}
	}

	/// <summary>
	/// 初始化数据库：创建库文件 + users 表 + 分表维护 + 启动午夜定时器。
	/// </summary>
	public void InitializeDatabase()
	{
		try
		{
			Client.DbMaintenance.CreateDatabase();

			// users 表 —— 普通表，仅当不存在时创建
			if (!Client.DbMaintenance.IsAnyTable("users", false))
				Client.CodeFirst.InitTables<AppZC.Models.DB.User>();

			// dispatch_orders 表
			if (!Client.DbMaintenance.IsAnyTable("dispatch_orders", false))
				Client.CodeFirst.InitTables<AppZC.Models.DB.DispatchOrder>();

			// production_results 表同时执行结构同步，为现有数据库补齐新增检测列。
			Client.CodeFirst.InitTables<AppZC.Models.DB.ProductionResult>();
			Client.Ado.ExecuteCommand(
				"UPDATE production_results SET TensionCount = 4 WHERE TensionCount IS NULL OR TensionCount = 0");

			// 分表维护：创建当月 + 下月，删除超过 4 个月的旧表
			RunSplitTableMaintenance();

			// 启动午夜定时器
			ScheduleMidnightMaintenance();
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "数据库初始化失败");
			LogManager.Flush();
			throw;
		}
	}

	// ═══════════════════════════════════════════
	//  分表维护（反射驱动，适配所有 [AutoSplitTable] 实体）
	// ═══════════════════════════════════════════

	/// <summary>
	/// 扫描所有标记了 [AutoSplitTable] 的实体类，依次执行分表维护。
	/// </summary>
	public void RunSplitTableMaintenance()
	{
		try
		{
			var entityTypes = GetAutoSplitTableTypes();
			if (entityTypes.Count == 0)
			{
				Logger.Warn("未找到任何 [AutoSplitTable] 实体，跳过分表维护");
				return;
			}

			foreach (var entityType in entityTypes)
				RunMaintenanceForType(entityType);
		}
		catch (Exception ex)
		{
			Logger.Warn(ex, "分表维护执行失败");
		}
	}

	/// <summary>
	/// 从当前程序集收集所有标记了 [AutoSplitTable] 的类型。
	/// </summary>
	private static List<Type> GetAutoSplitTableTypes()
	{
		return typeof(Models.DB.AutoSplitTableAttribute).Assembly
			.GetTypes()
			.Where(t => t.GetCustomAttribute<Models.DB.AutoSplitTableAttribute>() != null)
			.ToList();
	}

	/// <summary>
	/// 对单个实体类型执行：建当月表 → 读列信息 → 建下月表 → 删过期表。
	/// </summary>
	private void RunMaintenanceForType(Type entityType)
	{
		var autoAttr = entityType.GetCustomAttribute<Models.DB.AutoSplitTableAttribute>()!;
		var sugarAttr = entityType.GetCustomAttribute<SugarTable>();
		var tableTemplate = sugarAttr?.TableName ?? entityType.Name.ToLower();

		// 从表名模板提取前缀：plc_records_{year}{month:00} → plc_records_
		var braceIdx = tableTemplate.IndexOf('{');
		var prefix = braceIdx >= 0 ? tableTemplate[..braceIdx] : tableTemplate + "_";

		var now = DateTime.Now;

		// 1. 反射调用 CodeFirst.SplitTables().InitTables<T>() 建当月表
		var splitTables = Client.CodeFirst.SplitTables();
		var initMethod = splitTables.GetType().GetMethod("InitTables", Type.EmptyTypes)!
			.MakeGenericMethod(entityType);
		initMethod.Invoke(splitTables, null);

		var templateTableName = $"{prefix}{now.Year}{now.Month:00}01";

		// 2. 读列信息作为建表模板
		var columns = Client.DbMaintenance.GetColumnInfosByTableName(templateTableName);

		// 3. 建下月表
		var nextMonth = now.AddMonths(1);
		var nextTableName = $"{prefix}{nextMonth.Year}{nextMonth.Month:00}01";
		if (!Client.DbMaintenance.IsAnyTable(nextTableName, false))
		{
			Client.DbMaintenance.CreateTable(nextTableName, columns);
			Logger.Info("已创建分表: {0}", nextTableName);
		}

		// 4. 删过期表
		var cutoff = new DateTime(now.Year, now.Month, 1).AddMonths(-autoAttr.MaxRetentionMonths);
		DropOldTables(prefix, cutoff);
	}

	/// <summary>
	/// 删除指定前缀下、cutOff 之前的所有分表。
	/// </summary>
	private void DropOldTables(string prefix, DateTime cutoff)
	{
		var tables = Client.DbMaintenance.GetTableInfoList();

		foreach (var table in tables)
		{
			var name = table.Name;
			if (!name.StartsWith(prefix))
				continue;

			var suffix = name[prefix.Length..];
			if (suffix.Length != 8)
				continue;

			if (!int.TryParse(suffix[..4], out var year) ||
			    !int.TryParse(suffix[4..6], out var month))
				continue;

			if (year < 2000 || year > 2100 || month < 1 || month > 12)
				continue;

			var tableDate = new DateTime(year, month, 1);
			if (tableDate < cutoff)
			{
				Client.DbMaintenance.DropTable(name);
				Logger.Info("已删除过期分表: {0} (数据月份 {1})", name, suffix);
			}
		}
	}

	// ═══════════════════════════════════════════
	//  午夜定时器
	// ═══════════════════════════════════════════

	/// <summary>
	/// 启动午夜定时器，每天 00:00 执行分表维护。
	/// </summary>
	private void ScheduleMidnightMaintenance()
	{
		var now = DateTime.Now;
		var midnight = now.Date.AddDays(1);
		var dueTime = midnight - now;

		// System.Threading.Timer 改用 Timeout.Infinite 而非 Timeout.InfiniteTimeSpan
		_midnightTimer = new System.Threading.Timer(_ =>
		{
			RunSplitTableMaintenance();
			// 重新调度到下一个午夜
			ScheduleMidnightMaintenance();
		}, null, dueTime, Timeout.InfiniteTimeSpan);
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;

		_midnightTimer?.Dispose();
		_midnightTimer = null;
	}

	/// <summary>
	/// 将 SQLite 连接串中的相对路径转为绝对路径，并确保目录存在。
	/// </summary>
	public static string NormalizeSqliteConnectionStringIfNeeded(DbType dbType, string connectionString)
	{
		if (dbType != DbType.Sqlite)
			return connectionString;

		const string key = "Data Source=";
		var idx = connectionString.IndexOf(key, StringComparison.OrdinalIgnoreCase);
		if (idx < 0)
			return connectionString;

		var valueStart = idx + key.Length;
		var value = connectionString[valueStart..].Trim();
		if (value.StartsWith('"') && value.EndsWith('"') && value.Length >= 2)
			value = value[1..^1];

		if (string.IsNullOrWhiteSpace(value) || value.Contains(';'))
			return connectionString;

		if (!Path.IsPathRooted(value))
		{
			var absPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, value));
			var dir = Path.GetDirectoryName(absPath);
			if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
				Directory.CreateDirectory(dir);

			return connectionString[..valueStart] + absPath;
		}

		{
			var dir = Path.GetDirectoryName(value);
			if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
				Directory.CreateDirectory(dir);
			return connectionString;
		}
	}
}
