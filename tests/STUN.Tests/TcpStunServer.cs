using STUN.Server;
using System.Buffers;
using System.IO.Pipelines;
using System.Security.Authentication;
using Tls;

namespace STUN.Tests;

internal sealed class TcpStunServer : IAsyncDisposable
{
	private readonly StunServer _server;
	private readonly TlsConfiguration? _configuration;
	private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
	private readonly IPEndPoint _mappedAddress;
	private readonly CancellationTokenSource _cts = new();
	private readonly Task _acceptTask;
	private readonly List<Task> _connectionTasks = [];
	private int _connectionCount;
	private int _requestCount;
	private int _negotiatedProtocols;

	public IPEndPoint EndPoint { get; }

	public int ConnectionCount => Volatile.Read(ref _connectionCount);

	public int RequestCount => Volatile.Read(ref _requestCount);

	/// <summary>
	/// The TLS versions that the accepted connections negotiated, combined.
	/// </summary>
	public TlsProtocols NegotiatedProtocols => (TlsProtocols)Volatile.Read(ref _negotiatedProtocols);

	public TcpStunServer(IPEndPoint mappedAddress, TlsCertificateContext? certificate = null, TlsProtocols protocols = TlsProtocols.Tls12 | TlsProtocols.Tls13, StunServer? server = null)
	{
		_server = server ?? new StunServer();
		_mappedAddress = mappedAddress;

		if (certificate is not null)
		{
			_configuration = TlsConfiguration.CreateServer(new TlsServerOptions { ServerCertificateContexts = [certificate], EnabledProtocols = protocols });
		}

		_listener.Start();
		EndPoint = (IPEndPoint)_listener.LocalEndpoint;
		_acceptTask = AcceptAsync(_cts.Token);
	}

	private async Task AcceptAsync(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			Socket socket = await _listener.AcceptSocketAsync(cancellationToken);
			Interlocked.Increment(ref _connectionCount);
			_connectionTasks.Add(ServeAsync(socket, cancellationToken));
		}
	}

	private async Task ServeAsync(Socket socket, CancellationToken cancellationToken)
	{
		await using NetworkStream stream = new(socket, ownsSocket: true);
		await using StreamPipe transport = new(stream);
		await using TlsPipe? tls = _configuration is null ? null : new TlsPipe(transport, _configuration, leaveTransportOpen: true);
		IDuplexPipe connection = tls is null ? transport : tls;

		try
		{
			if (tls is not null)
			{
				await tls.HandshakeAsync(cancellationToken);

				if (tls.ConnectionInfo is { } info)
				{
					Interlocked.Or(ref _negotiatedProtocols, (int)info.Protocol);
				}
			}

			while (true)
			{
				ReadResult result = await connection.Input.ReadAsync(cancellationToken);
				ReadOnlySequence<byte> buffer = result.Buffer;
				try
				{
					while (!buffer.IsEmpty)
					{
						OperationStatus status = StunMessage.Decode(ref buffer, out StunMessage? request);
						if (status is OperationStatus.NeedMoreData)
						{
							break;
						}

						if (status is not OperationStatus.Done || request is null)
						{
							continue;
						}

						Interlocked.Increment(ref _requestCount);
						StunReply? reply = _server.Handle(request, _mappedAddress, EndPoint, transport: StunTransport.Tcp);
						if (reply is not null)
						{
							FlushResult flushed = await connection.Output.WriteAsync(reply.Message.Bytes, cancellationToken);
							if (flushed.IsCompleted || flushed.IsCanceled)
							{
								return;
							}
						}
					}
				}
				finally
				{
					// 本批完整帧均已处理，剩余半帧也已检查，等待新数据而非重读它。
					connection.Input.AdvanceTo(buffer.Start, buffer.End);
				}

				if (result.IsCompleted || result.IsCanceled)
				{
					return;
				}
			}
		}
		catch (Exception ex) when (ex is IOException or AuthenticationException)
		{
			// The client refused the certificate, or reset the connection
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
			_configuration?.Dispose();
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

	private sealed class StreamPipe(Stream stream) : IDuplexPipe, IAsyncDisposable
	{
		public PipeReader Input { get; } = PipeReader.Create(stream, new StreamPipeReaderOptions(leaveOpen: true));

		public PipeWriter Output { get; } = PipeWriter.Create(stream, new StreamPipeWriterOptions(leaveOpen: true));

		public async ValueTask DisposeAsync()
		{
			try
			{
				// 取消后的剩余输出不能在释放时重新发送。
				await Output.CompleteAsync(new ObjectDisposedException(nameof(StreamPipe)));
			}
			finally
			{
				await Input.CompleteAsync();
			}
		}
	}
}
