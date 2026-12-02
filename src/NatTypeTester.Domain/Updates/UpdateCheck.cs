namespace NatTypeTester.Domain.Updates;

public sealed record UpdateCheck(bool HasUpdate, string? LatestVersion);
