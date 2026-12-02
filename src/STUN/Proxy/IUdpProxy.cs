using System.Net;

namespace STUN.Proxy;

/// <summary>
/// Defines a UDP proxy that can send and receive datagrams, optionally through an intermediary.
/// </summary>
/// <remarks>
/// Disposal is asynchronous only, as a DTLS session sends close_notify when it ends.
/// </remarks>
public interface IUdpProxy : IAsyncDisposable
{
	/// <summary>
	/// Establishes the proxy connection.
	/// </summary>
	ValueTask ConnectAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Closes the proxy connection, after which <see cref="ConnectAsync"/> can establish it again.
	/// </summary>
	ValueTask CloseAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Sends <paramref name="datagram"/> to <paramref name="remote"/>.
	/// </summary>
	ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default);

	/// <summary>
	/// Receives a UDP datagram from any remote endpoint.
	/// </summary>
	/// <remarks>
	/// A <see cref="System.Net.Sockets.SocketException"/> with <see cref="System.Net.Sockets.SocketError.ConnectionReset"/> reports
	/// an ICMP port unreachable message caused by an earlier datagram, after which receiving can continue.
	/// </remarks>
	ValueTask<UdpProxyReceiveResult> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default);
}
