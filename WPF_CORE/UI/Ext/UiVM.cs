using System.Diagnostics.CodeAnalysis;
using ZC.Mvvm;

namespace AppZC.UI;

public partial class UiVM : UiViewModel
{
	public AppVM AppVM => (App.CurrentApp.MainWindow?.DataContext as AppVM)!;
}

public partial class UiVM<T> : UiViewModel<T> where T : System.Windows.FrameworkElement
{
	public required AppVM AppVM { get; init; }
}
