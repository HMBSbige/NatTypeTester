using System.Buffers;
using System.IO.Pipelines;
using System.Security.Authentication;
using Tls;

namespace STUN.Tests;

/// <summary>
/// Answers each Binding Request on its connections with a response carrying the mapped address, until the client closes the connection.
/// The connections are secured with TLS when a certificate is given.
/// </summary>
internal sealed class TcpStunServer : IAsyncDisposable
{
	private readonly TlsConfiguration? _configuration;
	private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
	private readonly IPEndPoint _mappedAddress;
	private readonly CancellationTokenSource _cts = new();
	private readonly Task _acceptTask;
	private readonly List<Task> _connectionTasks = [];
	private int _requestCount;
	private int _negotiatedProtocols;

	public IPEndPoint EndPoint { get; }

	public int RequestCount => Volatile.Read(ref _requestCount);

	/// <summary>
	/// The TLS versions that the accepted connections negotiated, combined.
	/// </summary>
	public TlsProtocols NegotiatedProtocols => (TlsProtocols)Volatile.Read(ref _negotiatedProtocols);

	public TcpStunServer(IPEndPoint mappedAddress, TlsCertificateContext? certificate = null, TlsProtocols protocols = TlsProtocols.Tls12 | TlsProtocols.Tls13)
	{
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
			_connectionTasks.Add(ServeAsync(socket, cancellationToken));
		}
	}

	private async Task ServeAsync(Socket socket, CancellationToken cancellationToken)
	{
		await using NetworkStream stream = new(socket, ownsSocket: true);
		IDuplexPipe transport = new StreamPipe(stream);
		await using TlsPipe? tls = _configuration is null ? null : new TlsPipe(transport, _configuration);
		IDuplexPipe connection = tls ?? transport;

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
				_ = StunMessage5389.TryParse(ref buffer, out StunMessage5389? request);
				connection.Input.AdvanceTo(buffer.Start, buffer.End);

				if (request is not null)
				{
					Interlocked.Increment(ref _requestCount);

					StunMessage5389 response = BindingResponses.Create(request, _mappedAddress);
					connection.Output.Advance(response.WriteTo(connection.Output.GetSpan(response.Length)));
					await connection.Output.FlushAsync(cancellationToken);
				}
				else if (result.IsCompleted)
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

	private sealed class StreamPipe(Stream stream) : IDuplexPipe
	{
		public PipeReader Input { get; } = PipeReader.Create(stream);

		public PipeWriter Output { get; } = PipeWriter.Create(stream);
	}
}
