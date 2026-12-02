namespace STUN.Messages.StunAttributeValues;

/// <summary>
/// The value of a STUN attribute.
/// </summary>
public interface IStunAttributeValue
{
	/// <summary>
	/// The length of the encoded value in bytes, excluding padding.
	/// </summary>
	int Length { get; }

	/// <summary>
	/// Writes the value to <paramref name="buffer"/>, which is at least <see cref="Length"/> bytes long, and returns <see cref="Length"/>.
	/// </summary>
	int WriteTo(Span<byte> buffer);
}
