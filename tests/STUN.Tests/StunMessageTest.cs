using System.Buffers;
using System.Buffers.Binary;

namespace STUN.Tests;

public sealed class StunMessageTest
{
	[Test]
	[Arguments("192.0.2.1:32853", "0001A147E112A643")]
	[Arguments("[2001:db8:1234:5678:11:2233:4455:6677]:32853", "0002A1470113A9FAA5D3F179BC25F4B5BED2B9D9")]
	public async Task AddressEncodingMatchesRfc5769(string endpoint, string encoded)
	{
		IPEndPoint expected = IPEndPoint.Parse(endpoint);
		StunMessageBuilder builder = new(StunMessageType.BindingResponse, Convert.FromHexString(RawStunMessage.TransactionId));
		builder.AddAddress(AttributeType.XorMappedAddress, expected);
		builder.AddAddress(AttributeType.ResponseOrigin, expected);
		StunMessage message = RawStunMessage.Parse(builder.Build().Bytes.Span);
		bool found = message.TryGetAttribute(AttributeType.XorMappedAddress, out ReadOnlySpan<byte> value);
		string actual = Convert.ToHexString(value);
		await Assert.That(found).IsTrue();
		await Assert.That(actual).IsEqualTo(encoded);
		await Assert.That(message.GetAddress(AttributeType.XorMappedAddress)).IsEqualTo(expected);
		await Assert.That(message.GetAddress(AttributeType.ResponseOrigin)).IsEqualTo(expected);
		await Assert.That(message.GetAddress(AttributeType.MappedAddress)).IsNull();
	}

	[Test]
	[Arguments("0003A147E112A643")]
	[Arguments("0001A1470113A9FAA5D3F179BC25F4B5BED2B9D9")]
	[Arguments("0002A147E112A643")]
	[Arguments("000100")]
	public async Task MalformedAddressDoesNotFallBackOrUseLaterDuplicate(string value)
	{
		StunMessage message = RawStunMessage.Parse(RawStunMessage.Build(
			(AttributeType.XorMappedAddress, value),
			(AttributeType.XorMappedAddress, "0001A147E112A643"),
			(AttributeType.MappedAddress, "00018055C0000201")));
		await Assert.That(message.GetAddress(AttributeType.XorMappedAddress)).IsNull();
		await Assert.That(message.GetAddress(AttributeType.MappedAddress)).IsEqualTo(IPEndPoint.Parse("192.0.2.1:32853"));
	}

	[Test]
	public async Task RawAttributesPreserveUnknownTypesAndIgnorePadding()
	{
		byte[] bytes = RawStunMessage.Build(((AttributeType)0x4321, "010203"), (AttributeType.Software, "6869"));
		bytes[27] = 0xFF;
		bytes[34] = 0xAA;
		bytes[35] = 0xBB;
		StunMessage message = RawStunMessage.Parse(bytes);
		List<string> values = [];
		foreach (StunAttribute attribute in message.Attributes)
		{
			values.Add($"{(ushort)attribute.Type:X4}:{Convert.ToHexString(attribute.Value)}");
		}
		await Assert.That(values).IsEquivalentTo(["4321:010203", "8022:6869"]);
		await Assert.That(message.Bytes.Span.SequenceEqual(bytes)).IsTrue();
		bytes.AsSpan().Clear();
		await Assert.That(message.Type).IsEqualTo(StunMessageType.BindingResponse);
		await Assert.That(Convert.ToHexString(message.TransactionId)).IsEqualTo(RawStunMessage.TransactionId);
	}

	[Test]
	public async Task BuilderEncodesTextErrorChangeAndPadding()
	{
		StunMessageBuilder builder = new(StunMessageType.BindingErrorResponse, Convert.FromHexString(RawStunMessage.TransactionId));
		builder.AddError(420, "Unknown");
		builder.AddChangeRequest(StunChange.Ip | StunChange.Port);
		builder.AddText(AttributeType.Software, "测试");
		builder.AddPadding(1);
		StunMessage message = builder.Build();
		await Assert.That(Convert.ToHexString(message.Bytes.Span)).IsEqualTo(
			"0111002C2112A442B7E7A701BC34D686FA87DFAE0009000B00000414556E6B6E6F776E00000300040000000680220006E6B58BE8AF9500000026000100000000");
		await Assert.That(message.ErrorCode).IsEqualTo(420);
		await Assert.That(message.ChangeRequest).IsEqualTo(StunChange.Ip | StunChange.Port);
		await Assert.That(() => builder.Build()).Throws<InvalidOperationException>();
		await Assert.That(() => builder.AddPadding(0)).Throws<InvalidOperationException>();
	}

	[Test]
	public async Task ErrorReasonLimitCountsUnicodeCharactersRatherThanUtf16OrUtf8Units()
	{
		StunMessageBuilder builder = new(StunMessageType.BindingErrorResponse);
		string reason = string.Concat(Enumerable.Repeat("😀", 127));
		builder.AddError(400, reason);
		StunMessage message = builder.Build();
		bool found = message.TryGetAttribute(AttributeType.ErrorCode, out ReadOnlySpan<byte> value);
		int length = value.Length;
		await Assert.That(found).IsTrue();
		await Assert.That(length).IsEqualTo(4 + 127 * 4);
		await Assert.That(() => new StunMessageBuilder().AddError(400, new string('a', 128))).Throws<ArgumentException>();
	}

	[Test]
	public async Task ClassicHeaderAndResponseRetainAllSixteenTransactionBytes()
	{
		StunMessage request = StunMessageBuilder.CreateClassicRequest().Build();
		StunMessageBuilder response = new(StunMessageType.BindingResponse, request.TransactionId);
		response.AddAddress(AttributeType.MappedAddress, new IPEndPoint(IPAddress.Loopback, 3478));
		StunMessage message = RawStunMessage.Parse(response.Build().Bytes.Span);
		await Assert.That(message.IsClassic).IsTrue();
		await Assert.That(message.TransactionId.Length).IsEqualTo(16);
		await Assert.That(message.TransactionId.SequenceEqual(request.TransactionId)).IsTrue();
		await Assert.That(message.GetAddress(AttributeType.MappedAddress)).IsEqualTo(new IPEndPoint(IPAddress.Loopback, 3478));
		await Assert.That(new StunMessageBuilder().Build().TransactionId.Length).IsEqualTo(12);
	}

	[Test]
	public async Task SegmentedDecoderConsumesOnlyCompleteFramesAndOwnsItsBytes()
	{
		byte[] first = RawStunMessage.Build((AttributeType.Software, "010203"));
		byte[] second = RawStunMessage.Build();
		byte[] both = [.. first, .. second];
		for (int split = 1; split < both.Length; ++split)
		{
			ReadOnlySequence<byte> buffer = Sequence(both.AsMemory(0, split), both.AsMemory(split));
			OperationStatus status = StunMessage.Decode(ref buffer, out StunMessage? message);
			await Assert.That(status).IsEqualTo(OperationStatus.Done);
			await Assert.That(message?.Bytes.Length).IsEqualTo(first.Length);
			await Assert.That(buffer.Length).IsEqualTo(second.Length);
			await Assert.That(StunMessage.Decode(ref buffer, out _)).IsEqualTo(OperationStatus.Done);
			await Assert.That(buffer.IsEmpty).IsTrue();
		}
		ReadOnlySequence<byte> single = new(first);
		StunMessage.Decode(ref single, out StunMessage? owned);
		first.AsSpan().Clear();
		await Assert.That(owned?.Type).IsEqualTo(StunMessageType.BindingResponse);
	}

	[Test]
	public async Task EveryIncompletePrefixIsRetainedButDatagramParsingRequiresExactlyOneFrame()
	{
		byte[] bytes = RawStunMessage.Build((AttributeType.Software, "010203"));
		for (int length = 0; length < bytes.Length; ++length)
		{
			ReadOnlySequence<byte> buffer = new(bytes.AsMemory(0, length));
			await Assert.That(StunMessage.Decode(ref buffer, out _)).IsEqualTo(OperationStatus.NeedMoreData);
			await Assert.That(buffer.Length).IsEqualTo(length);
			await Assert.That(StunMessage.TryParse(bytes.AsSpan(0, length), out _)).IsFalse();
		}
		await Assert.That(StunMessage.TryParse([.. bytes, 0], out _)).IsFalse();
		await Assert.That(StunMessage.TryParse([.. bytes, .. bytes], out _)).IsFalse();
	}

	[Test]
	[Arguments(0x4001, 0)]
	[Arguments(0x8001, 0)]
	[Arguments(0xC001, 0)]
	[Arguments(0x0002, 0)]
	[Arguments(0x0001, 1)]
	[Arguments(0x0001, 65535)]
	public async Task InvalidHeaderCannotStallDecoder(int type, int length)
	{
		byte[] bytes = RawStunMessage.Build();
		BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)type);
		BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)length);
		ReadOnlySequence<byte> buffer = new(bytes);
		await Assert.That(StunMessage.TryParse(bytes, out _)).IsFalse();
		await Assert.That(StunMessage.Decode(ref buffer, out _)).IsEqualTo(OperationStatus.InvalidData);
		await Assert.That(buffer.IsEmpty).IsTrue();
	}

	[Test]
	[Arguments(5)]
	[Arguments(65535)]
	public async Task MalformedAttributeConsumesBadFrameAndLeavesNextFrame(int length)
	{
		byte[] bad = RawStunMessage.Build((AttributeType.Software, "01"));
		BinaryPrimitives.WriteUInt16BigEndian(bad.AsSpan(22), (ushort)length);
		byte[] good = RawStunMessage.Build();
		ReadOnlySequence<byte> buffer = Sequence(bad, good);
		await Assert.That(StunMessage.TryParse(bad, out _)).IsFalse();
		await Assert.That(StunMessage.Decode(ref buffer, out _)).IsEqualTo(OperationStatus.InvalidData);
		await Assert.That(buffer.Length).IsEqualTo(good.Length);
		await Assert.That(StunMessage.Decode(ref buffer, out _)).IsEqualTo(OperationStatus.Done);
	}

	[Test]
	public async Task MaximumBodyLengthIncludesAttributePaddingAndIntegrity()
	{
		StunMessageBuilder builder = new();
		builder.AddPadding(65528);
		await Assert.That(() => builder.Build(fingerprint: true)).Throws<ArgumentOutOfRangeException>();
		StunMessage message = builder.Build();
		await Assert.That(message.Bytes.Length).IsEqualTo(65552);
		await Assert.That(StunMessage.TryParse(message.Bytes.Span, out _)).IsTrue();
		StunMessageBuilder tooLarge = new();
		await Assert.That(() => tooLarge.AddPadding(65529)).Throws<ArgumentOutOfRangeException>();
		await Assert.That(() => tooLarge.AddPadding(int.MaxValue)).Throws<ArgumentOutOfRangeException>();
		await Assert.That(() => tooLarge.AddPadding(-1)).Throws<ArgumentOutOfRangeException>();
	}

	private static ReadOnlySequence<byte> Sequence(ReadOnlyMemory<byte> first, ReadOnlyMemory<byte> second)
	{
		Segment start = new(first);
		Segment end = start.Append(second);
		return new ReadOnlySequence<byte>(start, 0, end, second.Length);
	}

	private sealed class Segment : ReadOnlySequenceSegment<byte>
	{
		internal Segment(ReadOnlyMemory<byte> memory)
		{
			Memory = memory;
		}

		internal Segment Append(ReadOnlyMemory<byte> memory)
		{
			Segment next = new(memory) { RunningIndex = RunningIndex + Memory.Length };
			Next = next;
			return next;
		}
	}
}
