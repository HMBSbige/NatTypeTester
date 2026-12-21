namespace STUN.Tests;

internal static class TestResponses
{
	public static IPEndPoint LocalAddress1 { get; } = IPEndPoint.Parse("127.0.0.1:114");

	public static StunMessage Response(StunMessage request, IPEndPoint? mapped = null, IPEndPoint? other = null, int? error = null)
	{
		StunMessageBuilder builder = new(error is null ? StunMessageType.BindingResponse : StunMessageType.BindingErrorResponse, request.TransactionId);
		if (mapped is not null)
		{
			builder.AddAddress(request.IsClassic ? AttributeType.MappedAddress : AttributeType.XorMappedAddress, mapped);
		}

		if (other is not null)
		{
			builder.AddAddress(request.IsClassic ? AttributeType.ChangedAddress : AttributeType.OtherAddress, other);
		}

		if (error is { } code)
		{
			builder.AddError(code, "Test error");
		}

		return builder.Build();
	}

	public static async Task ReplyAsync<T>(IStunDiscovery<T> discovery, IPEndPoint remote, IPEndPoint? mapped = null, IPEndPoint? other = null, IPEndPoint? local = null, int? error = null)
	{
		StunRequest request = discovery.Request ?? throw new InvalidOperationException("Discovery has already ended.");
		await Assert.That(discovery.Receive(Response(request.Message, mapped, other, error), remote, local ?? LocalAddress1)).IsTrue();
	}

	public static async Task AssertRequestAsync<T>(IStunDiscovery<T> discovery, IPEndPoint destination, StunChange? change = null)
	{
		StunRequest request = discovery.Request ?? throw new InvalidOperationException("Expected another request.");
		await Assert.That(request.Message.Type).IsEqualTo(StunMessageType.BindingRequest);
		await Assert.That(request.SendTo).IsEqualTo(destination);
		await Assert.That(request.Message.ChangeRequest).IsEqualTo(change);
	}

	public static async Task AssertEndsAsync<T>(IStunDiscovery<T> discovery, T expected)
	{
		await Assert.That(discovery.Request).IsNull();
		await Assert.That(discovery.Result).IsEqualTo(expected);
	}
}
