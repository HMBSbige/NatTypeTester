using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

/// <summary>Connects directly to STUN servers over TCP with local port reuse enabled.</summary>
public sealed class DirectTcpProxy : ITcpProxy
{
	/// <inheritdoc/>
	public bool CanShareLocalEndPoint => true;

	/// <inheritdoc/>
	public async ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		try
		{
			SocketPipe pipe = await SocketPipe.ConnectAsync(local, remote, cancellationToken, reuseAddress: true);
			return pipe.ToConnection();
		}
		catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionRefused)
		{
			throw new StunServerRefusedException("The STUN server refused the connection.", ex);
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
	}
}
