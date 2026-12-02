namespace NatTypeTester.Infrastructure.Configuration;

[JsonSerializable(typeof(AppConfig))]
[JsonSourceGenerationOptions
(
	PropertyNameCaseInsensitive = true,
	ReadCommentHandling = JsonCommentHandling.Skip,
	AllowTrailingCommas = true
)]
internal sealed partial class AppConfigJsonContext : JsonSerializerContext;
