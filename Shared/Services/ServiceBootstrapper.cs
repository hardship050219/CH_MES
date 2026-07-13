using NLog;

namespace AppZC.Services;

/// <summary>
/// 后台服务启动器 —— 集中管理所有 IBackgroundService 的生命周期。
/// 启动时按注册顺序依次 Initialize → Start，退出时 StopAll → Dispose。
/// </summary>
public static class ServiceBootstrapper
{
	private static readonly Logger Logger = LogManager.GetLogger("ZIT-APP");
	private static readonly List<IBackgroundService> Services = [];

	/// <summary>已注册的服务列表（只读）</summary>
	public static IReadOnlyList<IBackgroundService> Registered => Services.AsReadOnly();

	/// <summary>注册一个服务。注册后需调用 StartAll() 才会启动。</summary>
	public static void Register(IBackgroundService service)
	{
		Services.Add(service);
		Logger.Debug("  已注册后台服务: {0}", service.Name);
	}

	/// <summary>依次启动所有已注册服务（先 Initialize 再 Start）。单个失败不阻止其他服务启动。</summary>
	public static void StartAll()
	{
		foreach (var svc in Services)
		{
			var sw = System.Diagnostics.Stopwatch.StartNew();
			try
			{
				svc.Initialize();
				svc.Start();
				sw.Stop();
				Logger.Debug("  {0,-16} 已启动 ({1}ms)", svc.Name, sw.ElapsedMilliseconds);
			}
			catch (Exception ex)
			{
				sw.Stop();
				Logger.Error(ex, "  {0,-16} 启动失败 ({1}ms)，继续启动剩余服务", svc.Name, sw.ElapsedMilliseconds);
			}
		}
	}

	/// <summary>依次停止所有服务（先 StopAsync 再 Dispose）</summary>
	public static async Task StopAllAsync()
	{
		Services.Reverse(); // 反向停止
		foreach (var svc in Services)
		{
			try
			{
				Logger.Debug("  正在停止 {0} ...", svc.Name);
				await svc.StopAsync().ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				Logger.Warn(ex, "  停止 {0} 时出错，已忽略", svc.Name);
			}
			finally
			{
				(svc as IDisposable)?.Dispose();
			}
		}
	}
}
