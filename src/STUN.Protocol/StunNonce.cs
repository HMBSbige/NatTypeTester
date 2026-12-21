using STUN.Enums;
using STUN.Messages;
using System.Buffers;
using System.Buffers.Binary;
using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;

namespace STUN;

[Flags]
internal enum StunSecurityFeatures
{
	None = 0,
	PasswordAlgorithms = 1,
	UsernameAnonymity = 2
}

internal sealed class StunNonce(TimeProvider timeProvider)
{
	private static ReadOnlySpan<byte> Cookie => "obMatJos2"u8;

	// RFC 8489 erratum 6290: feature bits 0 and 1 are the two least significant bits.
	private static ReadOnlySpan<byte> Prefix => "obMatJos2AAAD"u8;

	private readonly byte[] _secret = RandomNumberGenerator.GetBytes(32);

	public static bool TryReadFeatures(ReadOnlySpan<byte> nonce, out StunSecurityFeatures features)
	{
		features = StunSecurityFeatures.None;
		if (!nonce.StartsWith(Cookie))
		{
			return true;
		}

		Span<byte> bits = stackalloc byte[3];
		if (nonce.Length < Cookie.Length + 4 || Base64.DecodeFromUtf8(nonce.Slice(Cookie.Length, 4), bits, out _, out int written) is not OperationStatus.Done || written != bits.Length)
		{
			return false;
		}

		features = (StunSecurityFeatures)bits[2];
		return true;
	}

	public void AddTo(StunMessageBuilder builder, IPEndPoint remote)
	{
		Span<byte> token = stackalloc byte[sizeof(long) + HMACSHA256.HashSizeInBytes];
		BinaryPrimitives.WriteInt64BigEndian(token, timeProvider.GetUtcNow().ToUnixTimeSeconds());
		Sign(remote, token.Slice(0, sizeof(long)), token.Slice(sizeof(long)));
		Span<byte> nonce = stackalloc byte[Prefix.Length + Base64.GetMaxEncodedToUtf8Length(token.Length)];
		Prefix.CopyTo(nonce);
		Base64.EncodeToUtf8(token, nonce.Slice(Prefix.Length), out _, out _);
		builder.Add(AttributeType.Nonce, nonce);
	}

	public bool IsValid(IPEndPoint remote, ReadOnlySpan<byte> nonce)
	{
		Span<byte> token = stackalloc byte[sizeof(long) + HMACSHA256.HashSizeInBytes];
		if (!nonce.StartsWith(Prefix) || Base64.DecodeFromUtf8(nonce.Slice(Prefix.Length), token, out _, out int written) is not OperationStatus.Done || written != token.Length)
		{
			return false;
		}

		Span<byte> tag = stackalloc byte[HMACSHA256.HashSizeInBytes];
		Sign(remote, token.Slice(0, sizeof(long)), tag);
		long age = timeProvider.GetUtcNow().ToUnixTimeSeconds() - BinaryPrimitives.ReadInt64BigEndian(token);
		return age is >= 0 and < 600 && CryptographicOperations.FixedTimeEquals(tag, token.Slice(sizeof(long)));
	}

	private void Sign(IPEndPoint remote, ReadOnlySpan<byte> timestamp, Span<byte> tag)
	{
		Span<byte> input = stackalloc byte[sizeof(long) + sizeof(ushort) + 16];
		timestamp.CopyTo(input);
		BinaryPrimitives.WriteUInt16BigEndian(input.Slice(sizeof(long)), (ushort)remote.Port);
		remote.Address.TryWriteBytes(input.Slice(sizeof(long) + sizeof(ushort)), out int length);
		HMACSHA256.HashData(_secret, input.Slice(0, sizeof(long) + sizeof(ushort) + length), tag);
	}
}
