using STUN.Server;
using System.Buffers.Binary;

namespace STUN.Tests;

public sealed class StunServerTest
{
	private static readonly IPEndPoint Remote = IPEndPoint.Parse("203.0.113.9:50000");
	private static readonly IPEndPoint Local = IPEndPoint.Parse("198.51.100.1:3478");
	private static readonly IPEndPoint Other = IPEndPoint.Parse("198.51.100.2:3479");

	[Test]
	[Arguments("203.0.113.9:50000", "0101000C2112A442000102030405060708090A0B002000080001E242EA12D54B")]
	[Arguments("[2001:db8::9]:50000", "010100182112A442000102030405060708090A0B002000140002E2420113A9FA000102030405060708090A02")]
	public async Task BindingMatchesWireVectorForPeerAddressFamilyAsync(string peer, string expected)
	{
		StunReply reply = new StunServer().Handle(Request().Build(), IPEndPoint.Parse(peer), Local)
			?? throw new InvalidOperationException("Missing Binding response.");

		await Assert.That(reply.SendFrom).IsEqualTo(Local);
		await Assert.That(reply.SendTo).IsEqualTo(IPEndPoint.Parse(peer));
		await Assert.That(Convert.ToHexString(reply.Message.Bytes.Span)).IsEqualTo(expected);
	}

	[Test]
	[Arguments(0, StunChange.Port, 1)]
	[Arguments(0, StunChange.Ip, 2)]
	[Arguments(0, StunChange.Ip | StunChange.Port, 3)]
	[Arguments(3, StunChange.None, 3)]
	[Arguments(1, StunChange.Ip | StunChange.Port, 2)]
	public async Task ChangeRequestUsesTopologyRelativeToEntranceAsync(int entrance, StunChange change, int expectedSource)
	{
		IPEndPoint[] endpoints = [Local, new(Local.Address, Other.Port), new(Other.Address, Local.Port), Other];
		StunMessageBuilder builder = Request();
		builder.AddChangeRequest(change);
		StunReply reply = new StunServer().Handle(builder.Build(fingerprint: true), Remote, endpoints[entrance], endpoints[3 - entrance])
			?? throw new InvalidOperationException("Missing Binding response.");

		await Assert.That(reply.SendFrom).IsEqualTo(endpoints[expectedSource]);
		await Assert.That(reply.SendTo).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.MappedAddress)).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.XorMappedAddress)).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.ResponseOrigin)).IsEqualTo(endpoints[expectedSource]);
		await Assert.That(reply.Message.GetAddress(AttributeType.OtherAddress)).IsEqualTo(endpoints[3 - entrance]);
		await Assert.That(reply.Message.HasFingerprint).IsTrue();
	}

	[Test]
	[Arguments(StunTransport.Udp)]
	[Arguments(StunTransport.Tcp)]
	[Arguments(StunTransport.Dtls)]
	public async Task TopologyIsAdvertisedWithoutChangeRequestAsync(StunTransport transport)
	{
		StunReply reply = Reply(new StunServer(), Request().Build(), Other, transport);

		await Assert.That(reply.SendFrom).IsEqualTo(Local);
		await Assert.That(reply.SendTo).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.XorMappedAddress)).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.MappedAddress)).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.ResponseOrigin)).IsEqualTo(Local);
		await Assert.That(reply.Message.GetAddress(AttributeType.OtherAddress)).IsEqualTo(Other);
	}

	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public async Task MissingRequiredFingerprintIsDiscardedAsync(bool classic)
	{
		StunMessage request = (classic ? StunMessageBuilder.CreateClassicRequest() : Request()).Build();

		await Assert.That(new StunServer { Fingerprint = true }.Handle(request, Remote, Local)).IsNull();
	}

	[Test]
	[Arguments(StunMessageType.BindingIndication)]
	[Arguments(StunMessageType.BindingResponse)]
	[Arguments(StunMessageType.BindingErrorResponse)]
	public async Task NonRequestsNeverReceiveRepliesAsync(StunMessageType type)
	{
		StunMessageBuilder builder = new(type);
		builder.Add((AttributeType)0x1234, []);

		await Assert.That(new StunServer().Handle(builder.Build(), Remote, Local, Other)).IsNull();
	}

	[Test]
	[Arguments(StunTransport.Tcp, AttributeType.ChangeRequest, "00000000")]
	[Arguments(StunTransport.Dtls, AttributeType.ResponsePort, "C3510000")]
	[Arguments(StunTransport.Tcp, AttributeType.Padding, "")]
	public async Task DatagramRoutingAndPaddingAreRejectedOnOtherTransportsAsync(StunTransport transport, AttributeType type, string value)
	{
		StunMessageBuilder builder = Request();
		builder.Add(type, Convert.FromHexString(value));
		StunReply reply = Reply(new StunServer(), builder.Build(), Other, transport);

		await AssertErrorAsync(reply, 420);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.UnknownAttribute, out ReadOnlySpan<byte> unknown) ? Convert.ToHexString(unknown) : null).IsEqualTo($"{(ushort)type:X4}");
	}

	[Test]
	[Arguments(null)]
	[Arguments("198.51.100.1:3479")]
	[Arguments("198.51.100.2:3478")]
	[Arguments("[2001:db8::1]:3479")]
	public async Task ChangeRequestRequiresCompleteTopologyEvenWithZeroFlagsAsync(string? other)
	{
		StunMessageBuilder builder = Request();
		builder.AddChangeRequest(StunChange.None);
		StunReply reply = Reply(new StunServer(), builder.Build(), other is null ? null : IPEndPoint.Parse(other));

		await AssertErrorAsync(reply, 420);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.UnknownAttribute, out ReadOnlySpan<byte> unknown) ? Convert.ToHexString(unknown) : null).IsEqualTo("0003");
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.OtherAddress, out _)).IsFalse();
	}

	[Test]
	[Arguments(AttributeType.ChangeRequest, "000006")]
	[Arguments(AttributeType.ChangeRequest, "00000001")]
	[Arguments(AttributeType.ChangeRequest, "0000000000000000")]
	[Arguments(AttributeType.ResponsePort, "C351")]
	[Arguments(AttributeType.ResponsePort, "00000000")]
	[Arguments(AttributeType.ResponsePort, "C351000000000000")]
	public async Task MalformedRoutingAttributesReturn400Async(AttributeType type, string value)
	{
		StunMessageBuilder builder = Request();
		builder.Add(type, Convert.FromHexString(value));

		await AssertErrorAsync(Reply(new StunServer(), builder.Build(), Other), 400);
	}

	[Test]
	[Arguments(AttributeType.ChangeRequest, "00000006", "00000002")]
	[Arguments(AttributeType.ResponsePort, "C3510000", "C3520000")]
	[Arguments(AttributeType.ResponsePort, "C3510000", "C351")]
	[Arguments(AttributeType.ResponsePort, "C3510000", "C351000000000000")]
	public async Task ConflictingRoutingAttributesReturn400Async(AttributeType type, string first, string second)
	{
		StunMessageBuilder builder = Request();
		builder.Add(type, Convert.FromHexString(first));
		builder.Add(type, Convert.FromHexString(second));

		await AssertErrorAsync(Reply(new StunServer(), builder.Build(), Other), 400);
	}

	[Test]
	public async Task UnknownRequiredAttributesAreDistinctAndOptionalAttributesAreIgnoredAsync()
	{
		StunMessageBuilder builder = Request();
		builder.Add((AttributeType)0x7777, []);
		builder.Add((AttributeType)0x7777, []);
		builder.Add((AttributeType)0x1234, []);
		builder.Add((AttributeType)0xAAAA, []);
		builder.AddChangeRequest(StunChange.Ip | StunChange.Port);
		builder.Add(AttributeType.ResponsePort, [0xC3, 0x51, 0, 0]);
		StunReply reply = Reply(new StunServer(), builder.Build(fingerprint: true), Other);

		await AssertErrorAsync(reply, 420);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.UnknownAttribute, out ReadOnlySpan<byte> unknown) ? Convert.ToHexString(unknown) : null).IsEqualTo("12347777");
		await Assert.That(reply.Message.HasFingerprint).IsTrue();
	}

	[Test]
	public async Task OptionalAndKnownResponseOnlyAttributesDoNotRedirectAsync()
	{
		StunMessageBuilder builder = Request();
		builder.Add((AttributeType)0xAAAA, []);
		builder.AddAddress(AttributeType.AlternateServer, Other);
		builder.AddAddress(AttributeType.MappedAddress, Other);
		StunReply reply = Reply(new StunServer(), builder.Build());

		await Assert.That(reply.Message.Type).IsEqualTo(StunMessageType.BindingResponse);
		await Assert.That(reply.SendTo).IsEqualTo(Remote);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.AlternateServer, out _)).IsFalse();
	}

	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public async Task ObsoleteResponseAddressCannotRedirectToAnotherHostAsync(bool classic)
	{
		StunMessageBuilder builder = classic ? StunMessageBuilder.CreateClassicRequest() : Request();
		builder.AddAddress(AttributeType.ResponseAddress, Other);
		StunReply reply = Reply(new StunServer(), builder.Build(), Other);

		await AssertErrorAsync(reply, 420);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.UnknownAttribute, out ReadOnlySpan<byte> unknown) ? Convert.ToHexString(unknown) : null).IsEqualTo(classic ? "00020002" : "0002");
	}

	[Test]
	public async Task ResponsePortChangesOnlyDestinationPortAsync()
	{
		StunMessageBuilder builder = Request();
		builder.Add(AttributeType.ResponsePort, [0xC3, 0x51, 0xFF, 0xFF]);
		StunReply reply = Reply(new StunServer(), builder.Build());

		await Assert.That(reply.SendFrom).IsEqualTo(Local);
		await Assert.That(reply.SendTo).IsEqualTo(new IPEndPoint(Remote.Address, 50001));
		await Assert.That(reply.Message.GetAddress(AttributeType.MappedAddress)).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.XorMappedAddress)).IsEqualTo(Remote);
	}

	[Test]
	public async Task PaddingAndResponsePortConflictEvenWhenPaddingIsEmptyAsync()
	{
		StunMessageBuilder builder = Request();
		builder.AddPadding(0);
		builder.Add(AttributeType.ResponsePort, [0xC3, 0x51, 0, 0]);
		builder.AddChangeRequest(StunChange.Ip | StunChange.Port);

		await AssertErrorAsync(Reply(new StunServer(), builder.Build(), Other), 400);
	}

	[Test]
	public async Task AuthenticatedPaddingUsesTheActualSizeOfTheSignedResponse()
	{
		StunServer server = new(new StunCredential.ShortTerm("alice", "secret"));
		StunMessageBuilder builder = Request();
		builder.AddText(AttributeType.Username, "alice");
		builder.AddPadding(1200);
		StunMessage request = builder.Build(StunIntegrity.Both, "secret"u8, fingerprint: true);
		StunMessage response = Reply(server, request, Other).Message;
		await Assert.That(response.VerifyIntegrity("secret"u8, StunIntegrity.Sha256)).IsTrue();
		await Assert.That(response.Bytes.Length).IsEqualTo(request.Bytes.Length);
	}

	[Test]
	[Arguments(0)]
	[Arguments(1500)]
	[Arguments(65520)]
	public async Task PaddingIsPresentWithoutAmplifyingLargeRequestsAsync(int padding)
	{
		StunMessageBuilder builder = Request();
		builder.AddPadding(padding);
		StunMessage request = builder.Build(fingerprint: true);
		StunReply reply = Reply(new StunServer(), request, Other);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.Padding, out _)).IsTrue();
		await Assert.That(reply.Message.Bytes.Length).IsLessThanOrEqualTo(Math.Max(request.Bytes.Length, 80));
		await Assert.That(reply.Message.Bytes.Length).IsLessThanOrEqualTo(65507);
		await Assert.That(reply.Message.HasFingerprint).IsTrue();
	}

	[Test]
	public async Task ClassicBindingPreservesTransactionAndLegacyAttributesAsync()
	{
		StunMessageBuilder builder = StunMessageBuilder.CreateClassicRequest();
		builder.AddChangeRequest(StunChange.Ip | StunChange.Port);
		StunMessage request = builder.Build();
		StunReply reply = Reply(new StunServer(), request, Other);

		await Assert.That(reply.Message.IsClassic).IsTrue();
		await Assert.That(reply.Message.TransactionId.SequenceEqual(request.TransactionId)).IsTrue();
		await Assert.That(reply.SendFrom).IsEqualTo(Other);
		await Assert.That(reply.Message.GetAddress(AttributeType.MappedAddress)).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.SourceAddress)).IsEqualTo(Other);
		await Assert.That(reply.Message.GetAddress(AttributeType.ChangedAddress)).IsEqualTo(Other);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.XorMappedAddress, out _)).IsFalse();
		await Assert.That(reply.Message.HasFingerprint).IsFalse();
	}

	[Test]
	[Arguments(StunTransport.Udp)]
	[Arguments(StunTransport.Tcp)]
	public async Task ClassicBasicBindingDoesNotInventAnAlternateEndpointAsync(StunTransport transport)
	{
		StunReply reply = Reply(new StunServer(), StunMessageBuilder.CreateClassicRequest().Build(), transport: transport);

		await Assert.That(reply.Message.GetAddress(AttributeType.MappedAddress)).IsEqualTo(Remote);
		await Assert.That(reply.Message.GetAddress(AttributeType.SourceAddress)).IsEqualTo(Local);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.ChangedAddress, out _)).IsFalse();
	}

	[Test]
	public async Task ClassicDtlsReturns500EvenWhenFingerprintIsRequiredAsync()
	{
		StunReply reply = Reply(new StunServer { Fingerprint = true }, StunMessageBuilder.CreateClassicRequest().Build(), Other, StunTransport.Dtls);

		await AssertErrorAsync(reply, 500);
		await Assert.That(reply.Message.IsClassic).IsTrue();
		await Assert.That(reply.Message.HasFingerprint).IsFalse();
	}

	[Test]
	public async Task AttributesAfterIntegrityCannotChangeRoutingAsync()
	{
		StunMessage signed = Request().Build(StunIntegrity.Sha1, "test-key"u8);
		byte[] bytes = [.. signed.Bytes.Span, .. Convert.FromHexString("000300040000000600270004C351000012340000")];
		BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)(bytes.Length - StunMessage.HeaderLength));
		StunReply reply = Reply(new StunServer(), RawStunMessage.Parse(bytes), Other);

		await Assert.That(reply.Message.Type).IsEqualTo(StunMessageType.BindingResponse);
		await Assert.That(reply.SendFrom).IsEqualTo(Local);
		await Assert.That(reply.SendTo).IsEqualTo(Remote);
	}

	[Test]
	[Arguments(StunIntegrity.Sha1, 0)]
	[Arguments(StunIntegrity.Sha256, 0)]
	[Arguments(StunIntegrity.Sha1, 400)]
	[Arguments(StunIntegrity.Both, 400)]
	[Arguments(StunIntegrity.Sha256, 420)]
	public async Task AuthenticatedSuccessAndErrorsUseTheSigningKeyAsync(StunIntegrity integrity, int error)
	{
		StunServer server = new(new StunCredential.ShortTerm("alice", "server-test-key", integrity));
		StunMessageBuilder builder = Request();
		builder.AddText(AttributeType.Username, "alice");
		if (error is 400)
		{
			builder.Add(AttributeType.ChangeRequest, [0, 0, 0, 1]);
		}
		else if (error is 420)
		{
			builder.Add((AttributeType)0x1234, []);
		}
		StunReply reply = Reply(server, builder.Build(integrity, "server-test-key"u8, fingerprint: true), Other);

		StunIntegrity responseIntegrity = integrity is StunIntegrity.Sha1 ? StunIntegrity.Sha1 : StunIntegrity.Sha256;
		await Assert.That(reply.Message.VerifyIntegrity("server-test-key"u8, responseIntegrity)).IsTrue();
		await Assert.That(reply.Message.Integrity).IsEqualTo(responseIntegrity);
		await Assert.That(reply.Message.HasFingerprint).IsTrue();
		if (error is 0)
		{
			await Assert.That(reply.Message.Type).IsEqualTo(StunMessageType.BindingResponse);
			await Assert.That(reply.Message.GetAddress(AttributeType.XorMappedAddress)).IsEqualTo(Remote);
		}
		else
		{
			await AssertErrorAsync(reply, error);
		}
	}

	[Test]
	public async Task AuthenticationPrecedesUnknownAttributeHandlingAsync()
	{
		StunServer server = new(new StunCredential.LongTerm("alice", "server-test-key", "stun.example"));
		StunMessageBuilder builder = Request();
		builder.Add((AttributeType)0x1234, []);
		builder.AddChangeRequest(StunChange.Ip | StunChange.Port);
		builder.Add(AttributeType.ResponsePort, [0xC3, 0x51, 0, 0]);
		StunReply reply = Reply(server, builder.Build(fingerprint: true), Other);

		await AssertErrorAsync(reply, 401);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.UnknownAttribute, out _)).IsFalse();
		await Assert.That(reply.Message.HasFingerprint).IsTrue();
	}

	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public async Task ClassicRequestsCannotBypassAuthenticationAsync(bool longTerm)
	{
		StunCredential credential = longTerm
			? new StunCredential.LongTerm("alice", "server-test-key", "stun.example")
			: new StunCredential.ShortTerm("alice", "server-test-key");
		StunReply reply = Reply(new StunServer(credential), StunMessageBuilder.CreateClassicRequest().Build(), Other);

		await Assert.That(reply.Message.Type).IsEqualTo(StunMessageType.BindingErrorResponse);
		await Assert.That(reply.Message.HasFingerprint).IsFalse();
		await Assert.That(reply.SendFrom).IsEqualTo(Local);
		await Assert.That(reply.SendTo).IsEqualTo(Remote);
	}

	private static StunMessageBuilder Request()
	{
		return new(transactionId: Convert.FromHexString("000102030405060708090A0B"));
	}

	private static StunReply Reply(StunServer server, StunMessage request, IPEndPoint? other = null, StunTransport transport = StunTransport.Udp)
	{
		return server.Handle(request, Remote, Local, other, transport) ?? throw new InvalidOperationException("Missing Binding response.");
	}

	private static async Task AssertErrorAsync(StunReply reply, int code)
	{
		await Assert.That(reply.Message.Type).IsEqualTo(StunMessageType.BindingErrorResponse);
		await Assert.That(reply.Message.ErrorCode).IsEqualTo(code);
		await Assert.That(reply.SendFrom).IsEqualTo(Local);
		await Assert.That(reply.SendTo).IsEqualTo(Remote);
		await Assert.That(reply.Message.TryGetAttribute(AttributeType.XorMappedAddress, out _)).IsFalse();
	}
}
