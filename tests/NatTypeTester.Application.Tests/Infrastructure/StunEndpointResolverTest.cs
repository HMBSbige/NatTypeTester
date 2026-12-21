using NatTypeTester.Infrastructure.Stun;
using System.Net;
using System.Net.Sockets;

namespace NatTypeTester.Application.Tests.Infrastructure;

public sealed class StunEndpointResolverTest
{
	[Test]
	[Arguments("192.0.2.1", null, null, "0.0.0.0:0")]
	[Arguments("[2001:db8::1]", null, "[2001:db8::2]:12345", "[2001:db8::2]:12345")]
	[Arguments("192.0.2.1", "[2001:db8::1]", null, "[::]:0")]
	[Arguments("[2001:db8::1]", "192.0.2.1", "192.0.2.2:12345", "192.0.2.2:12345")]
	public async Task LocalBindingFollowsDirectHopAsync(string server, string? proxy, string? local, string expectedLocal, CancellationToken cancellationToken)
	{
		StunTestRequest request = new(new HostEndpoint(server, 3478), proxy is null ? null : new ProxySettings(new HostEndpoint(proxy, 1080), null), local is null ? null : IPEndPoint.Parse(local), false);

		StunEndpointResolver.ResolvedEndpoints endpoints = await StunEndpointResolver.ResolveAsync(request, cancellationToken);

		await Assert.That(endpoints.Server).IsEqualTo(new IPEndPoint(IPAddress.Parse(server), 3478));
		await Assert.That(endpoints.Local).IsEqualTo(IPEndPoint.Parse(expectedLocal));
		await Assert.That(endpoints.Proxy?.Server).IsEqualTo(proxy is null ? null : new IPEndPoint(IPAddress.Parse(proxy), 1080));
	}

	[Test]
	[Arguments("192.0.2.1", null, "[2001:db8::2]:12345")]
	[Arguments("[2001:db8::1]", "192.0.2.1", "[2001:db8::2]:12345")]
	public async Task RejectsLocalFamilyMismatchWithDirectHopAsync(string server, string? proxy, string local, CancellationToken cancellationToken)
	{
		StunTestRequest request = new(new HostEndpoint(server, 3478), proxy is null ? null : new ProxySettings(new HostEndpoint(proxy, 1080), null), IPEndPoint.Parse(local), false);

		await Assert.That(() => StunEndpointResolver.ResolveAsync(request, cancellationToken)).Throws<SocketException>();
	}
}
