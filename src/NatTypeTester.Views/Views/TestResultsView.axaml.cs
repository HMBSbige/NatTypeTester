using Avalonia.Data.Converters;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using FluentIcons.Avalonia;
using FluentIcons.Common;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using System.Net;

namespace NatTypeTester.Views.Views;

public partial class TestResultsView : UserControl
{
	private MultipleDisposable? _copyFeedback;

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

	protected override void OnUnloaded(RoutedEventArgs e)
	{
		_copyFeedback?.Dispose();
		base.OnUnloaded(e);
	}

	private async void CopyEndPoint(object? sender, RoutedEventArgs e)
	{
		if (sender is not Button { CommandParameter: IPEndPoint endPoint, Content: FluentIcon icon } button)
		{
			return;
		}

		_copyFeedback?.Dispose();
		MultipleDisposable feedback = [];
		_copyFeedback = feedback;
		// ReSharper disable once AccessToDisposedClosure
		button.GetPropertyChangedObservable(Button.CommandParameterProperty).Subscribe(_ => feedback.Dispose()).DisposeWith(feedback);
		bool copied = TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard && await TryCopyAsync(clipboard, endPoint);
		if (feedback.IsDisposed)
		{
			return;
		}

		if (copied)
		{
			icon.Icon = Icon.Checkmark;
			Scope.Create(() => icon.Icon = Icon.Copy).DisposeWith(feedback);
			DispatcherTimer.RunOnce(feedback.Dispose, TimeSpan.FromSeconds(1.5)).DisposeWith(feedback);
			return;
		}

		feedback.Dispose();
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
