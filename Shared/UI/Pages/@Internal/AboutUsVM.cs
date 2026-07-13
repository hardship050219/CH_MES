using System.Windows.Input;
using ZC.Mvvm;

namespace AppZC.UI.Pages.Internal;

[AddToIOC(Lifetime = LifetimeType.Singleton)]
public partial class AboutUsVM : ZC.Mvvm.ObservableObject
{
	private static readonly IReadOnlyDictionary<string, string> KeyToUrlMapping = new Dictionary<string, string>()
	{
		["semi"] = "https://github.com/zit",
		["zc.mes"] = "https://github.com/zit",
		["mantra"] = "https://github.com/zit",
		["huska"] = "https://github.com/zit"
	};

	public AboutUsVM()
	{
		NavigateCommand = new ZC.Mvvm.AsyncRelayCommand<string>(OnNavigateAsync);
	}

	public ICommand NavigateCommand { get; set; }

	private static async Task OnNavigateAsync(string? arg)
	{
		if (arg is not null && KeyToUrlMapping.TryGetValue(arg.ToLower(), out var uri))
		{
			System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true });
		}
		await Task.CompletedTask;
	}
}
