using ZC.Mvvm;

namespace ZC.UI.Models;

public enum UiMessageType
{
	Info,
	Success,
	Warning,
	Error
}

public class UiNotification
{
	public string Title { get; set; } = string.Empty;
	public string Message { get; set; } = string.Empty;
	public UiMessageType Type { get; set; } = UiMessageType.Info;

	public UiNotification() { }
	public UiNotification(string title, string message, UiMessageType type = UiMessageType.Info)
	{
		Title = title;
		Message = message;
		Type = type;
	}
}

public interface IThemeInfo
{
	string Name { get; }
	object? Theme { get; }
}

public class ThemeInfo : IThemeInfo
{
	public string Name { get; set; } = string.Empty;
	public object? Theme { get; set; }

	public ThemeInfo() { }
	public ThemeInfo(string name, object? theme)
	{
		Name = name;
		Theme = theme;
	}
}

public interface IAppStartUpVM
{
	void SetProgress(double maxProgress, int totalTimeMs);
	bool IsCompleted { get; }
	event Func<Task>? OnCompleted;
}

public class AppBarSettings : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
	private double _height = 40;
	public double Height
	{
		get => _height;
		set => SetProperty(ref _height, value);
	}

	private double _leftUsedWidth;
	public double LeftUsedWidth
	{
		get => _leftUsedWidth;
		set => SetProperty(ref _leftUsedWidth, value);
	}

	private double _rightUseWidth;
	public double RightUseWidth
	{
		get => _rightUseWidth;
		set => SetProperty(ref _rightUseWidth, value);
	}
}
