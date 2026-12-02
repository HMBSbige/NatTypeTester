using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace STUN.Messages.StunAttributeValues;

/// <summary>
/// https://datatracker.ietf.org/doc/html/rfc5389#section-15.2
/// </summary>
public sealed class XorMappedAddressStunAttributeValue : IStunAttributeValue
{
	private const int HeaderLength = 4;

	// 魔数与事务 ID 拼成的 128 位大端整数：端口异或最高 16 位，IPv4 地址异或最高 32 位（魔数），IPv6 地址异或全部 128 位
	private readonly UInt128 _mask;

	/// <summary>
	/// Encodes <paramref name="endPoint"/> with <paramref name="magicCookieAndTransactionId"/>,
	/// the 4-byte magic cookie followed by the 12-byte transaction ID of the message.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="magicCookieAndTransactionId"/> is not 16 bytes long.</exception>
	/// <exception cref="ArgumentException"><paramref name="endPoint"/> is neither IPv4 nor IPv6.</exception>
	public XorMappedAddressStunAttributeValue(IPEndPoint endPoint, ReadOnlySpan<byte> magicCookieAndTransactionId)
	{
		ArgumentOutOfRangeException.ThrowIfNotEqual(magicCookieAndTransactionId.Length, 16, nameof(magicCookieAndTransactionId));

		EndPoint = AddressStunAttributeValue.ValidateEndPoint(endPoint);
		_mask = BinaryPrimitives.ReadUInt128BigEndian(magicCookieAndTransactionId);
	}

	private XorMappedAddressStunAttributeValue(IPEndPoint endPoint, UInt128 mask)
	{
		EndPoint = endPoint;
		_mask = mask;
	}

	public IPEndPoint EndPoint { get; }

	/// <inheritdoc />
	public int Length => AddressStunAttributeValue.GetLength(EndPoint);

	/// <inheritdoc />
	public int WriteTo(Span<byte> buffer)
	{
		int length = Length;
		ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, length, nameof(buffer));

		AddressStunAttributeValue.WriteHeader(buffer, EndPoint, (ushort)(EndPoint.Port ^ (ushort)(_mask >> 112)));

		Span<byte> address = buffer.Slice(HeaderLength, length - HeaderLength);
		EndPoint.Address.TryWriteBytes(address, out _);
		Xor(address, address, _mask);

		return length;
	}

	internal static bool TryParse(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> magicCookieAndTransactionId, [NotNullWhen(true)] out XorMappedAddressStunAttributeValue? value)
	{
		if (!AddressStunAttributeValue.HasValidFamilyAndLength(buffer))
		{
			value = null;
			return false;
		}

		UInt128 mask = BinaryPrimitives.ReadUInt128BigEndian(magicCookieAndTransactionId);
		ushort port = (ushort)(BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(2)) ^ (ushort)(mask >> 112));

		ReadOnlySpan<byte> encoded = buffer.Slice(HeaderLength);
		Span<byte> address = stackalloc byte[16];
		address = address.Slice(0, encoded.Length);
		Xor(encoded, address, mask);

		value = new XorMappedAddressStunAttributeValue(new IPEndPoint(new IPAddress(address), port), mask);
		return true;
	}

	private static void Xor(ReadOnlySpan<byte> source, Span<byte> destination, UInt128 mask)
	{
		if (source.Length is 4)
		{
			BinaryPrimitives.WriteUInt32BigEndian(destination, BinaryPrimitives.ReadUInt32BigEndian(source) ^ (uint)(mask >> 96));
		}
		else
		{
			BinaryPrimitives.WriteUInt128BigEndian(destination, BinaryPrimitives.ReadUInt128BigEndian(source) ^ mask);
		}
	}
}
