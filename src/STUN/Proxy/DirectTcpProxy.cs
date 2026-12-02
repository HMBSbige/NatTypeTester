using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

/// <summary>
/// A TCP proxy that connects directly to the destination without any intermediary.
/// </summary>
public sealed class DirectTcpProxy : ITcpProxy
{
	/// <inheritdoc />
	public async ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		try
		{
			SocketPipe pipe = await SocketPipe.ConnectAsync(local, remote, cancellationToken);
			return pipe.ToConnection();
		}
		catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionRefused)
		{
			throw new StunServerRefusedException(@"The STUN server refused the connection.", ex);
		}
	}

	/// <summary>
	/// Does nothing, as each connection owns its socket.
	/// </summary>
	public void Dispose()
	{
	}
}
