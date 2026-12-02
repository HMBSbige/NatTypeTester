namespace STUN.Messages.StunAttributeValues;

/// <summary>
/// 无法理解的属性，或者内容不合法的属性
/// </summary>
public sealed class UselessStunAttributeValue : IStunAttributeValue
{
	private UselessStunAttributeValue()
	{
	}

	/// <summary>
	/// The content is discarded when parsing, so every such attribute shares this value.
	/// </summary>
	public static UselessStunAttributeValue Instance { get; } = new();

	/// <summary>
	/// Always 0, because the content is not kept.
	/// </summary>
	public int Length => 0;

	/// <summary>
	/// Writing is not supported, because the content is not kept.
	/// </summary>
	/// <exception cref="NotSupportedException">Always thrown.</exception>
	public int WriteTo(Span<byte> buffer)
	{
		throw new NotSupportedException();
	}
}
