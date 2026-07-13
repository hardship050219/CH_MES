namespace AppZC.Models.DB;

/// <summary>
/// 标记一个实体类参与自动分表维护。
/// DatabaseService 启动时会扫描所有标记此属性的类型，
/// 自动执行建当月/下月表 + 清理过期表的维护。
///
/// 实体类需同时配置 SqlSugar 的分表特性：
///   [SplitTable(SplitType.Month)]
///   [SugarTable("xxx_{year}{month:00}")]
///
/// 可选参数：
///   MaxRetentionMonths — 保留最近 N 个完整月，默认 3（即保留当月 + 前3月共4个月）
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class AutoSplitTableAttribute : Attribute
{
	/// <summary>保留最近 N 个完整月的数据（不含当月），默认 3</summary>
	public int MaxRetentionMonths { get; init; } = 3;
}
