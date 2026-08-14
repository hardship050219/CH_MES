using AppZC.UI.Layouts;
using AppZC.UI.Pages;
using AppZC.UI.Pages.Internal;
using System.Windows;
using NLog;
using ZC.Mvvm;
using ZC.UI.Models;
using ZC.UI.Navigation;

namespace AppZC.UI;

[AddToIOC(Lifetime = LifetimeType.Singleton, AliasMapTo = [typeof(IApplicationViewModel)])]
[ObservableObject(IncludeAllPartialProperty = true)]
public partial class AppVM : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
	private static readonly Logger NavLogger = LogManager.GetLogger("NAV-MGR");
	public partial bool HasAdminRole { get; set; }

	public NavManager NavManager { get; } = new();
	public AppBarSettings AppBarSettings { get; } = new();

	public partial object? LayoutView { get; set; }

	private AppView? _appView;
	public AppView? View => _appView;

	public List<IThemeInfo> ThemeList { get; } = [];

	public partial IThemeInfo? SelectedTheme { get; set; }

	public partial int UiTick { get; set; } = 100;

	public partial object? SelectedNavData { get; set; }

	/// <summary>页面缓存：按 ViewModel 类型名复用已创建的页面</summary>
	private readonly Dictionary<string, FrameworkElement> _pageCache = new();

	partial void OnSelectedNavDataChanged(object? value)
	{
		if (value is not INavigationInfo navInfo) return;
		NavLogger.Debug("Navigate to '{0}' args='{1}'", navInfo.Header, navInfo.ViewModel?.Name ?? "null");
		NavManager.Navigate(value);
		NavManager.ActiveContent = GetOrCreatePage(navInfo);
	}

	public AppStartUpVM? AppStartUpVM { get; set; }

	public AppVM(AppStartUpVM? appStartUpVM = null)
	{
		AppStartUpVM = appStartUpVM;
		InitializeNavigations();
		InitializeThemes();
		NavigateTo("主页");
	}

	public void InitializeNavigations()
	{
		NavManager.NavInfos.Clear();
		NavManager.NavInfos.Add(new NavigationInfo("主页") { ViewModel = typeof(MainVM), AllowClose = false });
		NavManager.NavInfos.Add(new NavigationInfo("数据查询") { ViewModel = typeof(QueryVM), AllowClose = false });
		NavManager.NavInfos.Add(new NavigationInfo("系统配置") { ViewModel = typeof(ConfigVM), AllowClose = false });
		NavManager.NavInfos.Add(new NavigationInfo("参数配置") { ViewModel = typeof(ParamConfigVM), AllowClose = false });
	}

	public void InitializeThemes()
	{
		ThemeList.Add(new ThemeInfo("默认", null));
		ThemeList.Add(new ThemeInfo("亮色", null));
		ThemeList.Add(new ThemeInfo("暗色", null));
	}

	public void NavigateTo(string path)
	{
		var navInfo = NavManager.NavInfos.FirstOrDefault(n => n.Header == path);
		if (navInfo != null)
		{
			NavLogger.Debug("Navigate to '/{0}'", path);
			SelectedNavData = navInfo;
		}
		else
		{
			NavLogger.Warn("Navigate to '/{0}' — 页面未注册", path);
		}
	}

	/// <summary>
	/// 获取或创建页面 — 优先从缓存中复用，避免每次导航都 new 新的 View + ViewModel。
	/// </summary>
	private FrameworkElement GetOrCreatePage(INavigationInfo navInfo)
	{
		var key = navInfo.ViewModel?.Name ?? navInfo.Header;
		if (_pageCache.TryGetValue(key, out var cached))
			return cached;

		var page = CreatePage(navInfo);
		_pageCache[key] = page;
		return page;
	}

	private FrameworkElement CreatePage(INavigationInfo navInfo)
	{
		var app = App.CurrentApp;

		return navInfo.ViewModel?.Name switch
		{
			nameof(MainVM) => new MainPage
			{
				DataContext = new MainVM(app.MesIntegration, app.Plc, app.Config)
			},
			nameof(RegisterVM) => new RegisterPage
			{
				DataContext = new RegisterVM(app.Database)
			},
			nameof(PlcMonitorVM) => new PlcMonitorPage
			{
				// 使用 App 上的 PlcStruct 单例，与 PlcService 共享同一实例
				DataContext = new PlcMonitorVM(app.PlcStruct)
			},
			nameof(AboutUsVM) => new AboutUsPage { DataContext = new AboutUsVM() },
			nameof(QueryVM) => new QueryPage
			{
				DataContext = new QueryVM(app.Database)
			},
			nameof(ConfigVM) => new ConfigPage
			{
				DataContext = new ConfigVM()
			},
			nameof(ParamConfigVM) => new ParamConfigPage
			{
				DataContext = new ParamConfigVM()
			},
			_ => new MainPage { DataContext = new MainVM(app.MesIntegration, app.Plc, app.Config) }
		};
	}

	
	public void @ToggleGround()
	{
		if (NavManager.ActiveContent is UiView uiView)
			uiView.ShowBackgroundContent = !uiView.ShowBackgroundContent;
	}
	
	public void @ChangeColorTheme(IThemeInfo? themeInfo)
	{
		SelectedTheme = themeInfo;
		if (themeInfo is not null)
		{
			Notification.Show(new UiNotification(
				"主题已切换",
				$"主题切换到 {themeInfo.Name}",
				UiMessageType.Success));
		}
	}

	public void @FullScreenWindow()
	{
		// 全屏/恢复窗口
	}

	public void @MinimizeWindow()
	{
		if (App.Current.MainWindow != null)
			App.Current.MainWindow.WindowState = WindowState.Minimized;
	}

	public void @MaximizeOrRestoreWindow()
	{
		if (App.Current.MainWindow != null)
		{
			if (App.Current.MainWindow.WindowState == WindowState.Maximized)
				App.Current.MainWindow.WindowState = WindowState.Normal;
			else
				App.Current.MainWindow.WindowState = WindowState.Maximized;
		}
	}

	public void @CloseWindow()
	{
		App.Current.Shutdown();
	}

	partial void OnSelectedThemeChanged(IThemeInfo? value)
	{
		if (value is null) return;
		Notification.Show(new UiNotification(
			"主题已切换",
			$"主题切换到 {value.Name}",
			UiMessageType.Success));
	}
}
