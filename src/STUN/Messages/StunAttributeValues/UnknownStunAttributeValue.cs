using STUN.Enums;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace STUN.Messages.StunAttributeValues;

/// <summary>
/// https://datatracker.ietf.org/doc/html/rfc5389#section-15.9
/// </summary>
public sealed class UnknownStunAttributeValue : IStunAttributeValue
{
	/// <summary>
	/// The attribute types the server did not understand.
	/// </summary>
	public ImmutableArray<AttributeType> Types { get; init; } = [];

	/// <inheritdoc />
	public int Length => Types.Length * sizeof(ushort);

	/// <inheritdoc />
	public int WriteTo(Span<byte> buffer)
	{
		int length = Length;
		ArgumentOutOfRangeException.ThrowIfLessThan(buffer.Length, length, nameof(buffer));

		foreach (AttributeType type in Types)
		{
			BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)type);
			buffer = buffer.Slice(sizeof(ushort));
		}

		return length;
	}

	internal static bool TryParse(ReadOnlySpan<byte> buffer, [NotNullWhen(true)] out UnknownStunAttributeValue? value)
	{
		if (buffer.IsEmpty || buffer.Length % sizeof(ushort) is not 0)
		{
			value = null;
			return false;
		}

		ImmutableArray<AttributeType>.Builder types = ImmutableArray.CreateBuilder<AttributeType>(buffer.Length / sizeof(ushort));

		for (; !buffer.IsEmpty; buffer = buffer.Slice(sizeof(ushort)))
		{
			types.Add((AttributeType)BinaryPrimitives.ReadUInt16BigEndian(buffer));
		}

		value = new UnknownStunAttributeValue { Types = types.MoveToImmutable() };
		return true;
	}
}
