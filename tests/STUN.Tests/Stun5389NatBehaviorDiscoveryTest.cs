using System.Diagnostics;
using static STUN.Tests.TestResponses;

namespace STUN.Tests;

/// <summary>
/// The tests that a <see cref="Stun5389NatBehaviorDiscovery"/> can run, each of which starts with the binding test.
/// </summary>
public enum DiscoveryScope
{
	BindingTest,
	MappingBehaviorTest,
	FilteringBehaviorTest,
	Query
}

public sealed class Stun5389NatBehaviorDiscoveryTest
{
	private static readonly IPEndPoint MappedAddress1 = IPEndPoint.Parse(@"1.1.1.1:114");
	private static readonly IPEndPoint MappedAddress2 = IPEndPoint.Parse(@"1.1.1.1:514");
	private static readonly IPEndPoint MappedAddress3 = IPEndPoint.Parse(@"1.1.1.1:810");
	private static readonly IPEndPoint ServerAddress = IPEndPoint.Parse(@"2.2.2.2:1919");
	private static readonly IPEndPoint ChangedAddress1 = IPEndPoint.Parse(@"3.3.3.3:23333");
	private static readonly IPEndPoint ChangedAddress2 = IPEndPoint.Parse(@"3.3.3.3:1919");

	/// <summary>
	/// The binding test response through a NAT from a server whose OTHER-ADDRESS is <see cref="ChangedAddress1"/>.
	/// </summary>
	private static StunResponse BindingResponse => Response(ServerAddress, MappedAddress1, ChangedAddress1);

	private static StunResult5389 BindingSucceeded => new()
	{
		BindingTestResult = BindingTestResult.Success,
		PublicEndPoint = MappedAddress1,
		OtherEndPoint = ChangedAddress1,
		LocalEndPoint = LocalAddress1
	};

	private static Stun5389NatBehaviorDiscovery Start(DiscoveryScope scope)
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress);
		_ = scope switch
		{
			DiscoveryScope.BindingTest => session.CreateBindingTest(),
			DiscoveryScope.MappingBehaviorTest => session.CreateMappingBehaviorTest(),
			DiscoveryScope.FilteringBehaviorTest => session.CreateFilteringBehaviorTest(),
			DiscoveryScope.Query => session.CreateQuery(),
			_ => throw new UnreachableException()
		};
		return session;
	}

	/// <summary>
	/// Passes <paramref name="response"/> to <paramref name="session"/>, which must ask for another request and update its result to <paramref name="expected"/>.
	/// </summary>
	private static async Task AssertContinuesAsync(Stun5389NatBehaviorDiscovery session, StunResponse? response, StunResult5389 expected)
	{
		await Assert.That(session.GotResponse(response)).IsNotNull();
		await Assert.That(session.Result).IsEqualTo(expected);
	}

	/// <summary>
	/// Passes <paramref name="response"/> to <paramref name="session"/>, which must end with the result <paramref name="expected"/>.
	/// </summary>
	private static async Task AssertEndsAsync(Stun5389NatBehaviorDiscovery session, StunResponse? response, StunResult5389 expected)
	{
		await Assert.That(session.GotResponse(response)).IsNull();
		await Assert.That(session.Result).IsEqualTo(expected);
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestFailsWithoutResponseAsync([Matrix] DiscoveryScope scope)
	{
		await AssertEndsAsync(Start(scope), null, new StunResult5389
		{
			BindingTestResult = BindingTestResult.Fail
		});
	}

	[Test]
	[MatrixDataSource]
	public async Task BindingTestReportsUnsupportedServerWithoutMappedAddressAsync([Matrix] DiscoveryScope scope)
	{
		await AssertEndsAsync(Start(scope), Response(ServerAddress), new StunResult5389
		{
			BindingTestResult = BindingTestResult.UnsupportedServer,
			LocalEndPoint = LocalAddress1
		});
	}

	[Test]
	public async Task BindingTestSucceedsWithMappedAddressAsync()
	{
		await AssertEndsAsync(Start(DiscoveryScope.BindingTest), BindingResponse, BindingSucceeded);
	}

	[Test]
	[Arguments(null)]
	[Arguments(@"2.2.2.2:810")]
	[Arguments(@"3.3.3.3:1919")]
	public async Task MappingTestReportsUnsupportedServerWithInvalidOtherAddressAsync(string? other)
	{
		IPEndPoint? otherAddress = other is null ? null : IPEndPoint.Parse(other);
		StunResponse response = Response(ServerAddress, MappedAddress1, otherAddress);

		await AssertEndsAsync(Start(DiscoveryScope.MappingBehaviorTest), response, BindingSucceeded with
		{
			MappingBehavior = MappingBehavior.UnsupportedServer,
			OtherEndPoint = otherAddress
		});
	}

	[Test]
	public async Task MappingTestReportsDirectWhenMappedAddressIsLocalAsync()
	{
		StunResponse response = Response(ServerAddress, MappedAddress1, ChangedAddress1, local: MappedAddress1);

		await AssertEndsAsync(Start(DiscoveryScope.MappingBehaviorTest), response, BindingSucceeded with
		{
			MappingBehavior = MappingBehavior.Direct,
			LocalEndPoint = MappedAddress1
		});
	}

	[Test]
	public async Task MappingTestReportsEndpointIndependentWhenTest2KeepsMappingAsync()
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.MappingBehaviorTest);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertEndsAsync(session, Response(ChangedAddress2, MappedAddress1), BindingSucceeded with { MappingBehavior = MappingBehavior.EndpointIndependent });
	}

	[Test]
	[Arguments(true, MappingBehavior.AddressDependent)]
	[Arguments(false, MappingBehavior.AddressAndPortDependent)]
	public async Task MappingTestConcludesFromTest3MappingAsync(bool sameMapping, MappingBehavior expected)
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.MappingBehaviorTest);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertContinuesAsync(session, Response(ChangedAddress2, MappedAddress2), BindingSucceeded);
		// Test III compares its mapping with test II
		await AssertEndsAsync(session, Response(ChangedAddress1, sameMapping ? MappedAddress2 : MappedAddress3), BindingSucceeded with { MappingBehavior = expected });
	}

	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public async Task MappingTestFailsWithoutTest2MappingAsync(bool hasResponse)
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.MappingBehaviorTest);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertEndsAsync(session, hasResponse ? Response(ChangedAddress2) : null, BindingSucceeded with { MappingBehavior = MappingBehavior.Fail });
	}

	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public async Task MappingTestFailsWithoutTest3MappingAsync(bool hasResponse)
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.MappingBehaviorTest);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertContinuesAsync(session, Response(ChangedAddress2, MappedAddress2), BindingSucceeded);
		await AssertEndsAsync(session, hasResponse ? Response(ChangedAddress1) : null, BindingSucceeded with { MappingBehavior = MappingBehavior.Fail });
	}

	[Test]
	[Arguments(null)]
	[Arguments(@"2.2.2.2:810")]
	[Arguments(@"3.3.3.3:1919")]
	public async Task FilteringTestReportsUnsupportedServerWithInvalidOtherAddressAsync(string? other)
	{
		IPEndPoint? otherAddress = other is null ? null : IPEndPoint.Parse(other);
		StunResponse response = Response(ServerAddress, MappedAddress1, otherAddress);

		await AssertEndsAsync(Start(DiscoveryScope.FilteringBehaviorTest), response, BindingSucceeded with
		{
			FilteringBehavior = FilteringBehavior.UnsupportedServer,
			OtherEndPoint = otherAddress
		});
	}

	[Test]
	[Arguments(true, FilteringBehavior.EndpointIndependent)]
	[Arguments(false, FilteringBehavior.UnsupportedServer)]
	public async Task FilteringTestConcludesFromTest2SourceAsync(bool responseFromOtherAddress, FilteringBehavior expected)
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.FilteringBehaviorTest);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		// Test II requires a response from OtherAddress
		await AssertEndsAsync(session, Response(responseFromOtherAddress ? ChangedAddress1 : ServerAddress), BindingSucceeded with { FilteringBehavior = expected });
	}

	[Test]
	[Arguments(null, FilteringBehavior.AddressAndPortDependent)]
	[Arguments(@"2.2.2.2:810", FilteringBehavior.AddressDependent)]
	[Arguments(@"2.2.2.2:1919", FilteringBehavior.UnsupportedServer)]
	public async Task FilteringTestConcludesFromTest3SourceAsync(string? respondingServer, FilteringBehavior expected)
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.FilteringBehaviorTest);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertContinuesAsync(session, null, BindingSucceeded);
		// Test III requires a response from the same IP and a different port
		await AssertEndsAsync(session, respondingServer is null ? null : Response(IPEndPoint.Parse(respondingServer)), BindingSucceeded with { FilteringBehavior = expected });
	}

	/// <summary>
	/// Walks through every request a query can send and checks its target and CHANGE-REQUEST flags against RFC 5780 §4.3 and §4.4.
	/// </summary>
	[Test]
	public async Task QuerySendsRequestsInRfc5780OrderAsync()
	{
		Stun5389NatBehaviorDiscovery session = new(ServerAddress);

		await Assert.That(DiscoveryRequest.From(session.CreateQuery())).IsEqualTo(new DiscoveryRequest(ServerAddress));
		// Filtering test II: the primary address, changing both IP and port
		await Assert.That(DiscoveryRequest.From(session.GotResponse(BindingResponse))).IsEqualTo(new DiscoveryRequest(ServerAddress, ChangeIp: true, ChangePort: true));
		// Filtering test III, after test II gets no response: the primary address, changing only the port
		await Assert.That(DiscoveryRequest.From(session.GotResponse(null))).IsEqualTo(new DiscoveryRequest(ServerAddress, ChangePort: true));
		// Mapping test II, after filtering test III gets no response: the alternate IP and the primary port
		await Assert.That(DiscoveryRequest.From(session.GotResponse(null))).IsEqualTo(new DiscoveryRequest(new IPEndPoint(ChangedAddress1.Address, ServerAddress.Port)));
		// Mapping test III, after test II gets a different mapping: the alternate address and port
		await Assert.That(DiscoveryRequest.From(session.GotResponse(Response(ChangedAddress2, MappedAddress2)))).IsEqualTo(new DiscoveryRequest(ChangedAddress1));
	}

	[Test]
	public async Task QueryReportsUnsupportedServerWithoutOtherAddressAsync()
	{
		await AssertEndsAsync(Start(DiscoveryScope.Query), Response(ServerAddress, MappedAddress1), BindingSucceeded with
		{
			FilteringBehavior = FilteringBehavior.UnsupportedServer,
			OtherEndPoint = null
		});
	}

	[Test]
	public async Task QueryReportsDirectMappingWithAddressAndPortDependentFilteringAsync()
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.Query);
		StunResult5389 direct = BindingSucceeded with { LocalEndPoint = MappedAddress1 };

		await AssertContinuesAsync(session, Response(ServerAddress, MappedAddress1, ChangedAddress1, local: MappedAddress1), direct);
		await AssertContinuesAsync(session, null, direct);
		await AssertEndsAsync(session, null, direct with
		{
			MappingBehavior = MappingBehavior.Direct,
			FilteringBehavior = FilteringBehavior.AddressAndPortDependent
		});
	}

	[Test]
	public async Task QueryReportsAddressDependentMappingWithEndpointIndependentFilteringAsync()
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.Query);
		StunResult5389 filtered = BindingSucceeded with { FilteringBehavior = FilteringBehavior.EndpointIndependent };

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertContinuesAsync(session, Response(ChangedAddress1), filtered);
		await AssertContinuesAsync(session, Response(ChangedAddress2, MappedAddress2), filtered);
		await AssertEndsAsync(session, Response(ChangedAddress1, MappedAddress2), filtered with { MappingBehavior = MappingBehavior.AddressDependent });
	}

	[Test]
	public async Task QuerySkipsMappingWhenFilteringTest2ReportsUnsupportedServerAsync()
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.Query);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertEndsAsync(session, Response(ServerAddress), BindingSucceeded with { FilteringBehavior = FilteringBehavior.UnsupportedServer });
	}

	[Test]
	public async Task QuerySkipsMappingWhenFilteringTest3ReportsUnsupportedServerAsync()
	{
		Stun5389NatBehaviorDiscovery session = Start(DiscoveryScope.Query);

		await AssertContinuesAsync(session, BindingResponse, BindingSucceeded);
		await AssertContinuesAsync(session, null, BindingSucceeded);
		await AssertEndsAsync(session, Response(ServerAddress), BindingSucceeded with { FilteringBehavior = FilteringBehavior.UnsupportedServer });
	}
}
