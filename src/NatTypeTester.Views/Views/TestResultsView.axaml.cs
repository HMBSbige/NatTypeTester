using Avalonia.Data.Converters;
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

	protected override void OnUnloaded(RoutedEventArgs e)
	{
		_copyFeedback?.Dispose();
		base.OnUnloaded(e);
	}

	private void CopyEndPoint(object? sender, RoutedEventArgs e)
	{
		if (DataContext is not MainWindowViewModel model || sender is not Button { CommandParameter: IPEndPoint endPoint, Content: FluentIcon icon } button)
		{
			return;
		}

		_copyFeedback?.Dispose();
		MultipleDisposable feedback = [];
		_copyFeedback = feedback;
		// ReSharper disable once AccessToDisposedClosure
		button.GetPropertyChangedObservable(Button.CommandParameterProperty).Subscribe(_ => feedback.Dispose()).DisposeWith(feedback);
		model.CopyEndPointCommand.Execute(endPoint)
			.ObserveOn(RxSchedulers.MainThreadScheduler)
			.Subscribe(copied =>
			{
				if (!copied)
				{
					feedback.Dispose();
					return;
				}

				icon.Icon = Icon.Checkmark;
				Scope.Create(() => icon.Icon = Icon.Copy).DisposeWith(feedback);
				DispatcherTimer.RunOnce(feedback.Dispose, TimeSpan.FromSeconds(1.5)).DisposeWith(feedback);
			})
			.DisposeWith(feedback);
	}
}
