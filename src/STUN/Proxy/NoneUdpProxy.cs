using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

/// <summary>
/// A UDP proxy that communicates directly without any intermediary.
/// </summary>
public sealed class NoneUdpProxy : IUdpProxy
{
	private readonly Socket _socket;

	/// <summary>
	/// Only supplies the address family to receive with.
	/// </summary>
	private readonly IPEndPoint _anyRemote;

	private readonly int _localPort;

	/// <summary>
	/// Binds a UDP socket to <paramref name="localEndPoint"/>.
	/// </summary>
	/// <remarks>
	/// On Windows, the socket does not report ICMP port unreachable messages as <see cref="SocketError.ConnectionReset"/>,
	/// so that a closed port looks like a peer that does not respond, as it does on other platforms.
	/// </remarks>
	public NoneUdpProxy(IPEndPoint localEndPoint)
	{
		_socket = Socket.BindUdp(localEndPoint);
		_localPort = _socket.GetLocalEndPoint().Port;
		_anyRemote = new IPEndPoint(localEndPoint.AddressFamily is AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
	}

	/// <inheritdoc />
	public ValueTask ConnectAsync(CancellationToken cancellationToken = default)
	{
		return default;
	}

	/// <inheritdoc />
	public ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		return default;
	}

	/// <inheritdoc />
	public async ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		await _socket.SendToAsync(datagram, SocketFlags.None, remote, cancellationToken);
	}

	/// <inheritdoc />
	public async ValueTask<UdpProxyReceiveResult> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		// 绑定通配地址时，只有包信息能给出数据报到达的本地地址；.NET 没有返回包信息的 SocketAddress 重载
		SocketReceiveMessageFromResult result = await _socket.ReceiveMessageFromAsync(buffer, SocketFlags.None, _anyRemote, cancellationToken);
		return new UdpProxyReceiveResult(result.ReceivedBytes, (IPEndPoint)result.RemoteEndPoint, new IPEndPoint(result.PacketInformation.Address, _localPort));
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		_socket.Dispose();
		return default;
	}
}
