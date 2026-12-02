namespace NatTypeTester.Application.Contracts.Stun;

public interface IRfc3489AppService
{
	// progress 在测试开始时以及每次收到响应或超时后收到当时的结果
	Task<ClassicNatResult> TestAsync(StunTestInput input, IProgress<ClassicNatResult>? progress = null, CancellationToken cancellationToken = default);
}
