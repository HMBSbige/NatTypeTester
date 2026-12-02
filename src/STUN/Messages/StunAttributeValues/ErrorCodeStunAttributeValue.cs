using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Unicode;

namespace STUN.Messages.StunAttributeValues;

/// <summary>
/// https://datatracker.ietf.org/doc/html/rfc8489#section-14.8
/// </summary>
public sealed class ErrorCodeStunAttributeValue : IStunAttributeValue
{
	private const int HeaderLength = 4;

	// RFC 8489 §14.8：原因短语少于 128 个字符，编码时最多 509 字节，解码时最多 763 字节
	private const int MaxEncodedReasonPhraseLength = 509;
	private const int MaxDecodedReasonPhraseLength = 763;

	/// <summary>
	/// The error code (e.g. 420, 500).
	/// </summary>
	public ushort ErrorCode { get; init; }

	/// <summary>
	/// The reason phrase, truncated when written at a character boundary to at most 509 UTF-8 bytes.
	/// </summary>
	public string ReasonPhrase
	{
		get;
		init => field = value ?? throw new ArgumentNullException(nameof(value));
	} = string.Empty;

	/// <summary>
	/// The hundreds digit of the error code.
	/// </summary>
	public byte Class => (byte)(ErrorCode % 1000 / 100);

	/// <summary>
	/// The last two digits of the error code.
	/// </summary>
	public byte Number => (byte)(ErrorCode % 100);

	/// <inheritdoc />
	public int Length
	{
		get
		{
			Span<byte> reasonPhrase = stackalloc byte[MaxEncodedReasonPhraseLength];
			return HeaderLength + EncodeReasonPhrase(reasonPhrase);
		}
	}

	/// <inheritdoc />
	public int WriteTo(Span<byte> buffer)
	{
		int length = Length;
		ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, length, nameof(buffer));

		buffer[0] = buffer[1] = 0;
		buffer[2] = Class;
		buffer[3] = Number;
		EncodeReasonPhrase(buffer.Slice(HeaderLength, length - HeaderLength));

		return length;
	}

	internal static bool TryParse(ReadOnlySpan<byte> buffer, [NotNullWhen(true)] out ErrorCodeStunAttributeValue? value)
	{
		if (buffer.Length is < HeaderLength or > HeaderLength + MaxDecodedReasonPhraseLength)
		{
			value = null;
			return false;
		}

		int @class = buffer[2] & 0b111;
		int number = Math.Min(buffer[3], (byte)99);

		value = new ErrorCodeStunAttributeValue
		{
			ErrorCode = (ushort)(@class * 100 + number),
			ReasonPhrase = Encoding.UTF8.GetString(buffer.Slice(HeaderLength))
		};
		return true;
	}

	// 目标不够时 FromUtf16 只写出完整的字符，因此截断总落在字符边界上
	private int EncodeReasonPhrase(Span<byte> destination)
	{
		Utf8.FromUtf16(ReasonPhrase, destination.Slice(0, Math.Min(destination.Length, MaxEncodedReasonPhraseLength)), out _, out int bytesWritten);
		return bytesWritten;
	}
}
