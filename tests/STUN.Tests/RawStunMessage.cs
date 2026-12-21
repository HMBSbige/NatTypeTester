using System.Buffers.Binary;

namespace STUN.Tests;

internal static class RawStunMessage
{
	internal const string TransactionId = "B7E7A701BC34D686FA87DFAE";

	public static ReadOnlyMemory<byte> NotStun { get; } = Enumerable.Repeat(byte.MaxValue, StunMessage.HeaderLength).ToArray();

	internal static StunMessage Parse(ReadOnlySpan<byte> bytes)
	{
		return StunMessage.TryParse(bytes, out StunMessage? message) ? message : throw new InvalidOperationException("Invalid test message.");
	}

	internal static byte[] Build(params ReadOnlySpan<(AttributeType Type, string Value)> attributes)
	{
		List<byte> body = [];
		foreach ((AttributeType type, string value) in attributes)
		{
			byte[] bytes = Convert.FromHexString(value);
			body.AddRange([(byte)((ushort)type >> 8), (byte)type, (byte)(bytes.Length >> 8), (byte)bytes.Length]);
			body.AddRange(bytes);
			body.AddRange(new byte[(4 - bytes.Length % 4) % 4]);
		}
		byte[] result = [0x01, 0x01, 0, 0, 0x21, 0x12, 0xA4, 0x42, .. Convert.FromHexString(TransactionId), .. body];
		BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(2), (ushort)body.Count);
		return result;
	}
}
