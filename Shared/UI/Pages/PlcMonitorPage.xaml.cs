using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class PlcMonitorPage : UiView
{
	public PlcMonitorPage()
	{
		InitializeComponent();
	}
}
