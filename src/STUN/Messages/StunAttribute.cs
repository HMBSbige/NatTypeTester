using STUN.Enums;
using STUN.Messages.StunAttributeValues;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace STUN.Messages;

/// <summary>
/// https://datatracker.ietf.org/doc/html/rfc8489#section-14
/// </summary>
[SuppressMessage("Naming", "CA1711", Justification = "STUN attribute 是 RFC 术语")]
public readonly record struct StunAttribute(AttributeType Type, IStunAttributeValue Value)
{
	private const int HeaderLength = 4;

	public IStunAttributeValue Value { get; } = Value ?? throw new ArgumentNullException(nameof(Value));

	/// <summary>
	/// The length of the value in bytes, excluding padding.
	/// </summary>
	public int Length => Value.Length;

	/// <summary>
	/// The byte length of the whole attribute including the header and padding.
	/// </summary>
	public int RealLength => GetRealLength(Length);

	/// <summary>
	/// Creates a CHANGE-REQUEST attribute, which asks the server to send the response from a different IP and/or port.
	/// </summary>
	public static StunAttribute ChangeRequest(bool changeIp, bool changePort)
	{
		return new StunAttribute(AttributeType.ChangeRequest, new ChangeRequestStunAttributeValue { ChangeIp = changeIp, ChangePort = changePort });
	}

	/// <summary>
	/// Creates a plain (not XOR-obfuscated) address attribute, whose <paramref name="type"/> is
	/// <see cref="AttributeType.MappedAddress"/>, <see cref="AttributeType.ResponseAddress"/>, <see cref="AttributeType.SourceAddress"/>,
	/// <see cref="AttributeType.ChangedAddress"/>, <see cref="AttributeType.ReflectedFrom"/> or <see cref="AttributeType.OtherAddress"/>.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> is not a plain address attribute type.</exception>
	/// <exception cref="ArgumentException"><paramref name="endPoint"/> is neither IPv4 nor IPv6.</exception>
	public static StunAttribute Address(AttributeType type, IPEndPoint endPoint)
	{
		if (!IsPlainAddress(type))
		{
			throw new ArgumentOutOfRangeException(nameof(type), type, @"Not a plain address attribute type.");
		}

		return new StunAttribute(type, new AddressStunAttributeValue { EndPoint = endPoint });
	}

	/// <summary>
	/// Writes the attribute to <paramref name="buffer"/>, padded with zeros, and returns <see cref="RealLength"/>.
	/// </summary>
	public int WriteTo(Span<byte> buffer)
	{
		int length = Length;
		int realLength = GetRealLength(length);
		ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, realLength, nameof(buffer));

		BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)Type);
		BinaryPrimitives.WriteUInt16BigEndian(buffer.Slice(2), (ushort)length);
		Value.WriteTo(buffer.Slice(HeaderLength, length));
		buffer.Slice(HeaderLength + length, realLength - HeaderLength - length).Clear();

		return realLength;
	}

	/// <summary>
	/// Reads the header of the attribute at the start of <paramref name="buffer"/> and gets its length including padding.
	/// </summary>
	/// <returns><see langword="false"/> when the attribute or its padding runs past <paramref name="buffer"/>.</returns>
	internal static bool TryGetRealLength(ReadOnlySpan<byte> buffer, out int realLength)
	{
		if (buffer.Length < HeaderLength)
		{
			realLength = 0;
			return false;
		}

		realLength = GetRealLength(BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(2)));
		return buffer.Length >= realLength;
	}

	/// <summary>
	/// Parses the attribute at the start of <paramref name="buffer"/>, which <see cref="TryGetRealLength"/> has accepted.
	/// A value that is unknown or malformed becomes <see cref="UselessStunAttributeValue"/>.
	/// </summary>
	/// <param name="buffer">The buffer that starts with the attribute.</param>
	/// <param name="cookieAndTransactionId">The magic cookie and transaction ID of the message, which XOR-MAPPED-ADDRESS is decoded with.</param>
	/// <param name="realLength">The length of the attribute in <paramref name="buffer"/> including padding.</param>
	internal static StunAttribute Parse(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> cookieAndTransactionId, out int realLength)
	{
		AttributeType type = (AttributeType)BinaryPrimitives.ReadUInt16BigEndian(buffer);
		int length = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(2));
		realLength = GetRealLength(length);

		ReadOnlySpan<byte> value = buffer.Slice(HeaderLength, length);

		IStunAttributeValue? parsed = type switch
		{
			AttributeType.XorMappedAddress => XorMappedAddressStunAttributeValue.TryParse(value, cookieAndTransactionId, out XorMappedAddressStunAttributeValue? xorMapped) ? xorMapped : null,
			AttributeType.ChangeRequest => ChangeRequestStunAttributeValue.TryParse(value, out ChangeRequestStunAttributeValue? changeRequest) ? changeRequest : null,
			AttributeType.ErrorCode => ErrorCodeStunAttributeValue.TryParse(value, out ErrorCodeStunAttributeValue? errorCode) ? errorCode : null,
			AttributeType.UnknownAttribute => UnknownStunAttributeValue.TryParse(value, out UnknownStunAttributeValue? unknown) ? unknown : null,
			_ when IsPlainAddress(type) => AddressStunAttributeValue.TryParse(value, out AddressStunAttributeValue? address) ? address : null,
			_ => null
		};

		return new StunAttribute(type, parsed ?? UselessStunAttributeValue.Instance);
	}

	private static int GetRealLength(int length)
	{
		return HeaderLength + (length + 3 & ~3);
	}

	private static bool IsPlainAddress(AttributeType type)
	{
		return type is AttributeType.MappedAddress or AttributeType.ResponseAddress or AttributeType.SourceAddress
			or AttributeType.ChangedAddress or AttributeType.ReflectedFrom or AttributeType.OtherAddress;
	}
}
