using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;

namespace ZC.UI;

/// <summary>
/// 非模态 Toast 通知管理器。
/// 替代 MessageBox，通知条目自动 5 秒后消失，不阻塞 UI。
/// </summary>
public static class Notification
{
	/// <summary>所有当前活跃的通知条目，UI 可绑定此集合。</summary>
	public static ObservableCollection<ToastItem> Toasts { get; } = new();

	/// <summary>弹出通知，5 秒后自动消失。</summary>
	public static void Show(Models.UiNotification notification)
	{
		if (Application.Current?.Dispatcher.CheckAccess() != true)
		{
			Application.Current?.Dispatcher.Invoke(() => AddToast(notification));
			return;
		}
		AddToast(notification);
	}

	private static void AddToast(Models.UiNotification notification)
	{
		var toast = new ToastItem(notification);
		Toasts.Insert(0, toast);

		// 5 秒后自动移除
		var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
		timer.Tick += (_, _) =>
		{
			timer.Stop();
			Toasts.Remove(toast);
		};
		timer.Start();
	}
}

/// <summary>Toast 条目 — 包装 UiNotification 供 UI 绑定。</summary>
public class ToastItem
{
	public string Title { get; }
	public string Message { get; }
	public Models.UiMessageType Type { get; }

	public ToastItem(Models.UiNotification n)
	{
		Title = n.Title;
		Message = n.Message;
		Type = n.Type;
	}

	public string Icon => Type switch
	{
		Models.UiMessageType.Success => "✓",
		Models.UiMessageType.Warning => "⚠",
		Models.UiMessageType.Error => "✗",
		_ => "ℹ"
	};

	public string BarColor => Type switch
	{
		Models.UiMessageType.Success => "#27AE60",
		Models.UiMessageType.Warning => "#F39C12",
		Models.UiMessageType.Error => "#E74C3C",
		_ => "#2F80ED"
	};
}
