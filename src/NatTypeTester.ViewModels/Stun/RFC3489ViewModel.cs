namespace NatTypeTester.ViewModels.Stun;

public sealed partial class RFC3489ViewModel : StunTestViewModelBase
{
	private readonly IRfc3489AppService _service;

	public RFC3489ViewModel(IRfc3489AppService service, ILocalEndPointService localEndPointService, StunServerSettingsViewModel stunServer, ConnectionSettingsViewModel connection) : base(localEndPointService, stunServer, connection)
	{
		_service = service;

		TestClassicNatTypeCommand.DisposeWith(Disposables);
		TrackTesting(TestClassicNatTypeCommand.IsExecuting);
	}

	[Reactive]
	public partial NatType NatType { get; set; }

	[ReactiveCommand]
	private Task TestClassicNatTypeAsync(CancellationToken cancellationToken = default)
	{
		return RunTestAsync(async (input, token) =>
		{
			// 命令从界面线程开始执行，Progress 把报告送回界面线程
			ClassicNatResult result = await _service.TestAsync(input, new Progress<ClassicNatResult>(ApplyResult), token);
			ApplyResult(result);
		}, cancellationToken);
	}

	private void ApplyResult(ClassicNatResult result)
	{
		NatType = result.NatType;
		PublicEndPoint = result.PublicEndPoint?.ToString();
		LocalEnd = result.LocalEndPoint?.ToString();
	}
}
