using System.Windows;
using System.Windows.Input;

namespace AppZC.UI.Pages;

public partial class UnlockDialog : Window
{
	public string? Password { get; private set; }

	public UnlockDialog()
	{
		InitializeComponent();
		Loaded += (_, _) => PwdBox.Focus();
	}

	private void OkButton_OnClick(object sender, RoutedEventArgs e)
	{
		Password = PwdBox.Password;
		DialogResult = true;
		Close();
	}

	private void PwdBox_OnKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Enter)
		{
			Password = PwdBox.Password;
			DialogResult = true;
			Close();
		}
	}
}
