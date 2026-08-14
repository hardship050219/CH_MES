using Newtonsoft.Json.Linq;
using ZC.CFG;
using ZC.DB;
using ZC.Tasks;

namespace AppZC.Configs;

public class AppConfig : ConfigBase
{
	public string PluginLibPath { get; set; } = "Plugins";
	public DatabaseConnectionConfig Database { get; set; } = null!;
	public TaskServiceHostOptions TaskServiceHostOptions { get; set; } = null!;
	public JObject? GarnetServer { get; set; }

	/// <summary>业务日志存储路径（D盘），如果为空则使用默认路径 D:/Logs</summary>
	public string? LogPath { get; set; } = "D:\\Logs";

	// ── PLC ──
	public string PlcIpAddress { get; set; } = "192.168.250.1";
	public int PlcPort { get; set; } = 9600;
	public int PlcPollingIntervalMs { get; set; } = 200;
	public int PlcReconnectIntervalMs { get; set; } = 5000;

	// ════════════════════════════════════════════════════════
	// MES 对接配置
	// ════════════════════════════════════════════════════════

	/// <summary>MES 环境选择: Production / PreRelease / Test</summary>
	public string MesEnvironment { get; set; } = "Test";

	/// <summary>生产环境 MES 域名</summary>
	public string MesProductionUrl { get; set; } = "http://mes.kshg.com/";

	/// <summary>预发布环境 MES 域名</summary>
	public string MesPreReleaseUrl { get; set; } = "http://pre-release.mes.kshg.com/";

	/// <summary>测试环境 MES 域名</summary>
	public string MesTestUrl { get; set; } = "http://10.211.150.47/";

	/// <summary>
	/// MES 回调设备的完整地址（即任务传输接口 URL）。
	/// 格式: http://{设备主机名}:{端口}/{API路径}
	/// 示例: http://E_SW_0600_003.kshg:8094/receiveOrder
	/// </summary>
	public string MesCallbackUrl { get; set; } = "http://SD_03-005.kshg.com:8092/sendOrder1";

	/// <summary>设备编号</summary>
	public string EquipmentCode { get; set; } = string.Empty;

	/// <summary>厂商代码 reportVendor（确定后不可更改）</summary>
	public string ReportVendor { get; set; } = "YG";

	/// <summary>项目代码</summary>
	public string ProjectName { get; set; } = "None";

	/// <summary>产线名称</summary>
	public string ProductionLine { get; set; } = string.Empty;

	/// <summary>线体名称</summary>
	public string LineName { get; set; } = string.Empty;

	/// <summary>线体类型: Harness(线束) / Connector(连接器)</summary>
	public string LineType { get; set; } = "Harness";

	/// <summary>HTTP 请求超时（秒），默认 2</summary>
	public int MesHttpTimeoutSec { get; set; } = 2;

	/// <summary>MES 接口重试次数</summary>
	public int MesRetryCount { get; set; } = 3;

	/// <summary>MES 接口重试间隔（毫秒），默认 500</summary>
	public int MesRetryIntervalMs { get; set; } = 500;

	/// <summary>允许同一条码重复扫码次数，0=不允许重复，-1=不限制。默认 0</summary>
	public int MaxDuplicateSnCount { get; set; } = 0;

	/// <summary>追溯文件存储根目录</summary>
	public string TraceFileStorageRoot { get; set; } = "D:/traceDataStorage";

	// ════════════════════════════════════════════════════════
	// 工站 & 检测属性（报工上报 checkData）
	// ════════════════════════════════════════════════════════

	/// <summary>工站代码（如 S1）</summary>
	public string StationCode { get; set; } = "S1";

	/// <summary>工站名称（如 拉力检测）</summary>
	public string StationName { get; set; } = "拉力检测";

	/// <summary>拉力检测属性名数组（含单位），与 PLC 拉力值一一对应。</summary>
	public string[] TensionAttrNames { get; set; } =
	[
		"拉力值1(N)", "拉力值2(N)", "拉力值3(N)", "拉力值4(N)",
		"拉力值5(N)", "拉力值6(N)", "拉力值7(N)", "拉力值8(N)",
	];

	// ════════════════════════════════════════════════════════
	// 自动异常提报（可选）
	// ════════════════════════════════════════════════════════

	/// <summary>是否启用自动异常提报（NG 时上报 defectCode/defectName 等）</summary>
	public bool EnableDefectReport { get; set; } = false;

	/// <summary>缺陷代码（自动异常提报用）</summary>
	public string DefectCode { get; set; } = string.Empty;

	/// <summary>缺陷名称（自动异常提报用）</summary>
	public string DefectName { get; set; } = string.Empty;

	/// <summary>缺陷描述</summary>
	public string DefectDescription { get; set; } = string.Empty;

	/// <summary>追踪卡片</summary>
	public string DefectTrackingCard { get; set; } = string.Empty;

	/// <summary>获取当前环境的 MES URL（已拼接末尾 /）</summary>
	public string GetMesBaseUrl() => MesEnvironment switch
	{
		"Production" => MesProductionUrl,
		"PreRelease" => MesPreReleaseUrl,
		_ => MesTestUrl,
	};

	/// <summary>条码询问 API 路径（方法名可配置）</summary>
	public string MesSnCheckApiPath { get; set; } = "API/ThirdParty/snOperatorStartCheck";

	/// <summary>报工上报 API 路径（方法名可配置）</summary>
	public string MesStationDataApiPath { get; set; } = "API/ThirdParty/receiveStationData/v2";

	/// <summary>获取条码询问完整 API 路径</summary>
	public string GetSnCheckApiPath() => MesSnCheckApiPath;

	/// <summary>获取报工上报完整 API 路径</summary>
	public string GetStationDataApiPath() => MesStationDataApiPath;
}
