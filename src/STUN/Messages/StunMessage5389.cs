using STUN.Enums;
using STUN.Messages.StunAttributeValues;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace STUN.Messages;

/// <summary>
/// https://datatracker.ietf.org/doc/html/rfc5389#section-6
/// </summary>
public sealed class StunMessage5389
{
	#region Header

	private const int SizeOfMessageType = sizeof(StunMessageType);
	private const int SizeOfLength = sizeof(ushort);
	private const int SizeOfMagicCookie = sizeof(uint);
	private const int SizeOfTransactionId = 12;
	/// <summary>
	/// The fixed size of the STUN message header in bytes.
	/// </summary>
	public const int HeaderLength = SizeOfMessageType + SizeOfLength + SizeOfMagicCookie + SizeOfTransactionId;

	/// <summary>
	/// The fixed magic cookie of RFC 5389 messages.
	/// </summary>
	public const uint MagicCookieValue = 0x2112A442;

	// XOR-MAPPED-ADDRESS 按魔数和事务 ID 连成的 16 字节编解码，存成一块就不必在解析和比较时再拼接
	private CookieAndTransactionId _cookieAndTransactionId;

	/// <summary>
	/// The message class and method.
	/// </summary>
	public StunMessageType StunMessageType { get; init; } = StunMessageType.BindingRequest;

	/// <summary>
	/// <see cref="MagicCookieValue"/> for RFC 5389 messages.
	/// </summary>
	public uint MagicCookie
	{
		get => BinaryPrimitives.ReadUInt32BigEndian(_cookieAndTransactionId);
		init => BinaryPrimitives.WriteUInt32BigEndian(_cookieAndTransactionId, value);
	}

	/// <summary>
	/// The 96-bit transaction ID.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value being set is not 12 bytes long.</exception>
	public ReadOnlySpan<byte> TransactionId
	{
		get => ((ReadOnlySpan<byte>)_cookieAndTransactionId).Slice(SizeOfMagicCookie);
		init
		{
			ArgumentOutOfRangeException.ThrowIfNotEqual(value.Length, SizeOfTransactionId, nameof(TransactionId));
			value.CopyTo(((Span<byte>)_cookieAndTransactionId).Slice(SizeOfMagicCookie));
		}
	}

	#endregion

	public ImmutableArray<StunAttribute> Attributes { get; init => field = value.IsDefault ? [] : value; } = [];

	/// <summary>
	/// The byte length of all attributes, as carried in the header.
	/// </summary>
	public ushort MessageLength
	{
		get
		{
			int length = 0;

			foreach (StunAttribute attribute in Attributes)
			{
				length += attribute.RealLength;
			}

			return (ushort)length;
		}
	}

	/// <summary>
	/// The byte length of the whole message including the header.
	/// </summary>
	public int Length => HeaderLength + MessageLength;

	/// <summary>
	/// Creates a Binding Request with the RFC 5389 magic cookie and a random transaction ID.
	/// </summary>
	public StunMessage5389()
	{
		Span<byte> cookieAndTransactionId = _cookieAndTransactionId;
		BinaryPrimitives.WriteUInt32BigEndian(cookieAndTransactionId, MagicCookieValue);
		RandomNumberGenerator.Fill(cookieAndTransactionId.Slice(SizeOfMagicCookie));
	}

	private StunMessage5389(StunMessageType type, ReadOnlySpan<byte> cookieAndTransactionId, ImmutableArray<StunAttribute> attributes)
	{
		StunMessageType = type;
		cookieAndTransactionId.CopyTo(_cookieAndTransactionId);
		Attributes = attributes;
	}

	/// <summary>
	/// Writes the message to <paramref name="buffer"/> and returns <see cref="Length"/>.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="buffer"/> is shorter than <see cref="Length"/>.</exception>
	public int WriteTo(Span<byte> buffer)
	{
		ushort messageLength = MessageLength;
		int length = HeaderLength + messageLength;
		ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, length, nameof(buffer));

		BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)StunMessageType);
		BinaryPrimitives.WriteUInt16BigEndian(buffer.Slice(SizeOfMessageType), messageLength);
		((ReadOnlySpan<byte>)_cookieAndTransactionId).CopyTo(buffer.Slice(SizeOfMessageType + SizeOfLength));

		buffer = buffer.Slice(HeaderLength);
		foreach (StunAttribute attribute in Attributes)
		{
			int outLength = attribute.WriteTo(buffer);
			buffer = buffer.Slice(outLength);
		}

		return length;
	}

	/// <summary>
	/// Attempts to parse a STUN message that starts at the beginning of <paramref name="buffer"/>.
	/// </summary>
	/// <remarks>
	/// A message is rejected when its type is undefined or has either of the 2 most significant bits set (RFC 8489 §5),
	/// when its length is not a multiple of 4 (RFC 5389 §6), or when its attributes and their padding
	/// do not fit exactly within that length (RFC 5389 §15). Bytes after the message are ignored.
	/// </remarks>
	public static bool TryParse(ReadOnlySpan<byte> buffer, [NotNullWhen(true)] out StunMessage5389? message)
	{
		if (buffer.Length < HeaderLength || !TryReadHeader(buffer, out StunMessageType type, out int length) || buffer.Length - HeaderLength < length)
		{
			message = null;
			return false;
		}

		return TryParse(type, buffer.Slice(SizeOfMessageType + SizeOfLength, SizeOfMagicCookie + SizeOfTransactionId), buffer.Slice(HeaderLength, length), out message);
	}

	/// <summary>
	/// Attempts to parse a STUN message that starts at the beginning of <paramref name="sequence"/>,
	/// advancing it past the message on success and leaving it unchanged on failure.
	/// </summary>
	/// <remarks>
	/// Rejects the same messages as <see cref="TryParse(ReadOnlySpan{byte}, out StunMessage5389?)"/>.
	/// </remarks>
	public static bool TryParse(ref ReadOnlySequence<byte> sequence, [NotNullWhen(true)] out StunMessage5389? message)
	{
		message = null;

		if (sequence.Length < HeaderLength)
		{
			return false;
		}

		scoped ReadOnlySpan<byte> header = sequence.FirstSpan;

		if (header.Length < HeaderLength)
		{
			Span<byte> copy = stackalloc byte[HeaderLength];
			sequence.Slice(0, HeaderLength).CopyTo(copy);
			header = copy;
		}

		if (!TryReadHeader(header, out StunMessageType type, out int length) || sequence.Length - HeaderLength < length)
		{
			return false;
		}

		ReadOnlySpan<byte> cookieAndTransactionId = header.Slice(SizeOfMessageType + SizeOfLength, SizeOfMagicCookie + SizeOfTransactionId);
		ReadOnlySequence<byte> body = sequence.Slice(HeaderLength, length);
		bool parsed;

		if (body.IsSingleSegment)
		{
			parsed = TryParse(type, cookieAndTransactionId, body.FirstSpan, out message);
		}
		else
		{
			byte[] buffer = ArrayPool<byte>.Shared.Rent(length);

			try
			{
				body.CopyTo(buffer);
				parsed = TryParse(type, cookieAndTransactionId, buffer.AsSpan(0, length), out message);
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(buffer);
			}
		}

		if (parsed)
		{
			sequence = sequence.Slice(body.End);
		}

		return parsed;
	}

	/// <summary>
	/// Determines whether this message belongs to the same STUN transaction as another message
	/// by comparing their magic cookie and transaction ID.
	/// </summary>
	public bool IsSameTransaction(StunMessage5389 other)
	{
		return ((ReadOnlySpan<byte>)_cookieAndTransactionId).SequenceEqual(other._cookieAndTransactionId);
	}

	/// <summary>
	/// Gets the endpoint of the MAPPED-ADDRESS attribute, or <see langword="null"/> if the attribute is absent or malformed.
	/// </summary>
	public IPEndPoint? GetMappedAddress()
	{
		return (FindFirst(AttributeType.MappedAddress) as AddressStunAttributeValue)?.EndPoint;
	}

	/// <summary>
	/// Gets the endpoint of the CHANGED-ADDRESS attribute, or <see langword="null"/> if the attribute is absent or malformed.
	/// </summary>
	public IPEndPoint? GetChangedAddress()
	{
		return (FindFirst(AttributeType.ChangedAddress) as AddressStunAttributeValue)?.EndPoint;
	}

	/// <summary>
	/// Gets the endpoint of the XOR-MAPPED-ADDRESS attribute, falling back to <see cref="GetMappedAddress"/> if it is absent or malformed.
	/// Returns <see langword="null"/> if neither attribute is present and well-formed.
	/// </summary>
	public IPEndPoint? GetXorMappedAddress()
	{
		return (FindFirst(AttributeType.XorMappedAddress) as XorMappedAddressStunAttributeValue)?.EndPoint ?? GetMappedAddress();
	}

	/// <summary>
	/// Gets the endpoint of the OTHER-ADDRESS attribute, falling back to <see cref="GetChangedAddress"/> if it is absent or malformed.
	/// Returns <see langword="null"/> if neither attribute is present and well-formed.
	/// </summary>
	public IPEndPoint? GetOtherAddress()
	{
		return (FindFirst(AttributeType.OtherAddress) as AddressStunAttributeValue)?.EndPoint ?? GetChangedAddress();
	}

	private static bool TryReadHeader(ReadOnlySpan<byte> header, out StunMessageType type, out int length)
	{
		// 已定义的类型最高 2 位都是 0，所以 IsDefined 也拒绝了最高 2 位不为 0 的数据（RFC 8489 §5）
		type = (StunMessageType)BinaryPrimitives.ReadUInt16BigEndian(header);
		length = BinaryPrimitives.ReadUInt16BigEndian(header.Slice(SizeOfMessageType));
		return Enum.IsDefined(type) && length % 4 is 0;
	}

	private static bool TryParse(StunMessageType type, ReadOnlySpan<byte> cookieAndTransactionId, ReadOnlySpan<byte> body, [NotNullWhen(true)] out StunMessage5389? message)
	{
		// 先校验分帧并计数，使失败时不分配，成功时按确切个数分配一次
		int count = 0;

		for (ReadOnlySpan<byte> remaining = body; !remaining.IsEmpty; ++count)
		{
			if (!StunAttribute.TryGetRealLength(remaining, out int realLength))
			{
				message = null;
				return false;
			}

			remaining = remaining.Slice(realLength);
		}

		StunAttribute[] attributes = new StunAttribute[count];

		for (int i = 0; i < attributes.Length; ++i)
		{
			attributes[i] = StunAttribute.Parse(body, cookieAndTransactionId, out int realLength);
			body = body.Slice(realLength);
		}

		message = new StunMessage5389(type, cookieAndTransactionId, ImmutableCollectionsMarshal.AsImmutableArray(attributes));
		return true;
	}

	// 同一类型只处理第一个属性（RFC 5389 §15）
	private IStunAttributeValue? FindFirst(AttributeType type)
	{
		foreach (StunAttribute attribute in Attributes)
		{
			if (attribute.Type == type)
			{
				return attribute.Value;
			}
		}

		return null;
	}

	[InlineArray(SizeOfMagicCookie + SizeOfTransactionId)]
	private struct CookieAndTransactionId
	{
		private byte _element0;
	}
}
