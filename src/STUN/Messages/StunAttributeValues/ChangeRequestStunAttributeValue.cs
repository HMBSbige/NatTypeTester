using System.Diagnostics.CodeAnalysis;

namespace STUN.Messages.StunAttributeValues;

/// <summary>
/// https://datatracker.ietf.org/doc/html/rfc5780#section-7.2
/// </summary>
public sealed class ChangeRequestStunAttributeValue : IStunAttributeValue
{
	private const byte ChangeIpFlag = 0b100;
	private const byte ChangePortFlag = 0b10;

	/// <summary>
	/// Whether the response is requested from a different IP address.
	/// </summary>
	public bool ChangeIp { get; init; }

	/// <summary>
	/// Whether the response is requested from a different port.
	/// </summary>
	public bool ChangePort { get; init; }

	/// <inheritdoc />
	public int Length => 4;

	/// <inheritdoc />
	public int WriteTo(Span<byte> buffer)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, 4, nameof(buffer));

		buffer[0] = buffer[1] = buffer[2] = 0;
		buffer[3] = (byte)((ChangeIp ? ChangeIpFlag : 0) | (ChangePort ? ChangePortFlag : 0));

		return 4;
	}

	internal static bool TryParse(ReadOnlySpan<byte> buffer, [NotNullWhen(true)] out ChangeRequestStunAttributeValue? value)
	{
		if (buffer.Length != 4)
		{
			value = null;
			return false;
		}

		value = new ChangeRequestStunAttributeValue
		{
			ChangeIp = (buffer[3] & ChangeIpFlag) != 0,
			ChangePort = (buffer[3] & ChangePortFlag) != 0
		};
		return true;
	}
}
