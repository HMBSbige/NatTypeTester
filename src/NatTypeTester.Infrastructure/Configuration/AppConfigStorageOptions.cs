namespace NatTypeTester.Infrastructure.Configuration;

public sealed class AppConfigStorageOptions
{
	public string FilePath { get; set; } = ConfigurationConsts.ConfigFilePath;
}
