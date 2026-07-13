// ═══════════════════════════════════════════════════════════════
// 此文件由 WPF_CORE 和 MES_Station 共享，位于 Shared/Entry/
// 项目特有逻辑请使用 #if WPF_CORE / #if MES_STATION 区分
// ═══════════════════════════════════════════════════════════════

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