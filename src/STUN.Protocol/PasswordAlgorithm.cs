using STUN.Enums;
using STUN.Messages;
using System.Buffers.Binary;

namespace STUN;

internal enum PasswordAlgorithm : ushort
{
	Md5 = 1,
	Sha256 = 2
}

internal static class PasswordAlgorithms
{
	public static ReadOnlySpan<byte> Supported => [0, 2, 0, 0, 0, 1, 0, 0];

	// Preserve the entire offer, including unknown algorithms and their padded parameters.
	public static PasswordAlgorithm? Select(ReadOnlySpan<byte> offer)
	{
		PasswordAlgorithm? first = null;
		while (!offer.IsEmpty)
		{
			if (offer.Length < 4)
			{
				return null;
			}

			PasswordAlgorithm algorithm = (PasswordAlgorithm)BinaryPrimitives.ReadUInt16BigEndian(offer);
			int length = BinaryPrimitives.ReadUInt16BigEndian(offer.Slice(2));
			int entryLength = StunWire.AttributeLength(length);
			if (entryLength > offer.Length)
			{
				return null;
			}

			if (length is 0 && algorithm is PasswordAlgorithm.Sha256 or PasswordAlgorithm.Md5)
			{
				first ??= algorithm;
			}

			offer = offer.Slice(entryLength);
		}

		return first;
	}

	public static bool TryReadSelection(StunMessage request, out PasswordAlgorithm? algorithm)
	{
		algorithm = null;
		bool hasOffer = request.TryGetAttribute(AttributeType.PasswordAlgorithms, out ReadOnlySpan<byte> offer);
		bool hasSelection = request.TryGetAttribute(AttributeType.PasswordAlgorithm, out ReadOnlySpan<byte> selection);
		if (!hasOffer && !hasSelection)
		{
			return true;
		}

		if (!offer.SequenceEqual(Supported) || selection.Length is not 4)
		{
			return false;
		}

		algorithm = Select(selection);
		return algorithm is not null;
	}
}
