namespace NatTypeTester.ViewModels.Stun;

public sealed partial class RFC5780ViewModel : StunTestViewModelBase
{
	private readonly IRfc5780AppService _service;
	private readonly Dictionary<TransportType, ResultSnapshot> _cachedResults = [];

	public RFC5780ViewModel(IRfc5780AppService service, ILocalEndPointService localEndPointService, StunServerSettingsViewModel stunServer, ConnectionSettingsViewModel connection) : base(localEndPointService, stunServer, connection)
	{
		_service = service;

		DiscoveryNatTypeCommand.DisposeWith(Disposables);
		TrackTesting(DiscoveryNatTypeCommand.IsExecuting);

		IObservable<TransportType> transportType = this.WhenChanged(static viewModel => viewModel.TransportType);
		_isFilteringSupportedHelper = transportType.Map(static transport => transport.SupportsFilteringTest).ToProperty(this, static viewModel => viewModel.IsFilteringSupported).DisposeWith(Disposables);
		transportType
			.Subscribe(transport => ApplySnapshot(_cachedResults.GetValueOrDefault(transport)))
			.DisposeWith(Disposables);
	}

	[Reactive]
	public partial BindingTestResult BindingTestResult { get; set; }

	[Reactive]
	public partial MappingBehavior MappingBehavior { get; set; }

	[Reactive]
	public partial FilteringBehavior FilteringBehavior { get; set; }

	[Reactive]
	public partial TransportType TransportType { get; set; }

	[ObservableAsProperty(ReadOnly = true)]
	public partial bool IsFilteringSupported { get; }

	private readonly record struct ResultSnapshot(BindingTestResult BindingTestResult, MappingBehavior MappingBehavior, FilteringBehavior FilteringBehavior, string? PublicEndPoint, string? LocalEnd);

	[ReactiveCommand]
	private Task DiscoveryNatTypeAsync(StunTestType testType, CancellationToken cancellationToken = default)
	{
		return RunTestAsync(async (input, token) =>
		{
			TransportType transport = TransportType;
			// 命令从界面线程开始执行，Progress 把报告送回界面线程
			Progress<NatBehaviorResult> progress = new(state => ApplyAndCacheResult(state, transport, testType));

			NatBehaviorResult result = await _service.TestAsync(input, transport, testType, progress, token);

			ApplyAndCacheResult(result, transport, testType);
		}, cancellationToken);
	}

	private void ApplyAndCacheResult(NatBehaviorResult result, TransportType transport, StunTestType testType)
	{
		ResultSnapshot existing = _cachedResults.GetValueOrDefault(transport) with
		{
			PublicEndPoint = result.PublicEndPoint?.ToString(),
			LocalEnd = result.LocalEndPoint?.ToString()
		};
		ResultSnapshot snapshot = testType switch
		{
			StunTestType.Binding => existing with { BindingTestResult = result.BindingTestResult },
			StunTestType.Mapping => existing with { MappingBehavior = result.MappingBehavior },
			StunTestType.Filtering => existing with { FilteringBehavior = result.FilteringBehavior },
			StunTestType.Combining => existing with
			{
				BindingTestResult = result.BindingTestResult,
				MappingBehavior = result.MappingBehavior,
				FilteringBehavior = result.FilteringBehavior
			}
		};
		_cachedResults[transport] = snapshot;
		ApplySnapshot(snapshot);
	}

	private void ApplySnapshot(ResultSnapshot snapshot)
	{
		BindingTestResult = snapshot.BindingTestResult;
		MappingBehavior = snapshot.MappingBehavior;
		FilteringBehavior = snapshot.FilteringBehavior;
		PublicEndPoint = snapshot.PublicEndPoint;
		LocalEnd = snapshot.LocalEnd;
	}
}
