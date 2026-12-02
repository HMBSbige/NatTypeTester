using STUN.Messages.StunAttributeValues;
using System.Buffers.Binary;
using System.Text;

namespace STUN.Tests;

public sealed class StunAttributeTest
{
	[Test]
	public async Task TryGetRealLengthRejectsUnpaddedAttributeAsync()
	{
		// SOFTWARE "hello": the 5-byte value lacks its 3 bytes of padding (RFC 5389 §15)
		byte[] buffer = Convert.FromHexString(@"80220005" + RawStunMessage.Hello);

		await Assert.That(StunAttribute.TryGetRealLength(buffer, out _)).IsFalse();
	}

	/// <summary>
	/// RFC 5780 §7.2: the "change IP" flag is bit A (0x4) and the "change port" flag is bit B (0x2) of the last byte.
	/// </summary>
	[Test]
	[Arguments(true, false, "00000004")]
	[Arguments(false, true, "00000002")]
	[Arguments(true, true, "00000006")]
	public async Task ChangeRequestEncodesFlagsAsync(bool changeIp, bool changePort, string value)
	{
		byte[] buffer = new byte[8];
		int length = StunAttribute.ChangeRequest(changeIp, changePort).WriteTo(buffer);

		// TYPE 0x0003, LENGTH 4, VALUE
		await Assert.That(Convert.ToHexString(buffer, 0, length)).IsEqualTo(@"00030004" + value);
	}

	/// <summary>
	/// RFC 8489 §14.8: the reason phrase is at most 509 bytes when encoded; it must be cut between characters, never inside one.
	/// RFC 8489 §14: padding bytes are zero.
	/// </summary>
	[Test]
	[Arguments(200, 0, 169)] // 3-byte characters: 169 × 3 = 507 bytes, and one more would be 510
	[Arguments(1, 508, 508)] // 508 ASCII bytes and a 3-byte character that would end at byte 511
	public async Task ErrorCodeTruncatesReasonPhraseAtCharacterBoundaryAsync(int threeByteChars, int asciiPrefix, int expectedChars)
	{
		string reasonPhrase = new string('a', asciiPrefix) + new string('啊', threeByteChars);
		string expected = reasonPhrase.Substring(0, expectedChars);
		int expectedLength = 4 + Encoding.UTF8.GetByteCount(expected);

		StunAttribute attribute = new(AttributeType.ErrorCode, new ErrorCodeStunAttributeValue { ErrorCode = 500, ReasonPhrase = reasonPhrase });
		byte[] buffer = new byte[attribute.RealLength];
		buffer.AsSpan().Fill(0xFF);

		int written = attribute.WriteTo(buffer);

		using (Assert.Multiple())
		{
			await Assert.That(attribute.Length).IsEqualTo(expectedLength);
			await Assert.That(written).IsEqualTo(buffer.Length);
			await Assert.That((int)BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(2))).IsEqualTo(expectedLength);
			await Assert.That(Encoding.UTF8.GetString(buffer, 4 + 4, expectedLength - 4)).IsEqualTo(expected);
			await Assert.That(buffer.AsSpan(4 + expectedLength).ContainsAnyExcept((byte)0)).IsFalse();
		}
	}
}
