using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace NatTypeTester.ViewModels.Stun;

public abstract partial class StunTestViewModelBase : ViewModelBase
{
	private readonly ILocalEndPointService _localEndPointService;
	private readonly StunServerSettingsViewModel _stunServer;
	private readonly ConnectionSettingsViewModel _connection;

	[SuppressMessage("Usage", "CA2213", Justification = "TestAsync 通过 using 释放令牌源。")]
	private CancellationTokenSource? _cts;

	protected StunTestViewModelBase(ILocalEndPointService localEndPointService, StunServerSettingsViewModel stunServer, ConnectionSettingsViewModel connection)
	{
		_localEndPointService = localEndPointService;
		_stunServer = stunServer;
		_connection = connection;
		TestCommand.DisposeWith(Disposables);
		CancelTestCommand.DisposeWith(Disposables);

		this.WhenChanged(static viewModel => viewModel.CurrentTestType).Skip(1).Subscribe(_ => RaiseRowsChanged()).DisposeWith(Disposables);
		Signal.FromEventPattern(static handler => NatTypeTesterLanguage.CurrentChanged += handler, static handler => NatTypeTesterLanguage.CurrentChanged -= handler)
			.Subscribe(_ => RaiseRowsChanged())
			.DisposeWith(Disposables);

		this.WhenChanged(static viewModel => viewModel.LocalEnd).Skip(1).Subscribe(_ => OnInputChanged()).DisposeWith(Disposables);
		stunServer.WhenChanged(static viewModel => viewModel.CurrentStunServer).Skip(1).Subscribe(_ => OnInputChanged()).DisposeWith(Disposables);
		connection.Changed
			.Map(_ => connection.CreateProxyOptions())
			.StartWith(connection.CreateProxyOptions())
			.Unique()
			.Skip(1)
			.Subscribe(_ => OnInputChanged())
			.DisposeWith(Disposables);
	}

	public abstract IPEndPoint? PublicEndPoint { get; }

	public abstract IPEndPoint? LocalEndPoint { get; }

	public abstract bool HasResult { get; }

	public abstract bool HasIssues { get; }

	[Reactive]
	public partial string? LocalEnd { get; set; }

	[Reactive]
	public partial IReadOnlyList<string> LocalEndPoints { get; private set; } = [];

	[Reactive(nameof(IsTesting))]
	public partial StunTestType? CurrentTestType { get; private set; }

	public bool IsTesting => CurrentTestType.HasValue;

	public void RefreshLocalEndPoints()
	{
		IReadOnlyList<string> endPoints = _localEndPointService.GetLocalEndPoints();

		// 内容没变时不换列表，下拉框不必重建全部条目
		if (!LocalEndPoints.SequenceEqual(endPoints))
		{
			LocalEndPoints = endPoints;
		}
	}

	protected abstract Task RunTestAsync(StunTestInput input, StunTestType testType, CancellationToken cancellationToken);

	protected abstract void ClearCache();

	protected abstract void ShowCachedResult();

	protected abstract void RaiseRowsChanged();

	protected ResultRowState Present(ResultRowState result, StunTestType? row = null)
	{
		// 综合测试逐行显示已返回的结果，单项重测则暂时隐藏该行的旧结果。
		bool testing = CurrentTestType switch
		{
			null => false,
			StunTestType.Combining => !result.HasResult,
			_ => CurrentTestType == row
		};
		return testing ? new(NatTypeTesterLanguage.Current.Testing, null, result.HasResult) : result;
	}

	private void OnInputChanged()
	{
		CancelTest();
		ClearCache();
		ShowCachedResult();
	}

	// Progress 将报告送回界面线程，已排队的旧报告不能覆盖最终结果或下一轮测试。
	protected IProgress<T> CreateProgress<T>(Action<T> apply)
	{
		CancellationTokenSource? current = _cts;
		return new Progress<T>(value =>
		{
			if (_cts == current && current is { IsCancellationRequested: false })
			{
				apply(value);
			}
		});
	}

	[ReactiveCommand]
	private async Task TestAsync(StunTestType testType, CancellationToken cancellationToken = default)
	{
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, LifetimeToken);
		_cts = cts;

		try
		{
			CurrentTestType = testType;
			await RunTestAsync(_connection.CreateStunTestInput(_stunServer.CurrentStunServer, LocalEnd), testType, cts.Token);
		}
		finally
		{
			_cts = null;
			// 只有完整结果进入缓存，取消或出错时不能将中间进度显示为已完成。
			ShowCachedResult();
			CurrentTestType = null;
		}
	}

	[ReactiveCommand]
	protected void CancelTest()
	{
		_cts?.Cancel();
	}
}
