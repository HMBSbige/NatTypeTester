using Socks5;

namespace STUN.Tests;

[ClassDataSource<TestCertificate>(Shared = SharedType.PerTestSession)]
public sealed class Socks5UdpProxyTest(TestCertificate certificate)
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse(@"203.0.113.5:40000");

	private static readonly Socks5Credential Credential = new(@"user", @"password");

	// The server responds from another port, so the relay must pass back datagrams from any source
	[Test]
	[MatrixDataSource]
	public async Task BindingTestSucceedsAsync([Matrix] bool authenticate, CancellationToken cancellationToken)
	{
		Socks5Credential? credential = authenticate ? Credential : null;
		await using UdpStunServer server = UdpStunServer.Responding(Mapped, Interference.None);
		await using Socks5Relay relay = new(credential);
		await using Socks5UdpProxy proxy = new(Loopback, relay.EndPoint, credential);
		await using StunClient5389UDP client = new(server.EndPoint, proxy);

		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(result.LocalEndPoint).IsEqualTo(relay.AssociatedClient);
		}
	}

	[Test]
	public async Task DtlsBindingTestSucceedsAsync(CancellationToken cancellationToken)
	{
		await using DtlsStunServer server = new(Loopback, certificate.Context, Mapped);
		await using Socks5Relay relay = new();
		await using DtlsProxy proxy = new(new Socks5UdpProxy(Loopback, relay.EndPoint), @"localhost", skipCertificateValidation: true);
		await using StunClient5389UDP client = new(server.EndPoint, proxy);

		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(result.LocalEndPoint).IsEqualTo(relay.AssociatedClient);
		}
	}
}
