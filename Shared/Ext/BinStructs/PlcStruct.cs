using ZC.BinaryStruct;
using ZC.BinaryStruct1;
using ZC.MemoryToolkit;
using ZC.Mvvm;
using HslCommunication;
using HslCommunication.Profinet.Omron;

namespace AppZC.Ext.BinStructs;

/// <summary>
/// PLC 数据点位定义 — 欧姆龙 FINS 协议。
/// D1000: 状态控制字 (ushort)
///   0 = 等待扫码
///   1 = 扫码OK（上位机写入）
///   2 = 产品结果OK（PLC 写入）
///   3 = 产品结果NG（PLC 写入）
/// D1002-D1003: 压力值1 (float, 4 bytes)
/// D1004-D1005: 压力值2 (float)
/// D1006-D1007: 压力值3 (float)
/// D1008-D1009: 压力值4 (float)
/// </summary>
[ObservableObject]
[AddToIOC(Lifetime = LifetimeType.Singleton)]
[BinaryStruct(Length = 33, LengthUnit = 2,
	DefaultWriter = nameof(ReadWriteConnection), DefaultReader = nameof(ReadWriteConnection))]

[BinaryPointGroup(Name = "Main", Start = 1000, End = 1033, Points = ["*"], SrcAddress = "D1000")]
public partial class PlcStruct
{
	public IBinaryReadWriteConnection ReadWriteConnection = null!;

	// ── 状态控制 ──

	/// <summary>D1000: 0=等待扫码 1=扫码OK 2=产品OK 3=产品NG</summary>
	[BinaryPoint(Offset = 1000, SrcAddress = "D1000", ByteLength = 2, Description = "0-等待扫码 1-扫码OK 2-产品OK 3-产品NG")]
	public partial short 状态控制 { get; set; }

	// ── 压力值 ──

	/// <summary>D1002-D1003: 压力值1 (float)</summary>
	[BinaryPoint(Offset = 1002, SrcAddress = "D1002", ByteLength = 4, Description = "压力值1")]
	public partial float 压力值1 { get; set; }

	/// <summary>D1004-D1005: 压力值2 (float)</summary>
	[BinaryPoint(Offset = 1004, SrcAddress = "D1004", ByteLength = 4, Description = "压力值2")]
	public partial float 压力值2 { get; set; }

	/// <summary>D1006-D1007: 压力值3 (float)</summary>
	[BinaryPoint(Offset = 1006, SrcAddress = "D1006", ByteLength = 4, Description = "压力值3")]
	public partial float 压力值3 { get; set; }

	/// <summary>D1008-D1009: 压力值4 (float)</summary>
	[BinaryPoint(Offset = 1008, SrcAddress = "D1008", ByteLength = 4, Description = "压力值4")]
	public partial float 压力值4 { get; set; }
	
	/// <summary>D1010: 拉力值1结果（1=OK）</summary>
	[BinaryPoint(Offset = 1010, SrcAddress = "D1010", ByteLength = 2, Description = "拉力值结果1")]
	public partial short 压力值OK1 { get; set; }

	/// <summary>D1012: 拉力值2结果（1=OK）</summary>
	[BinaryPoint(Offset = 1012, SrcAddress = "D1012", ByteLength = 2, Description = "拉力值结果2")]
	public partial short 压力值OK2 { get; set; }

	/// <summary>D1014: 拉力值3结果（1=OK）</summary>
	[BinaryPoint(Offset = 1014, SrcAddress = "D1014", ByteLength = 2, Description = "拉力值结果3")]
	public partial short 压力值OK3 { get; set; }

	/// <summary>D1016: 拉力值4结果（1=OK）</summary>
	[BinaryPoint(Offset = 1016, SrcAddress = "D1016", ByteLength = 2, Description = "拉力值结果4")]
	public partial short 压力值OK4 { get; set; }

	/// <summary>D1018-D1019: 拉力最大值5</summary>
	[BinaryPoint(Offset = 1018, SrcAddress = "D1018", ByteLength = 4, Description = "拉力最大值5")]
	public partial float 压力值5 { get; set; }

	/// <summary>D1020-D1021: 拉力最大值6</summary>
	[BinaryPoint(Offset = 1020, SrcAddress = "D1020", ByteLength = 4, Description = "拉力最大值6")]
	public partial float 压力值6 { get; set; }

	/// <summary>D1022: 拉力值5结果（1=OK）</summary>
	[BinaryPoint(Offset = 1022, SrcAddress = "D1022", ByteLength = 2, Description = "拉力值结果5")]
	public partial short 压力值OK5 { get; set; }

	/// <summary>D1024: 拉力值6结果（1=OK）</summary>
	[BinaryPoint(Offset = 1024, SrcAddress = "D1024", ByteLength = 2, Description = "拉力值结果6")]
	public partial short 压力值OK6 { get; set; }

	/// <summary>D1026-D1027: 拉力最大值7</summary>
	[BinaryPoint(Offset = 1026, SrcAddress = "D1026", ByteLength = 4, Description = "拉力最大值7")]
	public partial float 压力值7 { get; set; }

	/// <summary>D1028-D1029: 拉力最大值8</summary>
	[BinaryPoint(Offset = 1028, SrcAddress = "D1028", ByteLength = 4, Description = "拉力最大值8")]
	public partial float 压力值8 { get; set; }

	/// <summary>D1030: 拉力值7结果（1=OK）</summary>
	[BinaryPoint(Offset = 1030, SrcAddress = "D1030", ByteLength = 2, Description = "拉力值结果7")]
	public partial short 压力值OK7 { get; set; }

	/// <summary>D1032: 拉力值8结果（1=OK）</summary>
	[BinaryPoint(Offset = 1032, SrcAddress = "D1032", ByteLength = 2, Description = "拉力值结果8")]
	public partial short 压力值OK8 { get; set; }

	// ── HSL 读取方法 ──

	/// <summary>通过 HSL 读取单个点位并反序列化到对应属性</summary>
	public ZC.Result<bool> ReadPointWithHsl(OmronFinsNet plcClient, string pointName)
	{
		if (plcClient == null) return ZC.Result.Err<bool>("plcClient 为空");
		if (string.IsNullOrWhiteSpace(pointName)) return ZC.Result.Err<bool>("pointName 为空");

		if (!StructInfo.Members.TryGetValue(pointName.AsMemory(), out var member) ||
		    member is not IBinaryPointInfo pointInfo)
			return ZC.Result.Err<bool>($"未找到点位: {pointName}");

		if (string.IsNullOrWhiteSpace(pointInfo.SrcAddress))
			return ZC.Result.Err<bool>($"点位未配置 SrcAddress: {pointName}");

		var byteLength = pointInfo.ByteLength > 0 ? pointInfo.ByteLength : 2;
		var wordCount = (ushort)((byteLength + 1) / 2);

		var hslResult = plcClient.Read(pointInfo.SrcAddress, wordCount);
		if (!hslResult.IsSuccess || hslResult.Content == null)
			return ZC.Result.Err<bool>($"读取失败: {hslResult.Message}");

		var dr = DeserializePoint(pointInfo.Id, hslResult.Content, pointInfo.ByteFormat);
		return dr.IsError()
			? ZC.Result.Err<bool>($"解析失败: {dr.Message}")
			: new ZC.Result<bool> { Value = true };
	}

	/// <summary>通过 HSL 读取整个点位组（逐个点位读取，保证字节序正确）</summary>
	public ZC.Result<bool> ReadPointGroupWithHsl(OmronFinsNet plcClient, string groupName)
	{
		if (plcClient == null) return ZC.Result.Err<bool>("plcClient 为空");
		if (string.IsNullOrWhiteSpace(groupName)) return ZC.Result.Err<bool>("groupName 为空");

		if (!StructInfo.Members.TryGetValue(groupName.AsMemory(), out var member) ||
		    member is not IBinaryPointGroupInfo groupInfo)
			return ZC.Result.Err<bool>($"未找到点位组: {groupName}");

		// 遍历组内所有点位，逐点用 ReadPointWithHsl 读取（字节序由 HSL 处理）
		foreach (var kv in StructInfo.Members)
		{
			if (kv.Value is not IBinaryPointInfo pointInfo) continue;
			if (pointInfo.Offset < groupInfo.Start || pointInfo.Offset >= groupInfo.End)
				continue;

			var pointResult = ReadPointWithHsl(plcClient, kv.Key.ToString());
			if (pointResult.IsError())
				return pointResult;
		}

		return new ZC.Result<bool> { Value = true };
	}
}
