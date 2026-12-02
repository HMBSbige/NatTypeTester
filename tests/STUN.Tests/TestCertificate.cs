using CryptoBase.Abstractions.Signatures;
using CryptoBase.Signatures.Ecdsa;
using CryptoBase.X509;
using System.Security.Cryptography.X509Certificates;
using Tls;

namespace STUN.Tests;

/// <summary>
/// A self-signed certificate for the test servers, made and signed in managed code, so that no platform key store is involved.
/// </summary>
public sealed class TestCertificate : IDisposable
{
	private readonly EcdsaP256 _key = EcdsaP256.GenerateKey();

	public TlsCertificateContext Context { get; }

	public TestCertificate()
	{
		SubjectAlternativeNameBuilder names = new();
		names.AddDnsName(@"localhost");

		CertificateBuilder builder = new(new X500DistinguishedName(@"CN=localhost").RawData)
		{
			Extensions = { new CertificateExtension(CertificateExtension.SubjectAlternativeName, false, names.Build().RawData) }
		};

		DateTimeOffset now = DateTimeOffset.UtcNow;
		Context = TlsCertificateContext.Create([builder.CreateSelfSigned(_key, SignatureAlgorithm.EcdsaSha256, now.AddDays(-1), now.AddDays(1))], _key);
	}

	public void Dispose()
	{
		_key.Dispose();
	}
}
