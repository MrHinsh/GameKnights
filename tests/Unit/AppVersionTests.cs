using System.Reflection;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit;

/// <summary>The app's version comes from the assembly's InformationalVersion, stamped by Build.ps1 from GitVersion.</summary>
public class AppVersionTests
{
    [Fact]
    public void The_current_version_is_the_assemblys_informational_version()
    {
        var stamped = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

        Assert.Equal(stamped, AppVersion.Current.Informational);
        Assert.StartsWith(AppVersion.Current.SemVer, stamped, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0.3.12+abc1234", "0.3.12", "abc1234", "v0.3.12 (abc1234)")]
    [InlineData("0.3.12+Branch.main.Sha.abc1234def5678", "0.3.12", "abc1234", "v0.3.12 (abc1234)")]
    [InlineData("0.4.0-feature.2+abc1234", "0.4.0-feature.2", "abc1234", "v0.4.0-feature.2 (abc1234)")]
    [InlineData("0.0.0-local", "0.0.0-local", null, "v0.0.0-local")]
    [InlineData(null, "0.0.0-local", null, "v0.0.0-local")]
    [InlineData("  ", "0.0.0-local", null, "v0.0.0-local")]
    public void The_version_is_shown_as_v_semver_and_short_commit(string? informational, string semVer, string? commit, string display)
    {
        var version = new AppVersion(informational);

        Assert.Equal(semVer, version.SemVer);
        Assert.Equal(commit, version.Commit);
        Assert.Equal(display, version.Display);
    }
}
