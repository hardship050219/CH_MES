using ZC.Mvvm;

namespace AppZC.UI;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class AppStartUpPage : System.Windows.Controls.UserControl
{
	public AppStartUpPage()
	{
		InitializeComponent();
	}
}
