using TUnit.Mocks.Verification;

namespace NatTypeTester.Application.Tests.Application;

public sealed class Rfc5780AppServiceTest
{
	private static readonly StunTestInput Input = new()
	{
		StunServer = "stun.example.com",
		Proxy = ProxyOptions.Direct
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
		INatBehaviorTesterMock tester = INatBehaviorTester.Mock();
		Progress<NatBehaviorResult> progress = new();

		await new Rfc5780AppService(tester).TestAsync(Input, transport, testType, progress, cancellationToken);

		CallRecord call = await Assert.That(tester.Invocations).HasSingleItem();
		await Assert.That(call.MemberName).IsEqualTo(method);
		StunTestRequest request = await Assert.That(call.Arguments.OfType<StunTestRequest>()).HasSingleItem();
		await Assert.That(request.Server.Port).IsEqualTo(port);
		await Assert.That(call.Arguments).Contains(progress);
	}

	[Test]
	[Arguments("  ", "unused", null, null)]
	[Arguments("user", null, "user", "")]
	[Arguments(" user ", " password ", " user ", " password ")]
	public async Task Socks5AuthenticationRequiresAUserNameAsync(string userName, string? password, string? expectedUserName, string? expectedPassword, CancellationToken cancellationToken)
	{
		INatBehaviorTesterMock tester = INatBehaviorTester.Mock();
		StunTestInput input = Input with { Proxy = ProxyOptions.Create(ProxyType.Socks5, "localhost", userName, password) };

		await new Rfc5780AppService(tester).TestAsync(input, TransportType.Udp, StunTestType.Binding, cancellationToken: cancellationToken);

		CallRecord call = await Assert.That(tester.Invocations).HasSingleItem();
		StunTestRequest request = await Assert.That(call.Arguments.OfType<StunTestRequest>()).HasSingleItem();
		ProxySettings proxy = await Assert.That(request.Proxy).IsNotNull();
		await Assert.That(proxy.Credential?.UserName).IsEqualTo(expectedUserName);
		await Assert.That(proxy.Credential?.Password).IsEqualTo(expectedPassword);
	}

	[Test]
	[Arguments("/dw.[/[:114")]
	[Arguments(null)]
	public Task InvalidSocks5AddressIsRejectedAsync(string? server, CancellationToken cancellationToken)
	{
		StunTestInput input = Input with { Proxy = ProxyOptions.Create(ProxyType.Socks5, server) };
		return AssertRejectedAsync<InputFailure.InvalidProxyAddress>(input, TransportType.Udp, StunTestType.Combining, cancellationToken);
	}

	[Test]
	public Task InvalidLocalEndPointIsRejectedAsync(CancellationToken cancellationToken)
	{
		StunTestInput input = Input with { LocalEndPoint = "127.0.0.1:65536" };
		return AssertRejectedAsync<InputFailure.InvalidLocalEndPoint>(input, TransportType.Udp, StunTestType.Combining, cancellationToken);
	}

	[Test]
	[Arguments(TransportType.Tcp)]
	[Arguments(TransportType.Tls)]
	[Arguments(TransportType.Dtls)]
	public Task FilteringTestRequiresUdpAsync(TransportType transport, CancellationToken cancellationToken)
	{
		return AssertRejectedAsync<InputFailure.FilteringRequiresUdp>(Input, transport, StunTestType.Filtering, cancellationToken);
	}

	private static async Task AssertRejectedAsync<TFailure>(StunTestInput input, TransportType transport, StunTestType testType, CancellationToken cancellationToken) where TFailure : InputFailure
	{
		INatBehaviorTesterMock tester = INatBehaviorTester.Mock();
		Rfc5780AppService service = new(tester);

		UserFriendlyException? exception = await Assert.ThrowsExactlyAsync<UserFriendlyException>(() => service.TestAsync(input, transport, testType, cancellationToken: cancellationToken));

		using (Assert.Multiple())
		{
			await Assert.That(exception?.Failure).IsTypeOf<TFailure>();
			await Assert.That(tester.Invocations).IsEmpty();
		}
	}
}
