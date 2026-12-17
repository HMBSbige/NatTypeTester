using Avalonia.Input;
using Avalonia.Interactivity;

namespace NatTypeTester.Views.Views;

public partial class MainView : UserControl
{
	public MainView()
	{
		InitializeComponent();
	}

	private void OpenSettings(object? sender, RoutedEventArgs e)
	{
		if (DataContext is MainWindowViewModel model)
		{
			model.IsSettingsOpen = true;
			BackButton.Focus();
		}
	}

	private void GoBack(object? sender, RoutedEventArgs e)
	{
		if (DataContext is MainWindowViewModel model && model.TryGoBack())
		{
			SettingsButton.Focus();
			e.Handled = true;
		}
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if (e is { Handled: false, Key: Key.Escape })
		{
			GoBack(this, e);
		}
	}
}
