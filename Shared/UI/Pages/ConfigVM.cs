using System;
using System.Linq;
using System.Windows;
using AppZC.Services;
using Newtonsoft.Json;
using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
[ObservableObject(IncludeAllPartialProperty = true)]
public partial class ConfigVM : ZC.Mvvm.ObservableObject
{
	// ── PLC ──
	public partial string PlcIp { get; set; } = string.Empty;
	public partial int PlcPort { get; set; }
	public partial int PlcPollingMs { get; set; }
	public partial int PlcReconnectMs { get; set; }

	// ── MES 请求地址 ──
	public partial string MesEnv { get; set; } = string.Empty;
	public partial string MesProductionUrl { get; set; } = string.Empty;
	public partial string MesPreReleaseUrl { get; set; } = string.Empty;
	public partial string MesTestUrl { get; set; } = string.Empty;
	public partial string MesSnCheckPath { get; set; } = string.Empty;
	public partial string MesStationDataPath { get; set; } = string.Empty;

	// ── 派工单回调 ──
	public partial string MesCallbackUrl { get; set; } = string.Empty;

	// ── HTTP ──
	public partial int MesTimeoutSec { get; set; }
	public partial int MesRetryCount { get; set; }
	public partial int MesRetryMs { get; set; }

	// ── 防重码 ──
	public partial int MaxDuplicateSn { get; set; }

	// ── 设备/厂商标识 ──
	public partial string EquipmentCode { get; set; } = string.Empty;
	public partial string ReportVendor { get; set; } = string.Empty;
	public partial string ProjectName { get; set; } = string.Empty;
	public partial string ProductionLine { get; set; } = string.Empty;
	public partial string LineName { get; set; } = string.Empty;
	public partial string LineType { get; set; } = string.Empty;

	// ── 工站 & 检测属性 ──
	public partial string StationCode { get; set; } = string.Empty;
	public partial string StationName { get; set; } = string.Empty;
	public partial string TensionAttrNames { get; set; } = string.Empty;

	public ConfigVM()
	{
		LoadFromConfig();
	}

	private void LoadFromConfig()
	{
		var c = App.CurrentApp.Config;
		PlcIp = c.PlcIpAddress;
		PlcPort = c.PlcPort;
		PlcPollingMs = c.PlcPollingIntervalMs;
		PlcReconnectMs = c.PlcReconnectIntervalMs;

		MesEnv = c.MesEnvironment;
		MesProductionUrl = c.MesProductionUrl;
		MesPreReleaseUrl = c.MesPreReleaseUrl;
		MesTestUrl = c.MesTestUrl;
		MesSnCheckPath = c.MesSnCheckApiPath;
		MesStationDataPath = c.MesStationDataApiPath;

		MesCallbackUrl = c.MesCallbackUrl;

		MesTimeoutSec = c.MesHttpTimeoutSec;
		MesRetryCount = c.MesRetryCount;
		MesRetryMs = c.MesRetryIntervalMs;

		MaxDuplicateSn = c.MaxDuplicateSnCount;

		// 设备/厂商标识
		EquipmentCode = c.EquipmentCode;
		ReportVendor = c.ReportVendor;
		ProjectName = c.ProjectName;
		ProductionLine = c.ProductionLine;
		LineName = c.LineName;
		LineType = c.LineType;

		// 工站 & 检测属性
		StationCode = c.StationCode;
		StationName = c.StationName;
		TensionAttrNames = string.Join("\n", c.TensionAttrNames ?? []);
	}

	/// <summary>保存配置到文件</summary>
	public void @Save()
	{
		var c = App.CurrentApp.Config;
		c.PlcIpAddress = PlcIp;
		c.PlcPort = PlcPort;
		c.PlcPollingIntervalMs = PlcPollingMs;
		c.PlcReconnectIntervalMs = PlcReconnectMs;

		c.MesEnvironment = MesEnv;
		c.MesProductionUrl = MesProductionUrl;
		c.MesPreReleaseUrl = MesPreReleaseUrl;
		c.MesTestUrl = MesTestUrl;
		c.MesSnCheckApiPath = MesSnCheckPath;
		c.MesStationDataApiPath = MesStationDataPath;

		c.MesCallbackUrl = MesCallbackUrl;

		c.MesHttpTimeoutSec = MesTimeoutSec;
		c.MesRetryCount = MesRetryCount;
		c.MesRetryIntervalMs = MesRetryMs;

		c.MaxDuplicateSnCount = MaxDuplicateSn;

		// 设备/厂商标识
		c.EquipmentCode = EquipmentCode;
		c.ReportVendor = ReportVendor;
		c.ProjectName = ProjectName;
		c.ProductionLine = ProductionLine;
		c.LineName = LineName;
		c.LineType = LineType;

		// 工站 & 检测属性
		c.StationCode = StationCode;
		c.StationName = StationName;
		c.TensionAttrNames = TensionAttrNames
			.Split('\n', StringSplitOptions.RemoveEmptyEntries)
			.Select(s => s.Trim('\r', ' '))
			.Where(s => !string.IsNullOrWhiteSpace(s))
			.ToArray();

		try
		{
			var path = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Configs", "AppConfig.json5");
			var json = JsonConvert.SerializeObject(c, Formatting.Indented);
			System.IO.File.WriteAllText(path, json);
			MessageBox.Show("配置已保存，重启后生效", "保存成功", MessageBoxButton.OK, MessageBoxImage.Information);
		}
		catch (Exception ex)
		{
			MessageBox.Show($"保存失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
		}
	}
}
