using STUN.Enums;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Tls;

namespace STUN.Proxy;

/// <summary>Secures STUN datagrams with one active DTLS association at a time.</summary>
/// <param name="innerProxy">The UDP proxy owned and disposed by this wrapper.</param>
/// <param name="targetHost">The STUN server hostname used for SNI and certificate validation.</param>
/// <param name="skipCertificateValidation">Set to <see langword="true"/> to accept any server certificate without verifying the server's identity.</param>
/// <remarks>For legacy STUN servers, DTLS 1.2 without the extended master secret is allowed. Sessions are never resumed.</remarks>
public sealed class DtlsProxy(IUdpProxy innerProxy, string targetHost, bool skipCertificateValidation = false) : IUdpProxy
{
	private readonly DtlsConfiguration _configuration = DtlsConfiguration.CreateClient
	(
		new DtlsClientOptions
		{
			TargetHost = targetHost,
			AllowLegacyMainSecret = true,
			CertificateValidator = skipCertificateValidation ? InsecureCertificateValidator.Instance : null
		}
	);

	private (DtlsTransport Transport, PeerDatagrams Datagrams)? _session;

	private bool _disposed;

	/// <inheritdoc/>
	public StunTransport Transport => StunTransport.Dtls;

	/// <inheritdoc/>
	/// <remarks>The DTLS handshake starts on the first send, not during binding.</remarks>
	public ValueTask ConnectAsync(CancellationToken cancellationToken = default)
	{
		return innerProxy.ConnectAsync(cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>Consecutive sends to the same endpoint reuse the association. Changing endpoints starts a new handshake.</remarks>
	/// <exception cref="System.Security.Authentication.AuthenticationException">The server certificate was refused.</exception>
	public async ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		if (_session is { } session && session.Datagrams.Peer.Equals(remote))
		{
			await session.Transport.SendAsync(datagram, cancellationToken);
			return;
		}

		await DisposeSessionAsync();

		PeerDatagrams datagrams = new(innerProxy, remote);
		DtlsTransport transport = new(datagrams, _configuration);

		try
		{
			await transport.HandshakeAsync(cancellationToken);
		}
		catch
		{
			await transport.DisposeAsync();
			throw;
		}

		_session = (transport, datagrams);

		await transport.SendAsync(datagram, cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>Send first to establish the association. Datagrams from other endpoints are ignored.</remarks>
	public async ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		(DtlsTransport transport, PeerDatagrams datagrams) = _session ?? throw new InvalidOperationException("DTLS session has not been established.");

		int received = await transport.ReceiveAsync(buffer, cancellationToken);

		if (received < 0)
		{
			await DisposeSessionAsync();
			return null;
		}

		// 握手完成时一定已经收到过数据报
		IPEndPoint local = datagrams.LastLocal ?? throw new UnreachableException();
		return new UdpProxyReceiveResult(received, datagrams.Peer, local);
	}

	/// <inheritdoc/>
	public async ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		try
		{
			await DisposeSessionAsync();
		}
		finally
		{
			await innerProxy.CloseAsync(cancellationToken);
		}
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;

		try
		{
			await DisposeSessionAsync();
		}
		finally
		{
			_configuration.Dispose();
			await innerProxy.DisposeAsync();
		}
	}

	private async ValueTask DisposeSessionAsync()
	{
		if (_session is not { Transport: var transport })
		{
			return;
		}

		_session = null;
		await transport.DisposeAsync();
	}

	private sealed class PeerDatagrams(IUdpProxy proxy, IPEndPoint peer) : IDatagramTransport
	{
		public IPEndPoint Peer => peer;

		// DtlsTransport 的后台接收循环写入，ReceiveFromAsync 读取，可能读到更早的数据报的值；
		// 数据报都来自同一个 peer、到达同一个本地地址，所以这个竞争无害
		public IPEndPoint? LastLocal { get; private set; }

		public async ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
		{
			while (true)
			{
				UdpProxyReceiveResult result;

				try
				{
					result = await proxy.ReceiveFromAsync(buffer, cancellationToken) ?? throw new EndOfStreamException();
				}
				catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset)
				{
					// IUdpProxy 允许报告 ConnectionReset，而这里抛出的任何异常都会让整个 DTLS 连接失败
					continue;
				}

				// 丢弃其他来源的数据报，包括上一个会话的服务器迟到的报文
				if (peer.Equals(result.Remote))
				{
					LastLocal = result.Local;
					return result.ReceivedBytes;
				}
			}
		}

		public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
		{
			return proxy.SendToAsync(datagram, peer, cancellationToken);
		}
	}
}
