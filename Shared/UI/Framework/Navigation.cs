using CommunityToolkit.Mvvm.ComponentModel;
using NLog;

namespace ZC.UI.Navigation;

public interface INavigationInfo
{
	string Header { get; }
	Type? ViewModel { get; }
	bool AllowClose { get; }
}

public class NavigationInfo : INavigationInfo
{
	public string Header { get; set; } = string.Empty;
	public Type? ViewModel { get; set; }
	public bool AllowClose { get; set; } = true;

	public NavigationInfo() { }
	public NavigationInfo(string header)
	{
		Header = header;
	}
}

public class NavManager : ObservableObject
{
	private object? _activeContent;
	public object? ActiveContent
	{
		get => _activeContent;
		set => SetProperty(ref _activeContent, value);
	}

	public List<INavigationInfo> NavInfos { get; } = [];

	private INavigationInfo? _selectedNavInfo;
	public INavigationInfo? SelectedNavInfo
	{
		get => _selectedNavInfo;
		set => SetProperty(ref _selectedNavInfo, value);
	}

	private static readonly Logger NavLogger = LogManager.GetLogger("NAV-MGR");

	public void Navigate(object? data)
	{
		if (data is INavigationInfo navInfo)
		{
			NavLogger.Debug("Navigate to '{}' args='{}'", navInfo.Header, navInfo.ViewModel?.Name ?? "null");
			SelectedNavInfo = navInfo;
			ActiveContent = navInfo;
		}
	}

	public void Navigate(string path)
	{
		var navInfo = NavInfos.FirstOrDefault(n => n.Header == path);
		if (navInfo != null)
		{
			NavLogger.Debug("Navigate to '/{}'", path);
			SelectedNavInfo = navInfo;
			ActiveContent = navInfo;
		}
	}
}
