using GameKnights.Notifications.Channels.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GameKnights.Tests.E2E;

/// <summary>Outside Development, email comes only from the club's own account set up in the app, never from configuration.</summary>
public class EmailFromConfigurationTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task Email_settings_in_configuration_count_only_in_development(string environment, bool enabled)
    {
        var db = Path.Combine(Path.GetTempPath(), $"bgc-email-{Guid.NewGuid():N}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment(environment)
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:SampleClub", "false")
            .UseSetting("Email:Enabled", "true")
            .UseSetting("Email:SmtpHost", "mail.example.test"));

        Assert.Equal(enabled, factory.Services.GetRequiredService<IOptions<EmailOptions>>().Value.Enabled);
    }
}