using System.Diagnostics.CodeAnalysis;

namespace NatTypeTester.ViewModels;

public abstract class ViewModelBase : ReactiveObject, IDisposable
{
	[SuppressMessage("Usage", "CA2213", Justification = "没有定时器和链接，不需要释放，释放后再次 Dispose 时 Cancel 会抛异常")]
	private readonly CancellationTokenSource _lifetime = new();

	protected MultipleDisposable Disposables { get; } = [];

	protected CancellationToken LifetimeToken => _lifetime.Token;

	protected void PersistSetting<T>(ISettingsAppService settings, IObservable<T> source, Func<AppSettingsDto, T, AppSettingsDto> update)
	{
		RunLatest(source.Skip(1).Unique(), (value, cancellationToken) => settings.UpdateAsync(current => update(current, value), cancellationToken));
	}

	protected void RunLatest<T>(IObservable<T> source, Func<T, CancellationToken, Task> action)
	{
		source
			.SwitchMap(value => Signal.FromAsync(cancellationToken => RunAsync(token => action(value, token), cancellationToken)))
			.Subscribe()
			.DisposeWith(Disposables);
	}

	protected void Forget(Func<CancellationToken, Task> taskFactory)
	{
		_ = RunAsync(taskFactory, LifetimeToken);
	}

	// 不是由自身取消引起的取消异常（例如请求超时）也交给全局处理
	private static async Task<RxVoid> RunAsync(Func<CancellationToken, Task> taskFactory, CancellationToken cancellationToken)
	{
		try
		{
			await taskFactory(cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
		}
		catch (Exception exception)
		{
			RxState.DefaultExceptionHandler.OnNext(exception);
		}

		return RxVoid.Default;
	}

	public virtual void Dispose()
	{
		_lifetime.Cancel();
		Disposables.Dispose();
		GC.SuppressFinalize(this);
	}
}
