using System.Net;

namespace NatTypeTester.ViewModels.Stun;

public sealed partial class RFC5780ViewModel : StunTestViewModelBase
{
	private readonly IRfc5780AppService _service;
	private readonly Dictionary<TransportType, ResultSnapshot> _cachedResults = [];

	public RFC5780ViewModel(IRfc5780AppService service, ILocalEndPointService localEndPointService, StunServerSettingsViewModel stunServer, ConnectionSettingsViewModel connection) : base(localEndPointService, stunServer, connection)
	{
		_service = service;

		this.WhenChanged(static viewModel => viewModel.TransportType)
			.Subscribe(_ => ShowCachedResult())
			.DisposeWith(Disposables);
	}

	[Reactive(nameof(BindingTestResult), nameof(MappingBehavior), nameof(FilteringBehavior), nameof(PublicEndPoint), nameof(LocalEndPoint), nameof(HasResult), nameof(HasIssues))]
	private partial ResultSnapshot? Result { get; set; }

	public BindingTestResult BindingTestResult => Result?.BindingTestResult ?? BindingTestResult.Unknown;

	public MappingBehavior MappingBehavior => Result?.MappingBehavior ?? MappingBehavior.Unknown;

	public FilteringBehavior FilteringBehavior => Result?.FilteringBehavior ?? FilteringBehavior.Unknown;

	public override IPEndPoint? PublicEndPoint => Result?.PublicEndPoint;

	public override IPEndPoint? LocalEndPoint => Result?.LocalEndPoint;

	public override bool HasResult => Result.HasValue;

	public override bool HasIssues => Result is { BindingFailed: true } || BindingTestResult is BindingTestResult.Fail or BindingTestResult.UnsupportedServer ||
		MappingBehavior is MappingBehavior.Fail or MappingBehavior.UnsupportedServer || FilteringBehavior is FilteringBehavior.UnsupportedServer;

	[Reactive(nameof(IsFilteringSupported))]
	public partial TransportType TransportType { get; set; }

	public bool IsFilteringSupported => TransportType.SupportsFilteringTest;

	protected override async Task RunTestAsync(StunTestInput input, StunTestType testType, CancellationToken cancellationToken)
	{
		TransportType transport = TransportType;
		IProgress<NatBehaviorResult> progress = CreateProgress<NatBehaviorResult>(state =>
		{
			if (transport == TransportType)
			{
				Result = MergeResult(state, transport, testType);
			}
		});
		NatBehaviorResult result = await _service.TestAsync(input, transport, testType, progress, cancellationToken);
		cancellationToken.ThrowIfCancellationRequested();
		_cachedResults[transport] = MergeResult(result, transport, testType);
	}

	protected override void ClearCache()
	{
		_cachedResults.Clear();
	}

	protected override void ShowCachedResult()
	{
		Result = _cachedResults.TryGetValue(TransportType, out ResultSnapshot cached) ? cached : null;
	}

	private ResultSnapshot MergeResult(NatBehaviorResult result, TransportType transport, StunTestType testType)
	{
		ResultSnapshot previous = _cachedResults.GetValueOrDefault(transport);
		// 单项映射、过滤测试也要先绑定，绑定失败时要显示异常，但不能覆盖独立的绑定测试结果。
		return new ResultSnapshot(
			testType is StunTestType.Combining or StunTestType.Binding ? result.BindingTestResult : previous.BindingTestResult,
			testType is StunTestType.Combining or StunTestType.Mapping ? result.MappingBehavior : previous.MappingBehavior,
			testType is StunTestType.Combining or StunTestType.Filtering ? result.FilteringBehavior : previous.FilteringBehavior,
			result.PublicEndPoint,
			result.LocalEndPoint,
			result.BindingTestResult is BindingTestResult.Fail or BindingTestResult.UnsupportedServer);
	}

	private readonly record struct ResultSnapshot(BindingTestResult BindingTestResult, MappingBehavior MappingBehavior, FilteringBehavior FilteringBehavior, IPEndPoint? PublicEndPoint, IPEndPoint? LocalEndPoint, bool BindingFailed);
}
