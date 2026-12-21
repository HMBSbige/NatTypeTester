using Socks5;
using System.Net;

namespace STUN.Proxy;

/// <summary>Opens a SOCKS5 CONNECT tunnel for each STUN connection.</summary>
/// <param name="server">The SOCKS5 server endpoint.</param>
/// <param name="credential">The proxy credential, or <see langword="null"/> to offer only the no-authentication method.</param>
/// <remarks>CONNECT cannot guarantee the same outbound endpoint for different destinations. Binding works, but mapping comparisons across connections fail.</remarks>
public sealed class Socks5TcpProxy(IPEndPoint server, Socks5Credential? credential = null) : ITcpProxy
{
	/// <inheritdoc/>
	public async ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		SocketPipe? pipe = null;
		try
		{
			pipe = await SocketPipe.ConnectAsync(local, server, cancellationToken);
			await Socks5Client.ConnectAsync(pipe, new Socks5Address(remote), credential, cancellationToken);
			return pipe.ToConnection();
		}
		catch (Exception ex)
		{
			if (pipe is not null)
			{
				await pipe.DisposeAsync();
			}

			if (ex is Socks5Exception { Reply: Socks5Reply.ConnectionRefused })
			{
				throw new StunServerRefusedException("The SOCKS5 proxy reported that the STUN server refused the connection.", ex);
			}
			if (ex is OperationCanceledException canceled)
			{
				throw new ProxyConnectCanceledException(canceled);
			}

			throw;
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
	}
}
