# Stun.Net

A STUN client for NAT type discovery over UDP, TCP, TLS and DTLS, optionally through a SOCKS5 proxy.

- [RFC 3489](https://datatracker.ietf.org/doc/html/rfc3489) classic NAT type discovery
- [RFC 5389](https://datatracker.ietf.org/doc/html/rfc5389)/[RFC 8489](https://datatracker.ietf.org/doc/html/rfc8489) binding and [RFC 5780](https://datatracker.ietf.org/doc/html/rfc5780) mapping and filtering behavior discovery
- IPv4 and IPv6
- Trimming and NativeAOT compatible

## Usage

The clients take IP endpoints; resolve a host name with `Dns` first.

```csharp
using System.Net;
using STUN.Client;
using STUN.StunResult;

IPEndPoint server = IPEndPoint.Parse("192.0.2.1:3478");
IPEndPoint local = new(IPAddress.Any, 0);

// RFC 5780
await using StunClient5389UDP client = new(server, local);
StunResult5389 result = await client.QueryAsync();
Console.WriteLine($"{result.MappingBehavior}, {result.FilteringBehavior}, {result.PublicEndPoint}");

// RFC 3489
await using StunClient3489 classic = new(server, local);
ClassicStunResult classicResult = await classic.QueryAsync();
Console.WriteLine($"{classicResult.NatType}, {classicResult.PublicEndPoint}");
```

`progress` receives the partial result when a test starts and after each response.

### Transports and proxies

Proxies compose by wrapping. A wrapping proxy owns the proxy it wraps, while a client never disposes a proxy passed to it.

```csharp
using Socks5;
using STUN.Proxy;

// DTLS
await using DtlsProxy dtls = new(new NoneUdpProxy(local), "stun.example.com");
await using StunClient5389UDP dtlsClient = new(server, dtls);

// TCP, which cannot test filtering behavior
await using StunClient5389TCP tcpClient = new(server, local);

// TLS over SOCKS5
IPEndPoint socks5Server = IPEndPoint.Parse("192.0.2.2:1080");
using TlsTcpProxy tls = new(new Socks5TcpProxy(socks5Server, new Socks5Credential("user", "password")), "stun.example.com");
await using StunClient5389TCP tlsClient = new(server, local, tls);

// UDP over SOCKS5
await using Socks5UdpProxy socks5Udp = new(local, socks5Server);
await using StunClient5389UDP socks5Client = new(server, socks5Udp);
```

### Errors

- A request that gets no response within `ReceiveTimeout` counts as unanswered, and the result reports it.
- Canceling a test throws `OperationCanceledException`.
- A server certificate that fails validation throws `AuthenticationException`; pass `skipCertificateValidation: true` to skip it.
- Other failures to reach the server or the proxy throw.
