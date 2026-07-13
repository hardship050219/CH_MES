using Newtonsoft.Json;

namespace AppZC.Ext.Models;

// ════════════════════════════════════════════════════════════════
// 1. 任务传输接口（MES → 设备） — 由设备厂商提供
// ════════════════════════════════════════════════════════════════

/// <summary>MES 下发的派工单请求</summary>
public class DispatchOrderRequest
{
	/// <summary>派工单号</summary>
	[JsonProperty("dispatchNo")]
	public string DispatchNo { get; set; } = string.Empty;

	/// <summary>订单号</summary>
	[JsonProperty("orderNo")]
	public string OrderNo { get; set; } = string.Empty;

	/// <summary>物料号/看板号</summary>
	[JsonProperty("materialNo")]
	public string MaterialNo { get; set; } = string.Empty;

	/// <summary>派工数量</summary>
	[JsonProperty("dispatchQuantity")]
	public int DispatchQuantity { get; set; }

	/// <summary>工序编码</summary>
	[JsonProperty("processCode")]
	public string ProcessCode { get; set; } = string.Empty;

	/// <summary>设备编号</summary>
	[JsonProperty("equipmentCode")]
	public string EquipmentCode { get; set; } = string.Empty;

	/// <summary>操作员工号</summary>
	[JsonProperty("operatorNo")]
	public string OperatorNo { get; set; } = string.Empty;

	/// <summary>班组，D（白班），N（夜班）</summary>
	[JsonProperty("workingTime")]
	public string WorkingTime { get; set; } = string.Empty;

	/// <summary>派工时间</summary>
	[JsonProperty("dispatchTime")]
	public string DispatchTime { get; set; } = string.Empty;

	/// <summary>事务流水号</summary>
	[JsonProperty("transNo")]
	public string TransNo { get; set; } = string.Empty;

	/// <summary>报文的 hash 值</summary>
	[JsonProperty("checksum")]
	public string Checksum { get; set; } = string.Empty;
}

/// <summary>设备对派工单的响应</summary>
public class DispatchOrderResponse
{
	[JsonProperty("success")]
	public bool Success { get; set; }

	/// <summary>0-执行成功；非0-执行失败</summary>
	[JsonProperty("code")]
	public int Code { get; set; }

	[JsonProperty("message")]
	public string Message { get; set; } = string.Empty;
}

// ════════════════════════════════════════════════════════════════
// 2. 条码询问接口（设备 → MES）
// ════════════════════════════════════════════════════════════════

/// <summary>设备询问条码是否可开工</summary>
public class SnCheckRequest
{
	/// <summary>过程码/条码/追溯码</summary>
	[JsonProperty("SN")]
	public string SN { get; set; } = string.Empty;

	/// <summary>派工单号</summary>
	[JsonProperty("dispatchNo")]
	public string DispatchNo { get; set; } = string.Empty;

	/// <summary>物料编码</summary>
	[JsonProperty("materialNo")]
	public string MaterialNo { get; set; } = string.Empty;

	/// <summary>设备编号</summary>
	[JsonProperty("equipmentCode")]
	public string EquipmentCode { get; set; } = string.Empty;

	/// <summary>操作员工号</summary>
	[JsonProperty("operatorNo")]
	public string OperatorNo { get; set; } = string.Empty;

	/// <summary>厂商代码，确定后不可更改</summary>
	[JsonProperty("reportVendor")]
	public string ReportVendor { get; set; } = string.Empty;

	/// <summary>线体名称（可选）</summary>
	[JsonProperty("lineName")]
	public string? LineName { get; set; }

	/// <summary>产线名称（可选）</summary>
	[JsonProperty("productionLine")]
	public string? ProductionLine { get; set; }

	/// <summary>报工类型（可选，默认 EQ）</summary>
	[JsonProperty("reportType")]
	public string? ReportType { get; set; }

	/// <summary>项目代码（可选，默认 None）</summary>
	[JsonProperty("projectName")]
	public string? ProjectName { get; set; }
}

/// <summary>MES 条码询问响应</summary>
public class SnCheckResponse
{
	[JsonProperty("success")]
	public bool Success { get; set; }

	/// <summary>0-成功；非0-失败</summary>
	[JsonProperty("code")]
	public int Code { get; set; }

	[JsonProperty("message")]
	public string Message { get; set; } = string.Empty;

	[JsonProperty("sys")]
	public string? Sys { get; set; }
}

// ════════════════════════════════════════════════════════════════
// 3. 接收报工数据接口（设备 → MES）
// ════════════════════════════════════════════════════════════════

/// <summary>报工上报请求（顶层）</summary>
public class StationDataReportRequest
{
	/// <summary>过程码/条码/追溯码</summary>
	[JsonProperty("SN")]
	public string SN { get; set; } = string.Empty;

	/// <summary>派工单号</summary>
	[JsonProperty("dispatchNo")]
	public string DispatchNo { get; set; } = string.Empty;

	/// <summary>设备编号</summary>
	[JsonProperty("equipmentCode")]
	public string EquipmentCode { get; set; } = string.Empty;

	/// <summary>操作员工号</summary>
	[JsonProperty("operatorNo")]
	public string OperatorNo { get; set; } = string.Empty;

	/// <summary>厂商代码</summary>
	[JsonProperty("reportVendor")]
	public string ReportVendor { get; set; } = string.Empty;

	/// <summary>项目代码</summary>
	[JsonProperty("projectName")]
	public string ProjectName { get; set; } = string.Empty;

	/// <summary>产线名称</summary>
	[JsonProperty("productionLine")]
	public string ProductionLine { get; set; } = string.Empty;

	/// <summary>线体名称</summary>
	[JsonProperty("lineName")]
	public string LineName { get; set; } = string.Empty;

	/// <summary>总体判定结果 OK/NG</summary>
	[JsonProperty("checkResult")]
	public string CheckResult { get; set; } = string.Empty;

	/// <summary>报工时间 yyyy-MM-dd HH:mm:ss</summary>
	[JsonProperty("createTime")]
	public string CreateTime { get; set; } = string.Empty;

	/// <summary>线体类型（可选）</summary>
	[JsonProperty("lineType")]
	public string? LineType { get; set; }

	/// <summary>缺陷代码（可选，自动异常提报用）</summary>
	[JsonProperty("defectCode")]
	public string? DefectCode { get; set; }

	/// <summary>缺陷名称（可选）</summary>
	[JsonProperty("defectName")]
	public string? DefectName { get; set; }

	/// <summary>缺陷描述（可选）</summary>
	[JsonProperty("defectDescription")]
	public string? DefectDescription { get; set; }

	/// <summary>追踪卡片（可选）</summary>
	[JsonProperty("defectTrackingCard")]
	public string? DefectTrackingCard { get; set; }

	/// <summary>站点数据数组</summary>
	[JsonProperty("stationData")]
	public List<StationDataItem> StationData { get; set; } = [];

	/// <summary>厂商自定义数据（可选）</summary>
	[JsonProperty("additionalFields")]
	public List<AdditionalField>? AdditionalFields { get; set; }
}

/// <summary>单个工站的数据</summary>
public class StationDataItem
{
	/// <summary>过程码/条码（如果该工序产出新条码则填写）</summary>
	[JsonProperty("SN")]
	public string? SN { get; set; }

	/// <summary>数据过站顺序（整数）</summary>
	[JsonProperty("stationNo")]
	public int StationNo { get; set; }

	/// <summary>工站代码</summary>
	[JsonProperty("stationCode")]
	public string StationCode { get; set; } = string.Empty;

	/// <summary>工站名称</summary>
	[JsonProperty("stationName")]
	public string StationName { get; set; } = string.Empty;

	/// <summary>当站检测结果 OK/NG</summary>
	[JsonProperty("checkResult")]
	public string CheckResult { get; set; } = string.Empty;

	/// <summary>数据生成时间 yyyy-MM-dd HH:mm:ss</summary>
	[JsonProperty("createTime")]
	public string CreateTime { get; set; } = string.Empty;

	/// <summary>检测佐证数据（键值对 + 图片）</summary>
	[JsonProperty("checkData")]
	public CheckData CheckData { get; set; } = new();
}

/// <summary>工站检测佐证数据</summary>
public class CheckData
{
	/// <summary>检测属性名1..80</summary>
	[JsonProperty("attrName1")]
	public string? AttrName1 { get; set; }
	[JsonProperty("attrName2")]
	public string? AttrName2 { get; set; }
	[JsonProperty("attrName3")]
	public string? AttrName3 { get; set; }
	[JsonProperty("attrName4")]
	public string? AttrName4 { get; set; }
	[JsonProperty("attrName5")]
	public string? AttrName5 { get; set; }
	[JsonProperty("attrName6")]
	public string? AttrName6 { get; set; }
	[JsonProperty("attrName7")]
	public string? AttrName7 { get; set; }
	[JsonProperty("attrName8")]
	public string? AttrName8 { get; set; }
	[JsonProperty("attrName9")]
	public string? AttrName9 { get; set; }
	[JsonProperty("attrName10")]
	public string? AttrName10 { get; set; }
	[JsonProperty("attrName11")]
	public string? AttrName11 { get; set; }
	[JsonProperty("attrName12")]
	public string? AttrName12 { get; set; }
	[JsonProperty("attrName13")]
	public string? AttrName13 { get; set; }
	[JsonProperty("attrName14")]
	public string? AttrName14 { get; set; }
	[JsonProperty("attrName15")]
	public string? AttrName15 { get; set; }
	[JsonProperty("attrName16")]
	public string? AttrName16 { get; set; }
	[JsonProperty("attrName17")]
	public string? AttrName17 { get; set; }
	[JsonProperty("attrName18")]
	public string? AttrName18 { get; set; }
	[JsonProperty("attrName19")]
	public string? AttrName19 { get; set; }
	[JsonProperty("attrName20")]
	public string? AttrName20 { get; set; }
	[JsonProperty("attrName21")]
	public string? AttrName21 { get; set; }
	[JsonProperty("attrName22")]
	public string? AttrName22 { get; set; }
	[JsonProperty("attrName23")]
	public string? AttrName23 { get; set; }
	[JsonProperty("attrName24")]
	public string? AttrName24 { get; set; }
	[JsonProperty("attrName25")]
	public string? AttrName25 { get; set; }
	[JsonProperty("attrName26")]
	public string? AttrName26 { get; set; }

	/// <summary>检测属性值1..80</summary>
	[JsonProperty("attrValue1")]
	public string? AttrValue1 { get; set; }
	[JsonProperty("attrValue2")]
	public string? AttrValue2 { get; set; }
	[JsonProperty("attrValue3")]
	public string? AttrValue3 { get; set; }
	[JsonProperty("attrValue4")]
	public string? AttrValue4 { get; set; }
	[JsonProperty("attrValue5")]
	public string? AttrValue5 { get; set; }
	[JsonProperty("attrValue6")]
	public string? AttrValue6 { get; set; }
	[JsonProperty("attrValue7")]
	public string? AttrValue7 { get; set; }
	[JsonProperty("attrValue8")]
	public string? AttrValue8 { get; set; }
	[JsonProperty("attrValue9")]
	public string? AttrValue9 { get; set; }
	[JsonProperty("attrValue10")]
	public string? AttrValue10 { get; set; }
	[JsonProperty("attrValue11")]
	public string? AttrValue11 { get; set; }
	[JsonProperty("attrValue12")]
	public string? AttrValue12 { get; set; }
	[JsonProperty("attrValue13")]
	public string? AttrValue13 { get; set; }
	[JsonProperty("attrValue14")]
	public string? AttrValue14 { get; set; }
	[JsonProperty("attrValue15")]
	public string? AttrValue15 { get; set; }
	[JsonProperty("attrValue16")]
	public string? AttrValue16 { get; set; }
	[JsonProperty("attrValue17")]
	public string? AttrValue17 { get; set; }
	[JsonProperty("attrValue18")]
	public string? AttrValue18 { get; set; }
	[JsonProperty("attrValue19")]
	public string? AttrValue19 { get; set; }
	[JsonProperty("attrValue20")]
	public string? AttrValue20 { get; set; }
	[JsonProperty("attrValue21")]
	public string? AttrValue21 { get; set; }
	[JsonProperty("attrValue22")]
	public string? AttrValue22 { get; set; }
	[JsonProperty("attrValue23")]
	public string? AttrValue23 { get; set; }
	[JsonProperty("attrValue24")]
	public string? AttrValue24 { get; set; }
	[JsonProperty("attrValue25")]
	public string? AttrValue25 { get; set; }
	[JsonProperty("attrValue26")]
	public string? AttrValue26 { get; set; }

	/// <summary>
	/// 通过索引获取 attrName（1-based, 范围 1-80）。
	/// 因为 JSON 固定字段名，这里用反射 — 调用方也可以直接用属性名。
	/// </summary>
	public string? GetAttrName(int index)
	{
		var prop = GetType().GetProperty($"AttrName{index}");
		return prop?.GetValue(this) as string;
	}

	/// <summary>通过索引设置 attrName</summary>
	public void SetAttrName(int index, string? value)
	{
		var prop = GetType().GetProperty($"AttrName{index}");
		prop?.SetValue(this, value);
	}

	/// <summary>通过索引获取 attrValue</summary>
	public string? GetAttrValue(int index)
	{
		var prop = GetType().GetProperty($"AttrValue{index}");
		return prop?.GetValue(this) as string;
	}

	/// <summary>通过索引设置 attrValue</summary>
	public void SetAttrValue(int index, string? value)
	{
		var prop = GetType().GetProperty($"AttrValue{index}");
		prop?.SetValue(this, value);
	}
}

/// <summary>厂商自定义数据字段</summary>
public class AdditionalField
{
	/// <summary>字段含义（如"良品数量"）</summary>
	[JsonProperty("label")]
	public string Label { get; set; } = string.Empty;

	/// <summary>字段名称（如 goodPieces）</summary>
	[JsonProperty("fieldName")]
	public string FieldName { get; set; } = string.Empty;

	/// <summary>字段值</summary>
	[JsonProperty("fieldValue")]
	public string FieldValue { get; set; } = string.Empty;
}

/// <summary>报工上报响应</summary>
public class StationDataReportResponse
{
	[JsonProperty("success")]
	public bool Success { get; set; }

	[JsonProperty("code")]
	public int Code { get; set; }

	[JsonProperty("errorLevel")]
	public string? ErrorLevel { get; set; }

	[JsonProperty("message")]
	public string Message { get; set; } = string.Empty;

	[JsonProperty("sys")]
	public string? Sys { get; set; }
}
