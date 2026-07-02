using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class RegisterPage : UiView
{
	public RegisterPage() => InitializeComponent();
}
