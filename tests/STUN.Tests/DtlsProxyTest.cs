using System.Security.Authentication;
using Tls;
using TUnit.Core.Enums;

namespace STUN.Tests;

[ClassDataSource<TestCertificate>(Shared = SharedType.PerTestSession)]
public sealed class DtlsProxyTest(TestCertificate certificate)
{
	private const int MappedPort = 40000;

	private static readonly IPEndPoint Local = new(IPAddress.Loopback, 0);

	// On a loaded machine the cold first handshake can take over 500 ms to send its ClientHello, which the test asserts was sent;
	// still well below the 10-second test timeout
	private static readonly TimeSpan ShortReceiveTimeout = TimeSpan.FromSeconds(2);

	/// <summary>
	/// A second loopback address for OTHER-ADDRESS. macOS configures only 127.0.0.1 by default,
	/// so the address cannot be bound there and the tests that use it are excluded on macOS.
	/// </summary>
	private static readonly IPAddress OtherIp = IPAddress.Parse(@"127.0.0.2");

	private static IPEndPoint Mapped(int port)
	{
		return new IPEndPoint(IPAddress.Parse(@"203.0.113.5"), port);
	}

	private static DtlsProxy CreateProxy(bool skipCertificateValidation = true)
	{
		return new DtlsProxy(new NoneUdpProxy(Local), @"localhost", skipCertificateValidation);
	}

	/// <summary>
	/// Mapping test II goes to the IP of OTHER-ADDRESS and the port of the primary server, so the primary server and the test II target need the same port.
	/// </summary>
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

	// Only an address and port dependent mapping sends a request to every server; the discovery tests cover the other mappings
	[Test]
	[ExcludeOn(OS.MacOs)]
	[Arguments(DtlsProtocols.Dtls12)]
	[Arguments(DtlsProtocols.Dtls13)]
	public async Task MappingBehaviorTestSendsEachRequestToItsTargetAsync(DtlsProtocols version, CancellationToken cancellationToken)
	{
		await using DtlsStunServer test3 = new(new IPEndPoint(OtherIp, 0), certificate.Context, Mapped(MappedPort + 3), protocols: version);
		(DtlsStunServer primary, DtlsStunServer test2) = await ListenPrimaryAndTest2Async(test3.EndPoint, version);

		await using (primary)
		await using (test2)
		{
			await using DtlsProxy proxy = CreateProxy();
			await using StunClient5389UDP client = new(primary.EndPoint, proxy);

			StunResult5389 result = await client.MappingBehaviorTestAsync(cancellationToken: cancellationToken);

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

	[Test]
	[Arguments(DtlsProtocols.Dtls12)]
	[Arguments(DtlsProtocols.Dtls13)]
	public async Task BindingTestSucceedsAsync(DtlsProtocols version, CancellationToken cancellationToken)
	{
		await using DtlsStunServer server = new(Local, certificate.Context, Mapped(MappedPort), protocols: version);
		await using DtlsProxy proxy = CreateProxy();
		await using StunClient5389UDP client = new(server.EndPoint, proxy);

		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped(MappedPort));
			await Assert.That(server.NegotiatedProtocols).IsEqualTo(version);
		}
	}

	// Each test ends its session with close_notify, and the server's late records of that session must not disturb the next handshake
	[Test]
	[Arguments(DtlsProtocols.Dtls12)]
	[Arguments(DtlsProtocols.Dtls13)]
	public async Task ConsecutiveBindingTestsToTheSameServerSucceedAsync(DtlsProtocols version, CancellationToken cancellationToken)
	{
		await using DtlsStunServer server = new(Local, certificate.Context, Mapped(MappedPort), protocols: version);
		await using DtlsProxy proxy = CreateProxy();
		await using StunClient5389UDP client = new(server.EndPoint, proxy);

		StunResult5389 first = await client.BindingTestAsync(cancellationToken: cancellationToken);
		StunResult5389 second = await client.BindingTestAsync(cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(first.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(second.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(server.RequestCount).IsEqualTo(2);
		}
	}

	// DtlsEngineOptions.HandshakeTimeout defaults to 40 seconds, longer than the 10-second default test timeout,
	// so this test times out unless ReceiveTimeout also bounds the handshake
	[Test]
	public async Task BindingTestFailsWithinReceiveTimeoutWhenServerIsSilentAsync(CancellationToken cancellationToken)
	{
		using Socket silentServer = UdpSockets.Bind(IPAddress.Loopback, 0);

		await using DtlsProxy proxy = CreateProxy();
		await using StunClient5389UDP client = new(UdpSockets.GetLocalEndPoint(silentServer), proxy) { ReceiveTimeout = ShortReceiveTimeout };

		StunResult5389 result = await client.BindingTestAsync(cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(result.BindingTestResult).IsEqualTo(BindingTestResult.Fail);
			await Assert.That(silentServer.Available).IsGreaterThan(0);
		}
	}

	[Test]
	public async Task CertificateValidationFailureThrowsAuthenticationExceptionAsync(CancellationToken cancellationToken)
	{
		await using DtlsStunServer server = new(Local, certificate.Context, Mapped(MappedPort));

		// Validates the server certificate, which a self-signed certificate fails
		await using DtlsProxy proxy = CreateProxy(skipCertificateValidation: false);
		await using StunClient5389UDP client = new(server.EndPoint, proxy);

		await Assert.That(async () => await client.BindingTestAsync(cancellationToken: cancellationToken)).Throws<AuthenticationException>();
	}
}
