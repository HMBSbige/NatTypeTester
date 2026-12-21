using STUN.Server;
using System.Diagnostics;

namespace STUN.Tests;

public enum Interference
{
	None,
	StrayResponse,
	NotStun
}

internal sealed class UdpStunServer : IAsyncDisposable
{
	private static readonly TimeSpan InterferenceLead = TimeSpan.FromMilliseconds(50);
	private static readonly TimeSpan RepeatInterval = TimeSpan.FromMilliseconds(100);
	private static readonly IPEndPoint StrayMappedAddress = IPEndPoint.Parse(@"198.51.100.9:9");
	private static readonly IPEndPoint Any = new(IPAddress.Any, 0);
	private static readonly StunServer InterferenceServer = new();

	private readonly Socket _socket;
	private readonly Socket? _responseSocket;
	private readonly StunServer _server;
	private readonly CancellationTokenSource _cts = new();
	private readonly Task _serveTask;
	private int _responseCount;
	private IPEndPoint? _lastClient;

	public IPEndPoint EndPoint { get; }

	public int ResponseCount => Volatile.Read(ref _responseCount);

	public IPEndPoint? LastClient => Volatile.Read(ref _lastClient);

	private UdpStunServer(IPEndPoint? mappedAddress, Interference interference, StunServer? server = null)
	{
		_server = server ?? new StunServer();
		_socket = UdpSockets.Bind(IPAddress.Loopback, 0);

		try
		{
			// 默认宿主刻意从不同端口响应；注入认证引擎时保持接收端口。
			if (mappedAddress is not null && server is null)
			{
				_responseSocket = UdpSockets.Bind(IPAddress.Loopback, 0);
			}
		}
		catch
		{
			_socket.Dispose();
			throw;
		}

		EndPoint = UdpSockets.GetLocalEndPoint(_socket);
		_serveTask = Task.Run(() => ServeAsync(mappedAddress, interference, _cts.Token));
	}

	public static UdpStunServer Responding(IPEndPoint mappedAddress, Interference interference, StunServer? server = null)
	{
		return new UdpStunServer(mappedAddress, interference, server);
	}

	public static UdpStunServer Unresponsive(Interference interference)
	{
		return new UdpStunServer(null, interference);
	}

	private async Task ServeAsync(IPEndPoint? mappedAddress, Interference interference, CancellationToken cancellationToken)
	{
		byte[] buffer = new byte[0x10000];

		while (!cancellationToken.IsCancellationRequested)
		{
			SocketReceiveFromResult received = await _socket.ReceiveFromAsync(buffer, SocketFlags.None, Any, cancellationToken);
			if (!StunMessage.TryParse(buffer.AsSpan(0, received.ReceivedBytes), out StunMessage? request))
			{
				continue;
			}

			Volatile.Write(ref _lastClient, (IPEndPoint)received.RemoteEndPoint);

			if (mappedAddress is null)
			{
				if (interference is Interference.None)
				{
					continue;
				}

				ReadOnlyMemory<byte> noise = CreateInterference(request, interference);
				while (true)
				{
					await _socket.SendToAsync(noise, SocketFlags.None, received.RemoteEndPoint, cancellationToken);
					await Task.Delay(RepeatInterval, cancellationToken);
				}
			}

			if (interference is not Interference.None)
			{
				await _socket.SendToAsync(CreateInterference(request, interference), SocketFlags.None, received.RemoteEndPoint, cancellationToken);
				await Task.Delay(InterferenceLead, cancellationToken);
			}

			StunReply? reply = _server.Handle(request, mappedAddress, EndPoint);
			if (reply is not null)
			{
				await (_responseSocket ?? _socket).SendToAsync(reply.Message.Bytes, SocketFlags.None, received.RemoteEndPoint, cancellationToken);
				Interlocked.Increment(ref _responseCount);
			}
		}
	}

	private ReadOnlyMemory<byte> CreateInterference(StunMessage request, Interference interference)
	{
		if (interference is Interference.NotStun)
		{
			return new byte[] { 0xFF, 0x00, 0x01 };
		}

		if (interference is not Interference.StrayResponse)
		{
			throw new UnreachableException();
		}

		StunMessageBuilder builder = request.IsClassic ? StunMessageBuilder.CreateClassicRequest() : new();
		StunReply reply = InterferenceServer.Handle(builder.Build(), StrayMappedAddress, EndPoint) ?? throw new UnreachableException();
		return reply.Message.Bytes;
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
		catch (SocketException)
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
