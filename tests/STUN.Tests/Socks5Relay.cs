using Socks5;
using System.Buffers;

namespace STUN.Tests;

/// <summary>
/// A SOCKS5 proxy for CONNECT and UDP ASSOCIATE requests to IPv4 loopback.
/// </summary>
/// <remarks>
/// Its UDP relay sends to every target from one socket and passes back datagrams from any source, like a full-cone NAT,
/// as both a DTLS association and a STUN server that responds from another port need.
/// </remarks>
internal sealed class Socks5Relay : IAsyncDisposable
{
	private static readonly IPEndPoint AnyIPv4 = new(IPAddress.Any, 0);

	private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
	private readonly CancellationTokenSource _cts = new();
	private readonly Socks5ServerOptions? _options;
	private readonly Task _acceptTask;
	private readonly List<Task> _connectionTasks = [];

	private IPEndPoint? _associatedClient;

	public IPEndPoint EndPoint { get; }

	/// <summary>
	/// The UDP endpoint that the client of the last UDP ASSOCIATE request declared.
	/// </summary>
	public IPEndPoint? AssociatedClient => Volatile.Read(ref _associatedClient);

	/// <param name="credential">The only credential to accept, or <see langword="null"/> to require no authentication.</param>
	public Socks5Relay(Socks5Credential? credential = null)
	{
		if (credential is { } expected)
		{
			_options = new Socks5ServerOptions { Authenticator = (offered, _) => ValueTask.FromResult(offered == expected) };
		}

		_listener.Start();
		EndPoint = (IPEndPoint)_listener.LocalEndpoint;
		_acceptTask = AcceptAsync(_cts.Token);
	}

	private async Task AcceptAsync(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			Socket client = await _listener.AcceptSocketAsync(cancellationToken);
			_connectionTasks.Add(ServeAsync(client, cancellationToken));
		}
	}

	private async Task ServeAsync(Socket client, CancellationToken cancellationToken)
	{
		await using NetworkStream stream = new(client, ownsSocket: true);

		try
		{
			Socks5ServerRequest request = await Socks5Server.ReadRequestAsync(stream, _options, cancellationToken);

			switch (request.Command)
			{
				case Socks5Command.Connect:
				{
					await ConnectAsync(stream, request, cancellationToken);
					break;
				}
				case Socks5Command.UdpAssociate:
				{
					IPEndPoint associatedClient = (IPEndPoint)request.Destination.ToEndPoint();
					Volatile.Write(ref _associatedClient, associatedClient);
					await AssociateAsync(stream, request, associatedClient, cancellationToken);
					break;
				}
				default:
				{
					await request.ReplyAsync(Socks5Reply.CommandNotSupported, cancellationToken: cancellationToken);
					break;
				}
			}
		}
		catch (IOException)
		{
			// The client reset the connection, or failed the handshake
		}
	}

	private static async Task ConnectAsync(NetworkStream client, Socks5ServerRequest request, CancellationToken cancellationToken)
	{
		using Socket target = new(SocketType.Stream, ProtocolType.Tcp);

		try
		{
			await target.ConnectAsync(request.Destination.ToEndPoint(), cancellationToken);
		}
		catch (SocketException ex)
		{
			await request.ReplyAsync(Socks5Reply.FromException(ex), cancellationToken: cancellationToken);
			return;
		}

		await request.ReplyAsync(Socks5Reply.Succeeded, cancellationToken: cancellationToken);
		NetworkStream upstream = new(target, ownsSocket: true);

		Task upload = client.CopyToAsync(upstream, cancellationToken);
		Task download = upstream.CopyToAsync(client, cancellationToken);

		// Once either side closes or resets its connection, closing both ends the other direction
		await Task.WhenAny(upload, download);
		await client.DisposeAsync();
		await upstream.DisposeAsync();

		try
		{
			await Task.WhenAll(upload, download);
		}
		catch (Exception ex) when (ex is IOException or ObjectDisposedException)
		{
			// Ended by the reset or by closing the sockets
		}
	}

	/// <summary>
	/// Relays datagrams between <paramref name="client"/> and any target until the client closes the TCP connection.
	/// </summary>
	private static async Task AssociateAsync(NetworkStream stream, Socks5ServerRequest request, IPEndPoint client, CancellationToken cancellationToken)
	{
		using Socket relay = UdpSockets.Bind(IPAddress.Loopback, 0);
		using Socket outbound = UdpSockets.Bind(IPAddress.Loopback, 0);

		await request.ReplyAsync(Socks5Reply.Succeeded, new Socks5Address(UdpSockets.GetLocalEndPoint(relay)), cancellationToken);

		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		Task upload = ForwardToTargetsAsync(relay, outbound, client, cts.Token);
		Task download = ForwardToClientAsync(outbound, relay, client, cts.Token);

		try
		{
			// Ends once the client closes the connection, or throws IOException if it resets it
			byte[] discard = new byte[1];
			while (await stream.ReadAsync(discard, cancellationToken) > 0)
			{
			}
		}
		finally
		{
			await cts.CancelAsync();

			try
			{
				await Task.WhenAll(upload, download);
			}
			catch (OperationCanceledException)
			{
			}
		}
	}

	private static async Task ForwardToTargetsAsync(Socket relay, Socket outbound, IPEndPoint client, CancellationToken cancellationToken)
	{
		byte[] buffer = new byte[0x10000];

		while (!cancellationToken.IsCancellationRequested)
		{
			SocketReceiveFromResult received = await ReceiveFromAsync(relay, buffer, cancellationToken);

			// As RFC 1928 requires, only datagrams from the endpoint the client declared are relayed
			if (client.Equals(received.RemoteEndPoint) && Socks5UdpHeader.Decode(buffer.AsMemory(0, received.ReceivedBytes), out Socks5UdpHeader header, out int headerLength) is OperationStatus.Done)
			{
				await outbound.SendToAsync(buffer.AsMemory(headerLength, received.ReceivedBytes - headerLength), SocketFlags.None, header.Address.ToEndPoint(), cancellationToken);
			}
		}
	}

	private static async Task ForwardToClientAsync(Socket outbound, Socket relay, IPEndPoint client, CancellationToken cancellationToken)
	{
		// The payload is received after room for the longest header, which then goes right in front of it
		const int payloadOffset = Socks5UdpHeader.MaxEncodedLength;
		byte[] buffer = new byte[payloadOffset + 0x10000];

		while (!cancellationToken.IsCancellationRequested)
		{
			SocketReceiveFromResult received = await ReceiveFromAsync(outbound, buffer.AsMemory(payloadOffset), cancellationToken);

			Socks5UdpHeader header = new(new Socks5Address(received.RemoteEndPoint));
			int start = payloadOffset - header.EncodedLength;
			_ = header.Encode(buffer.AsSpan(start));
			await relay.SendToAsync(buffer.AsMemory(start, header.EncodedLength + received.ReceivedBytes), SocketFlags.None, client, cancellationToken);
		}
	}

	private static async Task<SocketReceiveFromResult> ReceiveFromAsync(Socket socket, Memory<byte> buffer, CancellationToken cancellationToken)
	{
		while (true)
		{
			try
			{
				return await socket.ReceiveFromAsync(buffer, SocketFlags.None, AnyIPv4, cancellationToken);
			}
			catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset)
			{
				// On Windows, ICMP port unreachable caused by an earlier datagram, such as one sent to a client that has closed its socket
			}
		}
	}

	public async ValueTask DisposeAsync()
	{
		await _cts.CancelAsync();

		try
		{
			// The accept loop adds the connections, so they are all known once it ends
			await IgnoreCancellationAsync(_acceptTask);
			await IgnoreCancellationAsync(Task.WhenAll(_connectionTasks));
		}
		finally
		{
			_listener.Dispose();
			_cts.Dispose();
		}

		static async Task IgnoreCancellationAsync(Task task)
		{
			try
			{
				await task;
			}
			catch (OperationCanceledException)
			{
			}
		}
	}
}
