using System.Windows;
using System.Windows.Controls;
using ZC.Mvvm;

namespace AppZC.UI.Layouts;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class StartUpLayout : ApplicationLayoutView
{
	public StartUpLayout()
	{
		InitializeComponent();
	}

	public object? MainContent { get; protected set; }

	public override void SetMainContent(object? content)
	{
		var control = content as FrameworkElement;
		if (control == null) return;
		var parent = control.Parent as Panel;
		parent?.Children.Remove(control);
		Grid.SetRow(control, 2);
		if (MainContent is FrameworkElement oldControl)
		{
			var oldParent = oldControl.Parent as Panel;
			oldParent?.Children.Remove(oldControl);
		}
		MainContent = control;
		var grid = this.Content as Grid;
		grid?.Children.Add(control);
	}
}
