using STUN.Server;

namespace STUN.Tests;

internal sealed class UdpStunServer : IAsyncDisposable
{
	private readonly Socket _socket;
	private readonly Socket? _responseSocket;
	private readonly CancellationTokenSource _cts = new();
	private readonly Task _serveTask;

	public IPEndPoint EndPoint { get; }

	public UdpStunServer(IPEndPoint mappedAddress, StunServer? server = null)
	{
		_socket = UdpSockets.Bind(IPAddress.Loopback, 0);

		try
		{
			// 默认宿主刻意从不同端口响应；注入认证引擎时保持接收端口。
			if (server is null)
			{
				_responseSocket = UdpSockets.Bind(IPAddress.Loopback, 0);
			}
		}
		catch
		{
			_socket.Dispose();
			throw;
		}

		EndPoint = _socket.GetLocalEndPoint();
		_serveTask = ServeAsync(mappedAddress, server ?? new StunServer(), _cts.Token);
	}

	private async Task ServeAsync(IPEndPoint mappedAddress, StunServer server, CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			(StunMessage request, IPEndPoint client) = await UdpSockets.ReceiveRequestAsync(_socket, cancellationToken);
			StunReply? reply = server.Handle(request, mappedAddress, EndPoint);
			if (reply is not null)
			{
				await (_responseSocket ?? _socket).SendToAsync(reply.Message.Bytes, SocketFlags.None, client, cancellationToken);
			}
		}
	}

	public async ValueTask DisposeAsync()
	{
		await _cts.CancelAsync();

		try
		{
			await _serveTask;
		}
		catch (OperationCanceledException)
		{
		}
		catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset)
		{
			// Windows 会将客户端关闭后的 ICMP port unreachable 报为 ConnectionReset。
		}
		finally
		{
			_socket.Dispose();
			_responseSocket?.Dispose();
			_cts.Dispose();
		}
	}
}
