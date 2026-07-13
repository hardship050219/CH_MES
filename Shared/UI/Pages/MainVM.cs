using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using AppZC.Configs;
using AppZC.Ext.Models;
using AppZC.Services;
using NLog;
using ZC.Mvvm;


namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
[ObservableObject(IncludeAllPartialProperty = true)]
public partial class MainVM : ZC.Mvvm.ObservableObject
{
	private readonly Logger _logger = LogManager.GetLogger("MES");
	private readonly MesIntegrationService _mes;
	private readonly DispatcherTimer _pollTimer;

	// ════════════════════════════════════════════════════════
	// 流程状态
	// ════════════════════════════════════════════════════════

	public partial string FlowStep { get; set; } = "等待启动";
	public partial Brush FlowStepBrush { get; set; } = Brushes.Gray;
	public partial bool Step1Active { get; set; }
	public partial bool Step2Active { get; set; }
	public partial bool Step3Active { get; set; }
	public partial bool Step4Active { get; set; }
	public partial Brush Step1Brush { get; set; } = Brushes.Gray;
	public partial Brush Step2Brush { get; set; } = Brushes.Gray;
	public partial Brush Step3Brush { get; set; } = Brushes.Gray;
	public partial Brush Step4Brush { get; set; } = Brushes.Gray;

	public partial string PlcStatusText { get; set; } = "未连接";
	public partial Brush PlcStatusBrush { get; set; } = Brushes.Gray;
	public partial bool PlcConnected { get; set; }

	// ════════════════════════════════════════════════════════
	// MES 参数
	// ════════════════════════════════════════════════════════

	public partial string DispatchNo { get; set; } = "-";
	public partial string MaterialNo { get; set; } = "-";
	public partial string ProcessCode { get; set; } = "-";
	public partial string EquipmentCode { get; set; } = "-";
	public partial string OperatorNo { get; set; } = "-";
	public partial string CurrentSN { get; set; } = "-";
	public partial string OrderNo { get; set; } = "-";
	public partial string MesEnv { get; set; } = "-";
	public partial string LineType { get; set; } = "-";
	public partial string ReportVendor { get; set; } = "-";
	public partial string StationInfo { get; set; } = "-";
	public partial short PlcStatus { get; set; }
	public partial string PressureDisplay { get; set; } = "-";
	public partial int FailedCount { get; set; }
	public partial Brush FailedCountBrush { get; set; } = Brushes.Gray;
	public partial bool IsMesStationMode { get; set; }

#if MES_STATION
	// ════════════════════════════════════════════════════════
	// 料号切换（MES_Station 专属）
	// ════════════════════════════════════════════════════════
	public List<string> Stands { get; } = ["料号1", "料号2"];
	public partial string SelectedStand { get; set; }

	partial void OnSelectedStandChanged(string value)
	{
		var d900Value = value == "料号2" ? (short)2 : (short)1;
		var plc = App.CurrentApp?.Plc;
		if (plc != null)
		{
			plc.WriteD900(d900Value);
			AppendLog($"切换到 {value} → D900={d900Value}");
		}
		SaveLastMaterial(d900Value);
	}

	private static void SaveLastMaterial(short value)
	{
		try
		{
			var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last-material.json");
			File.WriteAllText(path, $"{{\"value\":{value}}}");
		}
		catch { /* 保存失败不影响主流程 */ }
	}

	private static short LoadLastMaterial()
	{
		try
		{
			var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last-material.json");
			if (!File.Exists(path)) return 1;
			var json = File.ReadAllText(path);
			var obj = Newtonsoft.Json.JsonConvert.DeserializeAnonymousType(json, new { value = 1 });
			return obj?.value == 2 ? (short)2 : (short)1;
		}
		catch { return 1; }
	}

	public partial double Press1 { get; set; }
	public partial double Press2 { get; set; }
	public partial double Press3 { get; set; }
	public partial double Press4 { get; set; }

	// ── 拉力实时值 / 设定值 ──
	public partial float LeftTensionActual { get; set; }   // D114
	public partial float LeftTensionSet { get; set; }      // D2000
	public partial float RightTensionActual { get; set; }  // D214
	public partial float RightTensionSet { get; set; }     // D2002
#endif

	// ════════════════════════════════════════════════════════
	// 扫码输入
	// ════════════════════════════════════════════════════════

	public partial string ScanSN { get; set; } = string.Empty;
	public partial bool CanScan { get; set; }
	public partial string ScanStatus { get; set; } = string.Empty;
	public partial Brush ScanStatusBrush { get; set; } = Brushes.Gray;

	/// <summary>清线：复位派工单、条码、PLC，允许接收新任务</summary>
	public void @ClearLine()
	{
		_mes.ClearLine();
		App.CurrentApp.Plc.WriteScanReset();
		App.CurrentApp.ResetScanCounts();
		ScanSN = string.Empty;
		ScanStatus = string.Empty;
		DispatchNo = MaterialNo = ProcessCode = OrderNo = "-";
		OperatorNo = CurrentSN = "-";
		PressureDisplay = "-";
		AppendLog("已清线，等待新派工单");
		UpdateFlow();
	}

	/// <summary>清空扫码内容并复位 PLC D1000=0</summary>
	public void @ClearScan()
	{
		ScanSN = string.Empty;
		ScanStatus = string.Empty;
		App.CurrentApp.Plc.WriteScanReset();
		AppendLog("扫码已清空，PLC D1000 已复位");
	}

#if MES_STATION
	/// <summary>台架复位（MES_Station 专属）— 确认后向 D904 写 1</summary>
	public void @ResetStand()
	{
		var result = MessageBox.Show(
			"确定要复位台架吗？",
			"确认复位",
			MessageBoxButton.YesNo,
			MessageBoxImage.Question);

		if (result == MessageBoxResult.Yes)
		{
			App.CurrentApp?.Plc?.WriteD904();
			AppendLog("台架复位已确认 → D904=1");
		}
	}
#endif

	/// <summary>扫码枪回车后调用：调用 MES 条码询问，OK 则通知 PLC</summary>
	public async Task OnScanSubmitAsync()
	{
		var sn = ScanSN?.Trim();
		if (string.IsNullOrEmpty(sn))
		{
			ScanStatus = "请输入条码";
			ScanStatusBrush = OrangeBrush;
			return;
		}

		ScanStatus = "询问中...";
		ScanStatusBrush = BlueBrush;
		CanScan = false;
		AppendLog($"扫码: {sn} → 询问 MES...");

		try
		{
			var (ok, msg) = await App.CurrentApp.HandleScanSnAsync(sn).ConfigureAwait(true);

			if (ok)
			{
				ScanStatus = "✓ OK";
				ScanStatusBrush = GreenBrush;
				AppendLog($"扫码 OK: {sn}");
				ScanSN = string.Empty;
			}
			else
			{
				ScanStatus = $"✗ {msg}";
				ScanStatusBrush = RedBrush;
				AppendLog($"扫码失败: {sn} — {msg}");
			}
		}
		catch (Exception ex)
		{
			ScanStatus = "网络异常";
			ScanStatusBrush = RedBrush;
			AppendLog($"扫码异常: {ex.Message}");
		}
		finally
		{
			CanScan = true;
		}
	}

	// ════════════════════════════════════════════════════════
	// 日志
	// ════════════════════════════════════════════════════════

	public ObservableCollection<string> LogEntries { get; } = [];

	private const int MaxLogEntries = 200;

	public MainVM(MesIntegrationService mes, PlcService plc, AppConfig config)
	{
		_mes = mes;

		MesEnv = config.MesEnvironment;
		LineType = config.LineType;
		ReportVendor = config.ReportVendor;
		StationInfo = $"{config.StationCode} / {config.StationName}";
		EquipmentCode = config.EquipmentCode;

#if MES_STATION
		IsMesStationMode = true;
		SelectedStand = LoadLastMaterial() == 2 ? "料号2" : "料号1";
#endif

		// ── MES 事件 ──
		_mes.OnOrderReceived += order =>
		{
			PopulateOrder(order);
			AppendLog($"收到派工单: {order.DispatchNo}  物料:{order.MaterialNo}");
			UpdateFlow();
		};

		// ── 初始化时如果已有恢复的工单，填充显示 ──
		if (_mes.CurrentOrder != null)
		{
			PopulateOrder(_mes.CurrentOrder);
			AppendLog($"恢复未完成工单: {_mes.CurrentOrder.DispatchNo}  物料:{_mes.CurrentOrder.MaterialNo}");
			UpdateFlow();
		}

		_mes.OnReportFailed += msg =>
		{
			AppendLog($"❌ {msg}");
			UpdateFlow();
		};

		// ── PLC 事件 ──
		plc.OnReadyForScan += () =>
		{
			AppendLog("PLC 等待扫码 (D1000=0)");
			UpdateFlow();
		};

		plc.OnResultReady += (pressures, isOk, tensionOk) =>
		{
			PressureDisplay = string.Join(" / ", pressures.Select(p => p.ToString("F3")));
			AppendLog($"检测完成: {(isOk ? "OK" : "NG")}  压力: {PressureDisplay}");
			UpdateFlow();
		};

		// ── 定时刷新 ──
		_pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
		_pollTimer.Tick += (_, _) =>
		{
			var plcStruct = App.CurrentApp.PlcStruct;
			PlcStatus = plcStruct.状态控制;
			PlcConnected = App.CurrentApp.Plc.connectResult?.IsSuccess == true;
			PlcStatusText = PlcConnected ? "已连接" : "未连接";
			PlcStatusBrush = PlcConnected ? new SolidColorBrush(Color.FromRgb(0x27, 0xAE, 0x60)) : new SolidColorBrush(Color.FromRgb(0xE7, 0x4C, 0x3C));
			CurrentSN = _mes.CurrentSN ?? "-";
			FailedCount = _mes.FailedReportCount;
			FailedCountBrush = FailedCount > 0 ? new SolidColorBrush(Color.FromRgb(0xE7, 0x4C, 0x3C)) : Brushes.Gray;
#if MES_STATION
			Press1 = plcStruct.压力值1;
			Press2 = plcStruct.压力值2;
			Press3 = plcStruct.压力值3;
			Press4 = plcStruct.压力值4;
			if (PlcConnected)
			{
				try
				{
					var client = App.CurrentApp.Plc.PlcClient;
					var r1 = client.ReadFloat("D114");
					var r2 = client.ReadFloat("D2000");
					var r3 = client.ReadFloat("D214");
					var r4 = client.ReadFloat("D2002");
					if (r1.IsSuccess) LeftTensionActual = r1.Content;
					if (r2.IsSuccess) LeftTensionSet = r2.Content;
					if (r3.IsSuccess) RightTensionActual = r3.Content;
					if (r4.IsSuccess) RightTensionSet = r4.Content;
				}
				catch { }
			}
#endif
			UpdateFlow();
		};
		_pollTimer.Start();

		AppendLog("系统已启动");
	}

	private static readonly SolidColorBrush BlueBrush = new(Color.FromRgb(0x34, 0x98, 0xDB));
	private static readonly SolidColorBrush GreenBrush = new(Color.FromRgb(0x27, 0xAE, 0x60));
	private static readonly SolidColorBrush OrangeBrush = new(Color.FromRgb(0xF3, 0x9C, 0x12));
	private static readonly SolidColorBrush RedBrush = new(Color.FromRgb(0xE7, 0x4C, 0x3C));

	private void UpdateFlow()
	{
		var hasOrder = _mes.CurrentDispatchNo != null;
		var hasSN = !string.IsNullOrEmpty(_mes.CurrentSN);

		Step1Active = Step2Active = Step3Active = Step4Active = false;
		Step1Brush = Step2Brush = Step3Brush = Step4Brush = Brushes.Gray;
		CanScan = false;

		if (!hasOrder)
		{
			FlowStep = "① 等待 MES 派工单...";
			FlowStepBrush = Brushes.Gray;
			Step1Active = true; Step1Brush = BlueBrush;
		}
		else if (hasOrder && !hasSN && PlcStatus <= 1)
		{
			FlowStep = "② 等待扫码...";
			FlowStepBrush = OrangeBrush;
			Step1Active = true; Step1Brush = GreenBrush;
			Step2Active = true; Step2Brush = BlueBrush;
			CanScan = true;
		}
		else if (hasSN && PlcStatus == 1)
		{
			FlowStep = "③ PLC 生产中...";
			FlowStepBrush = BlueBrush;
			Step1Active = true; Step1Brush = GreenBrush;
			Step2Active = true; Step2Brush = GreenBrush;
			Step3Active = true; Step3Brush = BlueBrush;
		}
		else if (PlcStatus == 2)
		{
			FlowStep = "④ 检测完成 — OK ✓";
			FlowStepBrush = GreenBrush;
			Step1Active = true; Step1Brush = GreenBrush;
			Step2Active = true; Step2Brush = GreenBrush;
			Step3Active = true; Step3Brush = GreenBrush;
			Step4Active = true; Step4Brush = GreenBrush;
		}
		else if (PlcStatus == 3)
		{
			FlowStep = "④ 检测完成 — NG ✗";
			FlowStepBrush = RedBrush;
			Step1Active = true; Step1Brush = GreenBrush;
			Step2Active = true; Step2Brush = GreenBrush;
			Step3Active = true; Step3Brush = GreenBrush;
			Step4Active = true; Step4Brush = RedBrush;
		}
		else
		{
			FlowStep = "空闲";
			FlowStepBrush = Brushes.Gray;
		}
	}

	public void @ClearLog()
	{
		LogEntries.Clear();
	}

	private void PopulateOrder(DispatchOrderRequest order)
	{
		DispatchNo = order.DispatchNo;
		MaterialNo = order.MaterialNo;
		ProcessCode = order.ProcessCode;
		EquipmentCode = order.EquipmentCode;
		OperatorNo = order.OperatorNo;
		OrderNo = order.OrderNo;
	}

	private void AppendLog(string msg)
	{
		var entry = $"{DateTime.Now:HH:mm:ss}  {msg}";
		Application.Current.Dispatcher.BeginInvoke(() =>
		{
			LogEntries.Add(entry);
			while (LogEntries.Count > MaxLogEntries)
				LogEntries.RemoveAt(0);
		});
	}
}
