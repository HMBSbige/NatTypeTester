using CryptoBase.X509;

namespace STUN.Proxy;

// 返回不带路径的 Valid，库就不检查链上的算法和密钥强度，等于完全不校验；
// 返回以证书自身为信任锚的路径虽然也能通过，但库仍会拒绝其中的弱密钥
internal sealed class InsecureCertificateValidator : ICertificateValidator
{
	public static InsecureCertificateValidator Instance { get; } = new();

	public ValueTask<CertificateValidationResult> ValidateAsync(CertificateValidationContext context, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(CertificateValidationResult.Valid);
	}
}
