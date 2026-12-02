namespace NatTypeTester.Application.Contracts.Updates;

public sealed record UpdateCheckResult(bool HasUpdate, string? LatestVersion);
