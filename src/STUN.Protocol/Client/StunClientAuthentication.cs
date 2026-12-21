using STUN.Enums;
using STUN.Messages;
using System.Net;
using System.Security.Authentication;

namespace STUN.Client;

internal enum AuthenticationResult
{
	Accepted,
	Retry,
	Ignore,
	InvalidIntegrity
}

internal sealed class StunClientAuthentication(StunCredential credential, IPEndPoint peer)
{
	private sealed record Challenge(byte[] Nonce, bool Anonymous, byte[] Offer, PasswordAlgorithm? Algorithm);

	private Challenge? _challenge;
	private bool _refreshed;
	private StunSigningKey _key = credential is StunCredential.ShortTerm shortTerm ? shortTerm.Key : default;

	public IPEndPoint Peer { get; } = peer;

	public StunMessage Build(StunMessageBuilder request, bool fingerprint)
	{
		if (credential is StunCredential.ShortTerm)
		{
			request.Add(AttributeType.Username, credential.Username);
		}
		else if (credential is StunCredential.LongTerm account && _challenge is { } challenge)
		{
			if (challenge.Anonymous)
			{
				request.Add(AttributeType.UserHash, account.UserHash);
			}
			else
			{
				request.Add(AttributeType.Username, account.Username);
			}

			request.Add(AttributeType.Realm, account.Realm);
			request.Add(AttributeType.Nonce, challenge.Nonce);
			if (challenge.Algorithm is { } algorithm)
			{
				request.Add(AttributeType.PasswordAlgorithms, challenge.Offer);
				request.Add(AttributeType.PasswordAlgorithm, [0, (byte)algorithm, 0, 0]);
			}
		}

		return _key.Build(request, fingerprint);
	}

	public AuthenticationResult Check(StunMessage response, int? error)
	{
		bool upgrade = false;
		if (credential is StunCredential.LongTerm account)
		{
			if (error is 401 or 438)
			{
				// RFC 8489 §9.2.4: a challenge may use either MAC with the previous key.
				if (response.Integrity is not StunIntegrity.None && !_key.WithIntegrity(StunIntegrity.Both).VerifyResponse(response))
				{
					return AuthenticationResult.InvalidIntegrity;
				}

				AcceptChallenge(account, response, error.Value);
				return AuthenticationResult.Retry;
			}

			upgrade = response.TryGetAttribute(AttributeType.PasswordAlgorithms, out _);
			if (error is 400 && response.Integrity is StunIntegrity.None ||
				!upgrade && response.TryGetAttribute(AttributeType.Nonce, out ReadOnlySpan<byte> nonce) &&
				StunNonce.TryReadFeatures(nonce, out StunSecurityFeatures features) && (features & StunSecurityFeatures.PasswordAlgorithms) is not 0)
			{
				return AuthenticationResult.Ignore;
			}
		}

		if (!_key.VerifyResponse(response))
		{
			return AuthenticationResult.InvalidIntegrity;
		}

		_key = _key.WithIntegrity(upgrade ? StunIntegrity.Sha256 : response.Integrity);
		_refreshed = false;
		return AuthenticationResult.Accepted;
	}

	private void AcceptChallenge(StunCredential.LongTerm account, StunMessage response, int error)
	{
		if (error is 401 ? _challenge is not null : _challenge is null || _refreshed)
		{
			throw new AuthenticationException($"STUN server rejected the credentials ({error}).");
		}

		if (!response.TryGetAttribute(AttributeType.Realm, out ReadOnlySpan<byte> realm) || !realm.SequenceEqual(account.Realm) ||
			!response.TryGetAttribute(AttributeType.Nonce, out ReadOnlySpan<byte> nonce) || nonce.Length is 0 or > 763 ||
			!StunNonce.TryReadFeatures(nonce, out StunSecurityFeatures features))
		{
			throw new AuthenticationException("STUN challenge has an unexpected realm or invalid nonce.");
		}

		bool anonymous = (features & StunSecurityFeatures.UsernameAnonymity) is not 0;
		bool offered = response.TryGetAttribute(AttributeType.PasswordAlgorithms, out ReadOnlySpan<byte> offer);
		PasswordAlgorithm? algorithm = PasswordAlgorithms.Select(offer);
		if (offered && algorithm is null || !offered && (features & StunSecurityFeatures.PasswordAlgorithms) is not 0)
		{
			throw new AuthenticationException("Missing or unsupported STUN password algorithms.");
		}

		if (_challenge is { } previous && (nonce.SequenceEqual(previous.Nonce) || previous.Anonymous && !anonymous || previous.Algorithm != algorithm))
		{
			throw new AuthenticationException("STUN nonce refresh reused a nonce or changed authentication policy.");
		}

		_challenge = new(nonce.ToArray(), anonymous, offer.ToArray(), algorithm);
		if (_key.Integrity is StunIntegrity.None)
		{
			_key = account.GetKey(algorithm);
		}
		_refreshed = error is 438;
	}
}
