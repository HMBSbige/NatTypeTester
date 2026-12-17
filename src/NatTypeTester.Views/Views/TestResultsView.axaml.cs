using Avalonia.Data.Converters;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using FluentIcons.Avalonia;
using FluentIcons.Common;
using System.Net;

namespace NatTypeTester.Views.Views;

public partial class TestResultsView : UserControl
{
	public static IMultiValueConverter EndPointText { get; } = new FuncMultiValueConverter<object?, string>(static values => values switch
	{
		[IPEndPoint endPoint, false] => endPoint.ToString(),
		[IPEndPoint endPoint, _] => $"••••••••:{endPoint.Port}",
		_ => "—"
	});

	public TestResultsView()
	{
		InitializeComponent();
	}

	private void ToggleAddressVisibility(object? sender, RoutedEventArgs e)
	{
		if (DataContext is MainWindowViewModel { Settings.Application: { } settings })
		{
			settings.IsAddressHidden = !settings.IsAddressHidden;
		}
	}

	private async void CopyEndPoint(object? sender, RoutedEventArgs e)
	{
		if (sender is not Button { CommandParameter: IPEndPoint endPoint, Content: FluentIcon icon })
		{
			return;
		}

		if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard && await TryCopyAsync(clipboard, endPoint))
		{
			icon.Icon = Icon.Checkmark;
			DispatcherTimer.RunOnce(() => icon.Icon = Icon.Copy, TimeSpan.FromSeconds(1.5));
			return;
		}

		AppLocator.Current.GetRequiredService<INotificationService>().Show(NatTypeTesterLanguage.Current.Error, NatTypeTesterLanguage.Current.ClipboardFailed, AppNotificationType.Error);
	}

	private static async Task<bool> TryCopyAsync(IClipboard clipboard, IPEndPoint endPoint)
	{
		try
		{
			await clipboard.SetTextAsync(endPoint.ToString());
			return true;
		}
		catch (Exception)
		{
			// 剪贴板被占用时，各平台抛出的异常类型不同。
			return false;
		}
	}
}
