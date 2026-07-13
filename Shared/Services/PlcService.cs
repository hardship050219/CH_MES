using AppZC.Ext.BinStructs;
using ZC.BinaryStruct;
using ZC.Mvvm;
using HslCommunication;
using HslCommunication.Profinet.Omron;
using NLog;

namespace AppZC.Services;

/// <summary>
/// PLC 通讯服务 — 轮询 D1000 状态 + D1002-D1008 压力值，驱动扫码→检测→报工流程。
///
/// 状态机:
///   D1000=0 → 等待扫码，触发 ReadyForScan 事件
///   D1000=1 → 扫码OK（上位机已写入），等待 PLC 检测完成
///   D1000=2 → 产品OK，读取压力值，触发 ResultReady
///   D1000=3 → 产品NG，读取压力值，触发 ResultReady
/// </summary>
[ObservableObject, AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class PlcService : IBackgroundService, IDisposable
{
	private readonly Logger _logger = LogManager.GetLogger("PLC");

	public string Name => "PLC";
	public AppConfig AppConfig { get; set; }
	public OmronFinsNet PlcClient { get; set; } = null!;
	public PlcStruct ReadStruct { get; }

	public OperateResult? connectResult;

	private CancellationTokenSource? _cts;
	private Task? _mainTask;
	private bool _disposed;

	/// <summary>上一轮的状态控制值，用于检测变化沿</summary>
	private short _lastStatus = 0;

	// ── 事件 ──

	/// <summary>PLC 状态变为 0（等待扫码），UI 应提示操作员扫码</summary>
	public event Action? OnReadyForScan;

	/// <summary>
	/// PLC 检测完成（状态=2或3），携带压力值数组和总体结果。
	/// 调用方应调用 MesIntegration.ReportWithTensionAsync 上报。
	/// </summary>
	public event Action<float[], bool, bool[]>? OnResultReady;

	public PlcService(AppConfig appConfig, PlcStruct readStruct)
	{
		AppConfig = appConfig;
		ReadStruct = readStruct;
	}

	// ════════════════════════════════════════════════════════════
	// IBackgroundService
	// ════════════════════════════════════════════════════════════

	public void Initialize()
	{
		PlcClient = new OmronFinsNet()
		{
			IpAddress = AppConfig.PlcIpAddress,
			Port = AppConfig.PlcPort,
			ConnectTimeOut = 3000,
		};

		connectResult = PlcClient.ConnectServer();
		if (connectResult.IsSuccess)
			_logger.Info("PLC 初始化连接成功: {0}:{1}", AppConfig.PlcIpAddress, AppConfig.PlcPort);
		else
			_logger.Info("PLC 初始化连接失败: {0}", connectResult.Message);
	}

	public void Start()
	{
		_cts = new CancellationTokenSource();
		_mainTask = Task.Run(() => MainLoop(_cts.Token));
	}

	public async Task StopAsync()
	{
		_cts?.Cancel();
		if (_mainTask != null && !_mainTask.IsCompleted)
		{
			try { await Task.WhenAny(_mainTask, Task.Delay(4000)).ConfigureAwait(false); }
			catch { }
		}
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;
		_cts?.Cancel();
		try { _mainTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
		_cts?.Dispose();
		_cts = null;
		if (PlcClient != null)
		{
			try { Task.Run(() => PlcClient.ConnectClose()).Wait(TimeSpan.FromSeconds(2)); } catch { }
			PlcClient = null!;
		}
	}

	// ════════════════════════════════════════════════════════════
	// 公开方法 — 写入扫码OK
	// ════════════════════════════════════════════════════════════

	/// <summary>向 PLC D1000 写入 0（复位，等待扫码）</summary>
	public void WriteScanReset()
	{
		if (PlcClient == null || connectResult?.IsSuccess != true)
		{
			_logger.Warn("PLC 未连接，无法写入复位");
			return;
		}

		var result = PlcClient.Write("D1000", (short)0);
		if (result.IsSuccess)
		{
			ReadStruct.状态控制 = 0;
			_lastStatus = 0;
			_logger.Info("PLC 写入 D1000=0（复位）成功");
		}
		else
		{
			_logger.Error("PLC 写入 D1000=0 失败: {0}", result.Message);
		}
	}

	/// <summary>向 PLC D1000 写入 1（扫码OK）</summary>
	public void WriteScanOk()
	{
		if (PlcClient == null || connectResult?.IsSuccess != true)
		{
			_logger.Warn("PLC 未连接，无法写入扫码OK");
			return;
		}

		var result = PlcClient.Write("D1000", (short)1);
		if (result.IsSuccess)
		{
			ReadStruct.状态控制 = 1;
			_lastStatus = 1;
			_logger.Info("PLC 写入 D1000=1（扫码OK）成功");
		}
		else
		{
			_logger.Error("PLC 写入 D1000=1 失败: {0}", result.Message);
		}
	}

	// ════════════════════════════════════════════════════════════
	// 主轮询循环
	// ════════════════════════════════════════════════════════════

	private async Task MainLoop(CancellationToken ct)
	{
		while (!ct.IsCancellationRequested)
		{
			try
			{
				// ── 连接保活 ──
				if (connectResult == null || !connectResult.IsSuccess)
				{
					var connectTask = Task.Run(() => PlcClient.ConnectServer(), ct);
					var timeoutTask = Task.Delay(3000, ct);
					var done = await Task.WhenAny(connectTask, timeoutTask);
					if (done == timeoutTask)
					{
						_logger.Error("PLC 连接超时（3 秒）");
						await Task.Delay(AppConfig.PlcReconnectIntervalMs, ct);
						continue;
					}
					connectResult = connectTask.Result;
					if (connectResult?.IsSuccess != true)
					{
						_logger.Error("PLC 连接失败！{0}", connectResult?.Message ?? "未知错误");
						await Task.Delay(AppConfig.PlcReconnectIntervalMs, ct);
						continue;
					}
					_logger.Info("PLC 重连成功！");
				}

				// ── 读取 D1000 状态 ──
				var statusResult = PlcClient.ReadInt16("D1000");
				if (!statusResult.IsSuccess)
				{
					_logger.Warn("读取状态控制失败: {0}", statusResult.Message);
					await Task.Delay(AppConfig.PlcPollingIntervalMs, ct);
					continue;
				}

				ReadStruct.状态控制 = statusResult.Content;
				var status = ReadStruct.状态控制;
				if (status != _lastStatus)
				{
					_logger.Info("PLC 状态变化: {0} → {1}", _lastStatus, status);
					_lastStatus = status;

					switch (status)
					{
						case 0:
							// 等待扫码
							OnReadyForScan?.Invoke();
							break;

						case 2:
						case 3:
							// 检测完成 — 读取压力值和OK标志
							ReadPressureValues();
							ReadStruct.ReadPointWithHsl(PlcClient, nameof(PlcStruct.压力值OK1));
							ReadStruct.ReadPointWithHsl(PlcClient, nameof(PlcStruct.压力值OK2));
							ReadStruct.ReadPointWithHsl(PlcClient, nameof(PlcStruct.压力值OK3));
							ReadStruct.ReadPointWithHsl(PlcClient, nameof(PlcStruct.压力值OK4));
							var pressures = new[]
							{
								ReadStruct.压力值1, ReadStruct.压力值2,
								ReadStruct.压力值3, ReadStruct.压力值4,
							};
							var tensionOk = new[]
							{
								(int)ReadStruct.压力值OK1 == 1,
								(int)ReadStruct.压力值OK2 == 1,
								(int)ReadStruct.压力值OK3 == 1,
								(int)ReadStruct.压力值OK4 == 1,
							};
							var isOk = status == 2;
							_logger.Info("PLC 检测完成: {0}, 压力值=[{1}], OK标志=[{2}]",
								isOk ? "OK" : "NG", string.Join(", ", pressures),
								string.Join(", ", tensionOk.Select(b => b ? "OK" : "NG")));
							OnResultReady?.Invoke(pressures, isOk, tensionOk);
							PlcClient.Write("D1000", (short)0);
							break;
					}
				}

				await Task.Delay(AppConfig.PlcPollingIntervalMs, ct);
			}
			catch (OperationCanceledException)
			{
				break;
			}
			catch (Exception e)
			{
				_logger.Error("PLC 运行时出错：{0}", e.Message);
				try { await Task.Delay(1000, ct); }
				catch (OperationCanceledException) { break; }
			}
		}
	}

	/// <summary>读取 D1002-D1008 四个压力值</summary>
	private void ReadPressureValues()
	{
		var readresult1 = PlcClient.ReadFloat("D1002");
		var readresult2 = PlcClient.ReadFloat("D1004");
		var readresult3 = PlcClient.ReadFloat("D1006");
		var readresult4 = PlcClient.ReadFloat("D1008");
		var readresult5 = PlcClient.ReadInt16("D1010");
		var readresult6 = PlcClient.ReadInt16("D1012");
		var readresult7 = PlcClient.ReadInt16("D1014");
		var readresult8 = PlcClient.ReadInt16("D1016");
		ReadStruct.压力值1 = readresult1.Content;
		ReadStruct.压力值2 = readresult2.Content;
		ReadStruct.压力值3 = readresult3.Content;
		ReadStruct.压力值4 = readresult4.Content;
		ReadStruct.压力值OK1 = readresult5.Content;
		ReadStruct.压力值OK2 = readresult6.Content;
		ReadStruct.压力值OK3 = readresult7.Content;
		ReadStruct.压力值OK4 = readresult8.Content;
	}
}
