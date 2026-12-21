using STUN.Enums;
using System.Diagnostics.CodeAnalysis;

namespace STUN.Messages;

/// <summary>A read-only view of one attribute in a STUN message.</summary>
[SuppressMessage("Naming", "CA1711", Justification = "STUN attribute 是 RFC 术语")]
public readonly ref struct StunAttribute
{
	/// <summary>Gets the wire type code, including codes not defined in <see cref="AttributeType"/>.</summary>
	public AttributeType Type { get; }

	/// <summary>Gets the raw value bytes, excluding the attribute header and alignment padding.</summary>
	public ReadOnlySpan<byte> Value { get; }

	internal StunAttribute(AttributeType type, ReadOnlySpan<byte> value)
	{
		Type = type;
		Value = value;
	}
}

/// <summary>A view of the attributes exposed by <see cref="StunMessage.Attributes"/> in wire order.</summary>
public readonly ref struct StunAttributes
{
	private readonly ReadOnlySpan<byte> _body;

	internal StunAttributes(ReadOnlySpan<byte> body)
	{
		_body = body;
	}

	/// <summary>Starts a new traversal of the attributes.</summary>
	/// <returns>An enumerator positioned before the first attribute.</returns>
	public Enumerator GetEnumerator()
	{
		return new Enumerator(_body);
	}

	/// <summary>Enumerates attributes without copying their values.</summary>
	public ref struct Enumerator
	{
		private ReadOnlySpan<byte> _remaining;
		private bool _afterIntegrity;

		internal Enumerator(ReadOnlySpan<byte> body)
		{
			_remaining = body;
		}

		/// <summary>Gets the current attribute after <see cref="MoveNext"/> returns <see langword="true"/>.</summary>
		public StunAttribute Current { get; private set; }

		/// <summary>Advances to the next visible attribute.</summary>
		/// <returns><see langword="true"/> if an attribute is available; otherwise, <see langword="false"/>.</returns>
		public bool MoveNext()
		{
			while (!_remaining.IsEmpty)
			{
				AttributeType type = StunWire.ReadAttributeHeader(_remaining, out int length);
				ReadOnlySpan<byte> value = _remaining.Slice(4, length);
				_remaining = _remaining.Slice(StunWire.AttributeLength(length));
				if (_afterIntegrity && type is not (AttributeType.MessageIntegritySha256 or AttributeType.Fingerprint))
				{
					continue;
				}
				_afterIntegrity |= type is AttributeType.MessageIntegrity or AttributeType.MessageIntegritySha256;
				Current = new StunAttribute(type, value);
				return true;
			}
			return false;
		}
	}
}
