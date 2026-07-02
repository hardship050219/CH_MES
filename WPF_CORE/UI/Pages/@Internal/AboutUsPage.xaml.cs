using AppZC.UI.Pages.Internal;
using ZC.Mvvm;

namespace AppZC.UI;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class AboutUsPage : System.Windows.Controls.UserControl
{
	public AboutUsPage()
	{
		InitializeComponent();
	}
}
