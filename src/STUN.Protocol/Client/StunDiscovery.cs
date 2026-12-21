using STUN.Enums;
using STUN.Messages;
using System.Net;
using System.Security.Authentication;

namespace STUN.Client;

/// <summary>Tracks Binding transactions for the built-in NAT discovery algorithms.</summary>
/// <typeparam name="TResult">The result produced by the algorithm.</typeparam>
/// <remarks>Implement <see cref="IStunDiscovery{TResult}"/> directly for a custom algorithm.</remarks>
public abstract class StunDiscovery<TResult> : IStunDiscovery<TResult>
{
	private readonly bool _classic;
	private readonly bool _fingerprint;
	private readonly StunCredential? _credential;
	private StunClientAuthentication? _authentication;
	private bool _invalidIntegrity;

	private protected StunDiscovery(IPEndPoint server, TResult initial, StunClientOptions? options = null, StunTransport transport = StunTransport.Udp, bool classic = false)
	{
		ArgumentNullException.ThrowIfNull(server);
		if (!Enum.IsDefined(transport))
		{
			throw new ArgumentOutOfRangeException(nameof(transport));
		}

		Server = server;
		Result = initial;
		Transport = transport;
		_classic = classic;
		_fingerprint = options is { Fingerprint: true };
		_credential = options?.Credential;
		Send(server);
	}

	private protected IPEndPoint Server { get; }

	/// <inheritdoc/>
	public StunTransport Transport { get; }

	/// <inheritdoc/>
	public TResult Result { get; private protected set; }

	/// <inheritdoc/>
	public StunRequest? Request { get; private set; }

	/// <inheritdoc/>
	/// <exception cref="ArgumentNullException">The message or either endpoint is <see langword="null"/>.</exception>
	/// <exception cref="AuthenticationException">The server rejected the credentials, the challenge was invalid, or a stream reply failed integrity verification.</exception>
	public bool Receive(StunMessage message, IPEndPoint remote, IPEndPoint local)
	{
		ArgumentNullException.ThrowIfNull(message);
		ArgumentNullException.ThrowIfNull(remote);
		ArgumentNullException.ThrowIfNull(local);
		if (Request is not { } pending || message.Type is not (StunMessageType.BindingResponse or StunMessageType.BindingErrorResponse) ||
			!pending.Message.TransactionId.SequenceEqual(message.TransactionId) || _fingerprint && !message.HasFingerprint)
		{
			return false;
		}

		bool failed = message.Type is StunMessageType.BindingErrorResponse;
		bool unknownAttribute = HasUnknownRequiredAttribute(message);
		int? error = failed && !unknownAttribute ? message.ErrorCode : null;
		if (error is 401 or 438 && !remote.Equals(pending.SendTo))
		{
			return false;
		}

		Request = null;
		AuthenticationResult? authentication = _authentication?.Check(message, error);
		if (authentication is AuthenticationResult.Retry)
		{
			Send(pending.SendTo, pending.Message.ChangeRequest ?? StunChange.None);
			return true;
		}

		if (authentication is AuthenticationResult.Ignore or AuthenticationResult.InvalidIntegrity)
		{
			_invalidIntegrity |= authentication is AuthenticationResult.InvalidIntegrity;
			if (_invalidIntegrity && Transport is StunTransport.Tcp)
			{
				throw new AuthenticationException("STUN response failed integrity verification.");
			}

			Request = pending;
			return false;
		}

		if (error is 401 or 438)
		{
			throw new AuthenticationException($"STUN server requires valid credentials ({error}).");
		}

		failed |= unknownAttribute;
		IPEndPoint? mapped = failed ? null : message.GetAddress(_classic ? AttributeType.MappedAddress : AttributeType.XorMappedAddress);
		IPEndPoint? other = failed ? null : message.GetAddress(_classic ? AttributeType.ChangedAddress : AttributeType.OtherAddress);
		Advance(new StunResponse(remote, local, mapped, other, failed));
		return true;
	}

	private static bool HasUnknownRequiredAttribute(StunMessage message)
	{
		foreach (StunAttribute attribute in message.Attributes)
		{
			if ((ushort)attribute.Type < 0x8000 && !Enum.IsDefined(attribute.Type))
			{
				return true;
			}
		}

		return false;
	}

	/// <inheritdoc/>
	/// <exception cref="AuthenticationException">A datagram failed integrity verification and no valid reply arrived before the deadline.</exception>
	public void HandleTimeout()
	{
		if (Request is null)
		{
			return;
		}

		Request = null;
		if (_invalidIntegrity)
		{
			throw new AuthenticationException("STUN response failed integrity verification.");
		}

		Advance(null);
	}

	private protected abstract void Advance(StunResponse? response);

	private protected void Send(IPEndPoint destination, StunChange change = StunChange.None)
	{
		StunMessageBuilder builder = _classic ? StunMessageBuilder.CreateClassicRequest() : new();
		if (change is not StunChange.None)
		{
			builder.AddChangeRequest(change);
		}

		if (_credential is not null && !destination.Equals(_authentication?.Peer))
		{
			_authentication = new(_credential, destination);
		}

		_invalidIntegrity = false;
		StunMessage message = _authentication?.Build(builder, _fingerprint) ?? builder.Build(fingerprint: _fingerprint);
		Request = new StunRequest(message, destination);
	}
}

internal sealed record StunResponse(IPEndPoint Remote, IPEndPoint Local, IPEndPoint? MappedAddress, IPEndPoint? OtherAddress, bool Failed)
{
	public IPEndPoint? MappingFor(IPEndPoint? originalLocal)
	{
		return Local.Equals(originalLocal) ? MappedAddress : null;
	}
}
