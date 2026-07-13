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
[BinaryStruct(Length = 10, LengthUnit = 2,
	DefaultWriter = nameof(ReadWriteConnection), DefaultReader = nameof(ReadWriteConnection))]

[BinaryPointGroup(Name = "Main", Start = 1000, End = 1020, Points = ["*"], SrcAddress = "D1000")]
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
	
	/// <summary>D1002-D1003: 压力值1 (float)</summary>
	[BinaryPoint(Offset = 1010, SrcAddress = "D1010", ByteLength = 2, Description = "压力值OK1")]
	public partial float 压力值OK1 { get; set; }

	/// <summary>D1004-D1005: 压力值2 (float)</summary>
	[BinaryPoint(Offset = 1011, SrcAddress = "D1012", ByteLength = 2, Description = "压力值OK2")]
	public partial float 压力值OK2 { get; set; }

	/// <summary>D1006-D1007: 压力值3 (float)</summary>
	[BinaryPoint(Offset = 1012, SrcAddress = "D1014", ByteLength = 2, Description = "压力值OK3")]
	public partial float 压力值OK3 { get; set; }

	/// <summary>D1008-D1009: 压力值4 (float)</summary>
	[BinaryPoint(Offset = 1013, SrcAddress = "D1016", ByteLength = 2, Description = "压力值OK4")]
	public partial float 压力值OK4 { get; set; }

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

	/// <summary>通过 HSL 读取整个点位组并反序列化</summary>
	public ZC.Result<bool> ReadPointGroupWithHsl(OmronFinsNet plcClient, string groupName)
	{
		if (plcClient == null) return ZC.Result.Err<bool>("plcClient 为空");
		if (string.IsNullOrWhiteSpace(groupName)) return ZC.Result.Err<bool>("groupName 为空");

		if (!StructInfo.Members.TryGetValue(groupName.AsMemory(), out var member) ||
		    member is not IBinaryPointGroupInfo groupInfo)
			return ZC.Result.Err<bool>($"未找到点位组: {groupName}");

		if (string.IsNullOrWhiteSpace(groupInfo.SrcAddress))
			return ZC.Result.Err<bool>($"点位组未配置 SrcAddress: {groupName}");

		var byteLength = groupInfo.ByteLength;
		if (byteLength <= 0)
			return ZC.Result.Err<bool>($"点位组 ByteLength 非法: {byteLength}");

		var wordCount = (ushort)((byteLength + 1) / 2);
		var hslResult = plcClient.Read(groupInfo.SrcAddress, wordCount);
		if (!hslResult.IsSuccess || hslResult.Content == null)
			return ZC.Result.Err<bool>($"读取失败: {hslResult.Message}");

		var dr = DeserializePointGroup(groupInfo.Id, hslResult.Content, groupInfo.ByteFormat);
		return dr.IsError()
			? ZC.Result.Err<bool>($"解析失败: {dr.Message}")
			: new ZC.Result<bool> { Value = true };
	}
}
