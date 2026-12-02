namespace NatTypeTester.Application.Tests.Application;

public sealed class StunServerListAppServiceTest
{
	[Test]
	public async Task LoadedServersAreNormalizedAndDeduplicatedAsync(CancellationToken cancellationToken)
	{
		StunServerListAppService service = new(new FakeStunServerListSource("stun.example.com:3478", "  ", "not a server", "STUN.EXAMPLE.COM", " stun.example.org:5349 ", "[::1]:3478"));

		IReadOnlyList<string> servers = await service.LoadAsync(new LoadStunServerListInput { Uri = "servers.txt", Proxy = new ProxyOptions { Type = ProxyType.Plain } }, cancellationToken);

		await Assert.That(servers).IsEquivalentTo(["stun.example.com", "stun.example.org:5349", "[::1]"], CollectionOrdering.Matching);
	}

	[Test]
	public async Task LocalFileIgnoresAnInvalidProxyAsync(CancellationToken cancellationToken)
	{
		FakeStunServerListSource source = new("stun.example.com");
		StunServerListAppService service = new(source);
		LoadStunServerListInput input = new()
		{
			Uri = "servers.txt",
			Proxy = new ProxyOptions { Type = ProxyType.Socks5, Server = "/dw.[/[:114" }
		};

		IReadOnlyList<string> servers = await service.LoadAsync(input, cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(servers).IsEquivalentTo(["stun.example.com"]);
			await Assert.That(source.ReadPath).IsEqualTo("servers.txt");
			await Assert.That(source.DownloadedAddress).IsNull();
		}
	}
}
