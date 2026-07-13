using ZC.IO;

namespace AppZC.UI;

public static class ViewModelLocator
{
	public static T Get<T>() where T : notnull =>
		(T)(App.CurrentApp.MainWindow?.DataContext ?? throw new InvalidOperationException("MainWindow DataContext 未初始化"));

	public static T? GetOrNull<T>() where T : class => App.CurrentApp.MainWindow?.DataContext as T;
}
