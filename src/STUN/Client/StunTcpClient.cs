using STUN.Enums;
using STUN.Messages;
using STUN.Proxy;
using System.Buffers;
using System.IO.Pipelines;
using System.Net;

namespace STUN.Client;

/// <summary>Runs STUN discoveries over TCP or TLS, keeping connections open for mapping comparisons.</summary>
/// <param name="local">The local endpoint to bind. Port zero selects a port on the first connection and reuses it for later connections.</param>
/// <param name="proxy">The proxy this client owns, or <see langword="null"/> for direct TCP.</param>
public sealed class StunTcpClient(IPEndPoint local, ITcpProxy? proxy = null) : StunClient(StunTransport.Tcp)
{
	private readonly ITcpProxy _proxy = proxy ?? new DirectTcpProxy();
	private IPEndPoint _local = local;

	/// <summary>The timeout for each new connection, including proxy and TLS handshakes. Defaults to three seconds.</summary>
	public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(3);

	private protected override async ValueTask<TResult> RunCoreAsync<TResult>(IStunDiscovery<TResult> discovery, IProgress<TResult>? progress, CancellationToken cancellationToken)
	{
		// Keep earlier mappings alive until the last comparison, including across TLS handshakes.
		Dictionary<IPEndPoint, TcpProxyConnection> connections = [];
		try
		{
			while (discovery.Request is { } request)
			{
				TResult previous = discovery.Result;
				if (!await ExchangeAsync(request, discovery, connections, cancellationToken))
				{
					discovery.HandleTimeout();
				}

				ReportChange(progress, previous, discovery.Result);
			}

			return discovery.Result;
		}
		finally
		{
			await Task.WhenAll(connections.Values.Select(static connection => connection.DisposeAsync().AsTask()));
		}
	}

	private async ValueTask<bool> ExchangeAsync<TResult>(StunRequest request, IStunDiscovery<TResult> discovery, Dictionary<IPEndPoint, TcpProxyConnection> connections, CancellationToken cancellationToken)
	{
		using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		try
		{
			if (!connections.TryGetValue(request.SendTo, out TcpProxyConnection? connection))
			{
				if (connections.Count is not 0 && !_proxy.CanShareLocalEndPoint)
				{
					return false;
				}

				deadline.CancelAfter(ConnectTimeout);
				connection = await _proxy.ConnectAsync(_local, request.SendTo, deadline.Token);
				connections.Add(request.SendTo, connection);
				_local = connection.LocalEndPoint;
			}

			deadline.CancelAfter(ReceiveTimeout);
			await connection.Transport.Output.WriteAsync(request.Message.Bytes, deadline.Token);
			return await ReceiveAsync(connection, request.SendTo, discovery, deadline.Token);
		}
		catch (StunServerRefusedException)
		{
			return false;
		}
		catch (OperationCanceledException ex) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
		{
			if (ex is ProxyConnectCanceledException)
			{
				throw new TimeoutException("Connecting the proxy timed out.", ex);
			}

			return false;
		}
	}

	private static async ValueTask<bool> ReceiveAsync<TResult>(TcpProxyConnection connection, IPEndPoint remote, IStunDiscovery<TResult> discovery, CancellationToken cancellationToken)
	{
		PipeReader input = connection.Transport.Input;
		while (true)
		{
			ReadResult read = await input.ReadAsync(cancellationToken);
			ReadOnlySequence<byte> buffer = read.Buffer;
			bool accepted = false;
			try
			{
				while (StunMessage.Decode(ref buffer, out StunMessage? message) is not OperationStatus.NeedMoreData)
				{
					cancellationToken.ThrowIfCancellationRequested();
					if (message is not null && discovery.Receive(message, remote, connection.LocalEndPoint))
					{
						accepted = true;
						return true;
					}
				}

				if (read.IsCompleted)
				{
					return false;
				}
			}
			finally
			{
				input.AdvanceTo(buffer.Start, accepted ? buffer.Start : buffer.End);
			}
		}
	}

	private protected override ValueTask DisposeProxyAsync()
	{
		_proxy.Dispose();
		return default;
	}
}
