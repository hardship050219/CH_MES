using System.Windows;
using System.Windows.Controls;
using ZC.Mvvm;

namespace AppZC.UI.Layouts;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class TopAppBarLayout : ApplicationLayoutView
{
	public TopAppBarLayout()
	{
		InitializeComponent();
		AppBarPanel.SizeChanged += (o, e) =>
		{
			var appVM = DataContext as AppVM;
			if (appVM == null) return;
			appVM.AppBarSettings.Height = e.NewSize.Height;

			if (appVM.View?.NotificationManager is FrameworkElement notificationManager)
			{
				var margin = notificationManager.Margin;
				notificationManager.Margin =
					new Thickness(margin.Left, appVM.AppBarSettings.Height, margin.Right, margin.Bottom);
			}

			if (appVM.View?.ToastManager is FrameworkElement toastManager)
			{
				var margin = toastManager.Margin;
				toastManager.Margin = new Thickness(margin.Left, appVM.AppBarSettings.Height, margin.Right, margin.Bottom);
			}
		};
	}

	public object? MainContent { get; protected set; }

	public override void SetMainContent(object? content)
	{
		var control = content as FrameworkElement;
		if (control == null) return;
		if (control.Parent == this)
			return;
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
