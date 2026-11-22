namespace UnitTest;

public sealed class SkipOnCIAttribute() : SkipAttribute("Skipped on CI")
{
	public override Task<bool> ShouldSkip(TestRegisteredContext context)
	{
		return Task.FromResult(TestEnvironment.IsCI);
	}
}
