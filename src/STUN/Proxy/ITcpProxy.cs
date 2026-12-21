using System.Net;

namespace STUN.Proxy;

/// <summary>Opens independent stream connections to STUN servers.</summary>
public interface ITcpProxy : IDisposable
{
	/// <summary>Gets whether simultaneous connections to different destinations can share one server-facing source endpoint.</summary>
	/// <remarks>Mapping comparisons across destinations require this capability.</remarks>
	bool CanShareLocalEndPoint => false;

	/// <summary>Connects to a STUN server and completes any proxy and TLS handshakes.</summary>
	/// <param name="local">The endpoint to bind on the client. Port zero requests an automatically assigned port.</param>
	/// <param name="remote">The STUN server endpoint, not the proxy endpoint.</param>
	/// <param name="cancellationToken">Cancels connection setup.</param>
	/// <returns>A new connection that the caller must dispose.</returns>
	/// <exception cref="StunServerRefusedException">The STUN server, not an intermediate proxy, refused the connection.</exception>
	/// <exception cref="OperationCanceledException">Connection setup was canceled.</exception>
	ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default);
}

// Only the driver can distinguish expiry of its deadline from cancellation by the caller.
internal sealed class ProxyConnectCanceledException(OperationCanceledException cause) : OperationCanceledException(cause.Message, cause, cause.CancellationToken);
