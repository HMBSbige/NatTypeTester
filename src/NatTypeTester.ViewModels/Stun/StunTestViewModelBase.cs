using System.Diagnostics.CodeAnalysis;

namespace NatTypeTester.ViewModels.Stun;

public abstract partial class StunTestViewModelBase : ViewModelBase
{
	private readonly ILocalEndPointService _localEndPointService;
	private readonly ConnectionSettingsViewModel _connection;

	[SuppressMessage("Usage", "CA2213", Justification = "RunTestAsync 通过 using 释放令牌源，此字段仅供取消命令访问。")]
	private CancellationTokenSource? _cts;

	protected StunTestViewModelBase(ILocalEndPointService localEndPointService, StunServerSettingsViewModel stunServer, ConnectionSettingsViewModel connection)
	{
		_localEndPointService = localEndPointService;
		StunServer = stunServer;
		_connection = connection;
		LocalEndPoints = [];

		CancelTestCommand.DisposeWith(Disposables);
	}

	public StunServerSettingsViewModel StunServer { get; }

	[Reactive]
	public partial string? PublicEndPoint { get; set; }

	[Reactive]
	public partial string? LocalEnd { get; set; }

	[Reactive]
	public partial IReadOnlyList<string> LocalEndPoints { get; private set; }

	[ObservableAsProperty(ReadOnly = false)]
	public partial bool IsTesting { get; }

	public void RefreshLocalEndPoints()
	{
		IReadOnlyList<string> endPoints = _localEndPointService.GetLocalEndPoints();

		// 内容没变时不换列表，下拉框不必重建全部条目
		if (!LocalEndPoints.SequenceEqual(endPoints))
		{
			LocalEndPoints = endPoints;
		}
	}

	// 子类在调用基类构造函数时还没有自己的命令，生成的字段又是基类私有的，所以由子类构造完命令后调用
	protected void TrackTesting(IObservable<bool> isExecuting)
	{
		_isTestingHelper = isExecuting.ToProperty(this, static viewModel => viewModel.IsTesting).DisposeWith(Disposables);
	}

	protected async Task RunTestAsync(Func<StunTestInput, CancellationToken, Task> test, CancellationToken cancellationToken)
	{
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		_cts = cts;

		try
		{
			await test(_connection.CreateStunTestInput(StunServer.CurrentStunServer, LocalEnd), cts.Token);
		}
		finally
		{
			_cts = null;
		}
	}

	[ReactiveCommand]
	private void CancelTest()
	{
		_cts?.Cancel();
	}
}
