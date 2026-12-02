namespace STUN.Tests;

internal static class BindingResponses
{
	/// <summary>
	/// Creates a Binding Success Response in the transaction of <paramref name="request"/> that carries <paramref name="mappedAddress"/>,
	/// and <paramref name="otherAddress"/> as the alternate server address when it is given.
	/// </summary>
	public static StunMessage5389 Create(StunMessage5389 request, IPEndPoint mappedAddress, IPEndPoint? otherAddress = null)
	{
		StunAttribute mapping = StunAttribute.Address(AttributeType.MappedAddress, mappedAddress);

		return new StunMessage5389
		{
			StunMessageType = StunMessageType.BindingResponse,
			MagicCookie = request.MagicCookie,
			TransactionId = request.TransactionId,
			Attributes = otherAddress is null
				? [mapping]
				: [mapping, StunAttribute.Address(AttributeType.ChangedAddress, otherAddress)]
		};
	}
}
