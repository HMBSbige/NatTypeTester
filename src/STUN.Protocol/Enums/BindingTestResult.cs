namespace STUN.Enums;

/// <summary>The outcome of the initial Binding transaction, independent of later behavior tests.</summary>
public enum BindingTestResult
{
	/// <summary>The Binding transaction has not completed.</summary>
	Unknown,

	/// <summary>The server returned a success response without a usable XOR-MAPPED-ADDRESS.</summary>
	UnsupportedServer,

	/// <summary>The server reported the client's mapped endpoint.</summary>
	Success,

	/// <summary>The request timed out, returned an error, or yielded a response with an unknown required attribute.</summary>
	Fail
}
