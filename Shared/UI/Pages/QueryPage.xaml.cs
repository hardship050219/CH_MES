using ZC.Mvvm;

namespace AppZC.UI.Pages;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class QueryPage : UiView
{
	public QueryPage() => InitializeComponent();
}
