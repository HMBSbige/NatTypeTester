namespace NatTypeTester.Domain.Stun;

// LocalEndPoint 为 null 时按服务器解析出的地址族绑定任意地址
public sealed record StunTestRequest(HostEndpoint Server, ProxySettings? Proxy, IPEndPoint? LocalEndPoint, bool SkipCertificateValidation);
