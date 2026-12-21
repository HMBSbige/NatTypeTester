using STUN.Enums;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace STUN.Messages;

/// <summary>Builds a single classic or modern STUN Binding message in attribute insertion order.</summary>
/// <remarks>
/// The message body can hold 65,532 bytes, including attribute headers, alignment padding and any attributes added by <see cref="Build"/>.
/// After a successful build, the builder accepts no more attributes or build calls.
/// </remarks>
public sealed class StunMessageBuilder
{
	private readonly List<byte> _buffer = new(64);
	private bool _built;

	private bool IsClassic => BinaryPrimitives.ReadUInt32BigEndian(CollectionsMarshal.AsSpan(_buffer).Slice(4)) is not StunWire.MagicCookie;

	/// <summary>Starts a message with the supplied transaction ID or a randomly generated modern ID.</summary>
	/// <param name="type">The Binding message type.</param>
	/// <param name="transactionId">A 12-byte modern ID, a 16-byte classic ID, or an empty span to generate a 12-byte ID.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> is not a defined message type.</exception>
	/// <exception cref="ArgumentException">The ID has an unsupported length or a classic ID starts with the magic cookie.</exception>
	public StunMessageBuilder(StunMessageType type = StunMessageType.BindingRequest, ReadOnlySpan<byte> transactionId = default)
	{
		if (!Enum.IsDefined(type))
		{
			throw new ArgumentOutOfRangeException(nameof(type));
		}

		CollectionsMarshal.SetCount(_buffer, StunMessage.HeaderLength);
		Span<byte> header = CollectionsMarshal.AsSpan(_buffer);
		BinaryPrimitives.WriteUInt16BigEndian(header, (ushort)type);
		if (transactionId.Length is 16)
		{
			if (BinaryPrimitives.ReadUInt32BigEndian(transactionId) is StunWire.MagicCookie)
			{
				throw new ArgumentException("A classic transaction ID cannot start with the magic cookie.", nameof(transactionId));
			}

			transactionId.CopyTo(header.Slice(4));
			return;
		}

		BinaryPrimitives.WriteUInt32BigEndian(header.Slice(4), StunWire.MagicCookie);
		if (transactionId.IsEmpty)
		{
			RandomNumberGenerator.Fill(header.Slice(8));
		}
		else if (transactionId.Length is 12)
		{
			transactionId.CopyTo(header.Slice(8));
		}
		else
		{
			throw new ArgumentException("A transaction ID must contain 12 or 16 bytes.", nameof(transactionId));
		}
	}

	/// <summary>Starts a classic Binding request.</summary>
	/// <returns>A builder with a random 16-byte transaction ID that does not start with the magic cookie.</returns>
	public static StunMessageBuilder CreateClassicRequest()
	{
		Span<byte> transactionId = stackalloc byte[16];
		do
		{
			RandomNumberGenerator.Fill(transactionId);
		} while (BinaryPrimitives.ReadUInt32BigEndian(transactionId) is StunWire.MagicCookie);

		return new StunMessageBuilder(transactionId: transactionId);
	}

	/// <summary>Copies a raw attribute value without interpreting it.</summary>
	/// <param name="type">The attribute type code, which may be unknown.</param>
	/// <param name="value">The wire value without the attribute header or alignment padding.</param>
	/// <exception cref="ArgumentException"><paramref name="type"/> is an integrity or fingerprint attribute reserved for <see cref="Build"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The attribute would exceed the message body limit.</exception>
	/// <exception cref="InvalidOperationException">The message has already been built.</exception>
	public void Add(AttributeType type, ReadOnlySpan<byte> value)
	{
		value.CopyTo(Append(type, value.Length));
	}

	/// <summary>Appends an attribute whose value is the UTF-8 encoding of the supplied text.</summary>
	/// <param name="type">The attribute type code.</param>
	/// <param name="text">The text to encode without normalization.</param>
	/// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
	/// <exception cref="System.Text.EncoderFallbackException"><paramref name="text"/> contains an unpaired surrogate.</exception>
	/// <exception cref="ArgumentException"><paramref name="type"/> is an integrity or fingerprint attribute reserved for <see cref="Build"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The attribute would exceed the message body limit.</exception>
	/// <exception cref="InvalidOperationException">The message has already been built.</exception>
	public void AddText(AttributeType type, string text)
	{
		ArgumentNullException.ThrowIfNull(text);
		StunWire.Utf8.GetBytes(text, Append(type, StunWire.Utf8.GetByteCount(text)));
	}

	/// <summary>Appends an address attribute, applying XOR encoding for XOR-MAPPED-ADDRESS.</summary>
	/// <param name="type">The address attribute type.</param>
	/// <param name="address">The IPv4 or IPv6 endpoint to encode.</param>
	/// <exception cref="ArgumentNullException"><paramref name="address"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> is not a supported address type or the attribute would exceed the message body limit.</exception>
	/// <exception cref="InvalidOperationException">The message has already been built or XOR-MAPPED-ADDRESS was requested for classic STUN.</exception>
	public void AddAddress(AttributeType type, IPEndPoint address)
	{
		ArgumentNullException.ThrowIfNull(address);
		if (!StunWire.IsAddress(type))
		{
			throw new ArgumentOutOfRangeException(nameof(type));
		}
		if (type is AttributeType.XorMappedAddress && IsClassic)
		{
			throw new InvalidOperationException("XOR-MAPPED-ADDRESS requires modern STUN.");
		}

		bool ipv4 = address.AddressFamily is AddressFamily.InterNetwork;
		Span<byte> value = Append(type, ipv4 ? 8 : 20);
		value[1] = ipv4 ? (byte)1 : (byte)2;
		BinaryPrimitives.WriteUInt16BigEndian(value.Slice(2), (ushort)address.Port);
		address.Address.TryWriteBytes(value.Slice(4), out _);
		if (type is AttributeType.XorMappedAddress)
		{
			StunWire.XorAddress(value, CollectionsMarshal.AsSpan(_buffer));
		}
	}

	/// <summary>Appends a CHANGE-REQUEST attribute.</summary>
	/// <param name="change">Flags requesting a different response source IP address, port, both or neither.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="change"/> contains unknown flags or the attribute would exceed the message body limit.</exception>
	/// <exception cref="InvalidOperationException">The message has already been built.</exception>
	public void AddChangeRequest(StunChange change)
	{
		if ((change & ~(StunChange.Ip | StunChange.Port)) is not 0)
		{
			throw new ArgumentOutOfRangeException(nameof(change));
		}

		BinaryPrimitives.WriteInt32BigEndian(Append(AttributeType.ChangeRequest, 4), (int)change);
	}

	/// <summary>Appends an ERROR-CODE attribute with a UTF-8 reason phrase.</summary>
	/// <param name="code">The STUN error code, from 300 through 699.</param>
	/// <param name="reason">A reason phrase of at most 127 Unicode scalar values. Classic STUN pads the phrase with spaces to a four-byte boundary.</param>
	/// <exception cref="ArgumentNullException"><paramref name="reason"/> is <see langword="null"/>.</exception>
	/// <exception cref="System.Text.EncoderFallbackException"><paramref name="reason"/> contains an unpaired surrogate.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The code is out of range, the reason is too long or the attribute would exceed the message body limit.</exception>
	/// <exception cref="InvalidOperationException">The message has already been built.</exception>
	public void AddError(int code, string reason)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(code, 300);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(code, 699);
		ArgumentNullException.ThrowIfNull(reason);
		StunWire.CheckTextLength(reason, nameof(reason));
		int length = StunWire.Utf8.GetByteCount(reason);
		Span<byte> value = Append(AttributeType.ErrorCode, IsClassic ? StunWire.AttributeLength(length) : 4 + length);
		value[2] = (byte)(code / 100);
		value[3] = (byte)(code % 100);
		StunWire.Utf8.GetBytes(reason, value.Slice(4));
		value.Slice(4 + length).Fill((byte)' ');
	}

	internal void AddUnknownAttributes(SortedSet<ushort> attributes)
	{
		// RFC 3489 §11.2.10 repeats an entry instead of adding two padding bytes.
		int count = attributes.Count + (IsClassic ? attributes.Count % 2 : 0);
		Span<byte> value = Append(AttributeType.UnknownAttribute, count * sizeof(ushort));
		foreach (ushort type in attributes)
		{
			BinaryPrimitives.WriteUInt16BigEndian(value, type);
			value = value.Slice(sizeof(ushort));
		}
		if (!value.IsEmpty)
		{
			BinaryPrimitives.WriteUInt16BigEndian(value, attributes.Min);
		}
	}

	/// <summary>Appends a zero-filled PADDING attribute.</summary>
	/// <param name="length">The value length in bytes, excluding the attribute header and alignment padding.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative or the attribute would exceed the message body limit.</exception>
	/// <exception cref="InvalidOperationException">The message has already been built.</exception>
	public void AddPadding(int length)
	{
		Append(AttributeType.Padding, length);
	}

	internal void PadTo(int size, StunIntegrity integrity, bool fingerprint)
	{
		AddPadding(Math.Max(0, size - EncodedLength(integrity, fingerprint) - StunWire.AttributeLength(0)) & ~3);
	}

	/// <summary>Completes the message, appending SHA-1, SHA-256 and fingerprint attributes in that order when requested.</summary>
	/// <param name="integrity">The HMAC algorithms to include, or <see cref="StunIntegrity.None"/> for an unsigned message.</param>
	/// <param name="key">The HMAC key. Supply a nonempty key only when requesting integrity.</param>
	/// <param name="fingerprint">Whether to append a FINGERPRINT attribute.</param>
	/// <returns>The encoded message, ready to send.</returns>
	/// <exception cref="ArgumentException">An integrity algorithm was specified without a key, or a key was supplied without an algorithm.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="integrity"/> contains unknown flags or the final body exceeds the size limit.</exception>
	/// <exception cref="InvalidOperationException">The message has already been built.</exception>
	public StunMessage Build(StunIntegrity integrity = StunIntegrity.None, ReadOnlySpan<byte> key = default, bool fingerprint = false)
	{
		EnsureWritable();
		if ((integrity & ~StunIntegrity.Both) is not 0)
		{
			throw new ArgumentOutOfRangeException(nameof(integrity));
		}
		if (key.IsEmpty != (integrity is StunIntegrity.None))
		{
			throw new ArgumentException("Specify both an integrity algorithm and a nonempty key, or neither.", nameof(key));
		}

		int length = EncodedLength(integrity, fingerprint);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(length, StunMessage.HeaderLength + StunWire.MaxBodyLength, nameof(integrity));
		byte[] bytes = new byte[length];
		_buffer.CopyTo(bytes);
		BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)(length - StunMessage.HeaderLength));

		int offset = _buffer.Count;
		int sha1Offset = 0;
		int sha256Offset = 0;
		if ((integrity & StunIntegrity.Sha1) is not 0)
		{
			sha1Offset = offset;
			offset += WriteIntegrity(bytes, offset, AttributeType.MessageIntegrity, key, HashAlgorithmName.SHA1, HMACSHA1.HashSizeInBytes);
		}
		if ((integrity & StunIntegrity.Sha256) is not 0)
		{
			sha256Offset = offset;
			offset += WriteIntegrity(bytes, offset, AttributeType.MessageIntegritySha256, key, HashAlgorithmName.SHA256, HMACSHA256.HashSizeInBytes);
		}
		if (fingerprint)
		{
			StunWire.WriteAttributeHeader(bytes.AsSpan(offset), AttributeType.Fingerprint, sizeof(uint));
			BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(offset + 4), StunWire.Fingerprint(bytes.AsSpan(0, offset)));
		}

		_built = true;
		return new StunMessage(bytes, sha1Offset, sha256Offset, fingerprint);
	}

	private int EncodedLength(StunIntegrity integrity, bool fingerprint)
	{
		return _buffer.Count + ((integrity & StunIntegrity.Sha1) is not 0 ? StunWire.AttributeLength(HMACSHA1.HashSizeInBytes) : 0)
			+ ((integrity & StunIntegrity.Sha256) is not 0 ? StunWire.AttributeLength(HMACSHA256.HashSizeInBytes) : 0)
			+ (fingerprint ? StunWire.AttributeLength(sizeof(uint)) : 0);
	}

	private static int WriteIntegrity(Span<byte> bytes, int offset, AttributeType type, ReadOnlySpan<byte> key, HashAlgorithmName algorithm, int length)
	{
		StunWire.WriteAttributeHeader(bytes.Slice(offset), type, length);
		StunWire.ComputeIntegrity(bytes, offset, length, key, algorithm, bytes.Slice(offset + 4, length));
		return StunWire.AttributeLength(length);
	}

	private Span<byte> Append(AttributeType type, int length)
	{
		EnsureWritable();
		if (type is AttributeType.MessageIntegrity or AttributeType.MessageIntegritySha256 or AttributeType.Fingerprint)
		{
			throw new ArgumentException("Integrity and fingerprint attributes are generated by Build.", nameof(type));
		}

		ArgumentOutOfRangeException.ThrowIfNegative(length);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(length, StunWire.MaxBodyLength - 4);
		int offset = _buffer.Count;
		int end = offset + StunWire.AttributeLength(length);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(end, StunMessage.HeaderLength + StunWire.MaxBodyLength, nameof(length));
		CollectionsMarshal.SetCount(_buffer, end);
		Span<byte> attribute = CollectionsMarshal.AsSpan(_buffer).Slice(offset);
		attribute.Clear();
		StunWire.WriteAttributeHeader(attribute, type, length);
		return attribute.Slice(4, length);
	}

	private void EnsureWritable()
	{
		if (_built)
		{
			throw new InvalidOperationException("The message has already been built.");
		}
	}
}
