using SqlSugar;
using ZC.Mvvm;

namespace AppZC.Services;

/// <summary>
/// PLC 生产记录仓储 —— 继承按月分表通用基类。
/// 自定义了按 CreatedAt 筛选 + 倒序排列的跨月查询。
/// </summary>
[AddToIOC(Lifetime = LifetimeType.Singleton)]
public class PlcRecordRepository : SplitTableRepository<Models.DB.PlcRecord>
{
	public PlcRecordRepository(DatabaseService databaseService) : base(databaseService) { }

	/// <summary>
	/// 跨月查询，附加 CreatedAt 时间范围过滤 + 倒序排列。
	/// </summary>
	public new List<Models.DB.PlcRecord> QueryByDateRange(DateTime start, DateTime end, int pageIndex = 1, int pageSize = 100)
	{
		return _db.Queryable<Models.DB.PlcRecord>()
			.SplitTable(start, end)
			.Where(r => r.CreatedAt >= start && r.CreatedAt <= end)
			.OrderByDescending(r => r.CreatedAt)
			.ToPageList(pageIndex, pageSize);
	}

	/// <summary>
	/// 获取指定日期范围内的记录总数（附加时间过滤）。
	/// </summary>
	public new int CountByDateRange(DateTime start, DateTime end)
	{
		return _db.Queryable<Models.DB.PlcRecord>()
			.SplitTable(start, end)
			.Where(r => r.CreatedAt >= start && r.CreatedAt <= end)
			.Count();
	}
}
