using Socks5;
using System.Buffers;
using System.Net;
using System.Net.Sockets;

namespace STUN.Proxy;

/// <summary>Relays STUN datagrams through a SOCKS5 UDP association.</summary>
/// <param name="localEndPoint">The local UDP endpoint to bind, not the endpoint of the TCP control connection.</param>
/// <param name="server">The SOCKS5 server endpoint.</param>
/// <param name="credential">The proxy credential, or <see langword="null"/> to offer only the no-authentication method.</param>
public sealed class Socks5UdpProxy(IPEndPoint localEndPoint, IPEndPoint server, Socks5Credential? credential = null) : IUdpProxy
{
	private Association? _association;

	private Association Connected => _association ?? throw new InvalidOperationException("SOCKS5 UDP association is not established.");

	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">The SOCKS5 server identified its UDP relay by domain name instead of IP address.</exception>
	public async ValueTask ConnectAsync(CancellationToken cancellationToken = default)
	{
		if (_association is not null)
		{
			throw new InvalidOperationException("SOCKS5 UDP association has been established.");
		}

		Socket udp = Socket.BindUdp(localEndPoint);
		Socket control = new(server.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

		try
		{
			await control.ConnectAsync(server, cancellationToken);

			// 中继只转发来自所声明端点的数据报
			IPEndPoint source = udp.GetLocalEndPoint();
			using NetworkStream stream = new(control);
			Socks5Address relay = await Socks5Client.UdpAssociateAsync(stream, new Socks5Address(source), credential, cancellationToken);

			IPEndPoint relayEndPoint = relay.ToEndPoint() switch
			{
				IPEndPoint { Address: var address } ip when address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) => new IPEndPoint(server.Address, ip.Port),
				IPEndPoint ip => ip,
				_ => throw new NotSupportedException("The SOCKS5 server named its UDP relay by domain name.")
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

	/// <inheritdoc/>
	public ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		_association?.Dispose();
		_association = null;
		return default;
	}

	/// <inheritdoc/>
	public async ValueTask SendToAsync(ReadOnlyMemory<byte> datagram, IPEndPoint remote, CancellationToken cancellationToken = default)
	{
		Association association = Connected;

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

	/// <inheritdoc/>
	/// <remarks>Discards fragmented datagrams and datagrams whose sender is identified by domain name.</remarks>
	public async ValueTask<UdpProxyReceiveResult?> ReceiveFromAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		Association association = Connected;
		byte[]? rented = buffer.Length < ushort.MaxValue ? ArrayPool<byte>.Shared.Rent(Math.Min(ushort.MaxValue, buffer.Length + Socks5UdpHeader.MaxEncodedLength)) : null;
		Memory<byte> datagram = rented is null ? buffer : rented;

		try
		{
			while (true)
			{
				// SOCKS5 头不占用调用方提供的有效载荷空间。
				SocketReceiveMessageFromResult result = await association.Udp.ReceiveMessageFromAsync(datagram, SocketFlags.None, association.Relay, cancellationToken);
				Memory<byte> received = datagram.Slice(0, result.ReceivedBytes);

				// 不支持分片，按 RFC 1928 丢弃；结果只能表示 IP 来源，以域名为来源的也丢弃。
				if ((result.SocketFlags & SocketFlags.Truncated) is not 0 || Socks5UdpHeader.Decode(received, out Socks5UdpHeader header, out int headerLength) is not OperationStatus.Done || header is not { Fragment: 0, Address.Type: not Socks5AddressType.DomainName })
				{
					continue;
				}

				Memory<byte> payload = received.Slice(headerLength);

				if (payload.Length > buffer.Length)
				{
					throw new SocketException((int)SocketError.MessageSize);
				}

				payload.Span.CopyTo(buffer.Span);
				return new UdpProxyReceiveResult(payload.Length, (IPEndPoint)header.Address.ToEndPoint(), new IPEndPoint(result.PacketInformation.Address, association.LocalPort));
			}
		}
		finally
		{
			if (rented is not null)
			{
				ArrayPool<byte>.Shared.Return(rented);
			}
		}
	}

	/// <inheritdoc/>
	public ValueTask DisposeAsync()
	{
		return CloseAsync();
	}

	// The TCP control connection must outlive the UDP association.
	private readonly record struct Association(Socket Control, Socket Udp, IPEndPoint Relay, int LocalPort) : IDisposable
	{
		public void Dispose()
		{
			Udp.Dispose();
			Control.Dispose();
		}
	}
}
