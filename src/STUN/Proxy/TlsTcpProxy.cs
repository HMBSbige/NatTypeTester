using System.Net;
using Tls;

namespace STUN.Proxy;

/// <summary>Secures each STUN connection with TLS.</summary>
/// <param name="innerProxy">The TCP proxy owned and disposed by this wrapper.</param>
/// <param name="targetHost">The STUN server hostname used for SNI and certificate validation.</param>
/// <param name="skipCertificateValidation">Set to <see langword="true"/> to accept any server certificate without verifying the server's identity.</param>
/// <remarks>For legacy STUN servers, TLS 1.2 without the extended master secret is allowed. Sessions are never resumed.</remarks>
public sealed class TlsTcpProxy(ITcpProxy innerProxy, string targetHost, bool skipCertificateValidation = false) : ITcpProxy
{
	/// <inheritdoc/>
	public bool CanShareLocalEndPoint => innerProxy.CanShareLocalEndPoint;

	private readonly TlsConfiguration _configuration = TlsConfiguration.CreateClient
	(
		new TlsClientOptions
		{
			TargetHost = targetHost,
			AllowLegacyMainSecret = true,
			CertificateValidator = skipCertificateValidation ? InsecureCertificateValidator.Instance : null
		}
	);

	/// <inheritdoc/>
	/// <exception cref="System.Security.Authentication.AuthenticationException">The server certificate was refused.</exception>
	/// <exception cref="TlsException">The TLS handshake failed.</exception>
	public async ValueTask<TcpProxyConnection> ConnectAsync(IPEndPoint local, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		TcpProxyConnection inner = await innerProxy.ConnectAsync(local, remote, cancellationToken);
		// 传输由内层连接释放，保留其端口复用策略。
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

	/// <inheritdoc/>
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
