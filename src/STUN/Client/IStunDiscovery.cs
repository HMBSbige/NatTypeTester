using STUN.Messages;

namespace STUN.Client;

internal interface IStunDiscovery<out TResult>
{
	TResult Result { get; }

	StunDiscoveryAction? GotResponse(StunResponse? response);
}
