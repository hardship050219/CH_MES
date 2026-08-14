using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class ParamConfigPage : UiView
{
	public ParamConfigPage()
	{
		InitializeComponent();
	}
}
