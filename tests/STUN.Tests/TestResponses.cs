namespace STUN.Tests;

internal static class TestResponses
{
	/// <summary>
	/// The local endpoint that receives a response by default.
	/// </summary>
	public static IPEndPoint LocalAddress1 { get; } = IPEndPoint.Parse(@"127.0.0.1:114");

	/// <summary>
	/// Creates a response from <paramref name="remote"/> to <paramref name="local"/>, or <see cref="LocalAddress1"/> by default,
	/// with MAPPED-ADDRESS <paramref name="mapped"/> and CHANGED-ADDRESS <paramref name="changed"/> when they are given.
	/// </summary>
	public static StunResponse Response(IPEndPoint remote, IPEndPoint? mapped = null, IPEndPoint? changed = null, IPEndPoint? local = null)
	{
		List<StunAttribute> attributes = [];

		if (mapped is not null)
		{
			attributes.Add(StunAttribute.Address(AttributeType.MappedAddress, mapped));
		}

		if (changed is not null)
		{
			attributes.Add(StunAttribute.Address(AttributeType.ChangedAddress, changed));
		}

		return new StunResponse(new StunMessage5389 { Attributes = [.. attributes] }, remote, local ?? LocalAddress1);
	}
}
