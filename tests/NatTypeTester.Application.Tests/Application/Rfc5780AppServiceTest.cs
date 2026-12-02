namespace NatTypeTester.Application.Tests.Application;

public sealed class Rfc5780AppServiceTest
{
	private static readonly StunTestInput Input = new()
	{
		StunServer = "stun.example.com",
		Proxy = new ProxyOptions { Type = ProxyType.Plain }
	};

	// 只有 UDP 能测过滤行为，其他传输的综合测试只测 mapping
	[Test]
	[Arguments(TransportType.Dtls, StunTestType.Combining, nameof(INatBehaviorTester.MappingBehaviorTestAsync), StunConsts.DefaultTlsPort)]
	[Arguments(TransportType.Tcp, StunTestType.Combining, nameof(INatBehaviorTester.MappingBehaviorTestAsync), StunConsts.DefaultPort)]
	[Arguments(TransportType.Udp, StunTestType.Combining, nameof(INatBehaviorTester.QueryAsync), StunConsts.DefaultPort)]
	[Arguments(TransportType.Udp, StunTestType.Binding, nameof(INatBehaviorTester.BindingTestAsync), StunConsts.DefaultPort)]
	[Arguments(TransportType.Udp, StunTestType.Filtering, nameof(INatBehaviorTester.FilteringBehaviorTestAsync), StunConsts.DefaultPort)]
	public async Task TestTypeSelectsTheTesterMethodAsync(TransportType transport, StunTestType testType, string method, ushort port, CancellationToken cancellationToken)
	{
		FakeNatBehaviorTester tester = new();
		Progress<NatBehaviorResult> progress = new();

		await new Rfc5780AppService(tester).TestAsync(Input, transport, testType, progress, cancellationToken);

		await Assert.That(tester.Calls).IsEquivalentTo([new FakeNatBehaviorTester.Call(method, port, progress)]);
	}

	[Test]
	[Arguments(TransportType.Tcp)]
	[Arguments(TransportType.Tls)]
	[Arguments(TransportType.Dtls)]
	public async Task FilteringTestRequiresUdpAsync(TransportType transport, CancellationToken cancellationToken)
	{
		FakeNatBehaviorTester tester = new();

		UserFriendlyException? exception = await Assert.That(() => new Rfc5780AppService(tester).TestAsync(Input, transport, StunTestType.Filtering, cancellationToken: cancellationToken)).ThrowsExactly<UserFriendlyException>();

		using (Assert.Multiple())
		{
			await Assert.That(exception?.Failure).IsTypeOf<InputFailure.FilteringRequiresUdp>();
			await Assert.That(tester.Calls).IsEmpty();
		}
	}
}
