using STUN.Enums;
using STUN.Messages;
using System.Buffers.Binary;
using System.Net;

namespace STUN.Server;

/// <summary>Handles STUN Binding requests without opening sockets or sending replies.</summary>
/// <param name="credential">The account to authenticate. Leave this <see langword="null"/> for unauthenticated or classic STUN requests.</param>
/// <param name="timeProvider">The clock used to issue and expire long-term authentication nonces. Defaults to <see cref="TimeProvider.System"/>.</param>
/// <remarks>Reuse the same instance across requests. A long-term nonce is valid only for the issuing instance and the original client endpoint.</remarks>
public sealed class StunServer(StunCredential? credential = null, TimeProvider? timeProvider = null)
{
	private readonly StunServerAuthentication? _authentication = credential is null ? null : new(credential, timeProvider ?? TimeProvider.System);

	/// <summary>Requires FINGERPRINT on requests. Modern STUN replies include it whenever the request does, even if this setting is disabled.</summary>
	public bool Fingerprint { get; init; }

	/// <summary>Builds a Binding response and selects the endpoints to use when sending it.</summary>
	/// <param name="request">The decoded message received from the client.</param>
	/// <param name="remote">The client's source address and port as observed by the server.</param>
	/// <param name="local">The address and port that received the request, not a wildcard binding.</param>
	/// <param name="other">
	/// For RFC 5780, listen on two IP addresses with the same two ports on each. Pass the endpoint
	/// whose IP address and port both differ from <paramref name="local"/>. Omit it for basic Binding.
	/// </param>
	/// <param name="transport">The incoming transport. Use <see cref="StunTransport.Tcp"/> for TLS over TCP.</param>
	/// <returns>A success or error reply, or <see langword="null"/> to discard the message without replying.</returns>
	/// <remarks>Only successful plain UDP responses may change endpoints. For TCP, TLS or DTLS, reply on the same connection or association.</remarks>
	/// <exception cref="ArgumentNullException"><paramref name="request"/>, <paramref name="remote"/> or <paramref name="local"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="transport"/> is not a defined value.</exception>
	public StunReply? Handle(StunMessage request, IPEndPoint remote, IPEndPoint local, IPEndPoint? other = null, StunTransport transport = StunTransport.Udp)
	{
		ArgumentNullException.ThrowIfNull(request);
		ArgumentNullException.ThrowIfNull(remote);
		ArgumentNullException.ThrowIfNull(local);
		if (!Enum.IsDefined(transport))
		{
			throw new ArgumentOutOfRangeException(nameof(transport));
		}

		if (request.Type is not StunMessageType.BindingRequest)
		{
			return null;
		}

		StunSigningKey signingKey = default;
		bool fingerprint = !request.IsClassic && (Fingerprint || request.HasFingerprint);
		// RFC 8489 §11 rejects classic STUN over DTLS before applying STUN usage rules.
		if (request.IsClassic && transport is StunTransport.Dtls)
		{
			return Error(500, "Server Error");
		}

		if (Fingerprint && !request.HasFingerprint)
		{
			return null;
		}

		if (_authentication?.Authenticate(request, remote, fingerprint, out signingKey) is { } rejection)
		{
			return new(rejection, local, remote);
		}

		if (!StunEndpoints.IsAlternate(local, other))
		{
			other = null;
		}

		SortedSet<ushort>? unknown = null;
		StunChange? change = null;
		int? port = null;
		bool padding = false;
		foreach (StunAttribute attribute in request.Attributes)
		{
			switch (attribute.Type)
			{
				case AttributeType.ChangeRequest when transport is StunTransport.Udp && other is not null:
					if (StunWire.ReadChangeRequest(attribute.Value) is not { } flags || change is not null && change != flags)
					{
						return Error(400, "Bad Request");
					}

					change = flags;
					break;
				case AttributeType.ResponsePort when transport is StunTransport.Udp:
					int requested = attribute.Value.Length is 4 ? BinaryPrimitives.ReadUInt16BigEndian(attribute.Value) : 0;
					if (requested is 0 || port is not null && port != requested)
					{
						return Error(400, "Bad Request");
					}

					port = requested;
					break;
				case AttributeType.Padding when transport is StunTransport.Udp:
					padding = true;
					break;
				case AttributeType.ChangeRequest or AttributeType.ResponsePort or AttributeType.Padding:
				case AttributeType.ResponseAddress or AttributeType.Password:
				case var type when (ushort)type < 0x8000 && !Enum.IsDefined(type):
					unknown ??= [];
					unknown.Add((ushort)attribute.Type);
					break;
			}
		}

		if (unknown is not null)
		{
			return Error(420, "Unknown Attribute", unknown);
		}
		if (padding && port is not null)
		{
			return Error(400, "Bad Request");
		}

		IPEndPoint source = other is not null && change is { } requestedChange ? StunEndpoints.Change(local, other, requestedChange) : local;
		IPEndPoint destination = port is { } target ? new(remote.Address, target) : remote;
		StunMessageBuilder response = new(StunMessageType.BindingResponse, request.TransactionId);
		if (!request.IsClassic)
		{
			response.AddAddress(AttributeType.XorMappedAddress, remote);
		}
		if (request.IsClassic || other is not null || padding || port is not null)
		{
			response.AddAddress(AttributeType.MappedAddress, remote);
			response.AddAddress(request.IsClassic ? AttributeType.SourceAddress : AttributeType.ResponseOrigin, source);
			if (other is not null)
			{
				// RFC 5780 §6.1: OTHER-ADDRESS is relative to the request, not the chosen response source.
				response.AddAddress(request.IsClassic ? AttributeType.ChangedAddress : AttributeType.OtherAddress, other);
			}
		}
		if (padding)
		{
			// Without an interface MTU, limit padding to the request size and the IPv4 UDP payload limit.
			response.PadTo(Math.Min(request.Bytes.Length, 65507), signingKey.Integrity, fingerprint);
		}

		return new(signingKey.Build(response, fingerprint), source, destination);

		StunReply Error(int code, string reason, SortedSet<ushort>? attributes = null)
		{
			StunMessageBuilder builder = new(StunMessageType.BindingErrorResponse, request.TransactionId);
			builder.AddError(code, reason);
			if (attributes is not null)
			{
				builder.AddUnknownAttributes(attributes);
			}

			return new(signingKey.Build(builder, fingerprint), local, remote);
		}
	}
}
