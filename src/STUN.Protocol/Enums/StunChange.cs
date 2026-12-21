namespace STUN.Enums;

/// <summary>Changes requested to the source endpoint of a UDP Binding response.</summary>
[Flags]
public enum StunChange
{
	/// <summary>Reply from the endpoint that received the request.</summary>
	None = 0,

	/// <summary>Reply from the server's alternate port.</summary>
	Port = 2,

	/// <summary>Reply from the server's alternate IP address.</summary>
	Ip = 4,
}
