using System.Windows;
using System.Windows.Controls;
using ZC.Mvvm;

namespace AppZC.UI.Layouts;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class DefaultLayout : ApplicationLayoutView
{
	public DefaultLayout()
	{
		InitializeComponent();
		DataContextChanged += (_, _) => (DataContext as AppVM)?.AppBarSettings.Height = 40;
	}

	protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
	{
		base.OnRenderSizeChanged(sizeInfo);
		(DataContext as AppVM)?.AppBarSettings.Height = 40;
	}

	public object? MainContent { get; protected set; }

	public override void SetMainContent(object? content)
	{
		var control = content as FrameworkElement;
		if (control == null) return;
		var parent = control.Parent as Panel;
		parent?.Children.Remove(control);
		Grid.SetColumn(control, 1);
		Grid.SetRow(control, 1);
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
