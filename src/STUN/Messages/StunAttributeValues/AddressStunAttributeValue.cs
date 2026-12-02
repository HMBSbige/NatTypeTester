using STUN.Enums;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;

namespace STUN.Messages.StunAttributeValues;

/// <summary>
/// The value of MAPPED-ADDRESS and the other plain address attributes:
/// RESPONSE-ADDRESS, SOURCE-ADDRESS, CHANGED-ADDRESS, REFLECTED-FROM and OTHER-ADDRESS.
/// https://datatracker.ietf.org/doc/html/rfc5389#section-15.1
/// </summary>
public sealed class AddressStunAttributeValue : IStunAttributeValue
{
	private const int HeaderLength = 4;

	/// <summary>
	/// An IPv4 or IPv6 endpoint.
	/// </summary>
	/// <exception cref="ArgumentException">The endpoint is neither IPv4 nor IPv6.</exception>
	public required IPEndPoint EndPoint
	{
		get;
		init => field = ValidateEndPoint(value);
	}

	/// <inheritdoc />
	public int Length => GetLength(EndPoint);

	/// <inheritdoc />
	public int WriteTo(Span<byte> buffer)
	{
		int length = Length;
		ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, length, nameof(buffer));

		WriteHeader(buffer, EndPoint, (ushort)EndPoint.Port);
		EndPoint.Address.TryWriteBytes(buffer.Slice(HeaderLength), out _);

		return length;
	}

	internal static bool TryParse(ReadOnlySpan<byte> buffer, [NotNullWhen(true)] out AddressStunAttributeValue? value)
	{
		if (!HasValidFamilyAndLength(buffer))
		{
			value = null;
			return false;
		}

		ushort port = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(2));
		value = new AddressStunAttributeValue { EndPoint = new IPEndPoint(new IPAddress(buffer.Slice(HeaderLength)), port) };
		return true;
	}

	internal static IPEndPoint ValidateEndPoint(IPEndPoint endPoint)
	{
		ArgumentNullException.ThrowIfNull(endPoint);

		if (endPoint.AddressFamily is not (AddressFamily.InterNetwork or AddressFamily.InterNetworkV6))
		{
			throw new ArgumentException(@"Only IPv4 and IPv6 endpoints can be encoded.", nameof(endPoint));
		}

		return endPoint;
	}

	internal static int GetLength(IPEndPoint endPoint)
	{
		return HeaderLength + (endPoint.AddressFamily is AddressFamily.InterNetworkV6 ? 16 : 4);
	}

	internal static void WriteHeader(Span<byte> buffer, IPEndPoint endPoint, ushort port)
	{
		buffer[0] = 0;
		buffer[1] = (byte)(endPoint.AddressFamily is AddressFamily.InterNetworkV6 ? IpFamily.IPv6 : IpFamily.IPv4);
		BinaryPrimitives.WriteUInt16BigEndian(buffer.Slice(2), port);
	}

	/// <summary>
	/// A value whose family is unknown or does not match its length is not a usable address (RFC 5389 §7.3.3).
	/// </summary>
	internal static bool HasValidFamilyAndLength(ReadOnlySpan<byte> buffer)
	{
		return buffer.Length >= HeaderLength && ((IpFamily)buffer[1], buffer.Length) is (IpFamily.IPv4, HeaderLength + 4) or (IpFamily.IPv6, HeaderLength + 16);
	}
}
