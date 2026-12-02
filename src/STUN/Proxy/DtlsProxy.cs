using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Tls;

namespace STUN.Proxy;

/// <summary>
/// A UDP proxy that wraps an inner <see cref="IUdpProxy"/> with DTLS encryption.
/// </summary>
/// <remarks>
/// DTLS 1.2 servers without the extended master secret (RFC 7627) are accepted, as many STUN servers lack it.
/// Such a session is never resumed, exports no keying material and authenticates no client, so a master secret not bound to its handshake costs STUN nothing.
/// </remarks>
/// <param name="innerProxy">The proxy that carries the DTLS records, which this proxy owns.</param>
/// <param name="targetHost">The server name to send in SNI and that the server certificate must identify.</param>
/// <param name="skipCertificateValidation">Whether to skip server certificate validation.</param>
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

	/// <inheritdoc />
	public ValueTask ConnectAsync(CancellationToken cancellationToken = default)
	{
		return innerProxy.ConnectAsync(cancellationToken);
	}

	/// <inheritdoc />
	/// <remarks>
	/// Each call discards the current DTLS session and performs a new handshake with <paramref name="remote"/>
	/// over the same inner proxy, so that every request reaches the endpoint it is addressed to.
	/// </remarks>
	public async ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		// 释放旧会话一定会发 close_notify。对端回复的 close_notify 对新会话来说是未知 epoch 或认证失败的记录，会被静默丢弃；
		// 来自其他服务器的回复则进不了新会话，因为适配器只接收 peer 发来的报文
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

	/// <inheritdoc />
	public async ValueTask<UdpProxyReceiveResult> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		(DtlsTransport transport, PeerDatagrams datagrams) = _session ?? throw new InvalidOperationException(@"DTLS session has not been established.");

		int received = await transport.ReceiveAsync(buffer, cancellationToken);

		if (received < 0)
		{
			// 对端已发 close_notify，不会再有响应，与沉默的服务器一样交给 STUN 超时处理；直接返回 -1 会让调用方 Slice 时抛异常
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
		}

		// 握手完成时一定已经收到过数据报
		IPEndPoint local = datagrams.LastLocal ?? throw new UnreachableException();
		return new UdpProxyReceiveResult(received, datagrams.Peer, local);
	}

	/// <inheritdoc />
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

	/// <inheritdoc />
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
					result = await proxy.ReceiveFromAsync(buffer, cancellationToken);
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
