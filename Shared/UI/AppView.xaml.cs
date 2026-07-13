using ZC.Mvvm;
using System.Windows;
using System.Windows.Input;

namespace AppZC.UI;

[AddToIOC(Lifetime = LifetimeType.Singleton, AliasMapTo = [typeof(ApplicationView)])]
public partial class AppView : ApplicationView
{
	public AppView()
	{
		InitializeComponent();
	}

	private void TopLevelViewHost_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.ButtonState != MouseButtonState.Pressed)
			return;

		if (e.ClickCount >= 2)
		{
			// 双击：最大化/还原
			if (Application.Current?.MainWindow is Window w)
			{
				w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
				e.Handled = true;
			}
			return;
		}

		// 无边框窗口需要手动支持拖动
		if (Application.Current?.MainWindow is Window window)
			window.DragMove();
	}
}
