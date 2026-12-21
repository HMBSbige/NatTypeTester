using static STUN.Tests.TestResponses;

namespace STUN.Tests;

public sealed class Stun5389NatBehaviorDiscoveryTest
{
	private static readonly IPEndPoint MappedAddress1 = IPEndPoint.Parse("1.1.1.1:114");
	private static readonly IPEndPoint MappedAddress2 = IPEndPoint.Parse("1.1.1.1:514");
	private static readonly IPEndPoint ServerAddress = IPEndPoint.Parse("2.2.2.2:1919");
	private static readonly IPEndPoint OtherAddress = IPEndPoint.Parse("3.3.3.3:23333");
	private static readonly IPEndPoint ChangedIp = new(OtherAddress.Address, ServerAddress.Port);
	private static readonly IPEndPoint ChangedPort = new(ServerAddress.Address, OtherAddress.Port);

	private static StunResult5389 BindingSucceeded => new()
	{
		BindingTestResult = BindingTestResult.Success,
		PublicEndPoint = MappedAddress1,
		OtherEndPoint = OtherAddress,
		LocalEndPoint = LocalAddress1
	};

	[Test]
	public async Task BindingFailsWithoutResponseAsync()
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress);
		session.HandleTimeout();
		await AssertEndsAsync(session, new StunResult5389 { BindingTestResult = BindingTestResult.Fail });
	}

	[Test]
	public async Task BindingRequiresXorMappedAddressAsync()
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, StunTest.Binding);
		StunRequest request = session.Request ?? throw new InvalidOperationException();
		StunMessageBuilder builder = new(StunMessageType.BindingResponse, request.Message.TransactionId);
		builder.AddAddress(AttributeType.MappedAddress, MappedAddress1);
		await Assert.That(session.Receive(builder.Build(), ServerAddress, LocalAddress1)).IsTrue();
		await AssertEndsAsync(session, new StunResult5389
		{
			BindingTestResult = BindingTestResult.UnsupportedServer,
			LocalEndPoint = LocalAddress1
		});
	}

	[Test]
	public async Task BindingAloneNeedsNoOtherAddressAsync()
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, StunTest.Binding);
		await ReplyAsync(session, ServerAddress, MappedAddress1);
		await AssertEndsAsync(session, BindingSucceeded with { OtherEndPoint = null });
	}

	[Test]
	[Arguments(StunTest.Mapping, null)]
	[Arguments(StunTest.Filtering, "2.2.2.2:23333")]
	[Arguments(StunTest.Query, "3.3.3.3:1919")]
	[Arguments(StunTest.Mapping, "[2001:db8::1]:3478")]
	public async Task RequiresAlternateIpAndPortAsync(StunTest test, string? other)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, test);
		IPEndPoint? otherAddress = other is null ? null : IPEndPoint.Parse(other);
		await ReplyAsync(session, ServerAddress, MappedAddress1, otherAddress);
		StunResult5389 expected = BindingSucceeded with { OtherEndPoint = otherAddress };
		await AssertEndsAsync(session, test is StunTest.Mapping
			? expected with { MappingBehavior = MappingBehavior.UnsupportedServer }
			: expected with { FilteringBehavior = FilteringBehavior.UnsupportedServer });
	}

	[Test]
	[Arguments(true, MappingBehavior.Direct)]
	[Arguments(false, MappingBehavior.EndpointIndependent)]
	public async Task MappingStopsWhenNoDestinationDependentMappingIsFoundAsync(bool direct, MappingBehavior expected)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, StunTest.Mapping);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress, direct ? MappedAddress1 : LocalAddress1);
		if (!direct)
		{
			await AssertRequestAsync(session, ChangedIp);
			await ReplyAsync(session, ChangedIp, MappedAddress1);
		}
		await AssertEndsAsync(session, BindingSucceeded with { MappingBehavior = expected, LocalEndPoint = direct ? MappedAddress1 : LocalAddress1 });
	}

	[Test]
	[Arguments("1.1.1.1:514", MappingBehavior.AddressDependent)]
	[Arguments("1.1.1.1:114", MappingBehavior.AddressAndPortDependent)]
	public async Task MappingComparesThirdResponseWithSecondMappingAsync(string mapped, MappingBehavior expected)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, StunTest.Mapping);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		await ReplyAsync(session, ChangedIp, MappedAddress2);
		await AssertRequestAsync(session, OtherAddress);
		await ReplyAsync(session, OtherAddress, IPEndPoint.Parse(mapped));
		await AssertEndsAsync(session, BindingSucceeded with { MappingBehavior = expected });
	}

	[Test]
	[Arguments(2)]
	[Arguments(3)]
	public async Task MappingCannotCompareDifferentLocalBindingsAsync(int step)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, StunTest.Mapping);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		if (step is 3)
		{
			await ReplyAsync(session, ChangedIp, MappedAddress2);
		}

		await ReplyAsync(session, step is 2 ? ChangedIp : OtherAddress, MappedAddress1, local: new IPEndPoint(LocalAddress1.Address, LocalAddress1.Port + 1));
		await Assert.That(session.Result.MappingBehavior).IsEqualTo(MappingBehavior.Fail);
		await Assert.That(session.Request).IsNull();
	}

	[Test]
	[Arguments(2, true, null)]
	[Arguments(2, false, 400)]
	[Arguments(3, true, null)]
	[Arguments(3, false, null)]
	public async Task MappingFailsWithoutSuccessfulMappingAsync(int step, bool timeout, int? error)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, StunTest.Mapping);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		if (step is 3)
		{
			await ReplyAsync(session, ChangedIp, MappedAddress2);
		}

		if (timeout)
		{
			session.HandleTimeout();
		}
		else
		{
			await ReplyAsync(session, step is 2 ? ChangedIp : OtherAddress, error is null ? null : MappedAddress1, error: error);
		}

		await AssertEndsAsync(session, BindingSucceeded with { MappingBehavior = MappingBehavior.Fail });
	}

	[Test]
	[Arguments(StunTest.Filtering, "3.3.3.3:23333", FilteringBehavior.EndpointIndependent)]
	[Arguments(StunTest.Query, "2.2.2.2:1919", FilteringBehavior.UnsupportedServer)]
	[Arguments(StunTest.Filtering, "3.3.3.3:810", FilteringBehavior.UnsupportedServer)]
	public async Task FilteringTest2RequiresAlternateSourceAsync(StunTest test, string remote, FilteringBehavior expected)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, test);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		await AssertRequestAsync(session, ServerAddress, StunChange.Ip | StunChange.Port);
		await ReplyAsync(session, IPEndPoint.Parse(remote), MappedAddress1);
		await AssertEndsAsync(session, BindingSucceeded with { FilteringBehavior = expected });
	}

	[Test]
	[Arguments(StunTest.Filtering, null, FilteringBehavior.AddressAndPortDependent)]
	[Arguments(StunTest.Filtering, "2.2.2.2:23333", FilteringBehavior.AddressDependent)]
	[Arguments(StunTest.Query, "2.2.2.2:1919", FilteringBehavior.UnsupportedServer)]
	[Arguments(StunTest.Filtering, "3.3.3.3:23333", FilteringBehavior.UnsupportedServer)]
	public async Task FilteringTest3RequiresOnlyAlternatePortAsync(StunTest test, string? remote, FilteringBehavior expected)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, test);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		session.HandleTimeout();
		await AssertRequestAsync(session, ServerAddress, StunChange.Port);
		if (remote is null)
		{
			session.HandleTimeout();
		}
		else
		{
			await ReplyAsync(session, IPEndPoint.Parse(remote), MappedAddress1);
		}

		await AssertEndsAsync(session, BindingSucceeded with { FilteringBehavior = expected });
	}

	[Test]
	[Arguments(1)]
	[Arguments(2)]
	[Arguments(3)]
	public async Task ErrorResponsesNeverProveConnectivityOrFilteringAsync(int step)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress);
		if (step > 1)
		{
			await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		}
		if (step > 2)
		{
			session.HandleTimeout();
		}

		IPEndPoint remote = step switch
		{
			1 => ServerAddress,
			2 => OtherAddress,
			_ => ChangedPort
		};
		await ReplyAsync(session, remote, MappedAddress1, OtherAddress, error: 400);
		await AssertEndsAsync(session, step is 1
			? new StunResult5389 { BindingTestResult = BindingTestResult.Fail, LocalEndPoint = LocalAddress1 }
			: BindingSucceeded with { FilteringBehavior = FilteringBehavior.UnsupportedServer });
	}

	[Test]
	public async Task QueryFiltersBeforeMappingAsync()
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress);
		await AssertRequestAsync(session, ServerAddress);
		await Assert.That(session.Request?.Message.IsClassic).IsFalse();
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		await AssertRequestAsync(session, ServerAddress, StunChange.Ip | StunChange.Port);
		session.HandleTimeout();
		await AssertRequestAsync(session, ServerAddress, StunChange.Port);
		session.HandleTimeout();
		await AssertRequestAsync(session, ChangedIp);
		await ReplyAsync(session, ChangedIp, MappedAddress2);
		await AssertRequestAsync(session, OtherAddress);
		await ReplyAsync(session, OtherAddress, MappedAddress2);
		await AssertEndsAsync(session, BindingSucceeded with
		{
			FilteringBehavior = FilteringBehavior.AddressAndPortDependent,
			MappingBehavior = MappingBehavior.AddressDependent
		});
	}

	[Test]
	[Arguments(true)]
	[Arguments(false)]
	public async Task QueryMapsAfterSuccessfulFilteringAsync(bool direct)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress, direct ? MappedAddress1 : LocalAddress1);
		await ReplyAsync(session, OtherAddress, MappedAddress1);
		if (!direct)
		{
			await AssertRequestAsync(session, ChangedIp);
			await ReplyAsync(session, ChangedIp, MappedAddress1);
		}

		await AssertEndsAsync(session, BindingSucceeded with
		{
			FilteringBehavior = FilteringBehavior.EndpointIndependent,
			MappingBehavior = direct ? MappingBehavior.Direct : MappingBehavior.EndpointIndependent,
			LocalEndPoint = direct ? MappedAddress1 : LocalAddress1
		});
	}

	[Test]
	[Arguments(StunTransport.Tcp, false)]
	[Arguments(StunTransport.Dtls, true)]
	public async Task NonUdpQueryOnlyMapsAsync(StunTransport transport, bool direct)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, transport: transport);
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress, direct ? MappedAddress1 : LocalAddress1);
		if (!direct)
		{
			await AssertRequestAsync(session, ChangedIp);
			await Assert.That(session.Result.FilteringBehavior).IsEqualTo(FilteringBehavior.Unknown);
			await ReplyAsync(session, ChangedIp, MappedAddress2);
			await AssertRequestAsync(session, OtherAddress);
			await ReplyAsync(session, OtherAddress, MappedAddress2);
		}

		await AssertEndsAsync(session, BindingSucceeded with
		{
			FilteringBehavior = FilteringBehavior.None,
			MappingBehavior = direct ? MappingBehavior.Direct : MappingBehavior.AddressDependent,
			LocalEndPoint = direct ? MappedAddress1 : LocalAddress1
		});
	}

	[Test]
	[Arguments(StunTransport.Tcp, false)]
	[Arguments(StunTransport.Dtls, true)]
	public async Task NonUdpQueryEndsWithoutFilteringWhenMappingCannotStartAsync(StunTransport transport, bool hasResponse)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, transport: transport);
		if (hasResponse)
		{
			await ReplyAsync(session, ServerAddress, MappedAddress1);
		}
		else
		{
			session.HandleTimeout();
		}

		StunResult5389 expected = hasResponse
			? BindingSucceeded with { OtherEndPoint = null, MappingBehavior = MappingBehavior.UnsupportedServer }
			: new() { BindingTestResult = BindingTestResult.Fail };
		await AssertEndsAsync(session, expected with { FilteringBehavior = FilteringBehavior.None });
	}

	[Test]
	[Arguments(StunTransport.Tcp)]
	[Arguments(StunTransport.Dtls)]
	public async Task RejectsExplicitFilteringWithoutUdpAsync(StunTransport transport)
	{
		await Assert.That(() => new Stun5389NatBehaviorDiscovery(ServerAddress, StunTest.Filtering, transport: transport)).Throws<ArgumentException>();
	}

	[Test]
	public async Task IgnoresResponsesFromPreviousTransactionsAndAfterCompletionAsync()
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress, StunTest.Mapping);
		StunRequest first = session.Request ?? throw new InvalidOperationException();
		await ReplyAsync(session, ServerAddress, MappedAddress1, OtherAddress);
		StunRequest? second = session.Request;
		await Assert.That(session.Receive(Response(first.Message, MappedAddress1), ChangedIp, LocalAddress1)).IsFalse();
		await Assert.That(session.Request).IsSameReferenceAs(second);
		await Assert.That(session.Result).IsEqualTo(BindingSucceeded);
		await ReplyAsync(session, ChangedIp, MappedAddress1);
		session.HandleTimeout();
		await Assert.That(session.Receive(Response(first.Message, MappedAddress1), ServerAddress, LocalAddress1)).IsFalse();
		await AssertEndsAsync(session, BindingSucceeded with { MappingBehavior = MappingBehavior.EndpointIndependent });
	}
}
