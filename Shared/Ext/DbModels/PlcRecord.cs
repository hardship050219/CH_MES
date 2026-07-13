using System.Threading;
using SqlSugar;

namespace AppZC.Models.DB;

/// <summary>
/// PLC 生产记录 —— 按月分表（表名 plc_records_202501）。
/// 使用 SqlSugar SplitTable 机制自动路由。
/// 注意：分表禁止自增列，ID 由应用层生成（时间戳 + 原子计数器）。
/// </summary>
[AutoSplitTable]
[SplitTable(SplitType.Month)]
[SugarTable("plc_records_{year}{month}{day}")]
public class PlcRecord
{
	private static long _idCounter = DateTime.UtcNow.Ticks;

	/// <summary>生成唯一 ID（时间戳基准 + 原子递增，跨分表唯一）</summary>
	public static long NextId() => Interlocked.Increment(ref _idCounter);

	[SugarColumn(IsPrimaryKey = true)]
	public long Id { get; set; } = NextId();

	/// <summary>记录生成时间（用于分表路由）</summary>
	[SplitField]
	[SugarColumn(ColumnName = "created_at")]
	public DateTime CreatedAt { get; set; } = DateTime.Now;

	/// <summary>左/右线</summary>
	[SugarColumn(ColumnName = "side", Length = 10)]
	public string Side { get; set; } = string.Empty;

	/// <summary>产品条码</summary>
	[SugarColumn(ColumnName = "product_code", Length = 128, IsNullable = true)]
	public string? ProductCode { get; set; }

	// ── 生产统计 ──

	/// <summary>生产总量（累计值）</summary>
	[SugarColumn(ColumnName = "total_production")]
	public int TotalProduction { get; set; }

	/// <summary>不良计数 1</summary>
	[SugarColumn(ColumnName = "defect_count_1")]
	public int DefectCount1 { get; set; }

	/// <summary>不良计数 2</summary>
	[SugarColumn(ColumnName = "defect_count_2")]
	public int DefectCount2 { get; set; }

	// ── 各工站判定结果（1=OK, 2=NG）──

	/// <summary>电测左结果</summary>
	[SugarColumn(ColumnName = "electric_left", IsNullable = true)]
	public ushort? ElectricLeft { get; set; }

	/// <summary>电测右结果</summary>
	[SugarColumn(ColumnName = "electric_right", IsNullable = true)]
	public ushort? ElectricRight { get; set; }

	/// <summary>针高低左结果</summary>
	[SugarColumn(ColumnName = "pin_height_left", IsNullable = true)]
	public ushort? PinHeightLeft { get; set; }

	/// <summary>针高低右结果</summary>
	[SugarColumn(ColumnName = "pin_height_right", IsNullable = true)]
	public ushort? PinHeightRight { get; set; }

	/// <summary>位置度 1 左结果</summary>
	[SugarColumn(ColumnName = "position1_left", IsNullable = true)]
	public ushort? Position1Left { get; set; }

	/// <summary>位置度 1 右结果</summary>
	[SugarColumn(ColumnName = "position1_right", IsNullable = true)]
	public ushort? Position1Right { get; set; }

	/// <summary>位置度 2 左结果</summary>
	[SugarColumn(ColumnName = "position2_left", IsNullable = true)]
	public ushort? Position2Left { get; set; }

	/// <summary>位置度 2 右结果</summary>
	[SugarColumn(ColumnName = "position2_right", IsNullable = true)]
	public ushort? Position2Right { get; set; }

	/// <summary>气密左结果</summary>
	[SugarColumn(ColumnName = "airtight_left", IsNullable = true)]
	public ushort? AirtightLeft { get; set; }

	/// <summary>气密右结果</summary>
	[SugarColumn(ColumnName = "airtight_right", IsNullable = true)]
	public ushort? AirtightRight { get; set; }

	/// <summary>中转相机左结果</summary>
	[SugarColumn(ColumnName = "camera_mid_left", IsNullable = true)]
	public ushort? CameraMidLeft { get; set; }

	/// <summary>中转相机右结果</summary>
	[SugarColumn(ColumnName = "camera_mid_right", IsNullable = true)]
	public ushort? CameraMidRight { get; set; }

	/// <summary>转盘相机左结果</summary>
	[SugarColumn(ColumnName = "camera_rotary_left", IsNullable = true)]
	public ushort? CameraRotaryLeft { get; set; }

	/// <summary>转盘相机右结果</summary>
	[SugarColumn(ColumnName = "camera_rotary_right", IsNullable = true)]
	public ushort? CameraRotaryRight { get; set; }

	/// <summary>溢胶反馈</summary>
	[SugarColumn(ColumnName = "overflow_result", IsNullable = true)]
	public ushort? OverflowResult { get; set; }

	/// <summary>移印检测反馈</summary>
	[SugarColumn(ColumnName = "print_result", IsNullable = true)]
	public ushort? PrintResult { get; set; }

	// ── 扫码内容 ──

	/// <summary>左扫码内容</summary>
	[SugarColumn(ColumnName = "scan_left", Length = 128, IsNullable = true)]
	public string? ScanLeft { get; set; }

	/// <summary>右扫码内容</summary>
	[SugarColumn(ColumnName = "scan_right", Length = 128, IsNullable = true)]
	public string? ScanRight { get; set; }

	/// <summary>备注</summary>
	[SugarColumn(ColumnName = "remark", Length = 256, IsNullable = true)]
	public string? Remark { get; set; }
}
