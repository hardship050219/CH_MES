using System.Windows.Threading;
using ZC.Mvvm;
using ZC.UI.Models;

namespace AppZC.UI;

[AddToIOC(Lifetime = LifetimeType.Singleton, AliasMapTo = [typeof(IAppStartUpVM)])]
public partial class AppStartUpVM : ZC.Mvvm.ObservableObject, IAppStartUpVM
{
	public Rect WindowSize { get; set; }

	public (double MaxProcess, int UseTimeOfMs, DateTime SetTime) ProcessInfo { get; set; }

	private DispatcherTimer? UpdateTimerHandle { get; set; }

	[ZC.Mvvm.ObservableProperty] private double _progress = 0;

	public event Func<Task>? OnCompleted;
	public bool IsCompleted { get; private set; } = false;

	public void SetProgress(double maxProgress, int totalTime)
	{
		if (UpdateTimerHandle == null)
			Start();
		ProcessInfo = (maxProgress, totalTime, DateTime.Now);
	}

	private void Start()
	{
		UpdateTimerHandle?.Stop();
		UpdateTimerHandle = new DispatcherTimer(TimeSpan.FromMilliseconds(30),
			DispatcherPriority.Normal, OnUpdate, Dispatcher.CurrentDispatcher);
		UpdateTimerHandle.Start();
	}

	private void OnUpdate(object? sender, EventArgs e)
	{
		var elapsedTimeMs = (DateTime.Now - ProcessInfo.SetTime).TotalMilliseconds;
		var targetProgress = ProcessInfo.MaxProcess * elapsedTimeMs / ProcessInfo.UseTimeOfMs;
		if (Progress < targetProgress && Progress < ProcessInfo.MaxProcess)
		{
			Progress = Math.Min(targetProgress, ProcessInfo.MaxProcess);
			return;
		}

		if (Progress < 100)
			return;

		UpdateTimerHandle?.Stop();
		UpdateTimerHandle = null;
		IsCompleted = true;
		OnCompleted?.Invoke();
	}
}
