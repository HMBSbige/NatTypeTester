namespace NatTypeTester.Domain.Stun;

// progress 在测试开始时以及每次收到响应或超时后收到当时的结果
public interface INatBehaviorTester
{
	Task<NatBehaviorResult> BindingTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken);

	Task<NatBehaviorResult> MappingBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken);

	// 只支持 UDP（见 SupportsFilteringTest），其他传输抛 ArgumentOutOfRangeException
	Task<NatBehaviorResult> FilteringBehaviorTestAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken);

	Task<NatBehaviorResult> QueryAsync(StunTestRequest request, TransportType transport, IProgress<NatBehaviorResult>? progress, CancellationToken cancellationToken);
}
