using System.Diagnostics;
using System.Security.Authentication;
using Tls;

namespace STUN.Tests;

[ClassDataSource<TestCertificate>(Shared = SharedType.PerTestSession)]
public sealed class StunClient5389TCPTest(TestCertificate certificate)
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Unreached = new(IPAddress.Loopback, 3478);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse(@"203.0.113.5:40000");

	private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(500);

	// The client closes each connection first, and each request after the first binds the local endpoint of the one before,
	// which only an abortive close frees at once
	[Test]
	[MatrixDataSource]
	public async Task ConsecutiveBindingTestsSucceedAsync([Matrix(TlsProtocols.None, TlsProtocols.Tls12, TlsProtocols.Tls13)] TlsProtocols tls, [Matrix] bool throughSocks5, CancellationToken cancellationToken)
	{
		// TlsProtocols.None stands for TCP without TLS
		await using TcpStunServer server = tls is TlsProtocols.None ? new(Mapped) : new(Mapped, certificate.Context, tls);
		await using Socks5Relay? relay = throughSocks5 ? new Socks5Relay() : null;
		ITcpProxy inner = relay is null ? new DirectTcpProxy() : new Socks5TcpProxy(relay.EndPoint);
		using ITcpProxy proxy = tls is TlsProtocols.None ? inner : new TlsTcpProxy(inner, @"localhost", skipCertificateValidation: true);
		await using StunClient5389TCP client = new(server.EndPoint, Loopback, proxy);

		StunResult5389 first = await client.BindingTestAsync(cancellationToken: cancellationToken);
		StunResult5389 second = await client.BindingTestAsync(cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(first.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(first.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(second.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(second.LocalEndPoint).IsEqualTo(first.LocalEndPoint);
			await Assert.That(server.RequestCount).IsEqualTo(2);
			await Assert.That(server.NegotiatedProtocols).IsEqualTo(tls);
		}
	}

	// A refused certificate is a configuration problem, not a result of the NAT test, as with DTLS
	[Test]
	public async Task CertificateValidationFailureThrowsAuthenticationExceptionAsync(CancellationToken cancellationToken)
	{
		await using TcpStunServer server = new(Mapped, certificate.Context);

		// Validates the server certificate, which a self-signed certificate fails
		using TlsTcpProxy proxy = new(new DirectTcpProxy(), @"localhost");
		await using StunClient5389TCP client = new(server.EndPoint, Loopback, proxy);

		await Assert.That(async () => await client.BindingTestAsync(cancellationToken: cancellationToken)).Throws<AuthenticationException>();
	}

	[Test]
	public async Task BindingTestFailsAtConnectTimeoutAsync(CancellationToken cancellationToken)
	{
		// The listener completes the TCP handshake but never accepts the connection, so the TLS handshake gets no reply
		using TcpListener server = new(IPAddress.Loopback, 0);
		server.Start();
		using TlsTcpProxy proxy = new(new DirectTcpProxy(), @"localhost");
		await using StunClient5389TCP client = new((IPEndPoint)server.LocalEndpoint, Loopback, proxy) { ConnectTimeout = ShortTimeout };

		long start = Stopwatch.GetTimestamp();
		StunResult5389 response = await client.BindingTestAsync(cancellationToken: cancellationToken);
		TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

		await Assert.That(response).IsEqualTo(new StunResult5389
		{
			BindingTestResult = BindingTestResult.Fail
		});
		// Only the connect timeout can end the TLS handshake, and not before it elapses (with slack for coarse timers)
		await Assert.That(elapsed).IsGreaterThanOrEqualTo(ShortTimeout / 2);
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestReceiveTimeoutAsync([Matrix] bool sendGarbage, CancellationToken cancellationToken)
	{
		await using UnresponsiveTcpServer server = new(sendGarbage);
		await using StunClient5389TCP client = new(server.EndPoint, Loopback) { ReceiveTimeout = ShortTimeout };

		long start = Stopwatch.GetTimestamp();
		StunResult5389 response = await client.BindingTestAsync(cancellationToken: cancellationToken);
		TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

		await Assert.That(response).IsEqualTo(new StunResult5389
		{
			BindingTestResult = BindingTestResult.Fail
		});
		// The server keeps the connection open, so only the receive timeout can end the request,
		// and not before it elapses (with slack for coarse timers)
		await Assert.That(elapsed).IsGreaterThanOrEqualTo(ShortTimeout / 2);
		await Assert.That(() => server.ClientClosed).CompletesWithin(TimeSpan.FromSeconds(5));
	}

	// A canceled request is not an unanswered one, which would conclude Fail as if the server were silent
	[Test]
	public async Task QueryThrowsWhenCanceledAsync(CancellationToken cancellationToken)
	{
		await using UnresponsiveTcpServer server = new(sendGarbage: false);
		// Outlasts the test timeout, so only the cancellation can end the request in time
		await using StunClient5389TCP client = new(server.EndPoint, Loopback) { ReceiveTimeout = TimeSpan.FromSeconds(30) };
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		cts.CancelAfter(TimeSpan.FromMilliseconds(200));

		await Assert.That(async () => await client.QueryAsync(cancellationToken: cts.Token)).Throws<OperationCanceledException>();
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestFailsWhenServerRefusesConnectionAsync([Matrix] bool useTls, CancellationToken cancellationToken)
	{
		using ITcpProxy? proxy = useTls ? new TlsTcpProxy(new DirectTcpProxy(), @"localhost") : null;
		// Without ConnectTimeout, only the refusal can end the connection attempt
		await using StunClient5389TCP client = new(GetClosedEndPoint(), Loopback, proxy) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		StunResult5389 response = await client.BindingTestAsync(cancellationToken: cancellationToken);

		await Assert.That(response).IsEqualTo(new StunResult5389
		{
			BindingTestResult = BindingTestResult.Fail
		});
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestFailsWhenSocks5ProxyReportsServerRefusedAsync([Matrix] bool useTls, CancellationToken cancellationToken)
	{
		await using Socks5Relay relay = new();
		Socks5TcpProxy socks5 = new(relay.EndPoint);
		using ITcpProxy proxy = useTls ? new TlsTcpProxy(socks5, @"localhost") : socks5;
		await using StunClient5389TCP client = new(GetClosedEndPoint(), Loopback, proxy);

		StunResult5389 response = await client.BindingTestAsync(cancellationToken: cancellationToken);

		await Assert.That(response).IsEqualTo(new StunResult5389
		{
			BindingTestResult = BindingTestResult.Fail
		});
	}

	[Test]
	public async Task BindingTestThrowsWhenSocks5ProxyRefusesConnectionAsync(CancellationToken cancellationToken)
	{
		using Socks5TcpProxy proxy = new(GetClosedEndPoint());
		await using StunClient5389TCP client = new(Unreached, Loopback, proxy) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		// An unreachable proxy is a configuration problem, not a result of the NAT test
		await Assert.That(async () => await client.BindingTestAsync(cancellationToken: cancellationToken)).Throws<SocketException>();
	}

	private static IPEndPoint GetClosedEndPoint()
	{
		using TcpListener listener = new(IPAddress.Loopback, 0);
		listener.Start();
		return (IPEndPoint)listener.LocalEndpoint;
	}

	private sealed class UnresponsiveTcpServer : IAsyncDisposable
	{
		private static readonly TimeSpan GarbageInterval = TimeSpan.FromMilliseconds(100);

		private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
		private readonly CancellationTokenSource _stopCts = new();

		public IPEndPoint EndPoint { get; }

		public Task ClientClosed { get; }

		public UnresponsiveTcpServer(bool sendGarbage)
		{
			_listener.Start();
			EndPoint = (IPEndPoint)_listener.LocalEndpoint;
			ClientClosed = ServeAsync(sendGarbage, _stopCts.Token);
		}

		private async Task ServeAsync(bool sendGarbage, CancellationToken cancellationToken)
		{
			using Socket socket = await _listener.AcceptSocketAsync(cancellationToken);

			try
			{
				if (sendGarbage)
				{
					while (true)
					{
						await socket.SendAsync(RawStunMessage.NotStun, cancellationToken);
						await Task.Delay(GarbageInterval, cancellationToken);
					}
				}
				else
				{
					byte[] buffer = new byte[StunMessage5389.HeaderLength];

					while (await socket.ReceiveAsync(buffer, cancellationToken) > 0)
					{
						// Discard the request and never reply
					}
				}
			}
			catch (SocketException)
			{
				// The client reset the connection
			}
		}

		public async ValueTask DisposeAsync()
		{
			await _stopCts.CancelAsync();

			try
			{
				await ClientClosed;
			}
			catch (OperationCanceledException)
			{
				// Stopped while the connection was still open, or before the client connected
			}
			finally
			{
				_listener.Dispose();
				_stopCts.Dispose();
			}
		}
	}
}
