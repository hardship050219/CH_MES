using System.Collections.Concurrent;
using AppZC.Ext.Models;
using AppZC.Models.DB;
using NLog;
using SqlSugar;

namespace AppZC.Services;

/// <summary>
/// MES 集成调度服务 —— 协调整个 MES 对接流程。
/// 
/// 实现 IBackgroundService，负责：
///   1. 托管 MesHttpServer（接收 MES 派工单）
///   2. 暴露 MesApiClient（条码询问、报工上报）
///   3. 管理设备忙/闲状态（防呆）
///   4. 报工失败重试队列（内存）
///   5. 派工单数据库存储 & 数量扣减
///   6. 对外提供统一 API 供 PLC 服务 / UI 调用
///
/// 完整流程：MES 派单 → 设备问条码 → 条码 OK → 生产 → 报工上报 → 数量-1
/// </summary>
public class MesIntegrationService : IBackgroundService, IDisposable
{
	private readonly Logger _logger = LogManager.GetLogger("MES");
	private readonly AppConfig _config;
	private readonly DatabaseService _db;

	private readonly MesHttpServer _httpServer;
	private readonly MesApiClient _apiClient;
	private readonly TraceFileStorage _fileStorage;

	/// <summary>报工失败队列（内存），用于二次上传</summary>
	private readonly ConcurrentQueue<StationDataReportRequest> _failedReports = new();

	private CancellationTokenSource? _retryCts;
	private Task? _retryTask;
	private bool _disposed;

	public string Name => "MES-Integration";

	// ── 外部可查询状态 ──

	/// <summary>当前派工单号（null = 空闲）</summary>
	public string? CurrentDispatchNo => _currentOrder?.DispatchNo;

	/// <summary>当前条码</summary>
	public string? CurrentSN { get; set; }

	/// <summary>设备是否忙线（防呆）</summary>
	public bool IsBusy => _currentOrder != null;

	/// <summary>当前派工单（公开只读，供 MainVM 初始化读取）</summary>
	public DispatchOrderRequest? CurrentOrder => _currentOrder;

	/// <summary>MES 下发的完整派工单</summary>
	private DispatchOrderRequest? _currentOrder;

	/// <summary>报工失败队列数量</summary>
	public int FailedReportCount => _failedReports.Count;

	// ── 对外事件 ──

	/// <summary>收到新派工单时触发</summary>
	public event Action<DispatchOrderRequest>? OnOrderReceived;

	/// <summary>报工失败时触发（用于 UI 弹窗报警）</summary>
	public event Action<string>? OnReportFailed;

	public MesIntegrationService(AppConfig config, DatabaseService db)
	{
		_config = config;
		_db = db;
		_httpServer = new MesHttpServer(config);
		_apiClient = new MesApiClient(config);
		_fileStorage = new TraceFileStorage(config);
	}

	// ════════════════════════════════════════════════════════════
	// IBackgroundService 生命周期
	// ════════════════════════════════════════════════════════════

	public void Initialize()
	{
		_httpServer.Initialize();

		// 订阅派工单接收事件
		_httpServer.OnDispatchOrderReceived += OnDispatchOrderReceived;
	}

	public void Start()
	{
		_httpServer.Start();

		// 恢复上次未完成的派工单
		RestoreLastOrder();

		// 启动失败重试后台任务
		_retryCts = new CancellationTokenSource();
		_retryTask = Task.Run(() => RetryLoop(_retryCts.Token));

		_logger.Info("[MES-Integration] 已启动（环境: {0}, 设备: {1}）",
			_config.MesEnvironment, _config.EquipmentCode);
	}

	/// <summary>恢复最近一条未完成的派工单（Status=0）</summary>
	private void RestoreLastOrder()
	{
		try
		{
			var order = _db.Client.Queryable<DispatchOrder>()
				.Where(d => d.Status == 0)
				.OrderByDescending(d => d.ReceivedAt)
				.First();

			if (order != null && order.RemainingQuantity > 0)
			{
				_currentOrder = new DispatchOrderRequest
				{
					DispatchNo = order.DispatchNo,
					OrderNo = order.OrderNo,
					MaterialNo = order.MaterialNo,
					ProcessCode = order.ProcessCode,
					EquipmentCode = order.EquipmentCode,
					OperatorNo = order.OperatorNo,
					WorkingTime = order.WorkingTime,
					DispatchQuantity = order.DispatchQuantity,
					TransNo = order.TransNo,
					Checksum = order.Checksum,
					DispatchTime = order.DispatchTime,
				};
				_httpServer.IsBusy = true;
				_logger.Info("[MES-Integration] 恢复未完成派工单: {0}, 剩余: {1}/{2}",
					order.DispatchNo, order.RemainingQuantity, order.DispatchQuantity);
				OnOrderReceived?.Invoke(_currentOrder);
			}
		}
		catch (Exception ex)
		{
			_logger.Debug("[MES-Integration] 无未完成派工单需要恢复 ({0})", ex.Message);
		}
	}

	public async Task StopAsync()
	{
		_retryCts?.Cancel();
		await _httpServer.StopAsync().ConfigureAwait(false);

		if (_retryTask != null && !_retryTask.IsCompleted)
		{
			try { await Task.WhenAny(_retryTask, Task.Delay(3000)).ConfigureAwait(false); }
			catch { }
		}
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;

		_retryCts?.Cancel();
		_retryCts?.Dispose();
		_httpServer.Dispose();
		_apiClient.Dispose();
	}

	// ════════════════════════════════════════════════════════════
	// 派工单接收处理（MES → 设备）
	// ════════════════════════════════════════════════════════════

	private void OnDispatchOrderReceived(DispatchOrderRequest order)
	{
		_currentOrder = order;
		_httpServer.IsBusy = true;

		_logger.Info("[MES-Integration] 新派工单: {0}, 物料: {1}, 工序: {2}, 设备: {3}, 操作员: {4}",
			order.DispatchNo, order.MaterialNo, order.ProcessCode,
			order.EquipmentCode, order.OperatorNo);

		// ── 存入数据库 ──
		try
		{
			var existing = _db.Client.Queryable<DispatchOrder>()
				.Where(d => d.DispatchNo == order.DispatchNo).First();
			if (existing != null)
			{
				existing.RemainingQuantity = order.DispatchQuantity;
				existing.Status = 0;
				_db.Client.Updateable(existing).ExecuteCommand();
				_logger.Info("[DB] 更新派工单: {0}, 数量: {1}", order.DispatchNo, order.DispatchQuantity);
			}
			else
			{
				var record = new DispatchOrder
				{
					DispatchNo = order.DispatchNo,
					OrderNo = order.OrderNo,
					MaterialNo = order.MaterialNo,
					ProcessCode = order.ProcessCode,
					EquipmentCode = order.EquipmentCode,
					OperatorNo = order.OperatorNo,
					WorkingTime = order.WorkingTime,
					DispatchQuantity = order.DispatchQuantity,
					RemainingQuantity = order.DispatchQuantity,
					TransNo = order.TransNo,
					Checksum = order.Checksum,
					DispatchTime = order.DispatchTime,
					ReceivedAt = DateTime.Now,
					Status = 0,
				};
				_db.Client.Insertable(record).ExecuteCommand();
				_logger.Info("[DB] 新增派工单: {0}, 数量: {1}", order.DispatchNo, order.DispatchQuantity);
			}
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "[DB] 保存派工单失败: {0}", order.DispatchNo);
		}

		OnOrderReceived?.Invoke(order);
	}

	// ════════════════════════════════════════════════════════════
	// 公开 API —— 条码询问（设备 → MES）
	// ════════════════════════════════════════════════════════════

	/// <summary>
	/// 询问 MES：条码是否可以开工作业。
	/// 仅当返回 success=true 时才能继续。
	/// </summary>
	public async Task<(bool Ok, string Message)> CheckSnAsync(
		string sn, CancellationToken ct = default)
	{
		if (_currentOrder == null)
			return (false, "无当前派工单，无法询问条码");

		var request = new SnCheckRequest
		{
			SN = sn,
			DispatchNo = _currentOrder.DispatchNo,
			MaterialNo = _currentOrder.MaterialNo,
			EquipmentCode = _currentOrder.EquipmentCode,
			OperatorNo = _currentOrder.OperatorNo,
			ReportVendor = _config.ReportVendor,
			LineName = _config.LineName,
			ProductionLine = _config.ProductionLine,
			ProjectName = _config.ProjectName,
		};

		var result = await _apiClient.CheckSnAsync(request, ct).ConfigureAwait(false);

		if (result.Success)
		{
			CurrentSN = sn;
			_logger.Info("[MES-Integration] 条码 {0} 询问 OK", sn);
			return (true, result.Message);
		}

		_logger.Warn("[MES-Integration] 条码 {0} 询问失败: [{1}] {2}", sn, result.Code, result.Message);
		return (false, $"[{result.Code}] {result.Message}");
	}

	// ════════════════════════════════════════════════════════════
	// 公开 API —— 报工上报（设备 → MES）
	// ════════════════════════════════════════════════════════════

	/// <summary>
	/// 从 PLC 拉力值 + 配置构建报工请求，并上报 MES。
	/// tensionValues 顺序对应 TensionAttrNames 配置。
	/// overallResult: PLC 给出的总体 OK/NG 判定。
	/// </summary>
	public async Task<(bool Ok, string Message)> ReportWithTensionAsync(
		string sn,
		float[] tensionValues,
		bool overallResult,
		string[]? imgFiles = null,
		int goodPieces = 0, int ngPieces = 0,
		bool[]? tensionOkFlags = null,
		CancellationToken ct = default)
	{
		if (_currentOrder == null)
			return (false, "无当前派工单，无法报工");

		var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

		// ── 构建 checkData ──
		var checkData = new CheckData
		{
			
		};

		// 拉力1-4沿用原有槽位，料号2的拉力5-8使用扩展槽位12-15。
		var baseTensionCount = Math.Min(4, tensionValues.Length);
		for (var i = 0; i < baseTensionCount; i++)
			SetTensionCheckData(checkData, i + 1, i, tensionValues[i]);

		var extendedTensionCount = Math.Min(8, tensionValues.Length);
		for (var i = 4; i < extendedTensionCount; i++)
			SetTensionCheckData(checkData, 12 + i - 4, i, tensionValues[i]);

		// 报工时间、条码、操作人员
		checkData.SetAttrName(5, "报工时间");
		checkData.SetAttrValue(5, now);
		checkData.SetAttrName(6, "报工条码");
		checkData.SetAttrValue(6, sn);
		checkData.SetAttrName(7, "操作人员");
		checkData.SetAttrValue(7, _currentOrder?.OperatorNo);

		// 拉力1-4结果沿用槽位8-11；料号2的拉力5-8结果使用槽位16-19。
		if (tensionOkFlags != null)
		{
			var baseResultCount = Math.Min(4, tensionOkFlags.Length);
			for (var i = 0; i < baseResultCount; i++)
				SetTensionResultCheckData(checkData, 8 + i, i, tensionOkFlags[i]);

			var extendedResultCount = Math.Min(8, tensionOkFlags.Length);
			for (var i = 4; i < extendedResultCount; i++)
				SetTensionResultCheckData(checkData, 16 + i - 4, i, tensionOkFlags[i]);
		}

		// ── 构建请求 ──
		var request = new StationDataReportRequest
		{
			SN = sn,
			DispatchNo = _currentOrder.DispatchNo,
			EquipmentCode = _currentOrder.EquipmentCode,
			OperatorNo = _currentOrder.OperatorNo,
			ReportVendor = _config.ReportVendor,
			ProjectName = _config.ProjectName,
			ProductionLine = _config.ProductionLine,
			LineName = _config.LineName,
			CheckResult = overallResult ? "OK" : "NG",
			CreateTime = now,
			StationData =
			[
				new StationDataItem
				{
					StationNo = 1,
					StationCode = _config.StationCode,
					StationName = _config.StationName,
					CheckResult = overallResult ? "OK" : "NG",
					CreateTime = now,
					CheckData = checkData,
				},
			],
		};

		// ── 异常提报（可选） ──
		if (_config.EnableDefectReport && !overallResult)
		{
			request.DefectCode = _config.DefectCode;
			request.DefectName = _config.DefectName;
			request.DefectDescription = _config.DefectDescription;
			request.DefectTrackingCard = _config.DefectTrackingCard;
		}

		// ── 附加字段 ──
		if (goodPieces > 0 || ngPieces > 0)
		{
			request.AdditionalFields = [];
			if (goodPieces > 0)
				request.AdditionalFields.Add(new AdditionalField { Label = "良品数量", FieldName = "goodPieces", FieldValue = goodPieces.ToString() });
			if (ngPieces > 0)
				request.AdditionalFields.Add(new AdditionalField { Label = "不良品数", FieldName = "ngPieces", FieldValue = ngPieces.ToString() });
		}

		var (ok, msg) = await ReportStationDataAsync(request, ct).ConfigureAwait(false);

		// ── 保存生产结果到数据库 ──
		SaveProductionResult(sn, tensionValues, overallResult, ok);

		// 报工成功后扣减剩余数量，并清空当前条码以允许重新扫码
		if (ok)
		{
			DecrementRemaining();
			CurrentSN = null;
		}

		return (ok, msg);
	}

	private void SetTensionCheckData(CheckData checkData, int slot, int tensionIndex, float value)
	{
		var attrName = tensionIndex < _config.TensionAttrNames.Length
			? _config.TensionAttrNames[tensionIndex]
			: $"拉力值{tensionIndex + 1}(N)";
		checkData.SetAttrName(slot, attrName);
		checkData.SetAttrValue(slot, value.ToString("F6"));
	}

	private static void SetTensionResultCheckData(CheckData checkData, int slot, int tensionIndex, bool isOk)
	{
		checkData.SetAttrName(slot, $"拉力值{tensionIndex + 1}(OK/NG)");
		checkData.SetAttrValue(slot, isOk ? "OK" : "NG");
	}

	/// <summary>保存生产检测结果到数据库</summary>
	private void SaveProductionResult(string sn, float[] pressures, bool isOk, bool reported)
	{
		try
		{
			var record = new ProductionResult
			{
				SN = sn,
				DispatchNo = CurrentDispatchNo ?? "-",
				MaterialNo = _currentOrder?.MaterialNo ?? "-",
				EquipmentCode = _currentOrder?.EquipmentCode ?? _config.EquipmentCode,
				OperatorNo = _currentOrder?.OperatorNo ?? "-",
				StationCode = _config.StationCode,
				CheckResult = isOk ? "OK" : "NG",
				TensionCount = Math.Min(8, pressures.Length),
				Pressure1 = pressures.Length > 0 ? pressures[0] : 0,
				Pressure2 = pressures.Length > 1 ? pressures[1] : 0,
				Pressure3 = pressures.Length > 2 ? pressures[2] : 0,
				Pressure4 = pressures.Length > 3 ? pressures[3] : 0,
				Pressure5 = pressures.Length > 4 ? pressures[4] : 0,
				Pressure6 = pressures.Length > 5 ? pressures[5] : 0,
				Pressure7 = pressures.Length > 6 ? pressures[6] : 0,
				Pressure8 = pressures.Length > 7 ? pressures[7] : 0,
				ReportedToMes = reported,
				CreatedAt = DateTime.Now,
			};
			_db.Client.Insertable(record).ExecuteCommand();
			_logger.Info("[DB] 保存生产结果: SN={0}, 结果={1}, 报工={2}",
				sn, record.CheckResult, reported ? "成功" : "失败");
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "[DB] 保存生产结果失败: SN={0}", sn);
		}
	}

	/// <summary>每次 PLC 报工成功后，派工单剩余数量 -1</summary>
	private void DecrementRemaining()
	{
		try
		{
			var order = _db.Client.Queryable<DispatchOrder>()
				.Where(d => d.DispatchNo == CurrentDispatchNo).First();
			if (order != null)
			{
				order.RemainingQuantity = Math.Max(0, order.RemainingQuantity - 1);
				if (order.RemainingQuantity <= 0)
				{
					order.Status = 1; // 已完成
					order.FinishedAt = DateTime.Now;
				}
				_db.Client.Updateable(order).ExecuteCommand();
				_logger.Info("[DB] 派工单 {0} 剩余数量: {1}/{2}",
					order.DispatchNo, order.RemainingQuantity, order.DispatchQuantity);
			}
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "[DB] 扣减数量失败");
		}
	}

	/// <summary>
	/// 上报工站数据到 MES（通用入口，传已构建好的 request）。
	/// 失败时自动加入重试队列并触发报警事件。
	/// </summary>
	public async Task<(bool Ok, string Message)> ReportStationDataAsync(
		StationDataReportRequest request, CancellationToken ct = default)
	{
		// 自动填充厂商标识
		request.ReportVendor ??= _config.ReportVendor;
		request.EquipmentCode ??= _currentOrder?.EquipmentCode ?? _config.EquipmentCode;
		request.ProjectName ??= _config.ProjectName;
		request.ProductionLine ??= _config.ProductionLine;
		request.LineName ??= _config.LineName;

		_logger.Info("[MES-Integration] 上报工站数据: SN={0}, 派工单={1}, 工站数={2}, 结果={3}",
			request.SN, request.DispatchNo, request.StationData.Count, request.CheckResult);

		var result = await _apiClient.ReportStationDataAsync(request, ct).ConfigureAwait(false);

		if (result.Success)
		{
			_logger.Info("[MES-Integration] 报工成功: {0}", result.Message);
			return (true, result.Message);
		}

		// 报工失败 → 入队列 + 报警
		_logger.Error("[MES-Integration] 报工失败: [{0}] {1}", result.Code, result.Message);
		_failedReports.Enqueue(request);

		var alertMsg = $"报工失败！条码:{request.SN} 原因:{result.Message}";
		OnReportFailed?.Invoke(alertMsg);

		return (false, result.Message);
	}

	// ════════════════════════════════════════════════════════════
	// 公开 API —— 清线
	// ════════════════════════════════════════════════════════════

	/// <summary>
	/// 清线：重置当前派工单/条码，允许接收新任务。
	/// </summary>
	public void ClearLine()
	{
		_logger.Info("[MES-Integration] 清线: 派工单={0}, 条码={1}", CurrentDispatchNo, CurrentSN);

		// ── 更新 DB 清线时间 ──
		try
		{
			var order = _db.Client.Queryable<DispatchOrder>()
				.Where(d => d.DispatchNo == CurrentDispatchNo).First();
			if (order != null)
			{
				order.Status = 2;
				order.ClearedAt = DateTime.Now;
				_db.Client.Updateable(order).ExecuteCommand();
				_logger.Info("[DB] 派工单 {0} 已清线", order.DispatchNo);
			}
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "[DB] 清线记录失败");
		}

		_currentOrder = null;
		CurrentSN = null;
		_httpServer.IsBusy = false;
	}

	// ════════════════════════════════════════════════════════════
	// 公开 API —— 失败重试队列
	// ════════════════════════════════════════════════════════════

	/// <summary>手动触发重试所有失败报工</summary>
	public async Task RetryFailedReportsAsync(CancellationToken ct = default)
	{
		while (_failedReports.TryDequeue(out var report))
		{
			_logger.Info("[MES-Integration] 重试失败报工: SN={0}", report.SN);
			var result = await _apiClient.ReportStationDataAsync(report, ct).ConfigureAwait(false);
			if (!result.Success)
			{
				// 仍然失败，放回队列
				_failedReports.Enqueue(report);
				_logger.Warn("[MES-Integration] 重试仍失败: {0}", result.Message);
				break;
			}
			_logger.Info("[MES-Integration] 重试成功: SN={0}", report.SN);
		}
	}

	// ── 后台定时重试 ──

	private async Task RetryLoop(CancellationToken ct)
	{
		while (!ct.IsCancellationRequested)
		{
			try
			{
				await Task.Delay(TimeSpan.FromMilliseconds(_config.MesRetryIntervalMs * 2), ct).ConfigureAwait(false);
			}
			catch (OperationCanceledException) { break; }

			if (!_failedReports.IsEmpty)
			{
				_logger.Info("[MES-Integration] 后台自动重试 {0} 条失败报工", _failedReports.Count);
				await RetryFailedReportsAsync(ct).ConfigureAwait(false);
			}
		}
	}

	// ════════════════════════════════════════════════════════════
	// 公开 API —— 文件存储
	// ════════════════════════════════════════════════════════════

	/// <summary>存储追溯文件，返回 MES 规范路径</summary>
	public Task<string?> StoreTraceFileAsync(
		string sourceFilePath,
		string yearMonth,
		string dispatchNo,
		string lineCode,
		string stationCode,
		string? targetFileName = null)
	{
		return _fileStorage.StoreAsync(
			sourceFilePath,
			_config.ReportVendor,
			yearMonth,
			dispatchNo,
			lineCode,
			stationCode,
			targetFileName);
	}
}
