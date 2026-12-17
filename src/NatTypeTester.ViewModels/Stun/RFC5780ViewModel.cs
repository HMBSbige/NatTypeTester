using System.Net;

namespace NatTypeTester.ViewModels.Stun;

public sealed partial class RFC5780ViewModel : StunTestViewModelBase
{
	private readonly IRfc5780AppService _service;
	private readonly Dictionary<TransportType, ResultSnapshot> _cachedResults = [];

	public RFC5780ViewModel(IRfc5780AppService service, ILocalEndPointService localEndPointService, StunServerSettingsViewModel stunServer, ConnectionSettingsViewModel connection) : base(localEndPointService, stunServer, connection)
	{
		_service = service;

		this.WhenChanged(static viewModel => viewModel.TransportType).Skip(1)
			.Subscribe(_ =>
			{
				CancelTest();
				ShowCachedResult();
			})
			.DisposeWith(Disposables);

		connection.WhenChanged(static settings => settings.SkipCertificateValidation).Skip(1)
			.Subscribe(_ =>
			{
				_cachedResults.Remove(TransportType.Tls);
				_cachedResults.Remove(TransportType.Dtls);
				if (TransportType.UsesTls)
				{
					CancelTest();
					ShowCachedResult();
				}
			})
			.DisposeWith(Disposables);
	}

	[Reactive(nameof(BindingRow), nameof(MappingRow), nameof(FilteringRow), nameof(PublicEndPoint), nameof(LocalEndPoint), nameof(HasResult), nameof(HasIssues))]
	private partial ResultSnapshot? Result { get; set; }

	public ResultRowState BindingRow => Present(ResultRowState.From(Result?.BindingTestResult ?? BindingTestResult.Unknown), StunTestType.Binding);

	public ResultRowState MappingRow => Present(ResultRowState.From(Result?.MappingBehavior ?? MappingBehavior.Unknown, Result?.MappingBindingFailure), StunTestType.Mapping);

	public ResultRowState FilteringRow => Present(ResultRowState.From(Result?.FilteringBehavior ?? FilteringBehavior.Unknown, Result?.FilteringBindingFailure), StunTestType.Filtering);

	public override IPEndPoint? PublicEndPoint => Result?.PublicEndPoint;

	public override IPEndPoint? LocalEndPoint => Result?.LocalEndPoint;

	public override bool HasResult => Result.HasValue;

	public override bool HasIssues => Result is { HasIssues: true };

	[Reactive(nameof(IsFilteringSupported))]
	public partial TransportType TransportType { get; set; }

	public bool IsFilteringSupported => TransportType.SupportsFilteringTest;

	protected override void RaiseRowsChanged()
	{
		this.RaisePropertyChanged(nameof(BindingRow));
		this.RaisePropertyChanged(nameof(MappingRow));
		this.RaisePropertyChanged(nameof(FilteringRow));
	}

	protected override async Task RunTestAsync(StunTestInput input, StunTestType testType, CancellationToken cancellationToken)
	{
		TransportType transport = TransportType;
		if (testType is StunTestType.Combining)
		{
			Result = null;
		}

		ResultSnapshot previous = Result.GetValueOrDefault();
		IProgress<NatBehaviorResult> progress = CreateProgress<NatBehaviorResult>(state => Result = previous.Merge(state, testType));
		NatBehaviorResult result = await _service.TestAsync(input, transport, testType, progress, cancellationToken);
		cancellationToken.ThrowIfCancellationRequested();
		_cachedResults[transport] = previous.Merge(result, testType);
	}

	protected override void ClearCache()
	{
		_cachedResults.Clear();
	}

	protected override void ShowCachedResult()
	{
		Result = _cachedResults.TryGetValue(TransportType, out ResultSnapshot cached) ? cached : null;
	}

	private readonly record struct ResultSnapshot(BindingTestResult BindingTestResult, MappingBehavior MappingBehavior, FilteringBehavior FilteringBehavior,
		IPEndPoint? PublicEndPoint, IPEndPoint? LocalEndPoint, BindingTestResult? MappingBindingFailure = null, BindingTestResult? FilteringBindingFailure = null)
	{
		public bool HasIssues => MappingBindingFailure.HasValue || FilteringBindingFailure.HasValue || BindingTestResult is BindingTestResult.Fail or BindingTestResult.UnsupportedServer ||
			MappingBehavior is MappingBehavior.Fail or MappingBehavior.UnsupportedServer || FilteringBehavior is FilteringBehavior.UnsupportedServer;

		public ResultSnapshot Merge(NatBehaviorResult result, StunTestType testType)
		{
			// 单项测试的前置绑定失败只属于该行，不能覆盖其他行的结果。
			BindingTestResult? failure = result.BindingTestResult is BindingTestResult.Fail or BindingTestResult.UnsupportedServer ? result.BindingTestResult : null;
			ResultSnapshot snapshot = this with { PublicEndPoint = result.PublicEndPoint, LocalEndPoint = result.LocalEndPoint };
			return testType switch
			{
				StunTestType.Combining => new(result.BindingTestResult, result.MappingBehavior, result.FilteringBehavior, result.PublicEndPoint, result.LocalEndPoint),
				StunTestType.Binding => snapshot with { BindingTestResult = result.BindingTestResult },
				StunTestType.Mapping => snapshot with { MappingBehavior = result.MappingBehavior, MappingBindingFailure = failure },
				StunTestType.Filtering => snapshot with { FilteringBehavior = result.FilteringBehavior, FilteringBindingFailure = failure }
			};
		}
	}
}
