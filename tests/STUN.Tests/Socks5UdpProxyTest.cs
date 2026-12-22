using Microsoft.Extensions.Time.Testing;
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
		await using UdpStunServer server = new(Mapped);
		await using Socks5Relay relay = new(credential);
		Socks5UdpProxy proxy = new(Loopback, relay.EndPoint, credential);
		await using StunUdpClient client = new(proxy);

		StunResult5389 result = await client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(result.LocalEndPoint).IsEqualTo(relay.AssociatedClient);
		}
	}

	[Test]
	public async Task ConsecutiveAuthenticatedDtlsBindingTestsSucceedAsync(CancellationToken cancellationToken)
	{
		StunCredential.LongTerm credential = new("alice", "binding-test-key", "stun.example");
		await using DtlsStunServer server = new(Loopback, certificate.Context, Mapped, server: new STUN.Server.StunServer(credential) { Fingerprint = true });
		await using Socks5Relay relay = new();
		DtlsProxy proxy = new(new Socks5UdpProxy(Loopback, relay.EndPoint), @"localhost", skipCertificateValidation: true);
		await using StunUdpClient client = new(proxy) { TimeProvider = new FakeTimeProvider() };

		StunResult5389 first = await client.QueryAsync(server.EndPoint, StunTest.Binding, new() { Credential = credential, Fingerprint = true }, cancellationToken: cancellationToken);
		await Assert.That(server.RequestCount).IsEqualTo(2);
		await Assert.That(first.LocalEndPoint).IsEqualTo(relay.AssociatedClient);
		StunResult5389 second = await client.QueryAsync(server.EndPoint, StunTest.Binding, new() { Credential = credential, Fingerprint = true }, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(first.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(first.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(second.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(second.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(second.LocalEndPoint).IsEqualTo(relay.AssociatedClient);
			await Assert.That(server.RequestCount).IsEqualTo(4);
		}
	}

	[Test]
	public async Task ReceiveBufferOnlyNeedsSpaceForStunPayloadAsync(CancellationToken cancellationToken)
	{
		await using UdpStunServer server = new(Mapped, new STUN.Server.StunServer());
		await using Socks5Relay relay = new();
		await using Socks5UdpProxy proxy = new(Loopback, relay.EndPoint);
		StunMessage request = new StunMessageBuilder().Build();
		StunMessageBuilder response = new(StunMessageType.BindingResponse, request.TransactionId);
		response.AddAddress(AttributeType.XorMappedAddress, Mapped);
		StunMessage expected = response.Build();
		// 缓冲仅容纳完整 STUN 响应；SOCKS5 封装必须由代理自行预留空间。
		byte[] buffer = new byte[expected.Bytes.Length];

		await proxy.ConnectAsync(cancellationToken);
		await proxy.SendToAsync(request.Bytes, server.EndPoint, cancellationToken);
		UdpProxyReceiveResult received = await proxy.ReceiveFromAsync(buffer, cancellationToken) ?? throw new EndOfStreamException();

		using (Assert.Multiple())
		{
			await Assert.That(received.ReceivedBytes).IsEqualTo(buffer.Length);
			await Assert.That(buffer.AsSpan().SequenceEqual(expected.Bytes.Span)).IsTrue();
			await Assert.That(received.Remote).IsEqualTo(server.EndPoint);
			await Assert.That(received.Local).IsEqualTo(relay.AssociatedClient);
		}
	}
}
