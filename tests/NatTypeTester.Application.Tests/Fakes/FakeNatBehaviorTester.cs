namespace NatTypeTester.Application.Tests.Fakes;

internal sealed class FakeNatBehaviorTester : INatBehaviorTester
{
	public sealed record Call(string Method, ushort Port, IProgress<NatBehaviorResult>? Progress);

	public List<Call> Calls { get; } = [];

	public Task<NatBehaviorResult> BindingTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RecordAsync(nameof(BindingTestAsync), request, progress);
	}

	public Task<NatBehaviorResult> MappingBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RecordAsync(nameof(MappingBehaviorTestAsync), request, progress);
	}

	public Task<NatBehaviorResult> FilteringBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RecordAsync(nameof(FilteringBehaviorTestAsync), request, progress);
	}

	public Task<NatBehaviorResult> QueryAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken)
	{
		return RecordAsync(nameof(QueryAsync), request, progress);
	}

	private Task<NatBehaviorResult> RecordAsync(string method, StunTestRequest request, IProgress<NatBehaviorResult>? progress)
	{
		Calls.Add(new Call(method, request.Server.Port, progress));

		return Task.FromResult(new NatBehaviorResult());
	}
}
