using CryptoBase.X509;
using Tls;

namespace STUN.Proxy;

internal static class StunTlsOptions
{
	public static TOptions Create<TOptions>(string targetHost, bool skipCertificateValidation) where TOptions : TlsClientOptionsBase, new()
	{
		return new TOptions
		{
			TargetHost = targetHost,
			AllowLegacyMainSecret = true,
			CertificateValidator = skipCertificateValidation ? InsecureCertificateValidator.Instance : null
		};
	}

	private sealed class InsecureCertificateValidator : ICertificateValidator
	{
		public static InsecureCertificateValidator Instance { get; } = new();

		public ValueTask<CertificateValidationResult> ValidateAsync(CertificateValidationContext context, CancellationToken cancellationToken = default)
		{
			// 不返回证书路径，否则即使信任证书本身，TLS 库仍会检查路径上的密钥强度。
			return ValueTask.FromResult(CertificateValidationResult.Valid);
		}
	}
}
