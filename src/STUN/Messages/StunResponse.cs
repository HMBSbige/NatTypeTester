using System.Net;

namespace STUN.Messages;

/// <summary>
/// Represents a STUN response containing the parsed message and the remote and local endpoints involved in the exchange.
/// </summary>
public sealed record StunResponse(StunMessage5389 Message, IPEndPoint Remote, IPEndPoint Local);
