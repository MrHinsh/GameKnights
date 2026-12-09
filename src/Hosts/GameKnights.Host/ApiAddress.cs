using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace GameKnights.Host;

/// <summary>
/// Where the screens reach the API: Api:BaseAddress when set, otherwise this app's own address on
/// loopback (https when the app listens on it, else http).
/// </summary>
public static partial class ApiAddress
{
    public static Uri Resolve(IServiceProvider services)
    {
        var configured = services.GetRequiredService<IConfiguration>()["Api:BaseAddress"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return new Uri(configured.TrimEnd('/') + "/");
        }

        var addresses = services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var address = addresses.FirstOrDefault(a => a.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            ?? addresses.FirstOrDefault()
            ?? throw new InvalidOperationException("The app is not listening yet; set Api:BaseAddress.");
        return new Uri(AnyHost().Replace(address, "$1localhost").TrimEnd('/') + "/");
    }

    [GeneratedRegex(@"^(https?://)(\+|\*|0\.0\.0\.0|\[::\])(?=:|/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex AnyHost();
}
