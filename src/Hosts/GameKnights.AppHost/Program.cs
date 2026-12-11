// Local development only: Bicep in infra/ is the source of truth for Azure.
// Containers run on WSL Containers on Windows, never Docker Desktop, however the AppHost is started.
if (OperatingSystem.IsWindows())
{
    Environment.SetEnvironmentVariable("ASPIRE_CONTAINER_RUNTIME", "wslc");
}

var builder = DistributedApplication.CreateBuilder(args);

// Azure SQL, the same resource the deploy creates. Locally it runs as a SQL Server container;
// tests start this AppHost too, so they run against the same setup (Aspire.Hosting.Testing).
var sql = builder.AddAzureSqlServer("sql")
    .RunAsContainer(c => c.WithLifetime(ContainerLifetime.Persistent));
// The sheet club gets its own database, so switching seeds needs no reset.
var seedClub = builder.Configuration["SeedClub"] ?? "Sample";
var db = sql.AddDatabase("club", seedClub == "Sheet" ? "club_sheet" : "club");

// SMTP catcher so no real email leaves a developer's machine.
var mail = builder.AddContainer("mail", "rnwood/smtp4dev")
    .WithHttpEndpoint(targetPort: 80, name: "ui")
    .WithEndpoint(targetPort: 25, name: "smtp", scheme: "tcp");

builder.AddDotnetProject("app", "../GameKnights.Host/GameKnights.Host.csproj")
    .WithReference(db)
    .WaitFor(db)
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
    // ResetDatabase=true drops the dev database on start (no migrations: new columns need it).
    .WithEnvironment("Database__ResetOnStart", builder.Configuration["ResetDatabase"] ?? "false")
    .WithExternalHttpEndpoints();

builder.Build().Run();
