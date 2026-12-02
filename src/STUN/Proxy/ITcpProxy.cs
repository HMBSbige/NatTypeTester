using System.Net;

namespace STUN.Proxy;

/// <summary>
/// Opens TCP connections to STUN servers, directly or through a proxy, optionally with TLS.
/// </summary>
/// <remarks>
/// Each connection is independent and owned by the caller, so one instance can open any number of them.
/// </remarks>
public interface ITcpProxy : IDisposable
{
	/// <summary>
	/// Connects to <paramref name="remote"/> from <paramref name="local"/>.
	/// </summary>
	/// <exception cref="StunServerRefusedException">The STUN server, rather than a proxy on the way, refused the connection.</exception>
	ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default);
}
