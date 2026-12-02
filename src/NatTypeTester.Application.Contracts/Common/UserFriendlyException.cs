namespace NatTypeTester.Application.Contracts.Common;

/// <summary>预期内的失败，<see cref="Failure"/> 是给用户看的原因，<see cref="Exception.Message"/> 在抛出时按它生成</summary>
public class UserFriendlyException(ILocalizedFailure failure, Exception? innerException = null) : Exception(failure.DisplayText, innerException)
{
	// 界面一直显示时保存它，切换语言后按它重新生成文本
	public ILocalizedFailure Failure { get; } = failure;
}
