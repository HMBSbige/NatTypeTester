using STUN.Enums;
using System.Net;

namespace STUN.Proxy;

/// <summary>Exchanges STUN datagrams using one local binding per discovery.</summary>
/// <remarks>Call <see cref="ConnectAsync"/> before sending or receiving and <see cref="CloseAsync"/> before the next discovery.</remarks>
public interface IUdpProxy : IAsyncDisposable
{
	/// <summary>Gets the transport used for STUN datagrams. The default is plain UDP.</summary>
	StunTransport Transport => StunTransport.Udp;

	/// <summary>Establishes the local binding and any proxy association.</summary>
	/// <param name="cancellationToken">Cancels setup.</param>
	/// <exception cref="InvalidOperationException">A binding is already active.</exception>
	/// <exception cref="OperationCanceledException">Setup was canceled.</exception>
	ValueTask ConnectAsync(CancellationToken cancellationToken = default);

	/// <summary>Releases the current binding so a later discovery can connect again.</summary>
	/// <param name="cancellationToken">Requests cancellation of the close operation.</param>
	ValueTask CloseAsync(CancellationToken cancellationToken = default);

	/// <summary>Sends one datagram to a STUN server.</summary>
	/// <param name="datagram">The payload without proxy or transport headers.</param>
	/// <param name="remote">The STUN server endpoint, not the relay endpoint.</param>
	/// <param name="cancellationToken">Cancels the send, including any handshake.</param>
	/// <exception cref="InvalidOperationException">No binding is active.</exception>
	/// <exception cref="OperationCanceledException">The send was canceled.</exception>
	ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default);

	/// <summary>Receives one datagram and identifies both endpoints.</summary>
	/// <param name="buffer">The destination for the payload without proxy or transport headers.</param>
	/// <param name="cancellationToken">Cancels the receive.</param>
	/// <returns>The payload length and endpoints, or <see langword="null"/> if the peer closed the association.</returns>
	/// <exception cref="InvalidOperationException">The binding or DTLS session has not been established.</exception>
	/// <exception cref="OperationCanceledException">The receive was canceled.</exception>
	/// <remarks>
	/// A <see cref="System.Net.Sockets.SocketException"/> with <see cref="System.Net.Sockets.SocketError.ConnectionReset"/> reports
	/// an ICMP port unreachable message caused by an earlier datagram, after which receiving can continue.
	/// </remarks>
	ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default);
}

/// <summary>Describes a datagram received through a UDP proxy.</summary>
/// <param name="ReceivedBytes">The number of payload bytes written to the receive buffer.</param>
/// <param name="Remote">The original sender's endpoint, not the relay endpoint.</param>
/// <param name="Local">The datagram's local destination, even when the socket is bound to a wildcard address.</param>
public readonly record struct UdpProxyReceiveResult(int ReceivedBytes, IPEndPoint Remote, IPEndPoint Local);
