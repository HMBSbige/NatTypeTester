using STUN.Messages;
using System.Net;

namespace STUN.Client;

/// <summary>
/// Represents a STUN discovery action to be sent, consisting of a message and a target endpoint.
/// </summary>
public sealed record StunDiscoveryAction(StunMessage5389 Message, IPEndPoint SendTo);
