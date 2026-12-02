using System.Net;
using Tls;

namespace STUN.Proxy;

/// <summary>
/// A TCP proxy that secures the connections of an inner <see cref="ITcpProxy"/> with TLS 1.2 or 1.3.
/// </summary>
/// <remarks>
/// TLS 1.2 servers without the extended master secret (RFC 7627) are accepted, as many STUN servers lack it.
/// Such a session is never resumed, exports no keying material and authenticates no client, so a master secret not bound to its handshake costs STUN nothing.
/// </remarks>
/// <param name="innerProxy">The proxy that opens the underlying connections, which this proxy owns.</param>
/// <param name="targetHost">The server name to send in SNI and that the server certificate must identify.</param>
/// <param name="skipCertificateValidation">Whether to skip server certificate validation.</param>
public sealed class TlsTcpProxy(ITcpProxy innerProxy, string targetHost, bool skipCertificateValidation = false) : ITcpProxy
{
	private readonly TlsConfiguration _configuration = TlsConfiguration.CreateClient
	(
		new TlsClientOptions
		{
			TargetHost = targetHost,
			AllowLegacyMainSecret = true,
			CertificateValidator = skipCertificateValidation ? InsecureCertificateValidator.Instance : null
		}
	);

	/// <inheritdoc />
	/// <remarks>
	/// The TLS handshake is part of connecting, so <paramref name="cancellationToken"/> also limits it.
	/// </remarks>
	/// <exception cref="System.Security.Authentication.AuthenticationException">The server certificate was refused.</exception>
	/// <exception cref="TlsException">The TLS handshake failed.</exception>
	public async ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		TcpProxyConnection inner = await innerProxy.ConnectAsync(local, remote, cancellationToken);
		// 传输由内层连接关闭：完成内层管道的写端会 shutdown 发出 FIN，本地端口随之进入 TIME_WAIT
		TlsPipe tls = new(inner.Transport, _configuration, leaveTransportOpen: true);
		TcpProxyConnection connection = new(tls, inner.LocalEndPoint, new TlsOwner(tls, inner));

		try
		{
			await tls.HandshakeAsync(cancellationToken);
		}
		catch
		{
			await connection.DisposeAsync();
			throw;
		}

		return connection;
	}

	/// <inheritdoc />
	public void Dispose()
	{
		try
		{
			_configuration.Dispose();
		}
		finally
		{
			innerProxy.Dispose();
		}
	}

	private sealed class TlsOwner(TlsPipe tls, TcpProxyConnection inner) : IAsyncDisposable
	{
		// 先释放 TlsPipe，close_notify 才能在内层连接关闭前发出
		public async ValueTask DisposeAsync()
		{
			try
			{
				await tls.DisposeAsync();
			}
			finally
			{
				await inner.DisposeAsync();
			}
		}
	}
}
