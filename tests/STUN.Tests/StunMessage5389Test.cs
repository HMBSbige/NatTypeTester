using System.Buffers;
using System.Buffers.Binary;

namespace STUN.Tests;

public sealed class StunMessage5389Test
{
	private const string MappedAddressValue = "000104D2C6336401";
	private static readonly IPEndPoint MappedEndPoint = IPEndPoint.Parse(@"198.51.100.1:1234");

	private const string ChangedAddressValue = "00010D97CB007101";
	private static readonly IPEndPoint ChangedEndPoint = IPEndPoint.Parse(@"203.0.113.1:3479");

	/// <summary>
	/// RFC 8489 §5: the 2 most significant bits of every STUN message are 0, which tells STUN apart from protocols multiplexed on the same port.
	/// </summary>
	[Test]
	[Arguments(0b01)]
	[Arguments(0b10)]
	[Arguments(0b11)]
	public async Task TryParseRejectsMostSignificantBitsAsync(int bits)
	{
		byte[] buffer = RawStunMessage.Build((AttributeType.XorMappedAddress, RawStunMessage.Rfc5769XorMappedAddress));
		buffer[0] |= (byte)(bits << 6);

		await Assert.That(StunMessage5389.TryParse(buffer, out _)).IsFalse();
	}

	[Test]
	[Arguments(1)]
	[Arguments(2)]
	[Arguments(3)]
	public async Task TryParseRejectsLengthNotMultipleOfFourAsync(int extraBytes)
	{
		// RFC 5389 §6: attributes are padded to a multiple of 4 bytes, so the 2 low bits of the length are always 0
		byte[] buffer = [.. RawStunMessage.Build((AttributeType.XorMappedAddress, RawStunMessage.Rfc5769XorMappedAddress)), .. new byte[extraBytes]];
		BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(2), (ushort)(buffer.Length - StunMessage5389.HeaderLength));

		await Assert.That(StunMessage5389.TryParse(buffer, out _)).IsFalse();
	}

	[Test]
	[Arguments(9)]
	[Arguments(12)]
	[Arguments(ushort.MaxValue)]
	public async Task TryParseRejectsAttributeOverrunningMessageAsync(int attributeLength)
	{
		// RFC 5389 §15: each attribute and its padding must lie within the message. This enlarges the length of the second attribute, XOR-MAPPED-ADDRESS
		byte[] buffer = RawStunMessage.Build((AttributeType.Software, RawStunMessage.Hello), (AttributeType.XorMappedAddress, RawStunMessage.Rfc5769XorMappedAddress));
		int secondAttribute = StunMessage5389.HeaderLength + 4 + 8;
		BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(secondAttribute + 2), (ushort)attributeLength);

		await Assert.That(StunMessage5389.TryParse(buffer, out _)).IsFalse();
	}

	/// <summary>
	/// A TCP stream can split a message anywhere: 10 splits the header, 30 splits the attributes.
	/// </summary>
	[Test]
	[Arguments(10)]
	[Arguments(30)]
	public async Task TryParseSequenceAcrossSegmentsAsync(int split)
	{
		byte[] buffer = [.. RawStunMessage.Build((AttributeType.XorMappedAddress, RawStunMessage.Rfc5769XorMappedAddress)), .. "next"u8];
		ReadOnlySequence<byte> incomplete = CreateSequence(buffer.AsMemory(0, split), buffer.AsMemory(split, buffer.Length - 5 - split));
		ReadOnlySequence<byte> complete = CreateSequence(buffer.AsMemory(0, split), buffer.AsMemory(split));
		long incompleteLength = incomplete.Length;

		using (Assert.Multiple())
		{
			await Assert.That(StunMessage5389.TryParse(ref incomplete, out _)).IsFalse();
			await Assert.That(incomplete.Length).IsEqualTo(incompleteLength);
			await Assert.That(StunMessage5389.TryParse(ref complete, out StunMessage5389? message)).IsTrue();
			await Assert.That(message?.GetXorMappedAddress()).IsEqualTo(IPEndPoint.Parse(@"192.0.2.1:32853"));
			await Assert.That(complete.Length).IsEqualTo(4);
		}
	}

	[Test]
	[Arguments(RawStunMessage.UnknownFamily)]
	[Arguments(RawStunMessage.IPv4FamilyWithIPv6Length)]
	[Arguments(RawStunMessage.IPv6FamilyWithIPv4Length)]
	public async Task MalformedAddressesAreIgnored(string malformed)
	{
		StunMessage5389 message = RawStunMessage.Parse
		(
			(AttributeType.XorMappedAddress, malformed),
			(AttributeType.MappedAddress, malformed),
			(AttributeType.OtherAddress, malformed),
			(AttributeType.ChangedAddress, malformed)
		);

		using (Assert.Multiple())
		{
			await Assert.That(message.GetXorMappedAddress()).IsNull();
			await Assert.That(message.GetMappedAddress()).IsNull();
			await Assert.That(message.GetOtherAddress()).IsNull();
			await Assert.That(message.GetChangedAddress()).IsNull();
		}
	}

	[Test]
	[Arguments(RawStunMessage.UnknownFamily)]
	[Arguments(RawStunMessage.IPv4FamilyWithIPv6Length)]
	[Arguments(RawStunMessage.IPv6FamilyWithIPv4Length)]
	public async Task MalformedAddressesFallBack(string malformed)
	{
		StunMessage5389 message = RawStunMessage.Parse
		(
			(AttributeType.XorMappedAddress, malformed),
			(AttributeType.MappedAddress, MappedAddressValue),
			(AttributeType.OtherAddress, malformed),
			(AttributeType.ChangedAddress, ChangedAddressValue)
		);

		using (Assert.Multiple())
		{
			await Assert.That(message.GetXorMappedAddress()).IsEqualTo(MappedEndPoint);
			await Assert.That(message.GetOtherAddress()).IsEqualTo(ChangedEndPoint);
		}
	}

	private static ReadOnlySequence<byte> CreateSequence(ReadOnlyMemory<byte> first, ReadOnlyMemory<byte> second)
	{
		Segment head = new(first, 0);
		Segment tail = head.Append(second);
		return new ReadOnlySequence<byte>(head, 0, tail, tail.Memory.Length);
	}

	private sealed class Segment : ReadOnlySequenceSegment<byte>
	{
		public Segment(ReadOnlyMemory<byte> memory, long runningIndex)
		{
			Memory = memory;
			RunningIndex = runningIndex;
		}

		public Segment Append(ReadOnlyMemory<byte> memory)
		{
			Segment next = new(memory, RunningIndex + Memory.Length);
			Next = next;
			return next;
		}
	}
}
