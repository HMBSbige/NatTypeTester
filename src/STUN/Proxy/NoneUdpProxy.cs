using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

/// <summary>Sends datagrams directly over a fresh UDP socket for each discovery.</summary>
/// <param name="localEndPoint">The endpoint to bind. Use port zero to let the system choose a port for each discovery.</param>
public sealed class NoneUdpProxy(IPEndPoint localEndPoint) : IUdpProxy
{
	private Socket? _socket;
	private int _localPort;

	private Socket Connected => _socket ?? throw new InvalidOperationException("The UDP socket is not bound.");

	/// <inheritdoc/>
	public ValueTask ConnectAsync(CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		if (_socket is not null)
		{
			throw new InvalidOperationException("The UDP socket is already bound.");
		}

		_socket = Socket.BindUdp(localEndPoint);
		_localPort = _socket.GetLocalEndPoint().Port;
		return default;
	}

	/// <inheritdoc/>
	public ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		_socket?.Dispose();
		_socket = null;
		return default;
	}

	/// <inheritdoc/>
	public async ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		await Connected.SendToAsync(datagram, SocketFlags.None, remote, cancellationToken);
	}

	/// <inheritdoc/>
	public async ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		// With a wildcard bind the destination address is only available in the packet information.
		SocketReceiveMessageFromResult result = await Connected.ReceiveMessageFromAsync(buffer, SocketFlags.None, localEndPoint, cancellationToken);
		return new UdpProxyReceiveResult(result.ReceivedBytes, (IPEndPoint)result.RemoteEndPoint, new IPEndPoint(result.PacketInformation.Address, _localPort));
	}

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
	{
		return CloseAsync();
	}
}
