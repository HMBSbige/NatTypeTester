using Microsoft.Extensions.Time.Testing;
using System.Security.Authentication;
using Tls;
using TUnit.Core.Enums;

namespace STUN.Tests;

[ClassDataSource<TestCertificate>(Shared = SharedType.PerTestSession)]
public sealed class DtlsProxyTest(TestCertificate certificate)
{
	private const int MappedPort = 40000;

	private static readonly IPEndPoint Local = new(IPAddress.Loopback, 0);

	// macOS only binds 127.0.0.1 by default.
	private static readonly IPAddress OtherIp = IPAddress.Parse("127.0.0.2");

	private static IPEndPoint Mapped(int port)
	{
		return new IPEndPoint(IPAddress.Parse("203.0.113.5"), port);
	}

	private static DtlsProxy CreateProxy(bool skipCertificateValidation = true)
	{
		return new DtlsProxy(new NoneUdpProxy(Local), "localhost", skipCertificateValidation);
	}

	// Mapping II changes the IP, not the port.
	private async Task<(DtlsStunServer Primary, DtlsStunServer Test2)> ListenPrimaryAndTest2Async(IPEndPoint test3, DtlsProtocols version)
	{
		for (int attempt = 1; ; ++attempt)
		{
			DtlsStunServer primary = new(Local, certificate.Context, Mapped(MappedPort), test3, version);

			try
			{
				return (primary, new DtlsStunServer(new IPEndPoint(OtherIp, primary.EndPoint.Port), certificate.Context, Mapped(MappedPort + 2), protocols: version));
			}
			catch (SocketException) when (attempt < 10)
			{
				await primary.DisposeAsync();
			}
			catch
			{
				await primary.DisposeAsync();
				throw;
			}
		}
	}

	[Test]
	[ExcludeOn(OS.MacOS)]
	[Arguments(DtlsProtocols.Dtls12)]
	[Arguments(DtlsProtocols.Dtls13)]
	public async Task MappingBehaviorTestSendsEachRequestToItsTargetAsync(DtlsProtocols version, CancellationToken cancellationToken)
	{
		await using DtlsStunServer test3 = new(new IPEndPoint(OtherIp, 0), certificate.Context, Mapped(MappedPort + 3), protocols: version);
		(DtlsStunServer primary, DtlsStunServer test2) = await ListenPrimaryAndTest2Async(test3.EndPoint, version);

		await using (primary)
		await using (test2)
		{
			DtlsProxy proxy = CreateProxy();
			await using StunUdpClient client = new(proxy) { TimeProvider = new FakeTimeProvider() };

			StunResult5389 result = await client.QueryAsync(primary.EndPoint, StunTest.Mapping, cancellationToken: cancellationToken);

			using (Assert.Multiple())
			{
				await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
				await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped(MappedPort));
				await Assert.That(result.OtherEndPoint).IsEqualTo(test3.EndPoint);
				await Assert.That(result.MappingBehavior).IsEqualTo(MappingBehavior.AddressAndPortDependent);
				await Assert.That(primary.RequestCount).IsEqualTo(1);
				await Assert.That(test2.RequestCount).IsEqualTo(1);
				await Assert.That(test3.RequestCount).IsEqualTo(1);
				await Assert.That(primary.NegotiatedProtocols).IsEqualTo(version);
				await Assert.That(test2.NegotiatedProtocols).IsEqualTo(version);
				await Assert.That(test3.NegotiatedProtocols).IsEqualTo(version);
			}
		}
	}

	// Each test ends its session with close_notify, and the server's late records of that session must not disturb the next handshake
	[Test]
	[Arguments(DtlsProtocols.Dtls12)]
	[Arguments(DtlsProtocols.Dtls13)]
	public async Task ConsecutiveAuthenticatedBindingTestsToTheSameServerSucceedAsync(DtlsProtocols version, CancellationToken cancellationToken)
	{
		StunCredential.LongTerm credential = new("alice", "binding-test-key", "stun.example");
		await using DtlsStunServer server = new(Local, certificate.Context, Mapped(MappedPort), protocols: version, server: new STUN.Server.StunServer(credential) { Fingerprint = true });
		DtlsProxy proxy = CreateProxy();
		await using StunUdpClient client = new(proxy) { TimeProvider = new FakeTimeProvider() };

		StunResult5389 first = await client.QueryAsync(server.EndPoint, StunTest.Binding, new() { Credential = credential, Fingerprint = true }, cancellationToken: cancellationToken);
		await Assert.That(server.RequestCount).IsEqualTo(2);
		await Assert.That(server.NegotiatedProtocols).IsEqualTo(version);
		StunResult5389 second = await client.QueryAsync(server.EndPoint, StunTest.Binding, new() { Credential = credential, Fingerprint = true }, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(first.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(first.PublicEndPoint).IsEqualTo(Mapped(MappedPort));
			await Assert.That(second.PublicEndPoint).IsEqualTo(Mapped(MappedPort));
			await Assert.That(second.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(server.RequestCount).IsEqualTo(4);
			await Assert.That(server.ConnectionCount).IsEqualTo(2);
			await Assert.That(server.NegotiatedProtocols).IsEqualTo(version);
		}
	}

	[Test]
	[MatrixDataSource]
	public async Task SilentHandshakeDistinguishesTimeoutFromCallerCancellationAsync([Matrix] bool cancel, CancellationToken cancellationToken)
	{
		FakeTimeProvider time = new();
		using Socket server = UdpSockets.Bind(IPAddress.Loopback, 0);
		ObservingUdpProxy proxy = new(CreateProxy());
		await using StunUdpClient client = new(proxy) { TimeProvider = time };
		using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		Task<StunResult5389> query = client.QueryAsync(server.GetLocalEndPoint(), StunTest.Binding, cancellationToken: caller.Token).AsTask();
		SocketReceiveFromResult hello = await server.ReceiveFromAsync(new byte[ushort.MaxValue], SocketFlags.None, Local, cancellationToken);
		await Assert.That(hello.ReceivedBytes).IsGreaterThan(0);

		if (cancel)
		{
			await caller.CancelAsync();
			await Assert.ThrowsAsync<OperationCanceledException>(() => query);
		}
		else
		{
			await time.AssertCanceledAtAsync(client.ReceiveTimeout, proxy.Sending);
			await Assert.That((await query).BindingTestResult).IsEqualTo(BindingTestResult.Fail);
		}
	}

	[Test]
	public async Task PeerCloseBeforeResponseEndsTheTransactionAsync(CancellationToken cancellationToken)
	{
		using DtlsConfiguration config = DtlsConfiguration.CreateServer(new DtlsServerOptions { ServerCertificateContexts = [certificate.Context], EnabledProtocols = DtlsProtocols.Dtls12 });
		await using DtlsListener listener = DtlsListener.Listen(Local, config);
		await using StunUdpClient client = new(CreateProxy());

		ValueTask<StunResult5389> binding = client.QueryAsync(listener.LocalEndPoint, StunTest.Binding, cancellationToken: cancellationToken);
		await using (DtlsTransport connection = await listener.AcceptAsync(cancellationToken))
		{
			await connection.ReceiveAsync(new byte[StunMessage.HeaderLength], cancellationToken);
		}

		await Assert.That((await binding).BindingTestResult).IsEqualTo(BindingTestResult.Fail);
	}

	[Test]
	public async Task CertificateValidationFailureThrowsAuthenticationExceptionAsync(CancellationToken cancellationToken)
	{
		await using DtlsStunServer server = new(Local, certificate.Context, Mapped(MappedPort));

		DtlsProxy proxy = CreateProxy(skipCertificateValidation: false);
		await using StunUdpClient client = new(proxy) { TimeProvider = new FakeTimeProvider() };

		await Assert.ThrowsAsync<AuthenticationException>(() => client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken).AsTask());
	}
}
