using System.Reflection;

namespace GameKnights.SharedKernel;

/// <summary>
/// The version the app was built as, read from the assembly's InformationalVersion ("&lt;semver&gt;+&lt;short sha&gt;",
/// stamped by Build.ps1 from GitVersion). Shown in the footer, the X-App-Version header and the MCP server info.
/// </summary>
public sealed class AppVersion
{
    public const string HeaderName = "X-App-Version";

    /// <summary>The version of this build: every assembly is stamped with the same one.</summary>
    public static AppVersion Current { get; } = FromAssembly(typeof(AppVersion).Assembly);

    public AppVersion(string? informationalVersion)
    {
        Informational = string.IsNullOrWhiteSpace(informationalVersion) ? "0.0.0-local" : informationalVersion.Trim();
        var plus = Informational.IndexOf('+', StringComparison.Ordinal);
        SemVer = plus < 0 ? Informational : Informational[..plus];
        var meta = plus < 0 ? null : Informational[(plus + 1)..];
        // A full SHA (or "Branch.main.Sha.<sha>") is cut to the short form people know from git.
        if (meta is not null)
        {
            var sha = meta[(meta.LastIndexOf('.') + 1)..];
            Commit = sha.Length > 7 ? sha[..7] : sha;
        }
    }

    public static AppVersion FromAssembly(Assembly assembly) =>
        new(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>The whole InformationalVersion, e.g. 0.0.336+ce8ce9f.</summary>
    public string Informational { get; }

    /// <summary>The semantic version, e.g. 0.0.336.</summary>
    public string SemVer { get; }

    /// <summary>The short commit it was built from, when known.</summary>
    public string? Commit { get; }

    /// <summary>As shown to people: "v0.0.336 (ce8ce9f)", or "v0.0.0-local".</summary>
    public string Display => Commit is null ? $"v{SemVer}" : $"v{SemVer} ({Commit})";

    public override string ToString() => Informational;
}
