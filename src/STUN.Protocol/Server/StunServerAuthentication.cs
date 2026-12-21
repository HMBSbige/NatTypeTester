using STUN.Enums;
using STUN.Messages;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;

namespace STUN.Server;

internal sealed class StunServerAuthentication(StunCredential credential, TimeProvider timeProvider)
{
	private readonly StunNonce? _nonces = credential is StunCredential.LongTerm ? new(timeProvider) : null;

	public StunMessage? Authenticate(StunMessage request, IPEndPoint remote, bool fingerprint, out StunSigningKey signingKey)
	{
		signingKey = default;
		if (request.IsClassic)
		{
			return Error(400, "Bad Request");
		}

		bool hasUsername = request.TryGetAttribute(AttributeType.Username, out ReadOnlySpan<byte> username);
		bool hasUserHash = request.TryGetAttribute(AttributeType.UserHash, out ReadOnlySpan<byte> userHash);
		if (credential is StunCredential.ShortTerm shortTerm)
		{
			if (!hasUsername || hasUserHash || request.Integrity is StunIntegrity.None)
			{
				return Error(400, "Bad Request");
			}

			if (!username.SequenceEqual(shortTerm.Username) || (shortTerm.Key.Integrity & request.PreferredIntegrity) is 0 || !shortTerm.Key.VerifyRequest(request))
			{
				return Error(401, "Unauthenticated");
			}

			signingKey = shortTerm.Key.WithIntegrity(request.PreferredIntegrity);
			return null;
		}

		if (credential is not StunCredential.LongTerm longTerm || _nonces is null)
		{
			throw new UnreachableException();
		}

		if (request.Integrity is StunIntegrity.None)
		{
			return Challenge();
		}

		if (hasUsername == hasUserHash ||
			!request.TryGetAttribute(AttributeType.Realm, out ReadOnlySpan<byte> realm) ||
			!request.TryGetAttribute(AttributeType.Nonce, out ReadOnlySpan<byte> nonce) ||
			!PasswordAlgorithms.TryReadSelection(request, out PasswordAlgorithm? algorithmId))
		{
			return Error(400, "Bad Request");
		}

		StunSigningKey key = longTerm.GetKey(algorithmId);
		if (!realm.SequenceEqual(longTerm.Realm) ||
			!(hasUsername ? username.SequenceEqual(longTerm.Username) : CryptographicOperations.FixedTimeEquals(userHash, longTerm.UserHash)) ||
			!key.VerifyRequest(request))
		{
			return Challenge();
		}

		if (!_nonces.IsValid(remote, nonce))
		{
			return Challenge(key);
		}

		signingKey = key;
		return null;

		StunMessage Error(int code, string reason)
		{
			StunMessageBuilder response = new(StunMessageType.BindingErrorResponse, request.TransactionId);
			response.AddError(code, reason);
			return response.Build(fingerprint: fingerprint);
		}

		StunMessage Challenge(StunSigningKey previousKey = default)
		{
			bool stale = previousKey.Integrity is not StunIntegrity.None;
			StunMessageBuilder response = new(StunMessageType.BindingErrorResponse, request.TransactionId);
			response.AddError(stale ? 438 : 401, stale ? "Stale Nonce" : "Unauthenticated");
			response.Add(AttributeType.Realm, longTerm.Realm);
			_nonces.AddTo(response, remote);
			response.Add(AttributeType.PasswordAlgorithms, PasswordAlgorithms.Supported);
			return previousKey.Build(response, fingerprint);
		}
	}
}
