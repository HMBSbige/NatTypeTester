namespace NatTypeTester.Domain.Stun;

public interface IClassicNatTester
{
	// progress 在测试开始时以及每次收到响应或超时后收到当时的结果
	Task<ClassicNatResult> TestAsync(StunTestRequest request, IProgress<ClassicNatResult>? progress, CancellationToken cancellationToken);
}
