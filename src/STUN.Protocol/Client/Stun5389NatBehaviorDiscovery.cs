using STUN.Enums;
using STUN.StunResult;
using System.Diagnostics;
using System.Net;

namespace STUN.Client;

/// <summary>Discovers the mapped endpoint and optionally tests NAT behavior using RFC 5780.</summary>
/// <param name="server">The primary STUN endpoint. Mapping and filtering tests require an alternate endpoint advertised in OTHER-ADDRESS.</param>
/// <param name="test">The tests to run. A full UDP query tests filtering first so mapping probes cannot open the filter.</param>
/// <param name="options">Authentication and fingerprint settings, or <see langword="null"/> to use the defaults.</param>
/// <param name="transport">The transport used for all probes. Use <see cref="StunTransport.Tcp"/> for TLS over TCP.</param>
/// <exception cref="ArgumentNullException"><paramref name="server"/> is <see langword="null"/>.</exception>
/// <exception cref="ArgumentException"><see cref="StunTest.Filtering"/> was requested on a transport other than plain UDP.</exception>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="test"/> or <paramref name="transport"/> is not a defined value.</exception>
public sealed class Stun5389NatBehaviorDiscovery(IPEndPoint server, StunTest test = StunTest.Query, StunClientOptions? options = null, StunTransport transport = StunTransport.Udp)
	: StunDiscovery<StunResult5389>(server, CreateInitialResult(test, transport), options, transport)
{
	private closed record Phase
	{
		public sealed record Binding : Phase;

		public sealed record Filtering2(IPEndPoint Other) : Phase;

		public sealed record Filtering3(IPEndPoint Other) : Phase;

		public sealed record Mapping(IPEndPoint Other, IPEndPoint? Second = null) : Phase;
	}

	private Phase _phase = new Phase.Binding();

	private protected override void Advance(StunResponse? response)
	{
		switch (_phase)
		{
			case Phase.Binding:
				HandleBinding(response);
				break;
			case Phase.Filtering2 phase:
				HandleFiltering2(phase.Other, response);
				break;
			case Phase.Filtering3 phase:
				HandleFiltering3(phase.Other, response);
				break;
			case Phase.Mapping phase:
				HandleMapping(phase, response);
				break;
			default:
				throw new UnreachableException();
		}

		if (Request is null && test is StunTest.Query && Transport is not StunTransport.Udp)
		{
			Result = Result with { FilteringBehavior = FilteringBehavior.None };
		}
	}

	private void HandleBinding(StunResponse? response)
	{
		Result = Result with
		{
			BindingTestResult = response switch
			{
				null or { Failed: true } => BindingTestResult.Fail,
				{ MappedAddress: null } => BindingTestResult.UnsupportedServer,
				_ => BindingTestResult.Success
			},
			LocalEndPoint = response?.Local,
			PublicEndPoint = response?.MappedAddress,
			OtherEndPoint = response?.OtherAddress
		};

		if (test is StunTest.Binding || Result.BindingTestResult is not BindingTestResult.Success)
		{
			return;
		}

		bool filtering = Transport is StunTransport.Udp && test is StunTest.Filtering or StunTest.Query;
		IPEndPoint? other = Result.OtherEndPoint;
		if (!StunEndpoints.IsAlternate(Server, other))
		{
			Result = filtering
				? Result with { FilteringBehavior = FilteringBehavior.UnsupportedServer }
				: Result with { MappingBehavior = MappingBehavior.UnsupportedServer };
			return;
		}

		if (filtering)
		{
			// 先过滤后映射，避免向备用地址发送请求改变 NAT 的过滤状态。
			_phase = new Phase.Filtering2(other);
			Send(Server, StunChange.Ip | StunChange.Port);
		}
		else
		{
			StartMapping(other);
		}
	}

	private void HandleFiltering2(IPEndPoint other, StunResponse? response)
	{
		if (response is null)
		{
			_phase = new Phase.Filtering3(other);
			Send(Server, StunChange.Port);
			return;
		}

		Result = Result with
		{
			FilteringBehavior = response.MappedAddress is not null && Equals(response.Remote, other)
				? FilteringBehavior.EndpointIndependent
				: FilteringBehavior.UnsupportedServer
		};
		FinishFiltering(other);
	}

	private void HandleFiltering3(IPEndPoint other, StunResponse? response)
	{
		Result = Result with
		{
			FilteringBehavior = response switch
			{
				null => FilteringBehavior.AddressAndPortDependent,
				{ MappedAddress: not null } when Equals(response.Remote.Address, Server.Address) && response.Remote.Port == other.Port
					=> FilteringBehavior.AddressDependent,
				_ => FilteringBehavior.UnsupportedServer
			}
		};
		FinishFiltering(other);
	}

	private void FinishFiltering(IPEndPoint other)
	{
		if (test is StunTest.Query && Result.FilteringBehavior is not FilteringBehavior.UnsupportedServer)
		{
			StartMapping(other);
		}
	}

	private void StartMapping(IPEndPoint other)
	{
		if (Equals(Result.PublicEndPoint, Result.LocalEndPoint))
		{
			Result = Result with { MappingBehavior = MappingBehavior.Direct };
			return;
		}

		_phase = new Phase.Mapping(other);
		Send(StunEndpoints.Change(Server, other, StunChange.Ip));
	}

	private void HandleMapping(Phase.Mapping phase, StunResponse? response)
	{
		if (response?.MappingFor(Result.LocalEndPoint) is not { } mapped)
		{
			Result = Result with { MappingBehavior = MappingBehavior.Fail };
		}
		else if (phase.Second is { } second)
		{
			Result = Result with
			{
				MappingBehavior = mapped.Equals(second) ? MappingBehavior.AddressDependent : MappingBehavior.AddressAndPortDependent
			};
		}
		else if (Equals(mapped, Result.PublicEndPoint))
		{
			Result = Result with { MappingBehavior = MappingBehavior.EndpointIndependent };
		}
		else
		{
			_phase = phase with { Second = mapped };
			Send(phase.Other);
		}
	}

	private static StunResult5389 CreateInitialResult(StunTest test, StunTransport transport)
	{
		if (!Enum.IsDefined(test))
		{
			throw new ArgumentOutOfRangeException(nameof(test));
		}

		if (test is StunTest.Filtering && transport is not StunTransport.Udp)
		{
			throw new ArgumentException("Filtering discovery requires UDP.", nameof(test));
		}

		return new StunResult5389();
	}
}
