using static STUN.Tests.TestResponses;

namespace STUN.Tests;

public sealed class Stun3489NatTypeDiscoveryTest
{
	private static readonly IPEndPoint MappedAddress1 = IPEndPoint.Parse("1.1.1.1:114");
	private static readonly IPEndPoint ServerAddress = IPEndPoint.Parse("2.2.2.2:1919");
	private static readonly IPEndPoint OtherAddress = IPEndPoint.Parse("3.3.3.3:23333");
	private static readonly IPEndPoint ChangedPort = new(ServerAddress.Address, OtherAddress.Port);

	private static ClassicStunResult Test1Succeeded => new()
	{
		PublicEndPoint = MappedAddress1,
		LocalEndPoint = LocalAddress1
	};

	[Test]
	public async Task ReportsUdpBlockedWithoutResponseAsync()
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		session.HandleTimeout();
		await AssertEndsAsync(session, new ClassicStunResult { NatType = NatType.UdpBlocked });
	}

	[Test]
	[Arguments(true, null)]
	[Arguments(false, "3.3.3.3:23333")]
	[Arguments(true, "2.2.2.2:23333")]
	[Arguments(true, "3.3.3.3:1919")]
	public async Task RequiresMappedAndAlternateAddressesAsync(bool hasMapped, string? other)
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		IPEndPoint? mapped = hasMapped ? MappedAddress1 : null;
		await ReplyAsync(session, ServerAddress, mapped, other is null ? null : IPEndPoint.Parse(other));
		await AssertEndsAsync(session, Test1Succeeded with { NatType = NatType.UnsupportedServer, PublicEndPoint = mapped });
	}

	[Test]
	[Arguments(true, true, NatType.OpenInternet)]
	[Arguments(true, false, NatType.SymmetricUdpFirewall)]
	[Arguments(false, true, NatType.FullCone)]
	public async Task ClassifiesTest2UsingLocalMappingAndConnectivityAsync(bool direct, bool receiveResponse, NatType expected)
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		IPEndPoint local = direct ? MappedAddress1 : LocalAddress1;
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress, local);
		if (receiveResponse)
		{
			await ReplyAsync(session, OtherAddress, MappedAddress1, local: local);
		}
		else
		{
			session.HandleTimeout();
		}

		await AssertEndsAsync(session, Test1Succeeded with { NatType = expected, LocalEndPoint = local });
	}

	[Test]
	[Arguments("2.2.2.2:1919")]
	[Arguments("2.2.2.2:23333")]
	[Arguments("3.3.3.3:1919")]
	public async Task RejectsUnexpectedTest2SourceAsync(string remote)
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		await ReplyAsync(session, IPEndPoint.Parse(remote), MappedAddress1);
		await AssertEndsAsync(session, Test1Succeeded with { NatType = NatType.UnsupportedServer });
	}

	[Test]
	[Arguments(2)]
	[Arguments(3)]
	public async Task ChangedSourceWithoutMappingDoesNotProveNatTypeAsync(int step)
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		if (step is 3)
		{
			session.HandleTimeout();
			await ReplyAsync(session, OtherAddress, MappedAddress1);
		}

		await ReplyAsync(session, step is 2 ? OtherAddress : ChangedPort);
		await AssertEndsAsync(session, Test1Succeeded with { NatType = NatType.UnsupportedServer });
	}

	[Test]
	public async Task AChangedLocalBindingDoesNotProveSymmetricNatAsync()
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		session.HandleTimeout();
		await ReplyAsync(session, OtherAddress, IPEndPoint.Parse("1.1.1.1:514"), local: IPEndPoint.Parse("127.0.0.2:114"));
		await AssertEndsAsync(session, Test1Succeeded);
	}

	[Test]
	[Arguments(false, "1.1.1.1:514", NatType.Symmetric)]
	[Arguments(false, null, NatType.Unknown)]
	[Arguments(true, null, NatType.Unknown)]
	public async Task ConcludesAfterSecondTest1Async(bool timeout, string? mapped, NatType expected)
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		session.HandleTimeout();
		IPEndPoint? mapping = mapped is null ? null : IPEndPoint.Parse(mapped);
		if (timeout)
		{
			session.HandleTimeout();
		}
		else
		{
			await ReplyAsync(session, OtherAddress, mapping);
		}

		await AssertEndsAsync(session, Test1Succeeded with { NatType = expected, PublicEndPoint = mapping ?? MappedAddress1 });
	}

	[Test]
	[Arguments(null, NatType.PortRestrictedCone)]
	[Arguments("2.2.2.2:23333", NatType.RestrictedCone)]
	[Arguments("2.2.2.2:1919", NatType.UnsupportedServer)]
	[Arguments("3.3.3.3:23333", NatType.UnsupportedServer)]
	public async Task RunsClassicRequestsAndClassifiesTest3Async(string? remote, NatType expected)
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		await AssertRequestAsync(session, ServerAddress);
		await Assert.That(session.Request?.Message.IsClassic).IsTrue();
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		await AssertRequestAsync(session, ServerAddress, StunChange.Ip | StunChange.Port);
		session.HandleTimeout();
		await AssertRequestAsync(session, OtherAddress);
		await ReplyAsync(session, OtherAddress, MappedAddress1);
		await AssertRequestAsync(session, ServerAddress, StunChange.Port);
		await Assert.That(session.Request?.Message.IsClassic).IsTrue();
		if (remote is null)
		{
			session.HandleTimeout();
		}
		else
		{
			await ReplyAsync(session, IPEndPoint.Parse(remote), MappedAddress1);
		}

		await AssertEndsAsync(session, Test1Succeeded with { NatType = expected });
	}

	[Test]
	[Arguments(1)]
	[Arguments(2)]
	[Arguments(3)]
	[Arguments(4)]
	public async Task DoesNotClassifyErrorResponsesAsNatBehaviorAsync(int step)
	{
		Stun3489NatTypeDiscovery session = new(ServerAddress);
		if (step > 1)
		{
			await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		}
		if (step > 2)
		{
			session.HandleTimeout();
		}
		if (step > 3)
		{
			await ReplyAsync(session, OtherAddress, MappedAddress1);
		}

		IPEndPoint remote = step switch
		{
			1 => ServerAddress,
			4 => ChangedPort,
			_ => OtherAddress
		};
		await ReplyAsync(session, remote, MappedAddress1, OtherAddress, error: 400);
		await AssertEndsAsync(session, Test1Succeeded with { NatType = NatType.UnsupportedServer, PublicEndPoint = step is 1 ? null : MappedAddress1 });
	}
}
