namespace NatTypeTester.Application.Tests.Application;

public sealed class StunServerListAppServiceTest
{
	[Test]
	public async Task LoadedServersAreNormalizedAndDeduplicatedAsync(CancellationToken cancellationToken)
	{
		Mock<IStunServerListSource> source = IStunServerListSource.Mock();
		source.ReadFileLinesAsync(AnyArgs()).Returns(["stun.example.com:3478", "  ", "not a server", "STUN.EXAMPLE.COM", " stun.example.org:5349 ", "[::1]:3478"]);
		StunServerListAppService service = new(source.Object);

		IReadOnlyList<string> servers = await service.LoadAsync(new LoadStunServerListInput { Uri = "servers.txt", Proxy = new ProxyOptions { Type = ProxyType.Plain } }, cancellationToken);

		await Assert.That(servers).IsEquivalentTo(["stun.example.com", "stun.example.org:5349", "[::1]"], CollectionOrdering.Matching);
	}

	[Test]
	public async Task LocalFileIgnoresAnInvalidProxyAsync(CancellationToken cancellationToken)
	{
		Mock<IStunServerListSource> source = IStunServerListSource.Mock();
		source.ReadFileLinesAsync("servers.txt", Any()).Returns(["stun.example.com"]);
		StunServerListAppService service = new(source.Object);
		LoadStunServerListInput input = new()
		{
			Uri = "servers.txt",
			Proxy = new ProxyOptions { Type = ProxyType.Socks5, Server = "/dw.[/[:114" }
		};

		IReadOnlyList<string> servers = await service.LoadAsync(input, cancellationToken);

		await Assert.That(servers).IsEquivalentTo(["stun.example.com"]);
		source.DownloadLinesAsync(AnyArgs()).WasNeverCalled();
	}
}
