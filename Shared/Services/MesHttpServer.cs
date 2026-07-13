using System.IO;
using System.Net;
using System.Text;
using AppZC.Ext.Models;
using Newtonsoft.Json;
using NLog;

namespace AppZC.Services;

/// <summary>
/// MES HTTP 服务端 —— 内嵌 HTTP 监听器，实现 IBackgroundService。
/// 接收沪光 MES 下发的派工单（任务传输接口），MES → 设备方向。
/// 
/// 监听地址: 由 MesCallbackUrl 配置（如 http://E_SW_0600_003.kshg:8094/receiveOrder）
/// </summary>
public class MesHttpServer : IBackgroundService, IDisposable
{
	private readonly Logger _logger = LogManager.GetLogger("MES");
	private readonly AppConfig _config;
	private HttpListener? _listener;
	private CancellationTokenSource? _cts;
	private Task? _mainTask;
	private bool _disposed;

	public string Name => "MES-HTTP-Server";

	/// <summary>
	/// 当前是否忙线（已有派工单在处理且未清线）。
	/// 外部通过 MesIntegrationService 设置。
	/// </summary>
	public bool IsBusy { get; set; }

	/// <summary>当接收到有效派工单时触发。订阅者负责处理业务逻辑。</summary>
	public event Action<DispatchOrderRequest>? OnDispatchOrderReceived;

	public MesHttpServer(AppConfig config)
	{
		_config = config;
	}

	/// <summary>HTTP 服务是否已成功启动并监听</summary>
	public bool IsRunning { get; private set; }

	public void Initialize()
	{
		_listener = new HttpListener();

		// 主前缀：MES 回调地址
		var prefix = _config.MesCallbackUrl.TrimEnd('/') + "/";
		_listener.Prefixes.Add(prefix);
		_logger.Info("[MES-HTTP] 监听: {0}", prefix);

		// 额外加 localhost 前缀方便本机浏览器测试
		var uri = new Uri(prefix);
		var localPrefix = $"http://localhost:{uri.Port}{uri.AbsolutePath}";
		if (!localPrefix.EndsWith("/")) localPrefix += "/";
		_listener.Prefixes.Add(localPrefix);
		_logger.Info("[MES-HTTP] 监听: {0}", localPrefix);
	}

	public void Start()
	{
		if (_listener == null)
			throw new InvalidOperationException("HttpListener 未初始化，请先调用 Initialize()");

		try
		{
			_listener.Start();
			IsRunning = true;
			_logger.Info("[MES-HTTP] 已启动，等待 MES 派工单 ...");
		}
		catch (HttpListenerException ex) when (ex.ErrorCode == 5) // 拒绝访问
		{
			_logger.Warn("[MES-HTTP] 启动失败: 权限不足。请以管理员身份运行，或用 netsh 注册 URL: " +
				"netsh http add urlacl url={0} user=Everyone",
				_config.MesCallbackUrl.TrimEnd('/') + "/");
			IsRunning = false;
			// 不抛异常，让应用继续运行，MES 任务接收功能不可用
			return;
		}
		catch (HttpListenerException ex)
		{
			_logger.Warn("[MES-HTTP] 启动失败: {0} (ErrorCode={1})", ex.Message, ex.ErrorCode);
			IsRunning = false;
			return;
		}

		_cts = new CancellationTokenSource();
		_mainTask = Task.Run(() => ListenLoop(_cts.Token));
	}

	public async Task StopAsync()
	{
		_cts?.Cancel();
		if (_listener?.IsListening == true)
			_listener.Stop();

		if (_mainTask != null && !_mainTask.IsCompleted)
		{
			try { await Task.WhenAny(_mainTask, Task.Delay(3000)).ConfigureAwait(false); }
			catch { /* 强制退出 */ }
		}
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;

		_cts?.Cancel();
		try { _listener?.Stop(); } catch { }
		try { _listener?.Close(); } catch { }
		_cts?.Dispose();
		_cts = null;
	}

	// ── 主监听循环 ──

	private async Task ListenLoop(CancellationToken ct)
	{
		while (!ct.IsCancellationRequested && _listener?.IsListening == true)
		{
			try
			{
				var contextTask = _listener.GetContextAsync();
				// HttpListener.GetContextAsync 不支持 CancellationToken 直接取消，
				// 通过 Task.WhenAny + 延迟来响应取消。
				var completed = await Task.WhenAny(contextTask, Task.Delay(-1, ct)).ConfigureAwait(false);
				if (completed != contextTask)
					break; // 取消信号

				var ctx = contextTask.Result;
				// 不阻塞当前循环，异步处理请求
				_ = Task.Run(() => HandleRequestAsync(ctx), CancellationToken.None);
			}
			catch (OperationCanceledException)
			{
				break;
			}
			catch (HttpListenerException) when (ct.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				_logger.Error(ex, "[MES-HTTP] 监听异常: {0}", ex.Message);
			}
		}

		_logger.Info("[MES-HTTP] 监听循环已退出");
	}

	// ── 请求处理 ──

	private async Task HandleRequestAsync(HttpListenerContext ctx)
	{
		var requestTime = DateTime.Now;
		_logger.Info("[MES-HTTP] 收到请求 {0} {1} 来自 {2}",
			ctx.Request.HttpMethod, ctx.Request.Url, ctx.Request.RemoteEndPoint);

		try
		{
			// GET: 健康检查（浏览器可直接访问验证服务是否运行）
			if (ctx.Request.HttpMethod == "GET")
			{
				await WriteJsonAsync(ctx, 200, new { status = "running", busy = IsBusy, dispatch = IsBusy ? "生产中" : "空闲" }).ConfigureAwait(false);
				return;
			}

			// 仅接受 POST 提交派工单
			if (ctx.Request.HttpMethod != "POST")
			{
				await WriteResponseAsync(ctx, 405, new DispatchOrderResponse
				{
					Success = false,
					Code = -1,
					Message = "仅支持 GET/POST 请求",
				}).ConfigureAwait(false);
				return;
			}

			// 读取 Body
			string body;
			using (var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
			{
				body = await reader.ReadToEndAsync().ConfigureAwait(false);
			}

			_logger.Info("[MES-HTTP] 请求体: {0}", body);

			DispatchOrderRequest? order;
			try
			{
				order = JsonConvert.DeserializeObject<DispatchOrderRequest>(body);
			}
			catch (JsonException ex)
			{
				_logger.Warn("[MES-HTTP] JSON 解析失败: {0}", ex.Message);
				await WriteResponseAsync(ctx, 400, new DispatchOrderResponse
				{
					Success = false,
					Code = -2,
					Message = "JSON 格式错误",
				}).ConfigureAwait(false);
				return;
			}

			if (order == null || string.IsNullOrWhiteSpace(order.DispatchNo))
			{
				await WriteResponseAsync(ctx, 400, new DispatchOrderResponse
				{
					Success = false,
					Code = -3,
					Message = "缺少派工单号",
				}).ConfigureAwait(false);
				return;
			}

			// 防呆：忙线时拒绝接收新任务
			if (IsBusy)
			{
				_logger.Warn("[MES-HTTP] 设备忙线，拒绝派工单 {0}", order.DispatchNo);
				await WriteResponseAsync(ctx, 200, new DispatchOrderResponse
				{
					Success = false,
					Code = -10,
					Message = "设备正在作业中，请清线后再派工",
				}).ConfigureAwait(false);
				return;
			}

			// 成功接收
			_logger.Info("[MES-HTTP] 接收派工单 {0} 成功", order.DispatchNo);
			await WriteResponseAsync(ctx, 200, new DispatchOrderResponse
			{
				Success = true,
				Code = 0,
				Message = $"派工单{order.DispatchNo} 已接收",
			}).ConfigureAwait(false);

			// 通知外部订阅者
			OnDispatchOrderReceived?.Invoke(order);
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "[MES-HTTP] 处理请求异常");
			try
			{
				await WriteResponseAsync(ctx, 500, new DispatchOrderResponse
				{
					Success = false,
					Code = -99,
					Message = "设备内部异常",
				}).ConfigureAwait(false);
			}
			catch { /* 响应发送失败也无能为力 */ }
		}
	}

	private static async Task WriteJsonAsync(HttpListenerContext ctx, int httpCode, object body)
	{
		var json = JsonConvert.SerializeObject(body);
		var buffer = Encoding.UTF8.GetBytes(json);
		ctx.Response.StatusCode = httpCode;
		ctx.Response.ContentType = "application/json; charset=utf-8";
		ctx.Response.ContentLength64 = buffer.Length;
		await ctx.Response.OutputStream.WriteAsync(buffer).ConfigureAwait(false);
		ctx.Response.Close();
	}

	private static async Task WriteResponseAsync(HttpListenerContext ctx, int httpCode, DispatchOrderResponse body)
	{
		var json = JsonConvert.SerializeObject(body);
		var buffer = Encoding.UTF8.GetBytes(json);

		ctx.Response.StatusCode = httpCode;
		ctx.Response.ContentType = "application/json; charset=utf-8";
		ctx.Response.ContentLength64 = buffer.Length;

		await ctx.Response.OutputStream.WriteAsync(buffer).ConfigureAwait(false);
		ctx.Response.Close();
	}
}
