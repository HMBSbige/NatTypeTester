using System.Net;

namespace NatTypeTester.ViewModels.Stun;

public sealed partial class RFC3489ViewModel(IRfc3489AppService service, ILocalEndPointService localEndPointService, StunServerSettingsViewModel stunServer, ConnectionSettingsViewModel connection) : StunTestViewModelBase(localEndPointService, stunServer, connection)
{
	private ClassicNatResult? _cachedResult;

	[Reactive(nameof(NatTypeRow), nameof(PublicEndPoint), nameof(LocalEndPoint), nameof(HasResult), nameof(HasIssues))]
	private partial ClassicNatResult? Result { get; set; }

	public ResultRowState NatTypeRow => Present(ResultRowState.From(Result?.NatType ?? NatType.Unknown));

	public override IPEndPoint? PublicEndPoint => Result?.PublicEndPoint;

	public override IPEndPoint? LocalEndPoint => Result?.LocalEndPoint;

	public override bool HasResult => Result is not null;

	public override bool HasIssues => Result is { NatType: NatType.Unknown or NatType.UnsupportedServer or NatType.UdpBlocked };

	protected override void RaiseRowsChanged()
	{
		this.RaisePropertyChanged(nameof(NatTypeRow));
	}

	protected override async Task RunTestAsync(StunTestInput input, StunTestType testType, CancellationToken cancellationToken)
	{
		Result = null;
		ClassicNatResult result = await service.TestAsync(input, CreateProgress<ClassicNatResult>(state => Result = state), cancellationToken);
		cancellationToken.ThrowIfCancellationRequested();
		_cachedResult = result;
	}

	protected override void ClearCache()
	{
		_cachedResult = null;
	}

	protected override void ShowCachedResult()
	{
		Result = _cachedResult;
	}
}
