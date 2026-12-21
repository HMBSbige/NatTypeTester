using STUN.Enums;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace STUN.Messages;

internal static class StunWire
{
	internal const uint MagicCookie = 0x2112A442;
	internal const int MaxBodyLength = ushort.MaxValue & ~3;
	internal static readonly UTF8Encoding Utf8 = new(false, true);

	internal static void CheckTextLength(string text, string parameter)
	{
		int count = 0;
		foreach (Rune _ in text.EnumerateRunes())
		{
			ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(++count, 128, parameter);
		}
	}

	internal static StunChange? ReadChangeRequest(ReadOnlySpan<byte> value)
	{
		if (value.Length is not sizeof(uint))
		{
			return null;
		}

		StunChange flags = (StunChange)BinaryPrimitives.ReadInt32BigEndian(value);
		return (flags & ~(StunChange.Ip | StunChange.Port)) is 0 ? flags : null;
	}

	internal static void XorAddress(Span<byte> value, ReadOnlySpan<byte> header)
	{
		// The port uses the first two cookie bytes; the address starts at the cookie again.
		value[2] ^= header[4];
		value[3] ^= header[5];
		for (int i = 4; i < value.Length; ++i)
		{
			value[i] ^= header[i];
		}
	}

	internal static int AttributeLength(int valueLength)
	{
		return 4 + ((valueLength + 3) & ~3);
	}

	internal static bool IsAddress(AttributeType type)
	{
		return type is AttributeType.MappedAddress or AttributeType.XorMappedAddress or AttributeType.ResponseAddress
			or AttributeType.SourceAddress or AttributeType.ChangedAddress or AttributeType.ReflectedFrom
			or AttributeType.AlternateServer or AttributeType.ResponseOrigin or AttributeType.OtherAddress;
	}

	internal static AttributeType ReadAttributeHeader(ReadOnlySpan<byte> source, out int length)
	{
		length = BinaryPrimitives.ReadUInt16BigEndian(source.Slice(2));
		return (AttributeType)BinaryPrimitives.ReadUInt16BigEndian(source);
	}

	internal static void WriteAttributeHeader(Span<byte> destination, AttributeType type, int length)
	{
		BinaryPrimitives.WriteUInt16BigEndian(destination, (ushort)type);
		BinaryPrimitives.WriteUInt16BigEndian(destination.Slice(2), (ushort)length);
	}

	internal static void ComputeIntegrity(ReadOnlySpan<byte> message, int offset, int length, ReadOnlySpan<byte> key, HashAlgorithmName algorithm, Span<byte> destination)
	{
		Span<byte> header = stackalloc byte[StunMessage.HeaderLength];
		message.Slice(0, header.Length).CopyTo(header);
		// RFC 8489 §14.5–14.6: only the header length changes; preserve received padding verbatim.
		BinaryPrimitives.WriteUInt16BigEndian(header.Slice(2), (ushort)(offset + 4 + length - header.Length));
		using IncrementalHash hmac = IncrementalHash.CreateHMAC(algorithm, key);
		hmac.AppendData(header);
		hmac.AppendData(message.Slice(header.Length, offset - header.Length));
		hmac.GetHashAndReset(destination);
	}

	internal static uint Fingerprint(ReadOnlySpan<byte> message)
	{
		// IEEE CRC-32, not the CRC32C polynomial used by the CPU CRC32 instruction.
		uint crc = uint.MaxValue;
		foreach (byte value in message)
		{
			crc ^= value;
			for (int bit = 0; bit < 8; ++bit)
			{
				crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1)));
			}
		}
		return ~crc ^ 0x5354554E;
	}
}
