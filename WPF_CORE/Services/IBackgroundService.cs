namespace AppZC.Services;

/// <summary>
/// 后台服务接口。实现此接口的服务会被 ServiceBootstrapper 自动管理生命周期。
/// 
/// 生命周期：Initialize() → Start() → [运行中] → StopAsync() → Dispose()
/// </summary>
public interface IBackgroundService
{
	/// <summary>服务名称，用于日志</summary>
	string Name { get; }

	/// <summary>初始化（建立连接、加载配置等），同步完成</summary>
	void Initialize();

	/// <summary>启动主循环，不阻塞。应在内部 Task.Run 或 async void 中运行</summary>
	void Start();

	/// <summary>停止服务，等待主循环退出</summary>
	Task StopAsync();
}
