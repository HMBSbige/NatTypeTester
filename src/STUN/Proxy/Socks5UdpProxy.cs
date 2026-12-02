using Socks5;
using System.Buffers;
using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

/// <summary>
/// A UDP proxy that routes datagrams through a SOCKS5 proxy server using UDP association.
/// </summary>
/// <param name="localEndPoint">The endpoint to bind the UDP socket to, as with <see cref="NoneUdpProxy"/>.</param>
/// <param name="server">The SOCKS5 proxy server.</param>
/// <param name="credential">The credential for username/password authentication, or <see langword="null"/> to offer no authentication only.</param>
public sealed class Socks5UdpProxy(IPEndPoint localEndPoint, IPEndPoint server, Socks5Credential? credential = null) : IUdpProxy
{
	private Association? _association;

	/// <inheritdoc />
	public async ValueTask ConnectAsync(CancellationToken cancellationToken = default)
	{
		if (_association is not null)
		{
			throw new InvalidOperationException(@"SOCKS5 UDP association has been established.");
		}

		Socket udp = Socket.BindUdp(localEndPoint);
		Socket control = new(server.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

		try
		{
			await control.ConnectAsync(server, cancellationToken);

			// 中继只转发来自所声明端点的数据报
			IPEndPoint source = udp.GetLocalEndPoint();
			Socks5Address relay = await Socks5Client.UdpAssociateAsync(new NetworkStream(control), new Socks5Address(source), credential, cancellationToken);

			IPEndPoint relayEndPoint = relay.ToEndPoint() switch
			{
				IPEndPoint { Address: var address } ip when address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) => new IPEndPoint(server.Address, ip.Port),
				IPEndPoint ip => ip,
				_ => throw new NotSupportedException(@"The SOCKS5 server named its UDP relay by domain name.")
			};

			// 连接后只收得到中继发来的数据报
			await udp.ConnectAsync(relayEndPoint, cancellationToken);
			_association = new Association(control, udp, relayEndPoint, source.Port);
		}
		catch
		{
			control.Dispose();
			udp.Dispose();
			throw;
		}
	}

	/// <inheritdoc />
	public ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		_association?.Dispose();
		_association = null;
		return default;
	}

	/// <inheritdoc />
	public async ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		Association association = _association ?? throw new InvalidOperationException(@"SOCKS5 UDP association is not established.");

		Socks5UdpHeader header = new(new Socks5Address(remote));
		byte[] buffer = ArrayPool<byte>.Shared.Rent(header.EncodedLength + datagram.Length);

		try
		{
			int headerLength = header.Encode(buffer);
			datagram.Span.CopyTo(buffer.AsSpan(headerLength));
			await association.Udp.SendAsync(buffer.AsMemory(0, headerLength + datagram.Length), SocketFlags.None, cancellationToken);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer);
		}
	}

	/// <inheritdoc />
	public async ValueTask<UdpProxyReceiveResult> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		Association association = _association ?? throw new InvalidOperationException(@"SOCKS5 UDP association is not established.");

		while (true)
		{
			SocketReceiveMessageFromResult result = await association.Udp.ReceiveMessageFromAsync(buffer, SocketFlags.None, association.Relay, cancellationToken);
			Memory<byte> received = buffer.Slice(0, result.ReceivedBytes);

			// 不支持分片，按 RFC 1928 丢弃；结果只能表示 IP 来源，以域名为来源的也丢弃
			if (Socks5UdpHeader.Decode(received, out Socks5UdpHeader header, out int headerLength) is not OperationStatus.Done || header is not { Fragment: 0, Address.Type: not Socks5AddressType.DomainName })
			{
				continue;
			}

			IPEndPoint remote = (IPEndPoint)header.Address.ToEndPoint();
			Memory<byte> payload = received.Slice(headerLength);

			// 去掉头部，数据在 buffer 内前移；Span.CopyTo 允许源与目标重叠
			payload.Span.CopyTo(buffer.Span);

			return new UdpProxyReceiveResult(payload.Length, remote, new IPEndPoint(result.PacketInformation.Address, association.LocalPort));
		}
	}

	/// <inheritdoc />
	public ValueTask DisposeAsync()
	{
		return CloseAsync(CancellationToken.None);
	}

	/// <summary>
	/// The UDP association lasts as long as <paramref name="Control"/>, the TCP connection that requested it.
	/// </summary>
	private readonly record struct Association(Socket Control, Socket Udp, IPEndPoint Relay, int LocalPort) : IDisposable
	{
		public void Dispose()
		{
			Udp.Dispose();
			Control.Dispose();
		}
	}
}
