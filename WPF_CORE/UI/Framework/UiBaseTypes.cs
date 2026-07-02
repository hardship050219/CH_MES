using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;

namespace ZC.UI
{
	/// <summary>WPF 替代 Avalonia 版 ApplicationView</summary>
	public class ApplicationView : UserControl
	{
		public FrameworkElement? TopLevelView => _topLevelView;
		private FrameworkElement? _topLevelView;

		public FrameworkElement? NotificationManager => _notificationManager;
		private FrameworkElement? _notificationManager;

		public FrameworkElement? ToastManager => _toastManager;
		private FrameworkElement? _toastManager;

		public FrameworkElement? DialogManager => _dialogManager;
		private FrameworkElement? _dialogManager;

		public void SetTopLevelView(FrameworkElement element) => _topLevelView = element;
		public void SetNotificationManager(FrameworkElement element) => _notificationManager = element;
		public void SetToastManager(FrameworkElement element) => _toastManager = element;
		public void SetDialogManager(FrameworkElement element) => _dialogManager = element;
	}

	/// <summary>WPF 替代 Avalonia 版 UiView</summary>
	public class UiView : UserControl
	{
		public static readonly DependencyProperty ShowBackgroundContentProperty =
			DependencyProperty.Register(nameof(ShowBackgroundContent), typeof(bool), typeof(UiView), new PropertyMetadata(false));

		public bool ShowBackgroundContent
		{
			get => (bool)GetValue(ShowBackgroundContentProperty);
			set => SetValue(ShowBackgroundContentProperty, value);
		}
	}

	/// <summary>WPF 替代 Avalonia 版 ApplicationWindow（标记类型，实际使用 MetroWindow）</summary>
	public class ApplicationWindow;
}

namespace ZC.Mvvm
{
	/// <summary>ViewModel 基类（WPF 替代）</summary>
	public class ViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
	{
	}

	/// <summary>带关联 View 的 ViewModel 基类</summary>
	public class ViewModel<TView> : ViewModel where TView : FrameworkElement
	{
		private TView? _view;
		public TView? View => _view;

		internal void SetView(TView view) => _view = view;
	}

	/// <summary>UiViewModel 基类（WPF 替代）</summary>
	public class UiViewModel : ViewModel
	{
		public object? ShowNotification(string title, string message, ZC.UI.Models.UiMessageType type = ZC.UI.Models.UiMessageType.Info)
		{
			ZC.UI.Notification.Show(new ZC.UI.Models.UiNotification(title, message, type));
			return null;
		}
	}

	/// <summary>带关联 View 的 UiViewModel 基类</summary>
	public class UiViewModel<TView> : UiViewModel where TView : FrameworkElement
	{
		private TView? _view;
		public TView? View => _view;

		internal void SetView(TView view) => _view = view;
	}
}
