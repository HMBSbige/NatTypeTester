using STUN.Enums;
using STUN.Messages;
using STUN.StunResult;
using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace STUN.Client;

/// <summary>
/// Implements the NAT behavior discovery algorithm as defined in RFC 5780 Section 4.2.
/// This is a pure state machine that produces <see cref="StunDiscoveryAction"/> steps
/// and consumes <see cref="StunResponse"/> results to determine NAT mapping and filtering behaviors.
/// </summary>
public sealed class Stun5389NatBehaviorDiscovery(IPEndPoint server) : IStunDiscovery<StunResult5389>
{
	/// <summary>
	/// The result so far, replaced by a new instance at each step.
	/// </summary>
	public StunResult5389 Result { get; private set; } = new();

	private enum Scope
	{
		BindingOnly,
		Mapping,
		Filtering,
		Full
	}

	private closed record Phase
	{
		public sealed record BindingTest : Phase;

		public sealed record FilteringTest2(IPEndPoint OtherEndPoint) : Phase;

		public sealed record FilteringTest3(IPEndPoint OtherEndPoint) : Phase;

		public sealed record MappingTest2(IPEndPoint OtherEndPoint) : Phase;

		public sealed record MappingTest3(IPEndPoint MappingTest2PublicEndPoint) : Phase;

		public sealed record Done : Phase;
	}

	private Scope _scope;
	private Phase _phase = new Phase.BindingTest();

	/// <summary>
	/// Starts the binding, filtering and mapping behavior tests and returns the first action to send.
	/// </summary>
	public StunDiscoveryAction CreateQuery()
	{
		return Start(Scope.Full);
	}

	/// <summary>
	/// Starts the binding test alone and returns the first action to send.
	/// </summary>
	public StunDiscoveryAction CreateBindingTest()
	{
		return Start(Scope.BindingOnly);
	}

	/// <summary>
	/// Starts the mapping behavior test and returns the first action to send.
	/// </summary>
	public StunDiscoveryAction CreateMappingBehaviorTest()
	{
		return Start(Scope.Mapping);
	}

	/// <summary>
	/// Starts the filtering behavior test and returns the first action to send.
	/// </summary>
	public StunDiscoveryAction CreateFilteringBehaviorTest()
	{
		return Start(Scope.Filtering);
	}

	/// <summary>
	/// Advances the discovery with <paramref name="response"/>, which is <see langword="null"/> when the request got no response,
	/// and returns the next action to send, or <see langword="null"/> when the discovery is done.
	/// </summary>
	public StunDiscoveryAction? GotResponse(StunResponse? response)
	{
		return _phase switch
		{
			Phase.BindingTest => HandleBindingTest(response),
			Phase.FilteringTest2 phase => HandleFilteringTest2(phase.OtherEndPoint, response),
			Phase.FilteringTest3 phase => HandleFilteringTest3(phase.OtherEndPoint, response),
			Phase.MappingTest2 phase => HandleMappingTest2(phase.OtherEndPoint, response),
			Phase.MappingTest3 phase => HandleMappingTest3(phase.MappingTest2PublicEndPoint, response),
			Phase.Done => null
		};
	}

	private StunDiscoveryAction Start(Scope scope)
	{
		_scope = scope;
		_phase = new Phase.BindingTest();
		return Request(server);
	}

	private StunDiscoveryAction? HandleBindingTest(StunResponse? response)
	{
		IPEndPoint? mappedAddress = response?.Message.GetXorMappedAddress();
		IPEndPoint? otherAddress = response?.Message.GetOtherAddress();

		Result = Result with
		{
			BindingTestResult = (response, mappedAddress) switch
			{
				(null, _) => BindingTestResult.Fail,
				(_, null) => BindingTestResult.UnsupportedServer,
				_ => BindingTestResult.Success
			},
			LocalEndPoint = response?.Local,
			PublicEndPoint = mappedAddress,
			OtherEndPoint = otherAddress
		};

		if (_scope is Scope.BindingOnly || Result.BindingTestResult is not BindingTestResult.Success)
		{
			_phase = new Phase.Done();
			return null;
		}

		if (!HasValidOtherAddress(otherAddress))
		{
			if (_scope is Scope.Filtering or Scope.Full)
			{
				Result = Result with { FilteringBehavior = FilteringBehavior.UnsupportedServer };
			}

			if (_scope is Scope.Mapping)
			{
				Result = Result with { MappingBehavior = MappingBehavior.UnsupportedServer };
			}

			_phase = new Phase.Done();
			return null;
		}

		if (_scope is Scope.Filtering or Scope.Full)
		{
			_phase = new Phase.FilteringTest2(otherAddress);
			return Request(server, changeIp: true, changePort: true);
		}

		return TransitionToMappingOrDone(otherAddress);
	}

	private StunDiscoveryAction? HandleFilteringTest2(IPEndPoint otherEndPoint, StunResponse? response)
	{
		if (response is not null)
		{
			Result = Result with
			{
				FilteringBehavior = Equals(response.Remote, otherEndPoint)
					? FilteringBehavior.EndpointIndependent
					: FilteringBehavior.UnsupportedServer
			};
			return TransitionAfterFiltering(otherEndPoint);
		}

		_phase = new Phase.FilteringTest3(otherEndPoint);
		return Request(server, changePort: true);
	}

	private StunDiscoveryAction? HandleFilteringTest3(IPEndPoint otherEndPoint, StunResponse? response)
	{
		if (response is null)
		{
			Result = Result with { FilteringBehavior = FilteringBehavior.AddressAndPortDependent };
		}
		else if (Equals(response.Remote.Address, server.Address) && response.Remote.Port != server.Port)
		{
			Result = Result with { FilteringBehavior = FilteringBehavior.AddressDependent };
		}
		else
		{
			Result = Result with { FilteringBehavior = FilteringBehavior.UnsupportedServer };
		}

		return TransitionAfterFiltering(otherEndPoint);
	}

	private StunDiscoveryAction? TransitionAfterFiltering(IPEndPoint otherEndPoint)
	{
		if (_scope is Scope.Full && Result.FilteringBehavior is not FilteringBehavior.UnsupportedServer)
		{
			return TransitionToMappingOrDone(otherEndPoint);
		}

		_phase = new Phase.Done();
		return null;
	}

	private StunDiscoveryAction? TransitionToMappingOrDone(IPEndPoint otherEndPoint)
	{
		if (Equals(Result.PublicEndPoint, Result.LocalEndPoint))
		{
			// RFC 5780 reports no NAT as Direct rather than Endpoint-Independent
			Result = Result with { MappingBehavior = MappingBehavior.Direct };
			_phase = new Phase.Done();
			return null;
		}

		_phase = new Phase.MappingTest2(otherEndPoint);
		return Request(new IPEndPoint(otherEndPoint.Address, server.Port));
	}

	private StunDiscoveryAction? HandleMappingTest2(IPEndPoint otherEndPoint, StunResponse? response)
	{
		IPEndPoint? mappedAddress = response?.Message.GetXorMappedAddress();

		if (mappedAddress is null)
		{
			Result = Result with { MappingBehavior = MappingBehavior.Fail };
		}
		else if (Equals(mappedAddress, Result.PublicEndPoint))
		{
			Result = Result with { MappingBehavior = MappingBehavior.EndpointIndependent };
		}
		else
		{
			_phase = new Phase.MappingTest3(mappedAddress);
			return Request(otherEndPoint);
		}

		_phase = new Phase.Done();
		return null;
	}

	private StunDiscoveryAction? HandleMappingTest3(IPEndPoint mappingTest2PublicEndPoint, StunResponse? response)
	{
		IPEndPoint? mappedAddress = response?.Message.GetXorMappedAddress();

		if (mappedAddress is null)
		{
			Result = Result with { MappingBehavior = MappingBehavior.Fail };
		}
		else
		{
			Result = Result with
			{
				MappingBehavior = Equals(mappedAddress, mappingTest2PublicEndPoint)
					? MappingBehavior.AddressDependent
					: MappingBehavior.AddressAndPortDependent
			};
		}

		_phase = new Phase.Done();
		return null;
	}

	private static StunDiscoveryAction Request(IPEndPoint sendTo, bool changeIp = false, bool changePort = false)
	{
		StunMessage5389 message = new()
		{
			StunMessageType = StunMessageType.BindingRequest,
			Attributes = changeIp || changePort ? [StunAttribute.ChangeRequest(changeIp, changePort)] : []
		};
		return new StunDiscoveryAction(message, sendTo);
	}

	private bool HasValidOtherAddress([NotNullWhen(true)] IPEndPoint? other)
	{
		return other is not null && !Equals(other.Address, server.Address) && other.Port != server.Port;
	}
}
