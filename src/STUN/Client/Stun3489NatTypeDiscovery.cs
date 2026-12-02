using STUN.Enums;
using STUN.Messages;
using STUN.StunResult;
using System.Net;

namespace STUN.Client;

/// <summary>
/// Implements the classic NAT type discovery algorithm as defined in RFC 3489 Section 10.1.
/// This is a pure state machine that produces <see cref="StunDiscoveryAction"/> steps
/// and consumes <see cref="StunResponse"/> results to determine the NAT type.
/// </summary>
public sealed class Stun3489NatTypeDiscovery(IPEndPoint server) : IStunDiscovery<ClassicStunResult>
{
	/// <summary>
	/// The result so far, replaced by a new instance at each step.
	/// </summary>
	public ClassicStunResult Result { get; private set; } = new();

	private closed record Phase
	{
		public sealed record Test1 : Phase;

		public sealed record Test2(IPEndPoint Test1Remote, IPEndPoint MappedAddress1, IPEndPoint ChangedAddress) : Phase;

		public sealed record Test1_2(IPEndPoint Test1Remote, IPEndPoint MappedAddress1) : Phase;

		public sealed record Test3(IPEndPoint Test1Remote, IPEndPoint MappedAddress1) : Phase;

		public sealed record Done : Phase;
	}

	private Phase _phase = new Phase.Test1();

	/// <summary>
	/// Starts the discovery and returns the first action to send.
	/// </summary>
	public StunDiscoveryAction CreateQuery()
	{
		_phase = new Phase.Test1();
		return Request(server);
	}

	/// <summary>
	/// Advances the discovery with <paramref name="response"/>, which is <see langword="null"/> when the request got no response,
	/// and returns the next action to send, or <see langword="null"/> when the discovery is done.
	/// </summary>
	public StunDiscoveryAction? GotResponse(StunResponse? response)
	{
		return _phase switch
		{
			Phase.Test1 => HandleTest1(response),
			Phase.Test2 phase => HandleTest2(phase, response),
			Phase.Test1_2 phase => HandleTest1_2(phase, response),
			Phase.Test3 phase => HandleTest3(phase, response),
			Phase.Done => null
		};
	}

	private StunDiscoveryAction? HandleTest1(StunResponse? response)
	{
		if (response is null)
		{
			Result = Result with { NatType = NatType.UdpBlocked };
			_phase = new Phase.Done();
			return null;
		}

		IPEndPoint? mappedAddress1 = response.Message.GetMappedAddress();
		IPEndPoint? changedAddress = response.Message.GetChangedAddress();

		Result = Result with { PublicEndPoint = mappedAddress1, LocalEndPoint = response.Local };

		// CHANGED-ADDRESS 与响应来源同 IP 或同端口时，无法做 test II/III
		if (mappedAddress1 is null || changedAddress is null
									|| Equals(changedAddress.Address, response.Remote.Address)
									|| changedAddress.Port == response.Remote.Port)
		{
			Result = Result with { NatType = NatType.UnsupportedServer };
			_phase = new Phase.Done();
			return null;
		}

		_phase = new Phase.Test2(response.Remote, mappedAddress1, changedAddress);
		return Request(server, changeIp: true, changePort: true);
	}

	private StunDiscoveryAction? HandleTest2(Phase.Test2 phase, StunResponse? response)
	{
		IPEndPoint? mappedAddress2 = response?.Message.GetMappedAddress();

		if (response is not null)
		{
			// test II 的响应必须同时换了 IP 和端口
			if (Equals(phase.Test1Remote.Address, response.Remote.Address) || phase.Test1Remote.Port == response.Remote.Port)
			{
				Result = Result with { NatType = NatType.UnsupportedServer, PublicEndPoint = mappedAddress2 };
				_phase = new Phase.Done();
				return null;
			}
		}

		if (Equals(phase.MappedAddress1, Result.LocalEndPoint))
		{
			Result = response is null
				? Result with { NatType = NatType.SymmetricUdpFirewall, PublicEndPoint = phase.MappedAddress1 }
				: Result with { NatType = NatType.OpenInternet, PublicEndPoint = mappedAddress2 };
			_phase = new Phase.Done();
			return null;
		}

		if (response is not null)
		{
			Result = Result with { NatType = NatType.FullCone, PublicEndPoint = mappedAddress2 };
			_phase = new Phase.Done();
			return null;
		}

		_phase = new Phase.Test1_2(phase.Test1Remote, phase.MappedAddress1);
		return Request(phase.ChangedAddress);
	}

	private StunDiscoveryAction? HandleTest1_2(Phase.Test1_2 phase, StunResponse? response)
	{
		IPEndPoint? mappedAddress12 = response?.Message.GetMappedAddress();

		if (mappedAddress12 is null)
		{
			Result = Result with { NatType = NatType.Unknown };
			_phase = new Phase.Done();
			return null;
		}

		if (!Equals(mappedAddress12, phase.MappedAddress1))
		{
			Result = Result with { NatType = NatType.Symmetric, PublicEndPoint = mappedAddress12 };
			_phase = new Phase.Done();
			return null;
		}

		_phase = new Phase.Test3(phase.Test1Remote, phase.MappedAddress1);
		return Request(server, changePort: true);
	}

	private StunDiscoveryAction? HandleTest3(Phase.Test3 phase, StunResponse? response)
	{
		if (response is not null)
		{
			IPEndPoint? mappedAddress3 = response.Message.GetMappedAddress();

			if (mappedAddress3 is not null
				&& Equals(response.Remote.Address, phase.Test1Remote.Address)
				&& response.Remote.Port != phase.Test1Remote.Port)
			{
				Result = Result with { NatType = NatType.RestrictedCone, PublicEndPoint = mappedAddress3 };
				_phase = new Phase.Done();
				return null;
			}
		}

		Result = Result with { NatType = NatType.PortRestrictedCone, PublicEndPoint = phase.MappedAddress1 };
		_phase = new Phase.Done();
		return null;
	}

	// RFC 3489 的请求不带 magic cookie
	private static StunDiscoveryAction Request(IPEndPoint sendTo, bool changeIp = false, bool changePort = false)
	{
		StunMessage5389 message = new()
		{
			StunMessageType = StunMessageType.BindingRequest,
			MagicCookie = 0,
			Attributes = changeIp || changePort ? [StunAttribute.ChangeRequest(changeIp, changePort)] : []
		};
		return new StunDiscoveryAction(message, sendTo);
	}
}
