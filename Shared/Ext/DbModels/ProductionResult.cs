using SqlSugar;

namespace AppZC.Models.DB;

/// <summary>
/// 生产结果记录 — 每个产品检测完成后存一条。
/// </summary>
[SugarTable("production_results")]
public class ProductionResult
{
	[SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
	public int Id { get; set; }

	/// <summary>产品条码</summary>
	[SugarColumn(Length = 100)]
	public string SN { get; set; } = string.Empty;

	/// <summary>派工单号</summary>
	[SugarColumn(Length = 30)]
	public string DispatchNo { get; set; } = string.Empty;

	/// <summary>物料号</summary>
	[SugarColumn(Length = 20)]
	public string MaterialNo { get; set; } = string.Empty;

	/// <summary>设备编号</summary>
	[SugarColumn(Length = 30)]
	public string EquipmentCode { get; set; } = string.Empty;

	/// <summary>操作员工号</summary>
	[SugarColumn(Length = 10)]
	public string OperatorNo { get; set; } = string.Empty;

	/// <summary>工站代码</summary>
	[SugarColumn(Length = 15)]
	public string StationCode { get; set; } = string.Empty;

	/// <summary>检测结果 OK/NG</summary>
	[SugarColumn(Length = 10)]
	public string CheckResult { get; set; } = string.Empty;

	/// <summary>本条记录包含的拉力通道数（料号1=4，料号2=8）</summary>
	public int TensionCount { get; set; } = 4;

	/// <summary>压力值1</summary>
	public float Pressure1 { get; set; }

	/// <summary>压力值2</summary>
	public float Pressure2 { get; set; }

	/// <summary>压力值3</summary>
	public float Pressure3 { get; set; }

	/// <summary>压力值4</summary>
	public float Pressure4 { get; set; }

	/// <summary>压力值5（料号2）</summary>
	public float Pressure5 { get; set; }

	/// <summary>压力值6（料号2）</summary>
	public float Pressure6 { get; set; }

	/// <summary>压力值7（料号2）</summary>
	public float Pressure7 { get; set; }

	/// <summary>压力值8（料号2）</summary>
	public float Pressure8 { get; set; }

	/// <summary>报工是否成功</summary>
	public bool ReportedToMes { get; set; }

	/// <summary>检测时间</summary>
	public DateTime CreatedAt { get; set; } = DateTime.Now;
}
