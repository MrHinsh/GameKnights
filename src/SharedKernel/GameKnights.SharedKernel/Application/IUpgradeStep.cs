namespace GameKnights.SharedKernel.Application;

/// <summary>
/// A module's upgrade step: fills values older data lacks, run once per start after the database is ready and
/// before any seeding, each in its own scope, before the workers start. A step only fills what is empty, so
/// running it again changes nothing, and it writes to its own module's data only.
/// </summary>
public interface IUpgradeStep
{
    Task RunAsync(CancellationToken ct);
}
