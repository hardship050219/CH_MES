using System.Windows.Input;
using System.Windows;
using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class MainPage : UiView
{
	public MainPage()
	{
		InitializeComponent();
		Loaded += (_, _) =>
		{
			ScanTextBox.Focus();

			// 日志自动滚到底部
			if (DataContext is MainVM vm)
			{
				vm.LogEntries.CollectionChanged += (_, _) =>
				{
					if (LogListBox.Items.Count > 0)
						LogListBox.ScrollIntoView(LogListBox.Items[^1]);
				};
			}
		};

		ScanTextBox.IsEnabledChanged += (_, _) =>
		{
			if (ScanTextBox.IsEnabled)
				ScanTextBox.Focus();
		};
	}

	private async void ScanTextBox_OnKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.Enter) return;

		var vm = DataContext as MainVM;
		if (vm == null) return;

		await vm.OnScanSubmitAsync();
		e.Handled = true;
	}
}
