using System.Buffers.Binary;

namespace STUN.Tests;

public sealed class StunIntegrityTest
{
	// RFC 5769 §2.1–2.3 includes nonzero padding covered by both HMAC and CRC.
	private const string Request = "000100582112A442B7E7A701BC34D686FA87DFAE802200105354554E207465737420636C69656E74002400046E0001FF80290008932FF9B151263B36000600096576746A3A68367659202020000800149AEAA70CBFD8CB56781EF2B5B2D3F249C1B571A280280004E57A3BCF";
	private const string IPv4Response = "0101003C2112A442B7E7A701BC34D686FA87DFAE8022000B7465737420766563746F7220002000080001A147E112A643000800142B91F599FD9E90C38C7489F92AF9BA53F06BE7D780280004C07D4C96";
	private const string IPv6Response = "010100482112A442B7E7A701BC34D686FA87DFAE8022000B7465737420766563746F7220002000140002A1470113A9FAA5D3F179BC25F4B5BED2B9D900080014A382954E4BE67BF11784C97C8292C275BFE3ED4180280004C8FB0B4C";
	private const string LongTermRequest = "000100602112A44278AD3433C6AD72C029DA412E00060012E3839EE38388E383AAE38383E382AFE382B900000015001C662F2F3439396B39353464364F4C33346F4C394653547679363473410014000B6578616D706C652E6F72670000080014F67024656DD64A3E02B8E0712E85C9A28CA89666";
	private static ReadOnlySpan<byte> Key => "VOkJxbRl1RmTxUk/WvJxBt"u8;

	[Test]
	public async Task DualIntegrityAndFingerprintEncodingMatchesIndependentFixture()
	{
		// Independently calculated using Python hmac/hashlib and zlib.crc32.
		const string expected = "000100442112A442B7E7A701BC34D686FA87DFAE00080014620D571A154F19BF1957F17E47A59BAC6EFAE3A6001C0020F1A6EED55EEB5B2A219F8BDE1EFED508C9EE04E147B42949B0CFF08BC8AFDC8680280004A2E49138";
		StunMessage message = new StunMessageBuilder(transactionId: Convert.FromHexString(RawStunMessage.TransactionId)).Build(StunIntegrity.Both, Key, fingerprint: true);
		await Assert.That(Convert.ToHexString(message.Bytes.Span)).IsEqualTo(expected);
		await Assert.That(RawStunMessage.Parse(Convert.FromHexString(expected)).VerifyIntegrity(Key, StunIntegrity.Both)).IsTrue();
	}

	[Test]
	[Arguments(Request, null)]
	[Arguments(IPv4Response, "192.0.2.1:32853")]
	[Arguments(IPv6Response, "[2001:db8:1234:5678:11:2233:4455:6677]:32853")]
	public async Task Rfc5769VectorsVerifyIndependently(string hex, string? address)
	{
		byte[] bytes = Convert.FromHexString(hex);
		StunMessage message = RawStunMessage.Parse(bytes);
		await Assert.That(message.HasFingerprint).IsTrue();
		await Assert.That(message.Integrity).IsEqualTo(StunIntegrity.Sha1);
		await Assert.That(message.VerifyIntegrity(Key, StunIntegrity.Sha1)).IsTrue();
		await Assert.That(message.VerifyIntegrity("wrong"u8, StunIntegrity.Sha1)).IsFalse();
		await Assert.That(message.VerifyIntegrity(Key, StunIntegrity.Both)).IsFalse();
		await Assert.That(message.GetAddress(AttributeType.XorMappedAddress)).IsEqualTo(address is null ? null : IPEndPoint.Parse(address));
		await Assert.That(message.Bytes.Span.SequenceEqual(bytes)).IsTrue();
		bytes[24] ^= 1;
		await Assert.That(StunMessage.TryParse(bytes, out _)).IsFalse();
	}

	[Test]
	public async Task BuilderMatchesRfc5769LongTermRequestByteForByte()
	{
		byte[] key = Convert.FromHexString("E8CA7AD59D5EB0518E312911D2DAB2A9");
		StunMessageBuilder builder = new(transactionId: Convert.FromHexString("78AD3433C6AD72C029DA412E"));
		builder.AddText(AttributeType.Username, "マトリックス");
		builder.AddText(AttributeType.Nonce, "f//499k954d6OL34oL9FSTvy64sA");
		builder.AddText(AttributeType.Realm, "example.org");
		StunMessage message = builder.Build(StunIntegrity.Sha1, key);
		await Assert.That(Convert.ToHexString(message.Bytes.Span)).IsEqualTo(LongTermRequest);
		await Assert.That(RawStunMessage.Parse(Convert.FromHexString(LongTermRequest)).VerifyIntegrity(key, StunIntegrity.Sha1)).IsTrue();
	}

	[Test]
	public async Task Rfc8489AppendixBWithVerifiedErratum6268()
	{
		const string request = "000100902112A44278AD3433C6AD72C029DA412E001E00204A3CF38FEF6992BDA952C6780417DA0F24819415569E60B205C46E41407F1704001500296F624D61744A6F733241414143662F2F3439396B39353464364F4C33346F4C394653547679363473410000000014000B6578616D706C652E6F726700001D000400020000001C0020B5C7BF005B6C52A21C51C5E892F81924136296CB927C43149309278CC6518E65";
		byte[] key = Convert.FromHexString("DD295A613B9058C3C23D6DC7165BDA072304D989C9D0AF3A8C7E184B4F9BB4A1");
		StunMessage message = RawStunMessage.Parse(Convert.FromHexString(request));
		await Assert.That(message.VerifyIntegrity(key, StunIntegrity.Sha256)).IsTrue();
	}

	[Test]
	public async Task TamperedSha256CannotFallBackToValidSha1()
	{
		byte[] bytes = new StunMessageBuilder().Build(StunIntegrity.Both, Key).Bytes.ToArray();
		bytes[^1] ^= 1;
		StunMessage message = RawStunMessage.Parse(bytes);
		await Assert.That(message.VerifyIntegrity(Key, StunIntegrity.Sha1)).IsFalse();
		await Assert.That(message.VerifyIntegrity(Key, StunIntegrity.Sha256)).IsFalse();
		await Assert.That(message.VerifyIntegrity(Key, StunIntegrity.Both)).IsFalse();
		await Assert.That(message.VerifyIntegrity(Key, StunIntegrity.None)).IsFalse();
	}

	[Test]
	public async Task PaddingTamperingFailsIntegrityWithoutFingerprint()
	{
		byte[] bytes = Convert.FromHexString(Request).AsSpan(0, 100).ToArray();
		BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), 80);
		await Assert.That(RawStunMessage.Parse(bytes).VerifyIntegrity(Key, StunIntegrity.Sha1)).IsTrue();
		bytes[75] = 0;
		await Assert.That(RawStunMessage.Parse(bytes).VerifyIntegrity(Key, StunIntegrity.Sha1)).IsFalse();
	}

	[Test]
	[Arguments(StunIntegrity.Sha1, AttributeType.MessageIntegrity)]
	[Arguments(StunIntegrity.Sha256, AttributeType.MessageIntegritySha256)]
	public async Task AppendedUnprotectedAttributesRemainInvisible(StunIntegrity integrity, AttributeType expected)
	{
		byte[] signed = new StunMessageBuilder().Build(integrity, Key).Bytes.ToArray();
		byte[] suffix = RawStunMessage.Build((AttributeType.MappedAddress, "00010D96C0000201"),
			(AttributeType.ChangeRequest, "00000006"), (AttributeType.ErrorCode, "00000401"), ((AttributeType)0x4321, "AB"));
		byte[] bytes = [.. signed, .. suffix.AsSpan(20)];
		BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)(bytes.Length - 20));
		StunMessage message = RawStunMessage.Parse(bytes);
		List<AttributeType> visible = [];
		foreach (StunAttribute attribute in message.Attributes)
		{
			visible.Add(attribute.Type);
		}
		await Assert.That(message.VerifyIntegrity(Key, integrity)).IsTrue();
		await Assert.That(message.TryGetAttribute((AttributeType)0x4321, out _)).IsFalse();
		await Assert.That(message.GetAddress(AttributeType.MappedAddress)).IsNull();
		await Assert.That(message.ErrorCode).IsNull();
		await Assert.That(message.ChangeRequest).IsNull();
		await Assert.That(visible).HasSingleItem().Item.IsEqualTo(expected);
	}

	[Test]
	public async Task InsertionBeforeSha256InvalidatesItAndNeverExposesInsertedAttributes()
	{
		byte[] signed = new StunMessageBuilder().Build(StunIntegrity.Both, Key).Bytes.ToArray();
		byte[] bytes = [.. signed.AsSpan(0, 44), 0x80, 0x22, 0, 0, .. signed.AsSpan(44)];
		BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)(bytes.Length - 20));
		StunMessage message = RawStunMessage.Parse(bytes);
		await Assert.That(message.VerifyIntegrity(Key, StunIntegrity.Sha1)).IsFalse();
		await Assert.That(message.TryGetAttribute(AttributeType.Software, out _)).IsFalse();
	}

	[Test]
	public void SigningRequiresBothAnAlgorithmAndAKey()
	{
		Assert.Throws<ArgumentException>(() => new StunMessageBuilder().Build(StunIntegrity.Sha256));
		Assert.Throws<ArgumentException>(() => new StunMessageBuilder().Build(key: Key));
	}

	[Test]
	[Arguments(AttributeType.MessageIntegrity)]
	[Arguments(AttributeType.MessageIntegritySha256)]
	[Arguments(AttributeType.Fingerprint)]
	public void BuilderReservesAuthenticationAttributeOrdering(AttributeType type)
	{
		StunMessageBuilder builder = new();
		Assert.Throws<ArgumentException>(() => builder.Add(type, []));
	}

	[Test]
	[Arguments(AttributeType.MessageIntegrity, 16)]
	[Arguments(AttributeType.MessageIntegrity, 24)]
	[Arguments(AttributeType.MessageIntegritySha256, 16)]
	[Arguments(AttributeType.MessageIntegritySha256, 36)]
	[Arguments(AttributeType.Fingerprint, 0)]
	[Arguments(AttributeType.Fingerprint, 8)]
	public async Task InvalidAuthenticationLengthsAreRejected(AttributeType type, int length)
	{
		byte[] bytes = RawStunMessage.Build((type, new string('0', length * 2)));
		await Assert.That(StunMessage.TryParse(bytes, out _)).IsFalse();
	}

	[Test]
	public async Task DuplicateReorderedOrNonfinalAuthenticationIsRejected()
	{
		string sha1 = new('0', 40);
		string sha256 = new('0', 64);
		await Assert.That(StunMessage.TryParse(RawStunMessage.Build((AttributeType.MessageIntegrity, sha1), (AttributeType.MessageIntegrity, sha1)), out _)).IsFalse();
		await Assert.That(StunMessage.TryParse(RawStunMessage.Build((AttributeType.MessageIntegritySha256, sha256), (AttributeType.MessageIntegritySha256, sha256)), out _)).IsFalse();
		await Assert.That(StunMessage.TryParse(RawStunMessage.Build((AttributeType.MessageIntegritySha256, sha256), (AttributeType.MessageIntegrity, sha1)), out _)).IsFalse();
		await Assert.That(StunMessage.TryParse(RawStunMessage.Build((AttributeType.Fingerprint, "00000000"), (AttributeType.Software, "")), out _)).IsFalse();
	}
}
