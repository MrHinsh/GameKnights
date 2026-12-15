// Local development only: Bicep in infra/ is the source of truth for Azure.
// Containers run on WSL Containers on Windows, never Docker Desktop, however the AppHost is started.
if (OperatingSystem.IsWindows())
{
    Environment.SetEnvironmentVariable("ASPIRE_CONTAINER_RUNTIME", "wslc");
}

var builder = DistributedApplication.CreateBuilder(args);

// SQLite, the one database every deployment uses (constitution). The sheet club gets its own file, so switching
// seeds needs no reset. The files live beside the AppHost's output, outside the repository's tracked files.
var seedClub = builder.Configuration["SeedClub"] ?? "Sample";
var dbFile = Path.Combine(builder.AppHostDirectory, "bin", "data", seedClub == "Sheet" ? "club_sheet.db" : "club.db");

// SMTP catcher so no real email leaves a developer's machine.
var mail = builder.AddContainer("mail", "rnwood/smtp4dev")
    .WithHttpEndpoint(targetPort: 80, name: "ui")
    .WithEndpoint(targetPort: 25, name: "smtp", scheme: "tcp");

builder.AddDotnetProject("app", "../GameKnights.Host/GameKnights.Host.csproj")
    .WithEnvironment("Database__Sqlite", $"Data Source={dbFile}")
    .WithEnvironment("Email__Enabled", "true")
    .WithEnvironment("Email__SmtpHost", mail.GetEndpoint("smtp").Property(EndpointProperty.Host))
    .WithEnvironment("Email__SmtpPort", mail.GetEndpoint("smtp").Property(EndpointProperty.Port))
    .WithEnvironment("Bgg__UseRecordedStub", "true")
    .WithEnvironment("Auth__UseDevelopmentSignIn", "true")
    // SeedClub=Sheet seeds the club from a week of the sign-up sheet instead of the small sample.
    .WithEnvironment("Seed__Club", seedClub)
    // Anonymised club data with its history, kept with the tests; SheetFile picks another scenario.
    .WithEnvironment("Seed__SheetFile", Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "..", "tests", "assets", builder.Configuration["SheetFile"] ?? "senario-democracy-01.json")))
    // Scenario people's BGG usernames, from the git-ignored private file; a missing file gives nobody one.
    .WithEnvironment("Seed__BggUsernamesFile", Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "..", "private", "test-bgg-usernames.json")))
    // ResetDatabase=true starts the dev database again from empty.
    .WithEnvironment("Database__ResetOnStart", builder.Configuration["ResetDatabase"] ?? "false")
    .WithExternalHttpEndpoints();

builder.Build().Run();
