using STUN.Enums;
using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Security.Cryptography;

namespace STUN.Messages;

/// <summary>A STUN Binding message that owns its complete wire representation.</summary>
/// <remarks>
/// Parsing validates the frame structure and any FINGERPRINT, but not the message authentication codes.
/// Use <see cref="VerifyIntegrity(ReadOnlySpan{byte}, StunIntegrity)"/> to check them with a key.
/// </remarks>
public sealed class StunMessage
{
	/// <summary>The fixed header size in bytes for both classic and modern STUN.</summary>
	public const int HeaderLength = 20;

	private readonly byte[] _bytes;
	private readonly int _sha1Offset;
	private readonly int _sha256Offset;

	internal StunMessage(byte[] bytes, int sha1Offset, int sha256Offset, bool hasFingerprint)
	{
		_bytes = bytes;
		_sha1Offset = sha1Offset;
		_sha256Offset = sha256Offset;
		HasFingerprint = hasFingerprint;
	}

	/// <summary>Gets the Binding message type from the header.</summary>
	public StunMessageType Type => (StunMessageType)BinaryPrimitives.ReadUInt16BigEndian(_bytes);

	/// <summary>Gets whether the header lacks the STUN magic cookie.</summary>
	public bool IsClassic => BinaryPrimitives.ReadUInt32BigEndian(_bytes.AsSpan(4)) is not StunWire.MagicCookie;

	/// <summary>Gets the 12-byte modern or 16-byte classic transaction ID in wire order.</summary>
	public ReadOnlySpan<byte> TransactionId => IsClassic ? _bytes.AsSpan(4, 16) : _bytes.AsSpan(8, 12);

	/// <summary>Gets the complete frame, including padding and attributes hidden from <see cref="Attributes"/>.</summary>
	public ReadOnlyMemory<byte> Bytes => _bytes;

	/// <summary>Gets whether the message ends with a valid FINGERPRINT attribute.</summary>
	public bool HasFingerprint { get; }

	/// <summary>Gets the integrity algorithms present in the message, regardless of verification.</summary>
	public StunIntegrity Integrity => (_sha1Offset is not 0 ? StunIntegrity.Sha1 : StunIntegrity.None) | (_sha256Offset is not 0 ? StunIntegrity.Sha256 : StunIntegrity.None);

	internal StunIntegrity PreferredIntegrity => _sha256Offset is not 0 ? StunIntegrity.Sha256 : Integrity;

	/// <summary>Gets the attributes in wire order, including duplicates and unknown types.</summary>
	/// <remarks>After the first integrity attribute, only MESSAGE-INTEGRITY-SHA256 and FINGERPRINT remain visible to enumeration and lookup.</remarks>
	public StunAttributes Attributes => new(_bytes.AsSpan(HeaderLength));

	/// <summary>Gets the code from the first visible ERROR-CODE attribute, or <see langword="null"/> if absent or invalid.</summary>
	public int? ErrorCode
	{
		get
		{
			if (!TryGetAttribute(AttributeType.ErrorCode, out ReadOnlySpan<byte> value) || value.Length < 4)
			{
				return null;
			}
			int category = value[2] & 7;
			return category is >= 3 and <= 6 && value[3] <= 99 ? category * 100 + value[3] : null;
		}
	}

	/// <summary>Gets the flags from the first visible CHANGE-REQUEST attribute, or <see langword="null"/> if absent or invalid.</summary>
	public StunChange? ChangeRequest => TryGetAttribute(AttributeType.ChangeRequest, out ReadOnlySpan<byte> value) ? StunWire.ReadChangeRequest(value) : null;

	/// <summary>Finds the first matching attribute in <see cref="Attributes"/>.</summary>
	/// <param name="type">The attribute type code to find.</param>
	/// <param name="value">The raw value without its header or padding, or an empty span if not found.</param>
	/// <returns><see langword="true"/> if the attribute is present, even if its value is empty.</returns>
	public bool TryGetAttribute(AttributeType type, out ReadOnlySpan<byte> value)
	{
		foreach (StunAttribute attribute in Attributes)
		{
			if (attribute.Type == type)
			{
				value = attribute.Value;
				return true;
			}
		}
		value = default;
		return false;
	}

	/// <summary>Decodes the first visible address of the requested type without falling back to other attributes.</summary>
	/// <param name="type">The address attribute type to find.</param>
	/// <returns>The IPv4 or IPv6 endpoint, or <see langword="null"/> for an absent, malformed or unsupported address, including XOR-MAPPED-ADDRESS in classic STUN.</returns>
	public IPEndPoint? GetAddress(AttributeType type)
	{
		if (!StunWire.IsAddress(type) || !TryGetAttribute(type, out ReadOnlySpan<byte> value) || value.Length < 4)
		{
			return null;
		}
		int length = value[1] switch { 1 => 4, 2 => 16, _ => 0 };
		if (length is 0 || value.Length != length + 4)
		{
			return null;
		}
		if (type is not AttributeType.XorMappedAddress)
		{
			return ReadAddress(value);
		}
		if (IsClassic)
		{
			return null;
		}

		Span<byte> decoded = stackalloc byte[value.Length];
		value.CopyTo(decoded);
		StunWire.XorAddress(decoded, _bytes);
		return ReadAddress(decoded);

		static IPEndPoint ReadAddress(ReadOnlySpan<byte> address)
		{
			return new IPEndPoint(new IPAddress(address.Slice(4)), BinaryPrimitives.ReadUInt16BigEndian(address.Slice(2)));
		}
	}

	/// <summary>Verifies the requested integrity attributes and any MESSAGE-INTEGRITY-SHA256 attribute present.</summary>
	/// <param name="key">The nonempty HMAC key.</param>
	/// <param name="integrity">The required algorithms: SHA-1, SHA-256 or both.</param>
	/// <returns><see langword="true"/> only if the inputs are valid, all required attributes are present and every checked HMAC matches.</returns>
	public bool VerifyIntegrity(ReadOnlySpan<byte> key, StunIntegrity integrity)
	{
		if (key.IsEmpty || integrity is StunIntegrity.None || (integrity & ~StunIntegrity.Both) is not 0 || (Integrity & integrity) != integrity)
		{
			return false;
		}
		bool valid = true;
		if ((integrity & StunIntegrity.Sha1) is not 0)
		{
			valid &= VerifyIntegrity(key, _sha1Offset, HashAlgorithmName.SHA1);
		}
		if (_sha256Offset is not 0)
		{
			valid &= VerifyIntegrity(key, _sha256Offset, HashAlgorithmName.SHA256);
		}
		return valid;
	}

	private bool VerifyIntegrity(ReadOnlySpan<byte> key, int offset, HashAlgorithmName algorithm)
	{
		int length = BinaryPrimitives.ReadUInt16BigEndian(_bytes.AsSpan(offset + 2));
		Span<byte> hash = stackalloc byte[32];
		StunWire.ComputeIntegrity(_bytes, offset, length, key, algorithm, hash);
		return CryptographicOperations.FixedTimeEquals(hash.Slice(0, length), _bytes.AsSpan(offset + 4, length));
	}

	/// <summary>Parses exactly one complete STUN frame, checking the fingerprint if present.</summary>
	/// <param name="data">The frame bytes, including the header.</param>
	/// <param name="message">A message with its own copy of the bytes on success; otherwise, <see langword="null"/>.</param>
	/// <returns><see langword="false"/> for incomplete or invalid frames or trailing data; otherwise, <see langword="true"/>.</returns>
	public static bool TryParse(ReadOnlySpan<byte> data, [NotNullWhen(true)] out StunMessage? message)
	{
		message = null;
		if (data.Length < HeaderLength || !TryReadLength(data, out int length) || data.Length != length
			|| !ValidateAttributes(data, out int sha1Offset, out int sha256Offset, out bool hasFingerprint))
		{
			return false;
		}
		message = new StunMessage(data.ToArray(), sha1Offset, sha256Offset, hasFingerprint);
		return true;
	}

	/// <summary>Decodes the first STUN frame in a stream, checking the fingerprint if present.</summary>
	/// <param name="buffer">The unread bytes. A complete frame is consumed even if its body is invalid. An invalid header discards the entire buffer.</param>
	/// <param name="message">A message with its own copy of the frame on success; otherwise, <see langword="null"/>.</param>
	/// <returns>
	/// <see cref="OperationStatus.Done"/> on success, <see cref="OperationStatus.NeedMoreData"/> without consuming an incomplete frame,
	/// or <see cref="OperationStatus.InvalidData"/> for an invalid header or body.
	/// </returns>
	public static OperationStatus Decode(ref ReadOnlySequence<byte> buffer, out StunMessage? message)
	{
		message = null;
		if (buffer.Length < HeaderLength)
		{
			return OperationStatus.NeedMoreData;
		}
		Span<byte> header = stackalloc byte[HeaderLength];
		buffer.Slice(0, HeaderLength).CopyTo(header);
		if (!TryReadLength(header, out int length))
		{
			buffer = buffer.Slice(buffer.End);
			return OperationStatus.InvalidData;
		}
		if (buffer.Length < length)
		{
			return OperationStatus.NeedMoreData;
		}
		byte[] bytes = buffer.Slice(0, length).ToArray();
		buffer = buffer.Slice(length);
		if (!ValidateAttributes(bytes, out int sha1Offset, out int sha256Offset, out bool hasFingerprint))
		{
			return OperationStatus.InvalidData;
		}
		message = new StunMessage(bytes, sha1Offset, sha256Offset, hasFingerprint);
		return OperationStatus.Done;
	}

	private static bool TryReadLength(ReadOnlySpan<byte> header, out int length)
	{
		StunMessageType type = (StunMessageType)BinaryPrimitives.ReadUInt16BigEndian(header);
		int bodyLength = BinaryPrimitives.ReadUInt16BigEndian(header.Slice(2));
		length = HeaderLength + bodyLength;
		return Enum.IsDefined(type) && (bodyLength & 3) is 0;
	}

	private static bool ValidateAttributes(ReadOnlySpan<byte> data, out int sha1Offset, out int sha256Offset, out bool hasFingerprint)
	{
		sha1Offset = 0;
		sha256Offset = 0;
		hasFingerprint = false;
		for (int offset = HeaderLength; offset < data.Length;)
		{
			ReadOnlySpan<byte> remaining = data.Slice(offset);
			if (remaining.Length < 4)
			{
				return false;
			}
			AttributeType type = StunWire.ReadAttributeHeader(remaining, out int length);
			int totalLength = StunWire.AttributeLength(length);
			if (totalLength > remaining.Length)
			{
				return false;
			}
			switch (type)
			{
				case AttributeType.MessageIntegrity:
					if (length is not HMACSHA1.HashSizeInBytes || sha1Offset is not 0 || sha256Offset is not 0)
					{
						return false;
					}
					sha1Offset = offset;
					break;
				case AttributeType.MessageIntegritySha256:
					// Binding does not define a truncated HMAC (RFC 8489 §14.6).
					if (length is not HMACSHA256.HashSizeInBytes || sha256Offset is not 0)
					{
						return false;
					}
					sha256Offset = offset;
					break;
				case AttributeType.Fingerprint:
					if (length is not 4 || remaining.Length is not 8 || BinaryPrimitives.ReadUInt32BigEndian(remaining.Slice(4)) != StunWire.Fingerprint(data.Slice(0, offset)))
					{
						return false;
					}
					hasFingerprint = true;
					break;
			}
			offset += totalLength;
		}
		return true;
	}
}
