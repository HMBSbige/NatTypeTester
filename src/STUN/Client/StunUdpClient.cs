using STUN.Messages;
using STUN.Proxy;
using System.Buffers;
using System.Net;
using System.Net.Sockets;

namespace STUN.Client;

/// <summary>Runs STUN discoveries over UDP or DTLS, retransmitting unanswered requests within the response deadline.</summary>
/// <param name="proxy">The proxy this client owns and connects for each discovery.</param>
public sealed class StunUdpClient(IUdpProxy proxy) : StunClient(proxy.Transport)
{
	/// <summary>Creates a client that sends plain UDP datagrams directly to the STUN server.</summary>
	/// <param name="local">The endpoint to bind for each discovery. Use port zero for an automatically assigned port.</param>
	public StunUdpClient(IPEndPoint local) : this(new NoneUdpProxy(local))
	{
	}

	private protected override async ValueTask<TResult> RunCoreAsync<TResult>(IStunDiscovery<TResult> discovery, IProgress<TResult>? progress, CancellationToken cancellationToken)
	{
		using (CancellationTokenSource connect = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
		{
			connect.CancelAfter(ReceiveTimeout);
			try
			{
				await proxy.ConnectAsync(connect.Token);
			}
			catch (OperationCanceledException ex) when (connect.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
			{
				throw new TimeoutException("Connecting the proxy timed out.", ex);
			}
		}

		byte[] buffer = ArrayPool<byte>.Shared.Rent(ushort.MaxValue);
		try
		{
			while (discovery.Request is { } request)
			{
				TResult previous = discovery.Result;
				using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				try
				{
					// The first send to each DTLS endpoint includes its handshake.
					deadline.CancelAfter(ReceiveTimeout);
					await proxy.SendToAsync(request.Message.Bytes, request.SendTo, deadline.Token);
					deadline.CancelAfter(ReceiveTimeout);
					await AwaitResponseAsync(discovery, request, buffer, deadline.Token);
				}
				catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
				{
					discovery.HandleTimeout();
				}

				ReportChange(progress, previous, discovery.Result);
			}

			return discovery.Result;
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer);
			// DTLS close_notify must not inherit cancellation from the test.
			await proxy.CloseAsync(CancellationToken.None);
		}
	}

	private async ValueTask AwaitResponseAsync<TResult>(IStunDiscovery<TResult> discovery, StunRequest request, byte[] buffer, CancellationToken deadline)
	{
		// RFC 8489 §6.2.1: up to seven identical sends, within the caller's transaction deadline.
		for (int attempt = 0; attempt < 6; ++attempt)
		{
			TimeSpan delay = TimeSpan.FromMilliseconds(500 << attempt);
			if (ReceiveTimeout != Timeout.InfiniteTimeSpan && delay >= ReceiveTimeout)
			{
				break;
			}

			using CancellationTokenSource retry = CancellationTokenSource.CreateLinkedTokenSource(deadline);
			retry.CancelAfter(delay);
			try
			{
				await ReceiveAsync(discovery, buffer, retry.Token);
				return;
			}
			catch (OperationCanceledException) when (retry.IsCancellationRequested && !deadline.IsCancellationRequested)
			{
				await proxy.SendToAsync(request.Message.Bytes, request.SendTo, deadline);
			}
		}

		await ReceiveAsync(discovery, buffer, deadline);
	}

	private async ValueTask ReceiveAsync<TResult>(IStunDiscovery<TResult> discovery, byte[] buffer, CancellationToken cancellationToken)
	{
		while (true)
		{
			cancellationToken.ThrowIfCancellationRequested();
			UdpProxyReceiveResult? received;
			try
			{
				received = await proxy.ReceiveFromAsync(buffer, cancellationToken);
			}
			catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset)
			{
				// Windows can report ICMP port unreachable for an earlier datagram.
				continue;
			}

			if (received is not { } result)
			{
				discovery.HandleTimeout();
				return;
			}

			if (StunMessage.TryParse(buffer.AsSpan(0, result.ReceivedBytes), out StunMessage? message) &&
				discovery.Receive(message, result.Remote, result.Local))
			{
				return;
			}
		}
	}

	private protected override ValueTask DisposeProxyAsync()
	{
		return proxy.DisposeAsync();
	}
}
