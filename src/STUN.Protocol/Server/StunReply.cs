using STUN.Messages;
using System.Net;

namespace STUN.Server;

/// <summary>A STUN response and its routing instructions.</summary>
/// <param name="Message">The encoded success or error response.</param>
/// <param name="SendFrom">The local endpoint to send from, accounting for CHANGE-REQUEST.</param>
/// <param name="SendTo">The client endpoint to send to, accounting for RESPONSE-PORT.</param>
public sealed record StunReply(StunMessage Message, IPEndPoint SendFrom, IPEndPoint SendTo);
