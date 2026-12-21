using STUN.Server;
using Tls;

namespace STUN.Tests;

internal sealed class DtlsStunServer : IAsyncDisposable
{
	private readonly StunServer _server;
	private readonly DtlsConfiguration _configuration;
	private readonly DtlsListener _listener;
	private readonly IPEndPoint _mappedAddress;
	private readonly IPEndPoint? _otherAddress;
	private readonly CancellationTokenSource _cts = new();
	private readonly Task _acceptTask;
	private readonly List<Task> _connectionTasks = [];
	private int _connectionCount;
	private int _requestCount;
	private int _negotiatedProtocols;

	public IPEndPoint EndPoint => _listener.LocalEndPoint;

	public int ConnectionCount => Volatile.Read(ref _connectionCount);

	public int RequestCount => Volatile.Read(ref _requestCount);

	/// <summary>
	/// The versions that the accepted connections negotiated, combined.
	/// </summary>
	public DtlsProtocols NegotiatedProtocols => (DtlsProtocols)Volatile.Read(ref _negotiatedProtocols);

	public DtlsStunServer(IPEndPoint localEndPoint, TlsCertificateContext certificate, IPEndPoint mappedAddress, IPEndPoint? otherAddress = null, DtlsProtocols protocols = DtlsProtocols.Dtls12 | DtlsProtocols.Dtls13, StunServer? server = null)
	{
		_server = server ?? new StunServer();
		_mappedAddress = mappedAddress;
		_otherAddress = otherAddress;

		_configuration = DtlsConfiguration.CreateServer(new DtlsServerOptions { ServerCertificateContexts = [certificate], EnabledProtocols = protocols });

		try
		{
			_listener = DtlsListener.Listen(localEndPoint, _configuration);
		}
		catch
		{
			_configuration.Dispose();
			throw;
		}

		_acceptTask = AcceptAsync(_cts.Token);
	}

	private async Task AcceptAsync(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			DtlsTransport connection = await _listener.AcceptAsync(cancellationToken);
			Interlocked.Increment(ref _connectionCount);
			_connectionTasks.Add(ServeAsync(connection, cancellationToken));
		}
	}

	private async Task ServeAsync(DtlsTransport connection, CancellationToken cancellationToken)
	{
		await using (connection)
		{
			if (connection.ConnectionInfo is { } info)
			{
				Interlocked.Or(ref _negotiatedProtocols, (int)info.Protocol);
			}

			byte[] buffer = new byte[0x10000];

			try
			{
				int length;

				while ((length = await connection.ReceiveAsync(buffer, cancellationToken)) >= 0)
				{
					if (!StunMessage.TryParse(buffer.AsSpan(0, length), out StunMessage? request))
					{
						continue;
					}

					Interlocked.Increment(ref _requestCount);

					StunReply? reply = _server.Handle(request, _mappedAddress, EndPoint, _otherAddress, StunTransport.Dtls);
					if (reply is not null)
					{
						await connection.SendAsync(reply.Message.Bytes, cancellationToken);
					}
				}
			}
			catch (IOException ex) when (ex is not TlsException or TlsException { Error: TlsError.AssociationReplaced })
			{
				// The client started a new session from the same address, or the connection's transport ended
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
			await _listener.DisposeAsync();
			_configuration.Dispose();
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
