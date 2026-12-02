using System.Net;

namespace STUN.Proxy;

/// <summary>
/// The result of <see cref="IUdpProxy.ReceiveFromAsync"/>.
/// </summary>
/// <param name="ReceivedBytes">The number of bytes written to the buffer.</param>
/// <param name="Remote">The endpoint that sent the datagram.</param>
/// <param name="Local">The local endpoint the datagram arrived at, with a specific address even when the socket is bound to a wildcard address.</param>
public readonly record struct UdpProxyReceiveResult(int ReceivedBytes, IPEndPoint Remote, IPEndPoint Local);
