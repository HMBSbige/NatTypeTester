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
				if (TransportType is TransportType.Tls or TransportType.Dtls)
				{
					CancelTest();
					ShowCachedResult();
				}
			})
			.DisposeWith(Disposables);
	}

	[Reactive(nameof(BindingTestResult), nameof(MappingBehavior), nameof(FilteringBehavior), nameof(MappingBindingFailure), nameof(FilteringBindingFailure), nameof(PublicEndPoint), nameof(LocalEndPoint), nameof(HasResult), nameof(HasIssues))]
	private partial ResultSnapshot? Result { get; set; }

	public BindingTestResult BindingTestResult => Result?.BindingTestResult ?? BindingTestResult.Unknown;

	public MappingBehavior MappingBehavior => Result?.MappingBehavior ?? MappingBehavior.Unknown;

	public FilteringBehavior FilteringBehavior => Result?.FilteringBehavior ?? FilteringBehavior.Unknown;

	public BindingTestResult? MappingBindingFailure => Result?.MappingBindingFailure;

	public BindingTestResult? FilteringBindingFailure => Result?.FilteringBindingFailure;

	public override IPEndPoint? PublicEndPoint => Result?.PublicEndPoint;

	public override IPEndPoint? LocalEndPoint => Result?.LocalEndPoint;

	public override bool HasResult => Result.HasValue;

	public override bool HasIssues => MappingBindingFailure.HasValue || FilteringBindingFailure.HasValue || BindingTestResult is BindingTestResult.Fail or BindingTestResult.UnsupportedServer ||
		MappingBehavior is MappingBehavior.Fail or MappingBehavior.UnsupportedServer || FilteringBehavior is FilteringBehavior.UnsupportedServer;

	[Reactive(nameof(IsFilteringSupported))]
	public partial TransportType TransportType { get; set; }

	public bool IsFilteringSupported => TransportType.SupportsFilteringTest;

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
