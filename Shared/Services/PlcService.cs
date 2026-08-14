using AppZC.Ext.BinStructs;
using ZC.BinaryStruct;
using ZC.Mvvm;
using HslCommunication;
using HslCommunication.Profinet.Omron;
using NLog;

namespace AppZC.Services;

public readonly record struct TensionAddressSet(
	string LeftActual,
	string LeftSet,
	string RightActual,
	string RightSet);

public sealed record PlcSnapshot
{
	public bool IsConnected { get; init; }
	public short SelectedMaterial { get; init; } = 1;
	public float Material1LeftSet { get; init; }
	public float Material1RightSet { get; init; }
	public float Material2LeftSet { get; init; }
	public float Material2RightSet { get; init; }
	public float LeftActual { get; init; }
	public float RightActual { get; init; }
	public bool MesShield { get; init; }
	public int OkTotal { get; init; }
	public int NgTotal { get; init; }
	public DateTime UpdatedAt { get; init; }
}

/// <summary>
/// PLC 通讯服务 — 按频率轮询过程、设定、控制和实时值点位组，驱动扫码→检测→报工流程。
///
/// 状态机:
///   D1000=0 → 等待扫码，触发 ReadyForScan 事件
///   D1000=1 → 扫码OK（上位机已写入），等待 PLC 检测完成
///   D1000=2 → 产品OK，触发 ResultReady
///   D1000=3 → 产品NG，触发 ResultReady
/// </summary>
[ObservableObject, AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class PlcService : IBackgroundService, IDisposable
{
	private readonly Logger _logger = LogManager.GetLogger("PLC");

	public string Name => "PLC";
	public AppConfig AppConfig { get; set; }
	private OmronFinsNet PlcClient { get; set; } = null!;
	public PlcStruct ReadStruct { get; }

	public OperateResult? connectResult;

	private readonly object _plcIoLock = new();
	private readonly object _snapshotLock = new();
	private volatile PlcSnapshot _snapshot = new();
	public PlcSnapshot Snapshot => _snapshot;

	private int _selectedMaterial = 1;
	/// <summary>当前 PLC 配方：1=料号1（四路），2=料号2（八路）</summary>
	public short SelectedMaterial
	{
		get => (short)Volatile.Read(ref _selectedMaterial);
		private set => Volatile.Write(ref _selectedMaterial, value);
	}

	public static TensionAddressSet GetTensionAddresses(short material) => material == 2
		? new("D314", "D2004", "D414", "D2006")
		: new("D114", "D2000", "D214", "D2002");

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

		lock (_plcIoLock)
			connectResult = PlcClient.ConnectServer();
		UpdateSnapshot(snapshot => snapshot with
		{
			IsConnected = connectResult.IsSuccess,
			UpdatedAt = DateTime.UtcNow,
		});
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
			try
			{
				Task.Run(() =>
				{
					lock (_plcIoLock)
						PlcClient.ConnectClose();
				}).Wait(TimeSpan.FromSeconds(2));
			}
			catch { }
			PlcClient = null!;
		}
	}

	/// <summary>向 PLC D900 写入值（料号选择：1=料号1, 2=料号2）</summary>
	public void WriteD900(short value)
	{
		var selectedMaterial = value == 2 ? (short)2 : (short)1;
		var materialChanged = SelectedMaterial != selectedMaterial;
		SelectedMaterial = selectedMaterial;
		UpdateSnapshot(snapshot => snapshot with
		{
			SelectedMaterial = SelectedMaterial,
			LeftActual = materialChanged ? 0 : snapshot.LeftActual,
			RightActual = materialChanged ? 0 : snapshot.RightActual,
			UpdatedAt = DateTime.UtcNow,
		});

		if (PlcClient == null || connectResult?.IsSuccess != true)
		{
			_logger.Warn("PLC 未连接，无法写入 D900");
			return;
		}

		OperateResult result;
		lock (_plcIoLock)
			result = PlcClient.Write("D900", value);
		if (result.IsSuccess)
			_logger.Info("PLC 写入 D900={0} 成功", value);
		else
			_logger.Error("PLC 写入 D900={0} 失败: {1}", value, result.Message);
	}

	/// <summary>向 PLC 指定地址写入 float 值</summary>
	public void WriteFloat(string address, float value)
	{
		if (PlcClient == null || connectResult?.IsSuccess != true)
		{
			_logger.Warn("PLC 未连接，无法写入 {0}", address);
			return;
		}

		OperateResult result;
		lock (_plcIoLock)
			result = PlcClient.Write(address, value);
		if (result.IsSuccess)
		{
			UpdateSetValueSnapshot(address, value);
			_logger.Info("PLC 写入 {0}={1} 成功", address, value);
		}
		else
			_logger.Error("PLC 写入 {0}={1} 失败: {2}", address, value, result.Message);
	}

	/// <summary>向 PLC D904 写入 1（台架复位）</summary>
	public void WriteD904()
	{
		if (PlcClient == null || connectResult?.IsSuccess != true)
		{
			_logger.Warn("PLC 未连接，无法写入 D904");
			return;
		}

		OperateResult result;
		lock (_plcIoLock)
			result = PlcClient.Write("D904", (short)1);
		if (result.IsSuccess)
			_logger.Info("PLC 写入 D904=1（台架复位）成功");
		else
			_logger.Error("PLC 写入 D904=1 失败: {0}", result.Message);
	}

	/// <summary>向 PLC D902 写入值（MES 屏蔽：1=屏蔽, 0=关闭）</summary>
	public void WriteD902(short value)
	{
		if (PlcClient == null || connectResult?.IsSuccess != true)
		{
			_logger.Warn("PLC 未连接，无法写入 D902");
			return;
		}

		OperateResult result;
		lock (_plcIoLock)
			result = PlcClient.Write("D902", value);
		if (result.IsSuccess)
		{
			UpdateSnapshot(snapshot => snapshot with
			{
				MesShield = value == 1,
				UpdatedAt = DateTime.UtcNow,
			});
			_logger.Info("PLC 写入 D902={0} 成功", value);
		}
		else
			_logger.Error("PLC 写入 D902={0} 失败: {1}", value, result.Message);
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

		OperateResult result;
		lock (_plcIoLock)
			result = PlcClient.Write("D1000", (short)0);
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

		OperateResult result;
		lock (_plcIoLock)
			result = PlcClient.Write("D1000", (short)1);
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
					var connectTask = Task.Run(() =>
					{
						lock (_plcIoLock)
							return PlcClient.ConnectServer();
					}, ct);
					var timeoutTask = Task.Delay(3000, ct);
					var done = await Task.WhenAny(connectTask, timeoutTask);
					if (done == timeoutTask)
					{
						_logger.Error("PLC 连接超时（3 秒）");
						await Task.Delay(AppConfig.PlcReconnectIntervalMs, ct);
						continue;
					}
					connectResult = connectTask.Result;
					UpdateSnapshot(snapshot => snapshot with
					{
						IsConnected = connectResult?.IsSuccess == true,
						UpdatedAt = DateTime.UtcNow,
					});
					if (connectResult?.IsSuccess != true)
					{
						_logger.Error("PLC 连接失败！{0}", connectResult?.Message ?? "未知错误");
						await Task.Delay(AppConfig.PlcReconnectIntervalMs, ct);
						continue;
					}
					_logger.Info("PLC 重连成功！");
				}

				// ── 过程组：D1000-D1032（33 字） ──
				OperateResult<byte[]> read;
				lock (_plcIoLock)
					read = PlcClient.Read("D1000", 33);
				if (!read.IsSuccess || read.Content == null)
				{
					_logger.Warn("批量读取失败: {0}", read.Message);
					await Task.Delay(AppConfig.PlcPollingIntervalMs, ct);
					continue;
				}

				// 手动解析给 PlcStruct 赋值
				var buf = read.Content;
				ReadStruct.状态控制   = (short)((buf[0]  << 8) | buf[1]);   // D1000
				ReadStruct.压力值1    = ReadBigEndianFloat(buf, 4);          // D1002-D1003
				ReadStruct.压力值2    = ReadBigEndianFloat(buf, 8);          // D1004-D1005
				ReadStruct.压力值3    = ReadBigEndianFloat(buf, 12);         // D1006-D1007
				ReadStruct.压力值4    = ReadBigEndianFloat(buf, 16);         // D1008-D1009
				ReadStruct.压力值OK1  = ReadBigEndianInt16(buf, 20);         // D1010
				ReadStruct.压力值OK2  = ReadBigEndianInt16(buf, 24);         // D1012
				ReadStruct.压力值OK3  = ReadBigEndianInt16(buf, 28);         // D1014
				ReadStruct.压力值OK4  = ReadBigEndianInt16(buf, 32);         // D1016
				ReadStruct.压力值5    = ReadBigEndianFloat(buf, 36);         // D1018-D1019
				ReadStruct.压力值6    = ReadBigEndianFloat(buf, 40);         // D1020-D1021
				ReadStruct.压力值OK5  = ReadBigEndianInt16(buf, 44);         // D1022
				ReadStruct.压力值OK6  = ReadBigEndianInt16(buf, 48);         // D1024
				ReadStruct.压力值7    = ReadBigEndianFloat(buf, 52);         // D1026-D1027
				ReadStruct.压力值8    = ReadBigEndianFloat(buf, 56);         // D1028-D1029
				ReadStruct.压力值OK7  = ReadBigEndianInt16(buf, 60);         // D1030
				ReadStruct.压力值OK8  = ReadBigEndianInt16(buf, 64);         // D1032

				var now = DateTime.UtcNow;
				ReadRealtimeGroup();
				ReadSettingsGroup();
				ReadControlGroup();
				ReadCountGroup();

				UpdateSnapshot(snapshot => snapshot with
				{
					IsConnected = true,
					UpdatedAt = now,
				});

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
							var allTensions = new[]
							{
								ReadStruct.压力值1, ReadStruct.压力值2,
								ReadStruct.压力值3, ReadStruct.压力值4,
								ReadStruct.压力值5, ReadStruct.压力值6,
								ReadStruct.压力值7, ReadStruct.压力值8,
							};
							var allTensionOk = new[]
							{
								ReadStruct.压力值OK1 == 1,
								ReadStruct.压力值OK2 == 1,
								ReadStruct.压力值OK3 == 1,
								ReadStruct.压力值OK4 == 1,
								ReadStruct.压力值OK5 == 1,
								ReadStruct.压力值OK6 == 1,
								ReadStruct.压力值OK7 == 1,
								ReadStruct.压力值OK8 == 1,
							};
							var tensionCount = SelectedMaterial == 2 ? 8 : 4;
							var tensions = allTensions[..tensionCount];
							var tensionOk = allTensionOk[..tensionCount];
							var isOk = status == 2;
							_logger.Info("PLC 检测完成: 料号{0}, {1}, 拉力值=[{2}], OK标志=[{3}]",
								SelectedMaterial, isOk ? "OK" : "NG", string.Join(", ", tensions),
								string.Join(", ", tensionOk.Select(b => b ? "OK" : "NG")));
							OnResultReady?.Invoke(tensions, isOk, tensionOk);
							lock (_plcIoLock)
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

	private void ReadSettingsGroup()
	{
		OperateResult<byte[]> read;
		lock (_plcIoLock)
			read = PlcClient.Read("D2000", 8);
		if (!read.IsSuccess || read.Content == null)
		{
			_logger.Warn("PLC 设定值组读取失败: {0}", read.Message);
			return;
		}

		var buffer = read.Content;
		UpdateSnapshot(snapshot => snapshot with
		{
			Material1LeftSet = ReadBigEndianFloat(buffer, 0),
			Material1RightSet = ReadBigEndianFloat(buffer, 4),
			Material2LeftSet = ReadBigEndianFloat(buffer, 8),
			Material2RightSet = ReadBigEndianFloat(buffer, 12),
			UpdatedAt = DateTime.UtcNow,
		});
	}

	private void ReadControlGroup()
	{
		OperateResult<byte[]> read;
		lock (_plcIoLock)
			read = PlcClient.Read("D900", 5);
		if (!read.IsSuccess || read.Content == null)
		{
			_logger.Warn("PLC 控制组读取失败: {0}", read.Message);
			return;
		}

		var material = ReadBigEndianInt16(read.Content, 0);
		var materialChanged = material is 1 or 2 && material != SelectedMaterial;
		if (material is 1 or 2)
			SelectedMaterial = material;

		UpdateSnapshot(snapshot => snapshot with
		{
			SelectedMaterial = SelectedMaterial,
			LeftActual = materialChanged ? 0 : snapshot.LeftActual,
			RightActual = materialChanged ? 0 : snapshot.RightActual,
			MesShield = ReadBigEndianInt16(read.Content, 4) == 1,
			UpdatedAt = DateTime.UtcNow,
		});
	}

	private void ReadCountGroup()
	{
		OperateResult<byte[]> read;
		lock (_plcIoLock)
			read = PlcClient.Read("D10", 1);
		if (!read.IsSuccess || read.Content == null)
		{
			_logger.Warn("PLC 计数组读取失败: {0}", read.Message);
			return;
		}

		UpdateSnapshot(snapshot => snapshot with
		{
			OkTotal = ReadBigEndianUInt16(read.Content, 0),
			NgTotal = 0,
			UpdatedAt = DateTime.UtcNow,
		});
	}

	private void ReadRealtimeGroup()
	{
		var addresses = GetTensionAddresses(SelectedMaterial);
		OperateResult<byte[]> left;
		OperateResult<byte[]> right;
		lock (_plcIoLock)
		{
			left = PlcClient.Read(addresses.LeftActual, 2);
			right = PlcClient.Read(addresses.RightActual, 2);
		}

		if (!left.IsSuccess || left.Content == null || !right.IsSuccess || right.Content == null)
		{
			_logger.Warn("PLC 料号{0}实时值组读取失败: 左={1}, 右={2}",
				SelectedMaterial, left.Message, right.Message);
			return;
		}

		UpdateSnapshot(snapshot => snapshot with
		{
			SelectedMaterial = SelectedMaterial,
			LeftActual = ReadBigEndianFloat(left.Content, 0),
			RightActual = ReadBigEndianFloat(right.Content, 0),
			UpdatedAt = DateTime.UtcNow,
		});
	}

	private void UpdateSnapshot(Func<PlcSnapshot, PlcSnapshot> update)
	{
		lock (_snapshotLock)
			_snapshot = update(_snapshot);
	}

	private void UpdateSetValueSnapshot(string address, float value)
	{
		UpdateSnapshot(snapshot => address switch
		{
			"D2000" => snapshot with { Material1LeftSet = value, UpdatedAt = DateTime.UtcNow },
			"D2002" => snapshot with { Material1RightSet = value, UpdatedAt = DateTime.UtcNow },
			"D2004" => snapshot with { Material2LeftSet = value, UpdatedAt = DateTime.UtcNow },
			"D2006" => snapshot with { Material2RightSet = value, UpdatedAt = DateTime.UtcNow },
			_ => snapshot,
		});
	}

	private static ushort ReadBigEndianUInt16(byte[] buffer, int offset)
	{
		return (ushort)((buffer[offset] << 8) | buffer[offset + 1]);
	}

	private static short ReadBigEndianInt16(byte[] buffer, int offset)
	{
		return (short)((buffer[offset] << 8) | buffer[offset + 1]);
	}

	/// <summary>FINS 浮点值按字内大端解析。</summary>
	private static float ReadBigEndianFloat(byte[] buffer, int offset)
	{
		if (!BitConverter.IsLittleEndian)
			return BitConverter.ToSingle(buffer, offset);
		var bytes = new byte[4];
		bytes[0] = buffer[offset + 1];
		bytes[1] = buffer[offset + 0];
		bytes[2] = buffer[offset + 3];
		bytes[3] = buffer[offset + 2];
		return BitConverter.ToSingle(bytes, 0);
	}
}
