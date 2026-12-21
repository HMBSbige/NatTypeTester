# Stun.Net.Protocol

STUN message codecs, authentication, NAT discovery and server-side Binding support without network I/O.

## Build and handle a Binding request

```csharp
using System.Net;
using STUN.Enums;
using STUN.Messages;
using STUN.Server;

StunMessageBuilder builder = new();
builder.AddText(AttributeType.Software, "Example");
StunMessage request = builder.Build(fingerprint: true);

// TryParse expects exactly one datagram
if (!StunMessage.TryParse(request.Bytes.Span, out var message))
    return;

StunServer server = new();
IPEndPoint peer = IPEndPoint.Parse("198.51.100.1:50000"); // Source seen by the server
IPEndPoint local = IPEndPoint.Parse("192.0.2.1:3478");    // Destination of the datagram

// A null reply means the server discarded the request
if (server.Handle(message, peer, local) is { } reply)
{
    // Send reply.Message.Bytes from reply.SendFrom to reply.SendTo
    Console.WriteLine(reply.Message.GetAddress(AttributeType.XorMappedAddress)); // 198.51.100.1:50000
}
```

## Simulate address-dependent filtering

```csharp
using System.Net;
using STUN.Client;
using STUN.Server;

IPEndPoint primary = IPEndPoint.Parse("192.0.2.1:3478");
IPEndPoint other = IPEndPoint.Parse("192.0.2.2:3479"); // RFC 5780: different IP and port
IPEndPoint peer = IPEndPoint.Parse("198.51.100.1:50000");
IPEndPoint local = IPEndPoint.Parse("10.0.0.1:30000");

StunServer server = new();
Stun5389NatBehaviorDiscovery client = new(primary, StunTest.Filtering);

while (client.Request is { } request)
{
    // On UDP, send request.Message.Bytes to request.SendTo and reuse the same bytes for retries
    StunReply? reply = server.Handle(request.Message, peer, request.SendTo, other);

    // Simulate a NAT that allows a different source port but blocks a different source IP
    if (reply is null || !reply.SendFrom.Address.Equals(primary.Address))
    {
        client.HandleTimeout();
        continue;
    }

    // With a real transport, keep waiting on the original deadline if Receive returns false
    client.Receive(reply.Message, reply.SendFrom, local);
}

Console.WriteLine(client.Result.FilteringBehavior); // AddressDependent
```

## Decode a stream one frame at a time

```csharp
using System.Buffers;
using STUN.Messages;

// Simulate a read containing one complete frame and the start of the next
ReadOnlyMemory<byte> frame = new StunMessageBuilder().Build().Bytes;
byte[] data = [.. frame.Span, .. frame.Span[..8]];
ReadOnlySequence<byte> buffer = new(data);

// Decode advances the buffer past each complete message
while (!buffer.IsEmpty)
{
    OperationStatus status = StunMessage.Decode(ref buffer, out var message);
    if (status == OperationStatus.NeedMoreData)
        break; // Keep the remaining bytes for the next read
    if (message is null)
        throw new InvalidDataException("Invalid STUN frame");

    Console.WriteLine(message.Type);
}

Console.WriteLine(buffer.Length); // 8
```
