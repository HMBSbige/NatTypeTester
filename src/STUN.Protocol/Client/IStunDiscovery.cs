using STUN.Enums;
using STUN.Messages;
using System.Net;

namespace STUN.Client;

/// <summary>Describes one STUN discovery without performing network I/O.</summary>
/// <typeparam name="TResult">The result accumulated across transactions.</typeparam>
/// <remarks>
/// Keep the same local endpoint throughout discovery. Send each <see cref="Request"/> and pass replies to
/// <see cref="Receive"/> until one is accepted or the deadline expires. On expiry, call <see cref="HandleTimeout"/>.
/// Read <see cref="Request"/> again after each transaction.
/// </remarks>
public interface IStunDiscovery<out TResult>
{
	/// <summary>The transport the caller must use for this discovery.</summary>
	StunTransport Transport { get; }

	/// <summary>The current result, final when <see cref="Request"/> is <see langword="null"/>.</summary>
	TResult Result { get; }

	/// <summary>The pending request, or <see langword="null"/> when discovery is complete. Retransmit the same bytes on datagram loss.</summary>
	StunRequest? Request { get; }

	/// <summary>Checks whether a decoded reply belongs to the pending transaction and advances discovery if accepted.</summary>
	/// <param name="message">The reply received from the network.</param>
	/// <param name="remote">The actual source of the reply, which may differ from the request destination.</param>
	/// <param name="local">The local address and port that received the reply, not a wildcard binding.</param>
	/// <returns><see langword="true"/> if the transaction ended; otherwise keep waiting without resetting its deadline.</returns>
	bool Receive(StunMessage message, IPEndPoint remote, IPEndPoint local);

	/// <summary>Ends the transaction without a reply when its deadline expires or the transport fails.</summary>
	/// <remarks>Do not call this between retransmissions of the same request.</remarks>
	void HandleTimeout();
}
