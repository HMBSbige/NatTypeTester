using Socks5;
using System.Net;

namespace STUN.Proxy;

/// <summary>
/// A TCP proxy that routes connections through a SOCKS5 proxy server.
/// </summary>
/// <param name="server">The SOCKS5 proxy server.</param>
/// <param name="credential">The credential for username/password authentication, or <see langword="null"/> to offer no authentication only.</param>
public sealed class Socks5TcpProxy(IPEndPoint server, Socks5Credential? credential = null) : ITcpProxy
{
	/// <inheritdoc />
	/// <remarks>
	/// <paramref name="local"/> is bound to the connection to the proxy server, so <see cref="TcpProxyConnection.LocalEndPoint"/> is its local endpoint.
	/// </remarks>
	public async ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		SocketPipe pipe = await SocketPipe.ConnectAsync(local, server, cancellationToken);

		try
		{
			await Socks5Client.ConnectAsync(pipe, new Socks5Address(remote), credential, cancellationToken);
		}
		catch (Socks5Exception ex) when (ex.Reply is Socks5Reply.ConnectionRefused)
		{
			await pipe.DisposeAsync();
			throw new StunServerRefusedException(@"The SOCKS5 proxy reported that the STUN server refused the connection.", ex);
		}
		catch
		{
			await pipe.DisposeAsync();
			throw;
		}

		return pipe.ToConnection();
	}

	/// <summary>
	/// Does nothing, as each connection owns its socket.
	/// </summary>
	public void Dispose()
	{
	}
}
