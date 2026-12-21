using STUN.Server;
using System.Diagnostics;
using System.Security.Authentication;
using Tls;
using TUnit.Core.Enums;

namespace STUN.Tests;

[ClassDataSource<TestCertificate>(Shared = SharedType.PerTestSession)]
public sealed class StunTcpClientTest(TestCertificate certificate)
{
	private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 0);

	private static readonly IPEndPoint Unreached = new(IPAddress.Loopback, 3478);

	private static readonly IPEndPoint Mapped = IPEndPoint.Parse("203.0.113.5:40000");

	private static readonly StunResult5389 BindingFailed = new() { BindingTestResult = BindingTestResult.Fail };

	private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(500);

	// 每轮 Query 结束后主动关闭连接，下一轮复用本地端点；中止式关闭避免 TIME_WAIT 阻止立即绑定。
	[Test]
	[MatrixDataSource]
	public async Task ConsecutiveAuthenticatedBindingTestsSucceedAsync([Matrix(TlsProtocols.None, TlsProtocols.Tls12, TlsProtocols.Tls13)] TlsProtocols tls, [Matrix] bool throughSocks5, CancellationToken cancellationToken)
	{
		StunCredential.LongTerm credential = new("alice", "binding-test-key", "stun.example");
		StunServer protocol = new(credential) { Fingerprint = true };
		await using TcpStunServer server = tls is TlsProtocols.None ? new(Mapped, server: protocol) : new(Mapped, certificate.Context, tls, protocol);
		await using Socks5Relay? relay = throughSocks5 ? new Socks5Relay() : null;
		ITcpProxy inner = relay is null ? new DirectTcpProxy() : new Socks5TcpProxy(relay.EndPoint);
		ITcpProxy proxy = tls is TlsProtocols.None ? inner : new TlsTcpProxy(inner, "localhost", skipCertificateValidation: true);
		await using StunTcpClient client = new(Loopback, proxy);

		StunResult5389 first = await client.QueryAsync(server.EndPoint, StunTest.Binding, new() { Credential = credential, Fingerprint = true }, cancellationToken: cancellationToken);
		StunResult5389 second = await client.QueryAsync(server.EndPoint, StunTest.Binding, new() { Credential = credential, Fingerprint = true }, cancellationToken: cancellationToken);

		using (Assert.Multiple())
		{
			await Assert.That(first.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(first.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(second.BindingTestResult).IsEqualTo(BindingTestResult.Success);
			await Assert.That(second.PublicEndPoint).IsEqualTo(Mapped);
			await Assert.That(second.LocalEndPoint).IsEqualTo(first.LocalEndPoint);
			await Assert.That(server.RequestCount).IsEqualTo(4);
			await Assert.That(server.ConnectionCount).IsEqualTo(2);
			await Assert.That(server.NegotiatedProtocols).IsEqualTo(tls);
		}
	}

	[Test]
	[ExcludeOn(OS.MacOS)]
	[MatrixDataSource]
	public async Task MappingRequiresOneLiveSourceBindingAcrossDestinationsAsync([Matrix] bool throughSocks5, CancellationToken cancellationToken)
	{
		using TcpListener primary = new(Loopback);
		primary.Start();
		IPEndPoint server = (IPEndPoint)primary.LocalEndpoint;
		IPAddress otherIp = IPAddress.Parse("127.0.0.2");
		using TcpListener alternate = new(otherIp, server.Port);
		alternate.Start();
		await using Socks5Relay? relay = throughSocks5 ? new Socks5Relay() : null;
		await using StunTcpClient client = new(Loopback, relay is null ? null : new Socks5TcpProxy(relay.EndPoint));

		ValueTask<StunResult5389> query = client.QueryAsync(server, StunTest.Mapping, cancellationToken: cancellationToken);
		using TcpClient first = await primary.AcceptTcpClientAsync(cancellationToken);
		await RespondAsync(first, new IPEndPoint(otherIp, server.Port is 3479 ? 3478 : 3479));
		bool sameBinding = false;
		if (!throughSocks5)
		{
			using TcpClient second = await alternate.AcceptTcpClientAsync(cancellationToken);
			sameBinding = Equals(second.Client.RemoteEndPoint, first.Client.RemoteEndPoint) && !first.Client.Poll(TimeSpan.Zero, SelectMode.SelectRead);
			await RespondAsync(second, null);
		}

		StunResult5389 result = await query;
		await Assert.That(sameBinding).IsEqualTo(!throughSocks5);
		await Assert.That(result.PublicEndPoint).IsEqualTo(Mapped);
		await Assert.That(result.MappingBehavior).IsEqualTo(throughSocks5 ? MappingBehavior.Fail : MappingBehavior.EndpointIndependent);
		await Assert.That(alternate.Pending()).IsFalse();

		async Task RespondAsync(TcpClient connection, IPEndPoint? other)
		{
			byte[] header = new byte[StunMessage.HeaderLength];
			NetworkStream stream = connection.GetStream();
			await stream.ReadExactlyAsync(header, cancellationToken);
			IPEndPoint local = connection.Client.LocalEndPoint as IPEndPoint ?? throw new InvalidOperationException();
			StunReply reply = new StunServer().Handle(RawStunMessage.Parse(header), Mapped, local, other, StunTransport.Tcp)
				?? throw new InvalidOperationException();
			await stream.WriteAsync(reply.Message.Bytes, cancellationToken);
		}
	}

	[Test]
	public async Task CertificateValidationFailureThrowsAuthenticationExceptionAsync(CancellationToken cancellationToken)
	{
		await using TcpStunServer server = new(Mapped, certificate.Context);

		TlsTcpProxy proxy = new(new DirectTcpProxy(), "localhost");
		await using StunTcpClient client = new(Loopback, proxy);

		await Assert.ThrowsAsync<AuthenticationException>(() => client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken).AsTask());
	}

	[Test]
	public async Task BindingTestFailsAtConnectTimeoutAsync(CancellationToken cancellationToken)
	{
		// The listener completes the TCP handshake but never accepts the connection, so the TLS handshake gets no reply
		using TcpListener server = new(IPAddress.Loopback, 0);
		server.Start();
		TlsTcpProxy proxy = new(new DirectTcpProxy(), "localhost");
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = ShortTimeout };

		long start = Stopwatch.GetTimestamp();
		StunResult5389 response = await client.QueryAsync((IPEndPoint)server.LocalEndpoint, StunTest.Binding, cancellationToken: cancellationToken);
		TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

		await Assert.That(response).IsEqualTo(BindingFailed);
		await Assert.That(elapsed).IsGreaterThanOrEqualTo(ShortTimeout / 2);
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestReceiveTimeoutAsync([Matrix] bool sendGarbage, CancellationToken cancellationToken)
	{
		await using UnresponsiveTcpServer server = new(sendGarbage);
		await using StunTcpClient client = new(Loopback) { ReceiveTimeout = ShortTimeout };

		long start = Stopwatch.GetTimestamp();
		StunResult5389 response = await client.QueryAsync(server.EndPoint, StunTest.Binding, cancellationToken: cancellationToken);
		TimeSpan elapsed = Stopwatch.GetElapsedTime(start);

		await Assert.That(response).IsEqualTo(BindingFailed);
		await Assert.That(elapsed).IsGreaterThanOrEqualTo(ShortTimeout / 2);
		await Assert.That(() => server.ClientClosed).CompletesWithin(TimeSpan.FromSeconds(5));
	}

	[Test]
	public async Task CancellationReleasesTheClientButDisposalIsFinalAsync(CancellationToken cancellationToken)
	{
		await using UnresponsiveTcpServer server = new(sendGarbage: false);
		await using TcpStunServer ready = new(Mapped);
		StunTcpClient client = new(Loopback) { ReceiveTimeout = Timeout.InfiniteTimeSpan };
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		await using (client)
		{
			Task<StunResult5389> pending = client.QueryAsync(server.EndPoint, cancellationToken: cts.Token).AsTask();
			try
			{
				await Assert.ThrowsAsync<InvalidOperationException>(QueryAsync);
			}
			finally
			{
				await cts.CancelAsync();
				await Assert.ThrowsAsync<OperationCanceledException>(() => pending);
			}

			await Assert.That((await QueryAsync()).PublicEndPoint).IsEqualTo(Mapped);
		}

		await Assert.ThrowsAsync<ObjectDisposedException>(QueryAsync);

		Task<StunResult5389> QueryAsync()
		{
			return client.QueryAsync(ready.EndPoint, StunTest.Binding, cancellationToken: cancellationToken).AsTask();
		}
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestFailsWhenServerRefusesConnectionAsync([Matrix] bool useTls, CancellationToken cancellationToken)
	{
		ITcpProxy? proxy = useTls ? new TlsTcpProxy(new DirectTcpProxy(), "localhost") : null;
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		StunResult5389 response = await client.QueryAsync(TcpSockets.GetClosedEndPoint(), StunTest.Binding, cancellationToken: cancellationToken);

		await Assert.That(response).IsEqualTo(BindingFailed);
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestFailsWhenSocks5ProxyReportsServerRefusedAsync([Matrix] bool useTls, CancellationToken cancellationToken)
	{
		await using Socks5Relay relay = new();
		Socks5TcpProxy socks5 = new(relay.EndPoint);
		ITcpProxy proxy = useTls ? new TlsTcpProxy(socks5, "localhost") : socks5;
		await using StunTcpClient client = new(Loopback, proxy);

		StunResult5389 response = await client.QueryAsync(TcpSockets.GetClosedEndPoint(), StunTest.Binding, cancellationToken: cancellationToken);

		await Assert.That(response).IsEqualTo(BindingFailed);
	}

	[Test]
	public async Task Socks5HandshakeTimeoutDoesNotImplyStunFailureAsync(CancellationToken cancellationToken)
	{
		using TcpListener silentProxy = new(IPAddress.Loopback, 0);
		silentProxy.Start();
		Socks5TcpProxy socks5 = new((IPEndPoint)silentProxy.LocalEndpoint);
		await using StunTcpClient client = new(Loopback, new TlsTcpProxy(socks5, "localhost")) { ConnectTimeout = ShortTimeout };

		await Assert.ThrowsAsync<TimeoutException>(() => client.QueryAsync(Unreached, StunTest.Binding, cancellationToken: cancellationToken).AsTask());
	}

	[Test]
	public async Task BindingTestThrowsWhenSocks5ProxyRefusesConnectionAsync(CancellationToken cancellationToken)
	{
		Socks5TcpProxy proxy = new(TcpSockets.GetClosedEndPoint());
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		await Assert.ThrowsAsync<SocketException>(() => client.QueryAsync(Unreached, StunTest.Binding, cancellationToken: cancellationToken).AsTask());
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
					byte[] buffer = new byte[StunMessage.HeaderLength];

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
