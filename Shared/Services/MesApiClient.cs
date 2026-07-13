using System.Net.Http;
using System.Text;
using AppZC.Ext.Models;
using Newtonsoft.Json;
using NLog;

namespace AppZC.Services;

/// <summary>
/// MES HTTP API 客户端 —— 封装设备主动调用沪光 MES 的两个接口：
///   1. 条码询问 (snOperatorStartCheck)
///   2. 接收报工数据 (receiveStationData/v2)
/// 内置可配置的重试机制和 MES 日志记录。
/// </summary>
public class MesApiClient
{
	private readonly AppConfig _config;
	private readonly HttpClient _http;
	private readonly Logger _logger = LogManager.GetLogger("MES");

	public MesApiClient(AppConfig config)
	{
		_config = config;

		_http = new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(config.MesHttpTimeoutSec),
		};
		_http.DefaultRequestHeaders.Add("Accept", "application/json");
	}

	/// <summary>当前 MES 基础 URL</summary>
	private string BaseUrl => _config.GetMesBaseUrl();

	// ════════════════════════════════════════════════════════════
	// 条码询问
	// ════════════════════════════════════════════════════════════

	/// <summary>
	/// 询问 MES：条码是否可以在当前工单开工作业。
	/// </summary>
	public async Task<SnCheckResponse> CheckSnAsync(SnCheckRequest request, CancellationToken ct = default)
	{
		var url = BaseUrl + _config.GetSnCheckApiPath();
		return await PostWithRetryAsync<SnCheckRequest, SnCheckResponse>(
			url, request, "条码询问", ct: ct).ConfigureAwait(false);
	}

	// ════════════════════════════════════════════════════════════
	// 报工上报
	// ════════════════════════════════════════════════════════════

	/// <summary>
	/// 上报工站报工数据到 MES。
	/// 返回的 success 表示 MES 是否正确接收。
	/// </summary>
	public async Task<StationDataReportResponse> ReportStationDataAsync(
		StationDataReportRequest request, CancellationToken ct = default)
	{
		var url = BaseUrl + _config.GetStationDataApiPath();
		return await PostWithRetryAsync<StationDataReportRequest, StationDataReportResponse>(
			url, request, "报工上报", ct: ct).ConfigureAwait(false);
	}

	// ════════════════════════════════════════════════════════════
	// 通用 POST + 重试
	// ════════════════════════════════════════════════════════════

	private async Task<TResp> PostWithRetryAsync<TReq, TResp>(
		string url, TReq body, string operation,
		TimeSpan? retryDelay = null, TimeSpan? timeout = null,
		CancellationToken ct = default)
		where TResp : new()
	{
		var maxRetries = _config.MesRetryCount;
		var delay = retryDelay ?? TimeSpan.FromMilliseconds(_config.MesRetryIntervalMs);
		var t = timeout ?? TimeSpan.FromSeconds(_config.MesHttpTimeoutSec);

		for (var attempt = 0; attempt <= maxRetries; attempt++)
		{
			var isRetry = attempt > 0;
			if (isRetry)
			{
				_logger.Warn("[MES] {0} 第 {1}/{2} 次重试，等待 {3}ms ...",
					operation, attempt, maxRetries, (int)delay.TotalMilliseconds);
				try { await Task.Delay(delay, ct).ConfigureAwait(false); }
				catch (OperationCanceledException) { throw; }
			}

			try
			{
				var json = JsonConvert.SerializeObject(body);
				_logger.Info("[MES] {0} 请求 → {1} | body: {2}", operation, url, json);

				var content = new StringContent(json, Encoding.UTF8, "application/json");
				var response = await _http.PostAsync(url, content, ct).ConfigureAwait(false);
				var responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

				_logger.Info("[MES] {0} 响应 ← HTTP {1} | {2}", operation, (int)response.StatusCode, responseBody);

				if (response.IsSuccessStatusCode)
				{
					var result = JsonConvert.DeserializeObject<TResp>(responseBody);
					return result ?? new TResp();
				}

				_logger.Warn("[MES] {0} 失败: HTTP {1}", operation, (int)response.StatusCode);
			}
			catch (TaskCanceledException)
			{
				_logger.Warn("[MES] {0} 超时（{1}ms）", operation, (int)t.TotalMilliseconds);
			}
			catch (HttpRequestException ex)
			{
				_logger.Error(ex, "[MES] {0} 网络异常: {1}", operation, ex.Message);
			}
			catch (Exception ex)
			{
				_logger.Error(ex, "[MES] {0} 未知异常: {1}", operation, ex.Message);
			}
		}

		_logger.Error("[MES] {0} 全部 {1} 次尝试失败", operation, maxRetries + 1);
		return new TResp();
	}

	public void Dispose()
	{
		_http?.Dispose();
	}
}
