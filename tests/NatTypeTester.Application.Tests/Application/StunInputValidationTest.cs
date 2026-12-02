namespace NatTypeTester.Application.Tests.Application;

// 输入在访问网络之前解析，格式错误给出用户能看懂的原因
public sealed class StunInputValidationTest
{
	[Test]
	public async Task InvalidSocks5AddressIsRejectedAsync(CancellationToken cancellationToken)
	{
		StunTestInput input = new()
		{
			StunServer = "127.0.0.1",
			Proxy = new ProxyOptions { Type = ProxyType.Socks5, Server = "/dw.[/[:114" }
		};

		UserFriendlyException? exception = await Assert.That(() => new Rfc5780AppService(new FakeNatBehaviorTester()).TestAsync(input, TransportType.Udp, StunTestType.Combining, cancellationToken: cancellationToken)).ThrowsExactly<UserFriendlyException>();

		await Assert.That(exception?.Failure).IsTypeOf<InputFailure.InvalidProxyAddress>();
	}

	[Test]
	public async Task InvalidLocalEndPointIsRejectedAsync(CancellationToken cancellationToken)
	{
		StunTestInput input = new()
		{
			StunServer = "127.0.0.1",
			Proxy = new ProxyOptions { Type = ProxyType.Plain },
			LocalEndPoint = "127.0.0.1:65536"
		};

		UserFriendlyException? exception = await Assert.That(() => new Rfc5780AppService(new FakeNatBehaviorTester()).TestAsync(input, TransportType.Udp, StunTestType.Combining, cancellationToken: cancellationToken)).ThrowsExactly<UserFriendlyException>();

		await Assert.That(exception?.Failure).IsTypeOf<InputFailure.InvalidLocalEndPoint>();
	}
}
