using SqlSugar;

namespace AppZC.Models.DB;

/// <summary>
/// MES 下发的派工单记录。
/// </summary>
[SugarTable("dispatch_orders")]
public class DispatchOrder
{
	[SugarColumn(IsPrimaryKey = true)]
	public string DispatchNo { get; set; } = string.Empty;

	/// <summary>订单号</summary>
	[SugarColumn(Length = 12)]
	public string OrderNo { get; set; } = string.Empty;

	/// <summary>物料号</summary>
	[SugarColumn(Length = 20)]
	public string MaterialNo { get; set; } = string.Empty;

	/// <summary>工序编码</summary>
	[SugarColumn(Length = 20)]
	public string ProcessCode { get; set; } = string.Empty;

	/// <summary>设备编号</summary>
	[SugarColumn(Length = 30)]
	public string EquipmentCode { get; set; } = string.Empty;

	/// <summary>操作员工号</summary>
	[SugarColumn(Length = 10)]
	public string OperatorNo { get; set; } = string.Empty;

	/// <summary>班组 D/N</summary>
	[SugarColumn(Length = 1)]
	public string WorkingTime { get; set; } = string.Empty;

	/// <summary>原始派工数量</summary>
	public int DispatchQuantity { get; set; }

	/// <summary>剩余未完成数量</summary>
	public int RemainingQuantity { get; set; }

	/// <summary>事务流水号</summary>
	[SugarColumn(Length = 20)]
	public string TransNo { get; set; } = string.Empty;

	/// <summary>报文 checksum</summary>
	[SugarColumn(Length = 32)]
	public string Checksum { get; set; } = string.Empty;

	/// <summary>派工时间</summary>
	[SugarColumn(Length = 19)]
	public string DispatchTime { get; set; } = string.Empty;

	/// <summary>接收时间</summary>
	public DateTime ReceivedAt { get; set; } = DateTime.Now;

	/// <summary>完成时间（数量减到0时）</summary>
	[SugarColumn(IsNullable = true)]
	public DateTime? FinishedAt { get; set; }

	/// <summary>清线时间</summary>
	[SugarColumn(IsNullable = true)]
	public DateTime? ClearedAt { get; set; }

	/// <summary>状态: 0-生产中 1-已完成 2-已清线</summary>
	public int Status { get; set; }
}
