using MahApps.Metro.Controls;
using System.Windows;
using ZC.Mvvm;

namespace AppZC.UI;

[AddToIOC(Lifetime = LifetimeType.Singleton, AliasMapTo = [typeof(ApplicationWindow)])]
public partial class AppWindow : MetroWindow
{
	public AppWindow()
	{
		InitializeComponent();
		Loaded += OnLoaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (DataContext is not AppVM appVM)
			return;

		appVM.NavigateTo("主页");
	}
}