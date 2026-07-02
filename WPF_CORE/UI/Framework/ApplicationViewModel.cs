using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZC.Mvvm;

namespace ZC.UI;

public interface IApplicationViewModel
{
	Navigation.NavManager NavManager { get; }
	Models.AppBarSettings AppBarSettings { get; }
	object? LayoutView { get; set; }
	FrameworkElement? AppView { get; }
	IEnumerable<Models.IThemeInfo> ThemeList { get; }
	Models.IThemeInfo? SelectedTheme { get; set; }
	int UiTick { get; set; }
	void ToggleGround();
	void ChangeColorTheme(Models.IThemeInfo? themeInfo);
}

public class ApplicationViewModel<TView> : UiViewModel, IApplicationViewModel where TView : FrameworkElement
{
	public Navigation.NavManager NavManager { get; } = new();
	public Models.AppBarSettings AppBarSettings { get; } = new();

	private object? _layoutView;
	public object? LayoutView
	{
		get => _layoutView;
		set => SetProperty(ref _layoutView, value);
	}

	private TView? _appView;
	public TView? AppView => _appView;
	FrameworkElement? IApplicationViewModel.AppView => _appView;

	public List<Models.IThemeInfo> ThemeList { get; } = [];
	IEnumerable<Models.IThemeInfo> IApplicationViewModel.ThemeList => ThemeList;

	private Models.IThemeInfo? _selectedTheme;
	public Models.IThemeInfo? SelectedTheme
	{
		get => _selectedTheme;
		set => SetProperty(ref _selectedTheme, value);
	}

	private int _uiTick = 100;
	public int UiTick
	{
		get => _uiTick;
		set => SetProperty(ref _uiTick, value);
	}

	public virtual IEnumerable<Navigation.INavigationInfo> CreateNavigations() => Array.Empty<Navigation.INavigationInfo>();
	public virtual IEnumerable<Models.IThemeInfo> CreateThemes() => Array.Empty<Models.IThemeInfo>();

	public void ToggleGround() { }
	public void ChangeColorTheme(Models.IThemeInfo? themeInfo) { }

	internal void SetAppView(TView view) => _appView = view;
}
