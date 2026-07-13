using System.Windows;
using System.Windows.Controls;

namespace ZC.UI;

public class ApplicationLayoutView : UserControl
{
	public virtual void SetMainContent(object? content) { }
}

public static class Extensions
{
	public static void SetVisible(this FrameworkElement element, bool visible)
	{
		element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
	}

	public static void RemoveFromParent(this FrameworkElement element)
	{
		if (element.Parent is Panel panel)
			panel.Children.Remove(element);
		else if (element.Parent is ContentControl contentControl)
			contentControl.Content = null;
		else if (element.Parent is Decorator decorator)
			decorator.Child = null;
	}
}
