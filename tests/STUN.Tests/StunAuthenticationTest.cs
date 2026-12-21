using Microsoft.Extensions.Time.Testing;
using STUN.Server;
using System.Security.Authentication;

namespace STUN.Tests;

public sealed class StunAuthenticationTest
{
	private static readonly IPEndPoint Server = IPEndPoint.Parse("192.0.2.1:3478");
	private static readonly IPEndPoint Other = IPEndPoint.Parse("192.0.2.2:3479");
	private static readonly IPEndPoint Peer = IPEndPoint.Parse("198.51.100.1:50000");
	private static readonly IPEndPoint Local = IPEndPoint.Parse("10.0.0.1:1234");
	private static readonly StunCredential.LongTerm Account = new("マトリックス", "TheMatrIX", "example.org");
	private static readonly StunCredential.ShortTerm Temporary = new("alice", "secret");

	private static StunMessage Pending(Stun5389NatBehaviorDiscovery client)
	{
		return client.Request?.Message ?? throw new InvalidOperationException("Expected a pending request.");
	}

	private static StunMessage Respond(StunServer server, StunMessage request, IPEndPoint? peer = null)
	{
		return server.Handle(request, peer ?? Peer, Server, Other)?.Message ?? throw new InvalidOperationException("Expected a response.");
	}

	private static StunMessage Challenge(StunMessage request, string nonce, string? algorithms = null, string realm = "example.org", int error = 401)
	{
		StunMessageBuilder builder = new(StunMessageType.BindingErrorResponse, request.TransactionId);
		builder.AddError(error, "Challenge");
		builder.AddText(AttributeType.Realm, realm);
		builder.AddText(AttributeType.Nonce, nonce);
		if (algorithms is not null)
		{
			builder.Add(AttributeType.PasswordAlgorithms, Convert.FromHexString(algorithms));
		}

		return builder.Build();
	}

	[Test]
	public async Task LongTermAuthenticationRenewsExpiredNonceWithoutLosingChangeRequest()
	{
		FakeTimeProvider time = new();
		StunServer server = new(Account, time) { Fingerprint = true };
		Stun5389NatBehaviorDiscovery client = new(Server, StunTest.Filtering, new() { Credential = Account, Fingerprint = true });
		StunMessage initial = Pending(client);
		await Assert.That(initial.Integrity).IsEqualTo(StunIntegrity.None);
		await Assert.That(initial.TryGetAttribute(AttributeType.Username, out _)).IsFalse();
		StunMessage challenge = Respond(server, initial);
		await Assert.That(challenge.ErrorCode).IsEqualTo(401);
		await Assert.That(challenge.TryGetAttribute(AttributeType.Nonce, out ReadOnlySpan<byte> nonce) && nonce.StartsWith("obMatJos2AAAD"u8)).IsTrue();
		await Assert.That(client.Receive(challenge, Server, Local)).IsTrue();

		StunMessage signed = Pending(client);
		await Assert.That(signed.TransactionId.SequenceEqual(initial.TransactionId)).IsFalse();
		await Assert.That(signed.TryGetAttribute(AttributeType.Username, out _)).IsFalse();
		await Assert.That(signed.TryGetAttribute(AttributeType.UserHash, out ReadOnlySpan<byte> hash) ? Convert.ToHexString(hash) : null)
			.IsEqualTo("4A3CF38FEF6992BDA952C6780417DA0F24819415569E60B205C46E41407F1704");
		await Assert.That(signed.VerifyIntegrity(Convert.FromHexString("DD295A613B9058C3C23D6DC7165BDA072304D989C9D0AF3A8C7E184B4F9BB4A1"), StunIntegrity.Sha256)).IsTrue();
		await Assert.That(Respond(server, signed, new IPEndPoint(Peer.Address, Peer.Port + 1)).ErrorCode).IsEqualTo(438);
		await Assert.That(client.Receive(Respond(server, signed), Server, Local)).IsTrue();

		time.Advance(TimeSpan.FromHours(1));
		StunMessage expired = Pending(client);
		StunMessage stale = Respond(server, expired);
		await Assert.That(stale.ErrorCode).IsEqualTo(438);
		await Assert.That(stale.Integrity).IsEqualTo(StunIntegrity.Sha256);
		await Assert.That(client.Receive(stale, Server, Local)).IsTrue();
		StunMessage renewed = Pending(client);
		await Assert.That(renewed.TransactionId.SequenceEqual(expired.TransactionId)).IsFalse();
		await Assert.That(renewed.ChangeRequest).IsEqualTo(StunChange.Ip | StunChange.Port);
		await Assert.That(client.Receive(Respond(server, renewed), Other, Local)).IsTrue();
		await Assert.That(client.Result.FilteringBehavior).IsEqualTo(FilteringBehavior.EndpointIndependent);
		await Assert.That(client.Request).IsNull();
	}

	[Test]
	[Arguments("legacy-nonce", null, StunIntegrity.Sha1)]
	[Arguments("obMatJos2AAABnonce", "00030002ABCD00000001000000020000", StunIntegrity.Sha256)]
	public async Task PasswordDerivationIsIndependentOfMessageIntegrity(string nonce, string? offer, StunIntegrity integrity)
	{
		Stun5389NatBehaviorDiscovery client = new(Server, StunTest.Binding, new() { Credential = Account });
		await Assert.That(client.Receive(Challenge(Pending(client), nonce, offer), Server, Local)).IsTrue();
		StunMessage request = Pending(client);
		await Assert.That(request.TryGetAttribute(AttributeType.Username, out ReadOnlySpan<byte> user) && user.SequenceEqual("マトリックス"u8)).IsTrue();
		await Assert.That(request.TryGetAttribute(AttributeType.PasswordAlgorithms, out ReadOnlySpan<byte> list) ? Convert.ToHexString(list) : null).IsEqualTo(offer);
		await Assert.That(request.TryGetAttribute(AttributeType.PasswordAlgorithm, out ReadOnlySpan<byte> selected) ? Convert.ToHexString(selected) : null)
			.IsEqualTo(offer is null ? null : "00010000");
		await Assert.That(request.VerifyIntegrity(Convert.FromHexString("E8CA7AD59D5EB0518E312911D2DAB2A9"), integrity)).IsTrue();
	}

	[Test]
	[Arguments("other.example", "legacy", null)]
	[Arguments("example.org", "obMatJos2AAABnonce", null)]
	[Arguments("example.org", "obMatJos2AAABnonce", "00030000")]
	[Arguments("example.org", "obMatJos2AAABnonce", "0002000000010001")]
	public async Task InvalidChallengesCannotStartAnotherTransaction(string realm, string nonce, string? algorithms)
	{
		Stun5389NatBehaviorDiscovery client = new(Server, options: new() { Credential = Account });
		StunMessage challenge = Challenge(Pending(client), nonce, algorithms, realm);
		await Assert.That(() => client.Receive(challenge, Server, Local)).Throws<AuthenticationException>();
		await Assert.That(client.Request).IsNull();
	}

	[Test]
	public async Task LongTermResponseRejectsStrippedOffersAndUpgradesSubsequentIntegrity()
	{
		Stun5389NatBehaviorDiscovery client = new(Server, StunTest.Filtering, new() { Credential = Account });
		await Assert.That(client.Receive(Challenge(Pending(client), "legacy"), Server, Local)).IsTrue();
		StunMessage request = Pending(client);
		byte[] key = Convert.FromHexString("E8CA7AD59D5EB0518E312911D2DAB2A9");
		StunMessageBuilder response = new(StunMessageType.BindingResponse, request.TransactionId);
		response.AddText(AttributeType.Nonce, "obMatJos2AAABnonce");
		await Assert.That(client.Receive(response.Build(StunIntegrity.Sha1, key), Server, Local)).IsFalse();

		response = new(StunMessageType.BindingResponse, request.TransactionId);
		response.AddAddress(AttributeType.XorMappedAddress, Peer);
		response.AddAddress(AttributeType.OtherAddress, Other);
		response.Add(AttributeType.PasswordAlgorithms, [0, 1, 0, 0]);
		await Assert.That(client.Receive(response.Build(StunIntegrity.Sha1, key), Server, Local)).IsTrue();
		await Assert.That(Pending(client).VerifyIntegrity(key, StunIntegrity.Sha256)).IsTrue();
	}

	[Test]
	public async Task NonceRefreshAcceptsEitherMacWithThePreviousKeyWithoutDowngradingTheRetry()
	{
		Stun5389NatBehaviorDiscovery client = new(Server, StunTest.Binding, new() { Credential = Account });
		await Assert.That(client.Receive(Challenge(Pending(client), "initial", "00020000"), Server, Local)).IsTrue();
		byte[] key = Convert.FromHexString("DD295A613B9058C3C23D6DC7165BDA072304D989C9D0AF3A8C7E184B4F9BB4A1");
		StunMessageBuilder stale = new(StunMessageType.BindingErrorResponse, Pending(client).TransactionId);
		stale.AddError(438, "Stale Nonce");
		stale.AddText(AttributeType.Realm, "example.org");
		stale.AddText(AttributeType.Nonce, "renewed");
		stale.Add(AttributeType.PasswordAlgorithms, [0, 2, 0, 0]);

		StunMessage valid = stale.Build(StunIntegrity.Sha1, key);
		byte[] tampered = valid.Bytes.ToArray();
		tampered[^1] ^= 1;
		await Assert.That(client.Receive(RawStunMessage.Parse(tampered), Server, Local)).IsFalse();
		await Assert.That(client.Receive(valid, Server, Local)).IsTrue();
		await Assert.That(Pending(client).VerifyIntegrity(key, StunIntegrity.Sha256)).IsTrue();
	}

	[Test]
	public async Task UnsignedNonceRefreshIsAllowedButCannotLoop()
	{
		Stun5389NatBehaviorDiscovery client = new(Server, options: new() { Credential = Account });
		await Assert.That(client.Receive(Challenge(Pending(client), "a"), Server, Local)).IsTrue();
		await Assert.That(client.Receive(Challenge(Pending(client), "b", error: 438), Server, Local)).IsTrue();
		StunMessage retry = Pending(client);
		await Assert.That(retry.TryGetAttribute(AttributeType.Nonce, out ReadOnlySpan<byte> nonce) && nonce.SequenceEqual("b"u8)).IsTrue();
		await Assert.That(() => client.Receive(Challenge(retry, "c", error: 438), Server, Local)).Throws<AuthenticationException>();
	}

	[Test]
	public async Task ShortTermAlgorithmIsNegotiatedPerEndpoint()
	{
		StunServer server = new(Temporary);
		Stun5389NatBehaviorDiscovery client = new(Server, options: new() { Credential = Temporary });
		StunMessage initial = Pending(client);
		await Assert.That(initial.Integrity).IsEqualTo(StunIntegrity.Both);
		await Assert.That(client.Receive(Respond(server, initial), Server, Local)).IsTrue();
		StunMessage filtering = Pending(client);
		await Assert.That(filtering.Integrity).IsEqualTo(StunIntegrity.Sha256);
		await Assert.That(client.Receive(Respond(server, filtering), Other, Local)).IsTrue();
		await Assert.That(client.Request?.SendTo).IsEqualTo(new IPEndPoint(Other.Address, Server.Port));
		await Assert.That(Pending(client).Integrity).IsEqualTo(StunIntegrity.Both);
	}

	[Test]
	[Arguments(StunTransport.Tcp)]
	[Arguments(StunTransport.Udp)]
	[Arguments(StunTransport.Dtls)]
	public async Task InvalidIntegrityIsNeverReportedAsNatFailure(StunTransport transport)
	{
		Stun5389NatBehaviorDiscovery client = new(Server, StunTest.Binding, new() { Credential = Temporary }, transport);
		StunMessage unsigned = TestResponses.Response(Pending(client), Peer);
		if (transport is StunTransport.Tcp)
		{
			await Assert.That(() => client.Receive(unsigned, Server, Local)).Throws<AuthenticationException>();
		}
		else
		{
			await Assert.That(client.Receive(unsigned, Server, Local)).IsFalse();
			await Assert.That(client.HandleTimeout).Throws<AuthenticationException>();
		}

		await Assert.That(client.Request).IsNull();
		await Assert.That(client.Result.BindingTestResult).IsEqualTo(BindingTestResult.Unknown);
	}

	[Test]
	public async Task OnlyAnAuthenticatedBindingResponseWithTheRequiredFingerprintAdvances()
	{
		Stun5389NatBehaviorDiscovery client = new(Server, StunTest.Binding, new() { Credential = Temporary, Fingerprint = true });
		StunMessage request = Pending(client);
		await Assert.That(client.Receive(request, Server, Local)).IsFalse();
		StunMessageBuilder invalid = new(StunMessageType.BindingResponse, request.TransactionId);
		invalid.AddAddress(AttributeType.XorMappedAddress, Other);
		await Assert.That(client.Receive(invalid.Build(StunIntegrity.Sha256, "wrong"u8, fingerprint: true), Server, Local)).IsFalse();
		StunMessageBuilder missing = new(StunMessageType.BindingResponse, request.TransactionId);
		await Assert.That(client.Receive(missing.Build(StunIntegrity.Sha256, "secret"u8), Server, Local)).IsFalse();
		await Assert.That(Pending(client)).IsSameReferenceAs(request);
		await Assert.That(client.Receive(Respond(new(Temporary), request), Server, Local)).IsTrue();
		await Assert.That(client.Result.PublicEndPoint).IsEqualTo(Peer);
	}
}
