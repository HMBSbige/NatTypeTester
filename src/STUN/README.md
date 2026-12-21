# Stun.Net

Discover NAT behavior over UDP, TCP, TLS or DTLS, directly or through SOCKS5.

## Discover NAT behavior over UDP

```csharp
using System.Net;
using STUN.Client;
using STUN.StunResult;

// Replace this address with a server that supports RFC 5780
IPEndPoint server = IPEndPoint.Parse("192.0.2.1:3478");
IPEndPoint local = new(IPAddress.Any, 0);
await using StunUdpClient client = new(local);

// Filtering requires plain UDP and runs first to avoid interference from mapping probes
StunResult5389 result = await client.QueryAsync(server);
Console.WriteLine($"Public endpoint: {result.PublicEndPoint}");
Console.WriteLine($"Mapping: {result.MappingBehavior}");
Console.WriteLine($"Filtering: {result.FilteringBehavior}");
```

## Get the public IP address and port

```csharp
using System.Net;
using STUN.Client;

IPEndPoint server = IPEndPoint.Parse("192.0.2.1:3478");
IPEndPoint local = new(IPAddress.Any, 0);
await using StunUdpClient client = new(local);

// Binding needs no RFC 5780 support, unlike StunTest.Mapping and StunTest.Filtering
var result = await client.QueryAsync(server, StunTest.Binding);
Console.WriteLine(result.PublicEndPoint);
```

## Detect the classic NAT type (RFC 3489)

```csharp
using System.Net;
using STUN.Client;
using STUN.StunResult;

// Classic discovery requires plain UDP and an RFC 3489 server
IPEndPoint server = IPEndPoint.Parse("192.0.2.1:3478");
IPEndPoint local = new(IPAddress.Any, 0);
await using StunUdpClient client = new(local);

ClassicStunResult result = await client.RunAsync(new Stun3489NatTypeDiscovery(server));
Console.WriteLine(result.NatType);
```

## Authenticate a Binding request

```csharp
using System.Net;
using STUN;
using STUN.Client;

IPEndPoint server = IPEndPoint.Parse("192.0.2.1:3478");
IPEndPoint local = new(IPAddress.Any, 0);
await using StunTcpClient client = new(local);

string password = Environment.GetEnvironmentVariable("STUN_PASSWORD")
    ?? throw new InvalidOperationException("Set STUN_PASSWORD");

StunClientOptions options = new()
{
    // The client only answers challenges for this realm
    Credential = new StunCredential.LongTerm("alice", password, "example.org")
};

var result = await client.QueryAsync(server, StunTest.Binding, options);
Console.WriteLine(result.PublicEndPoint);
```

## Use TLS through SOCKS5

```csharp
using System.Net;
using STUN.Client;
using STUN.Proxy;

IPEndPoint local = new(IPAddress.Any, 0);
IPEndPoint server = IPEndPoint.Parse("192.0.2.1:5349");
IPEndPoint proxy = IPEndPoint.Parse("192.0.2.2:1080");

// Use the STUN server's hostname for certificate validation, not the proxy's
const string host = "stun.example.org";

// Disposing the client also disposes the entire proxy chain
await using StunTcpClient tls = new(local, new TlsTcpProxy(new Socks5TcpProxy(proxy), host));
Console.WriteLine((await tls.QueryAsync(server, StunTest.Binding)).PublicEndPoint);
```

## Connect directly over DTLS

```csharp
using System.Net;
using STUN.Client;
using STUN.Proxy;

IPEndPoint local = new(IPAddress.Any, 0);
IPEndPoint server = IPEndPoint.Parse("192.0.2.1:5349");
const string host = "stun.example.org";

await using StunUdpClient dtls = new(new DtlsProxy(new NoneUdpProxy(local), host));
Console.WriteLine((await dtls.QueryAsync(server, StunTest.Binding)).PublicEndPoint);
```
