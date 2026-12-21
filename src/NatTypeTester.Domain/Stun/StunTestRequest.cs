namespace NatTypeTester.Domain.Stun;

// LocalEndPoint 为 null 时，自动选择本地 IP 和端口
public sealed record StunTestRequest(HostEndpoint Server, ProxySettings? Proxy, IPEndPoint? LocalEndPoint, bool SkipCertificateValidation);
