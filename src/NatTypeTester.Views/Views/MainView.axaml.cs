using Avalonia.Input;
using Avalonia.Interactivity;

namespace NatTypeTester.Views.Views;

public partial class MainView : UserControl
{
	private TopLevel? _topLevel;

	public MainView()
	{
		InitializeComponent();
	}

	protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
	{
		base.OnAttachedToVisualTree(e);
		_topLevel = TopLevel.GetTopLevel(this);
		_topLevel?.BackRequested += GoBack;
	}

	protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
	{
		_topLevel?.BackRequested -= GoBack;
		_topLevel = null;

		base.OnDetachedFromVisualTree(e);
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
