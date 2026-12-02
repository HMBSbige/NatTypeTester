namespace NatTypeTester.Application.Contracts.Stun;

public interface IRfc5780AppService
{
	// progress 在测试开始时以及每次收到响应或超时后收到当时的结果
	Task<NatBehaviorResult> TestAsync(StunTestInput input, TransportType transport, StunTestType testType, IProgress<NatBehaviorResult>? progress = null, CancellationToken cancellationToken = default);
}
