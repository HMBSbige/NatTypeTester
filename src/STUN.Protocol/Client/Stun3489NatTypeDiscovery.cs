using STUN.Enums;
using STUN.StunResult;
using System.Diagnostics;
using System.Net;

namespace STUN.Client;

/// <summary>Classifies the NAT using the classic RFC 3489 tests over plain UDP.</summary>
/// <param name="server">The primary endpoint of a server supporting CHANGED-ADDRESS and CHANGE-REQUEST.</param>
/// <exception cref="ArgumentNullException"><paramref name="server"/> is <see langword="null"/>.</exception>
public sealed class Stun3489NatTypeDiscovery(IPEndPoint server) : StunDiscovery<ClassicStunResult>(server, new(), classic: true)
{
	private closed record Phase
	{
		public sealed record Test1 : Phase;

		public sealed record Test2(IPEndPoint Primary, IPEndPoint Other) : Phase;

		public sealed record Test1Again(IPEndPoint Test3Remote) : Phase;

		public sealed record Test3(IPEndPoint Remote) : Phase;
	}

	private Phase _phase = new Phase.Test1();

	private protected override void Advance(StunResponse? response)
	{
		switch (_phase)
		{
			case Phase.Test1:
				HandleTest1(response);
				break;
			case Phase.Test2 phase:
				HandleTest2(phase, response);
				break;
			case Phase.Test1Again phase:
				HandleTest1Again(phase, response);
				break;
			case Phase.Test3 phase:
				HandleTest3(phase, response);
				break;
			default:
				throw new UnreachableException();
		}
	}

	private void HandleTest1(StunResponse? response)
	{
		if (response is null)
		{
			Result = Result with { NatType = NatType.UdpBlocked };
			return;
		}

		Result = Result with { PublicEndPoint = response.MappedAddress, LocalEndPoint = response.Local };

		if (response.MappedAddress is null || !StunEndpoints.IsAlternate(response.Remote, response.OtherAddress))
		{
			Result = Result with { NatType = NatType.UnsupportedServer };
			return;
		}

		_phase = new Phase.Test2(response.Remote, response.OtherAddress);
		Send(Server, StunChange.Ip | StunChange.Port);
	}

	private void HandleTest2(Phase.Test2 phase, StunResponse? response)
	{
		if (response is not null)
		{
			if (response.MappedAddress is null || !Equals(response.Remote, phase.Other))
			{
				Result = Result with { NatType = NatType.UnsupportedServer };
				return;
			}

			Result = Result with
			{
				NatType = Equals(Result.PublicEndPoint, Result.LocalEndPoint) ? NatType.OpenInternet : NatType.FullCone,
				PublicEndPoint = response.MappedAddress
			};
			return;
		}

		if (Equals(Result.PublicEndPoint, Result.LocalEndPoint))
		{
			Result = Result with { NatType = NatType.SymmetricUdpFirewall };
			return;
		}

		_phase = new Phase.Test1Again(StunEndpoints.Change(phase.Primary, phase.Other, StunChange.Port));
		Send(phase.Other);
	}

	private void HandleTest1Again(Phase.Test1Again phase, StunResponse? response)
	{
		if (response is { Failed: true })
		{
			Result = Result with { NatType = NatType.UnsupportedServer };
			return;
		}

		if (response?.MappingFor(Result.LocalEndPoint) is not { } mapped)
		{
			return;
		}

		if (!Equals(mapped, Result.PublicEndPoint))
		{
			Result = Result with { NatType = NatType.Symmetric, PublicEndPoint = mapped };
			return;
		}

		_phase = new Phase.Test3(phase.Test3Remote);
		Send(Server, StunChange.Port);
	}

	private void HandleTest3(Phase.Test3 phase, StunResponse? response)
	{
		if (response is null)
		{
			Result = Result with { NatType = NatType.PortRestrictedCone };
		}
		else if (response.MappedAddress is { } mapped && Equals(response.Remote, phase.Remote))
		{
			Result = Result with { NatType = NatType.RestrictedCone, PublicEndPoint = mapped };
		}
		else
		{
			Result = Result with { NatType = NatType.UnsupportedServer };
		}
	}
}
