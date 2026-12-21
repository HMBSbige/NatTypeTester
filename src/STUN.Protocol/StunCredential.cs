using STUN.Enums;
using STUN.Messages;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using static STUN.Messages.StunWire;

namespace STUN;

/// <summary>Credentials for authenticating STUN messages on the client or server.</summary>
/// <remarks>Prepare the username, password and realm with the OpaqueString profile (RFC 8265 §4.2) before use.</remarks>
public closed class StunCredential
{
	private StunCredential(string username)
	{
		ArgumentException.ThrowIfNullOrEmpty(username);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(Utf8.GetByteCount(username), 509, nameof(username));
		Username = Utf8.GetBytes(username);
	}

	internal byte[] Username { get; }

	/// <summary>Authenticates the first request with a shared secret, without a server challenge.</summary>
	public sealed class ShortTerm : StunCredential
	{
		internal StunSigningKey Key { get; }

		/// <summary>Creates short-term credentials for a previously agreed username and password.</summary>
		/// <param name="username">The STUN username, at most 508 UTF-8 bytes.</param>
		/// <param name="password">The shared secret used as the message integrity key.</param>
		/// <param name="integrity">Use both algorithms unless the peers agreed on one in advance.</param>
		/// <exception cref="ArgumentNullException">The username or password is <see langword="null"/>.</exception>
		/// <exception cref="ArgumentException">The username or password is empty.</exception>
		/// <exception cref="ArgumentOutOfRangeException">The username is too long, or <paramref name="integrity"/> is <see cref="StunIntegrity.None"/> or contains unknown flags.</exception>
		public ShortTerm(string username, string password, StunIntegrity integrity = StunIntegrity.Both) : base(username)
		{
			ArgumentException.ThrowIfNullOrEmpty(password);
			if (integrity is not (StunIntegrity.Sha1 or StunIntegrity.Sha256 or StunIntegrity.Both))
			{
				throw new ArgumentOutOfRangeException(nameof(integrity));
			}

			Key = new(Utf8.GetBytes(password), integrity);
		}
	}

	/// <summary>Authenticates requests through a server challenge for a specific realm.</summary>
	public sealed class LongTerm : StunCredential
	{
		private readonly byte[] _md5;
		private readonly byte[] _sha256;

		internal byte[] Realm { get; }
		internal byte[] UserHash { get; }

		/// <summary>Derives the account keys without retaining the cleartext password.</summary>
		/// <param name="username">The STUN username, at most 508 UTF-8 bytes.</param>
		/// <param name="password">The password for this account and realm.</param>
		/// <param name="realm">The exact realm to advertise or accept in challenges, at most 127 Unicode scalar values.</param>
		/// <exception cref="ArgumentNullException">The username, password or realm is <see langword="null"/>.</exception>
		/// <exception cref="ArgumentException">The username, password or realm is empty.</exception>
		/// <exception cref="ArgumentOutOfRangeException">The username or realm exceeds its length limit.</exception>
		[SuppressMessage("Security", "CA5351", Justification = "RFC 8489 §9.2.2 requires MD5 for peers without PASSWORD-ALGORITHMS.")]
		public LongTerm(string username, string password, string realm) : base(username)
		{
			ArgumentException.ThrowIfNullOrEmpty(password);
			ArgumentException.ThrowIfNullOrEmpty(realm);
			CheckTextLength(realm, nameof(realm));

			Realm = Utf8.GetBytes(realm);
			int userRealmLength = Username.Length + 1 + Realm.Length;
			byte[] input = new byte[userRealmLength + 1 + Utf8.GetByteCount(password)];
			Username.CopyTo(input, 0);
			input[Username.Length] = (byte)':';
			Realm.CopyTo(input, Username.Length + 1);
			UserHash = SHA256.HashData(input.AsSpan(0, userRealmLength));
			input[userRealmLength] = (byte)':';

			try
			{
				Utf8.GetBytes(password, input.AsSpan(userRealmLength + 1));
				_sha256 = SHA256.HashData(input);
				_md5 = MD5.HashData(input);
			}
			finally
			{
				CryptographicOperations.ZeroMemory(input);
			}
		}

		internal StunSigningKey GetKey(PasswordAlgorithm? algorithm)
		{
			return new(algorithm is PasswordAlgorithm.Sha256 ? _sha256 : _md5,
				algorithm is null ? StunIntegrity.Sha1 : StunIntegrity.Sha256);
		}
	}
}

internal readonly struct StunSigningKey(byte[] key, StunIntegrity integrity)
{
	public StunIntegrity Integrity { get; } = integrity;

	public StunSigningKey WithIntegrity(StunIntegrity algorithm)
	{
		return new(key, algorithm);
	}

	public StunMessage Build(StunMessageBuilder builder, bool fingerprint)
	{
		return builder.Build(Integrity, key, fingerprint);
	}

	public bool VerifyRequest(StunMessage request)
	{
		return request.VerifyIntegrity(key, request.PreferredIntegrity);
	}

	public bool VerifyResponse(StunMessage response)
	{
		return response.Integrity is StunIntegrity.Sha1 or StunIntegrity.Sha256 &&
			(Integrity & response.Integrity) is not 0 && response.VerifyIntegrity(key, response.Integrity);
	}
}
