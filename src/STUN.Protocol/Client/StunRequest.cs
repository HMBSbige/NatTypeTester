using STUN.Messages;
using System.Net;

namespace STUN.Client;

/// <summary>A STUN request ready for transmission.</summary>
/// <param name="Message">The encoded request, including its transaction ID.</param>
/// <param name="SendTo">The server endpoint for this transaction, which may change between probes.</param>
public sealed record StunRequest(StunMessage Message, IPEndPoint SendTo);
