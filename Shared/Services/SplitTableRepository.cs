using SqlSugar;

namespace AppZC.Services;

/// <summary>
/// 按月分表仓储泛型基类。
/// 继承后自动获得 Insert/Query/Count 等分表操作。
/// T 需标记 [SplitTable(SplitType.Month)] [SugarTable("xxx_{year}{month:00}")]。
///
/// 用法：
///   [AddToIOC]
///   public class AlarmRecordRepository : SplitTableRepository&lt;AlarmRecord&gt;
///   {
///       public AlarmRecordRepository(DatabaseService db) : base(db) { }
///       // 自定义查询写在这里
///   }
/// </summary>
public abstract class SplitTableRepository<T> where T : class, new()
{
	protected readonly SqlSugarClient _db;

	protected SplitTableRepository(DatabaseService databaseService)
	{
		_db = databaseService.Client;
	}

	// ═══════════════════════════════════════════
	//  插入
	// ═══════════════════════════════════════════

	/// <summary>插入一条记录，自动路由到 [SplitField] 对应月份的分表。返回受影响行数。</summary>
	public int Insert(T record)
	{
		return _db.Insertable(record).SplitTable().ExecuteCommand();
	}

	/// <summary>异步插入一条记录。</summary>
	public Task<int> InsertAsync(T record)
	{
		return Task.Run(() => _db.Insertable(record).SplitTable().ExecuteCommand());
	}

	/// <summary>批量插入，自动按月份分散路由。</summary>
	public int InsertBatch(List<T> records)
	{
		if (records.Count == 0) return 0;
		return _db.Insertable(records).SplitTable().ExecuteCommand();
	}

	/// <summary>异步批量插入。</summary>
	public Task<int> InsertBatchAsync(List<T> records)
	{
		if (records.Count == 0) return Task.FromResult(0);
		return Task.Run(() => _db.Insertable(records).SplitTable().ExecuteCommand());
	}

	// ═══════════════════════════════════════════
	//  查询
	// ═══════════════════════════════════════════

	/// <summary>
	/// 跨月查询，SqlSugar 内部自动 UNION ALL。
	/// 仅按分表路由过滤月份；需要进一步筛选/排序请子类重写或调用后 Linq。
	/// </summary>
	public List<T> QueryByDateRange(DateTime start, DateTime end, int pageIndex = 1, int pageSize = 100)
	{
		return _db.Queryable<T>()
			.SplitTable(start, end)
			.ToPageList(pageIndex, pageSize);
	}

	/// <summary>查询指定月份的所有记录。</summary>
	public List<T> QueryByMonth(DateTime month)
	{
		var start = new DateTime(month.Year, month.Month, 1);
		var end = start.AddMonths(1).AddSeconds(-1);
		return QueryByDateRange(start, end, 1, int.MaxValue);
	}

	/// <summary>查询当月所有记录。</summary>
	public List<T> QueryCurrentMonth()
	{
		return QueryByMonth(DateTime.Now);
	}

	/// <summary>获取指定日期范围内的记录总数。</summary>
	public int CountByDateRange(DateTime start, DateTime end)
	{
		return _db.Queryable<T>()
			.SplitTable(start, end)
			.Count();
	}

	// ═══════════════════════════════════════════
	//  WriteAction 工厂（对接 WriteQueue）
	// ═══════════════════════════════════════════

	/// <summary>生成单条写入的 WriteAction，方便通过 WriteQueue 异步批量写。</summary>
	public static WriteAction ToWriteAction(T record)
	{
		return new WriteAction(db => db.Insertable(record).SplitTable().ExecuteCommand());
	}

	/// <summary>生成批量写入的 WriteAction。</summary>
	public static WriteAction ToWriteActionBatch(List<T> records)
	{
		return new WriteAction(db => db.Insertable(records).SplitTable().ExecuteCommand());
	}
}
