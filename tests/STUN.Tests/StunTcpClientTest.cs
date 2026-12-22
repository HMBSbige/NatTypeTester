using Microsoft.Extensions.Time.Testing;
using STUN.Server;
using System.IO.Pipelines;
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

	private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(1);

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
		FakeTimeProvider time = new();
		using TcpListener server = new(Loopback);
		server.Start();
		ObservingTcpProxy proxy = new(new TlsTcpProxy(new DirectTcpProxy(), "localhost"));
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = Deadline, TimeProvider = time };

		Task<StunResult5389> query = client.QueryAsync((IPEndPoint)server.LocalEndpoint, StunTest.Binding, cancellationToken: cancellationToken).AsTask();
		using TcpClient peer = await server.AcceptTcpClientAsync(cancellationToken);
		await peer.GetStream().ReadExactlyAsync(new byte[1], cancellationToken);
		await time.AssertCanceledAtAsync(Deadline, proxy.Connecting);

		await Assert.That(await query).IsEqualTo(BindingFailed);
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestReceiveTimeoutAsync([Matrix] bool sendGarbage, CancellationToken cancellationToken)
	{
		FakeTimeProvider time = new();
		using TcpListener server = new(Loopback);
		server.Start();
		ObservingTcpProxy proxy = new(new DirectTcpProxy(), sendGarbage ? RawStunMessage.NotStun.Length : 0);
		await using StunTcpClient client = new(Loopback, proxy) { ReceiveTimeout = Deadline, TimeProvider = time };

		Task<StunResult5389> query = client.QueryAsync((IPEndPoint)server.LocalEndpoint, StunTest.Binding, cancellationToken: cancellationToken).AsTask();
		using TcpClient peer = await server.AcceptTcpClientAsync(cancellationToken);
		NetworkStream stream = peer.GetStream();
		await stream.ReadExactlyAsync(new byte[StunMessage.HeaderLength], cancellationToken);
		if (sendGarbage)
		{
			time.Advance(Deadline / 2);
			await stream.WriteAsync(RawStunMessage.NotStun, cancellationToken);
		}

		CancellationToken read = await proxy.PendingRead.WaitAsync(cancellationToken);
		await time.AssertCanceledAtAsync(Deadline, read);
		await Assert.That(await query).IsEqualTo(BindingFailed);

		try
		{
			await Assert.That(await peer.Client.ReceiveAsync(new byte[1], cancellationToken)).IsEqualTo(0);
		}
		catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset)
		{
			// An abortive close sends RST instead of EOF.
		}
	}

	[Test]
	public async Task CancellationReleasesTheClientButDisposalIsFinalAsync(CancellationToken cancellationToken)
	{
		using TcpListener server = new(Loopback);
		server.Start();
		await using TcpStunServer ready = new(Mapped);
		StunTcpClient client = new(Loopback) { ReceiveTimeout = Timeout.InfiniteTimeSpan };
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		await using (client)
		{
			Task<StunResult5389> pending = client.QueryAsync((IPEndPoint)server.LocalEndpoint, cancellationToken: cts.Token).AsTask();
			using TcpClient peer = await server.AcceptTcpClientAsync(cancellationToken);
			try
			{
				await peer.GetStream().ReadExactlyAsync(new byte[StunMessage.HeaderLength], cancellationToken);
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
		using TcpClient notListening = new(Loopback);
		ITcpProxy? proxy = useTls ? new TlsTcpProxy(new DirectTcpProxy(), "localhost") : null;
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		StunResult5389 response = await client.QueryAsync(notListening.Client.GetLocalEndPoint(), StunTest.Binding, cancellationToken: cancellationToken);

		await Assert.That(response).IsEqualTo(BindingFailed);
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestFailsWhenSocks5ProxyReportsServerRefusedAsync([Matrix] bool useTls, CancellationToken cancellationToken)
	{
		using TcpClient notListening = new(Loopback);
		await using Socks5Relay relay = new();
		Socks5TcpProxy socks5 = new(relay.EndPoint);
		ITcpProxy proxy = useTls ? new TlsTcpProxy(socks5, "localhost") : socks5;
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		StunResult5389 response = await client.QueryAsync(notListening.Client.GetLocalEndPoint(), StunTest.Binding, cancellationToken: cancellationToken);

		await Assert.That(response).IsEqualTo(BindingFailed);
	}

	[Test]
	public async Task Socks5HandshakeTimeoutDoesNotImplyStunFailureAsync(CancellationToken cancellationToken)
	{
		FakeTimeProvider time = new();
		using TcpListener silentProxy = new(Loopback);
		silentProxy.Start();
		Socks5TcpProxy socks5 = new((IPEndPoint)silentProxy.LocalEndpoint);
		ObservingTcpProxy proxy = new(new TlsTcpProxy(socks5, "localhost"));
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = Deadline, TimeProvider = time };

		Task<StunResult5389> query = client.QueryAsync(Unreached, StunTest.Binding, cancellationToken: cancellationToken).AsTask();
		using TcpClient peer = await silentProxy.AcceptTcpClientAsync(cancellationToken);
		await peer.GetStream().ReadExactlyAsync(new byte[1], cancellationToken);
		await time.AssertCanceledAtAsync(Deadline, proxy.Connecting);

		await Assert.ThrowsAsync<TimeoutException>(() => query);
	}

	[Test]
	public async Task BindingTestThrowsWhenSocks5ProxyRefusesConnectionAsync(CancellationToken cancellationToken)
	{
		using TcpClient notListening = new(Loopback);
		Socks5TcpProxy proxy = new(notListening.Client.GetLocalEndPoint());
		await using StunTcpClient client = new(Loopback, proxy) { ConnectTimeout = Timeout.InfiniteTimeSpan };

		await Assert.ThrowsAsync<SocketException>(() => client.QueryAsync(Unreached, StunTest.Binding, cancellationToken: cancellationToken).AsTask());
	}

	private sealed class ObservingTcpProxy(ITcpProxy inner, int expectedBytes = 0) : ITcpProxy
	{
		private readonly TaskCompletionSource<CancellationToken> _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public CancellationToken Connecting { get; private set; }

		public Task<CancellationToken> PendingRead => _pending.Task;

		public async ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default)
		{
			Connecting = cancellationToken;
			TcpProxyConnection connection = await inner.ConnectAsync(local, remote, cancellationToken);
			return new TcpProxyConnection(new ObservedInput(connection.Transport, expectedBytes, _pending), connection.LocalEndPoint, connection);
		}

		public void Dispose()
		{
			inner.Dispose();
		}

		// A successful server write does not imply the client has processed the invalid frame.
		private sealed class ObservedInput(IDuplexPipe pipe, int expectedBytes, TaskCompletionSource<CancellationToken> pending) : PipeReader, IDuplexPipe
		{
			private long _lastBufferLength;

			public PipeReader Input => this;
			public PipeWriter Output => pipe.Output;

			public override async ValueTask<ReadResult> ReadAsync(CancellationToken cancellationToken = default)
			{
				ValueTask<ReadResult> read = pipe.Input.ReadAsync(cancellationToken);
				if (_lastBufferLength >= expectedBytes)
				{
					pending.TrySetResult(cancellationToken);
				}

				ReadResult result = await read;
				_lastBufferLength = result.Buffer.Length;
				return result;
			}

			public override bool TryRead(out ReadResult result)
			{
				return pipe.Input.TryRead(out result);
			}

			public override void AdvanceTo(SequencePosition consumed)
			{
				pipe.Input.AdvanceTo(consumed);
			}

			public override void AdvanceTo(SequencePosition consumed, SequencePosition examined)
			{
				pipe.Input.AdvanceTo(consumed, examined);
			}

			public override void CancelPendingRead()
			{
				pipe.Input.CancelPendingRead();
			}

			public override void Complete(Exception? exception = null)
			{
				pipe.Input.Complete(exception);
			}
		}
	}
}
