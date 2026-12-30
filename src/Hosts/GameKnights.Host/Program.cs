using GameKnights.Workers.Dispatch;
using GameKnights.Api;
using GameKnights.Api.Auth;
using GameKnights.Host.Links;
using GameKnights.Host.Persistence;
using GameKnights.Api.Screens;
using GameKnights.Workers;
using GameKnights.GameNights.Data;
using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Games.Reference.Bgg;
using GameKnights.GameNights.Links.DataProtection;
using GameKnights.Games.Reference.Recorded;
using GameKnights.Membership.Data;
using GameKnights.Notifications.Data;
using GameKnights.Notifications.Channels.Email;
using GameKnights.Stats.Data;
using GameKnights.People.Data;
using GameKnights.SharedKernel.LiveUpdates.SignalR;
using GameKnights.Seating.Data;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Data;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.Selection.HostSelection.Volunteer;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.Seating.TableBuilding.ByHand;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.Stv;
using GameKnights.Api.Client;
using GameKnights.Host;
using GameKnights.Web.Api;
using GameKnights.Mcp;
using GameKnights.People.SignIn.Auth0;
using Microsoft.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var config = builder.Configuration;
var services = builder.Services;
var useDevSignIn = builder.Environment.IsDevelopment() || config.GetValue<bool>("Auth:UseDevelopmentSignIn");

// Capabilities, in dependency order. Only the hosts wire driven ports to adapters.
services
    .AddModuleDbContext<PeopleDbContext>(config)
    .AddModuleDbContext<MembershipDbContext>(config)
    .AddModuleDbContext<GamesDbContext>(config)
    .AddModuleDbContext<GameNightsDbContext>(config)
    .AddModuleDbContext<SelectionDbContext>(config)
    .AddModuleDbContext<SeatingDbContext>(config)
    .AddModuleDbContext<NotificationsDbContext>(config)
    .AddModuleDbContext<GameKnights.Stats.Data.StatsDbContext>(config);
services
    .AddPeopleModule()
    .AddMembershipModule()
    .AddGamesModule()
    .AddGameNightsModule()
    .AddSelectionModule()
    .AddSeatingModule()
    .AddNotificationsModule()
    .AddStatsModule();

// Options, one per slot today; the club's settings choose among them by name (docs/archive/design.md, Extension points).
services.AddSingleton<ISelectionMode, Democracy>();
services.AddSingleton<IHostSelectionPolicy, Volunteer>();
services.AddSingleton<IGameOfferingPolicy, HostPicks>();
services.AddSingleton<IParticipantChoicePolicy, RankedChoice>();
services.AddSingleton<ITableBuildingStrategy, ByHand>();
services.AddSingleton<ITableBuildingStrategy, Borda>();
services.AddSingleton<ITableBuildingStrategy, Stv>();
// Placement rules (FR-044): the organiser turns them on and orders them.
services.AddSingleton<IPlacementRule, GameKnights.Seating.PlacementRules.KeepApart.KeepApart>();
services.AddSingleton<IPlacementRule, GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames.NewcomersOffHeavyGames>();
services.AddSingleton<IPlacementRule, GameKnights.Seating.PlacementRules.NewcomersAtTeachingTables.NewcomersAtTeachingTables>();
services.AddSingleton<IPlacementRule, GameKnights.Seating.PlacementRules.NeedsATeachAtTeachingTables.NeedsATeachAtTeachingTables>();
// Table analyses (FR-041, T109): facts beside each draft, served through the API and MCP.
services.AddSingleton<ITableAnalysis, GameKnights.Seating.Analyses.DemandVsSeats.DemandVsSeats>();
services.AddSingleton<ITableAnalysis, GameKnights.Seating.Analyses.ForecastTables.ForecastTables>();

services.AddSingleton(TimeProvider.System);
services.AddDataProtection();

// Live updates: one SignalR hub for clients, and in-process watchers for server-rendered pages.
services.AddSignalRLiveUpdates();
services.AddSingleton<INightLiveUpdates, NightLiveUpdates>();
services.AddScoped<PublishNightChanges>();
services.AddScoped<IDomainEventHandler<VotesChanged>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<GamesOffered>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<NominationWithdrawn>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<NominationChanged>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.RegistrationChanged>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.WaitingListChanged>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<TablesPublished>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<NominationPreferred>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<PhaseChanged>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<PhaseOpened>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<PhaseClosed>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.GameNightCancelled>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.GameNightRestored>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.GameNightMoved>>(sp => sp.GetRequiredService<PublishNightChanges>());
services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.GameNightChanged>>(sp => sp.GetRequiredService<PublishNightChanges>());
// Email from configuration is for development only (smtp4dev under Aspire); a deployment's email
// comes only from the club's own account, set up in the app.
var emailFromConfig = builder.Environment.IsDevelopment();
services.Configure<EmailOptions>(o =>
{
    config.GetSection("Email").Bind(o);
    o.Enabled &= emailFromConfig;
});
services.AddSingleton<GameKnights.Notifications.Contracts.INotificationChannel, EmailChannel>();
// Browser notifications (board 19): the second channel; VAPID keys from Key Vault (WebPush--PublicKey, WebPush--PrivateKey).
services.Configure<GameKnights.Notifications.Channels.WebPush.WebPushOptions>(o =>
{
    config.GetSection("WebPush").Bind(o);
    if (config["Site:BaseUrl"] is { Length: > 0 } site && site.StartsWith("https://", StringComparison.Ordinal))
    {
        o.Subject = site;
    }
});
services.AddHttpClient<GameKnights.Notifications.Contracts.IBrowserPushSender, GameKnights.Notifications.Channels.WebPush.WebPushSender>();
services.AddScoped<GameKnights.Notifications.Contracts.IMessageLinks, MessageLinks>();
services.AddSingleton<SetupLinkTokens>();
services.AddSingleton<GameKnights.Membership.Contracts.IClubLinks, ClubLinkTokens>();
// Seed:SheetFile may be relative to the app's folder: a deployed test site carries its scenario in seed/.
var sheetFile = config["Seed:SheetFile"] is { } seedFile ? Path.Combine(builder.Environment.ContentRootPath, seedFile) : null;
if (config.GetValue("Bgg:UseRecordedStub", true))
{
    // The sheet seed file carries the games its history played, so the stub can serve them offline.
    var sheetGames = config.GetValue<string>("Seed:Club") == "Sheet" ? SheetClub.RecordedGames(sheetFile) : [];
    services.AddSingleton<IGameReference>(new RecordedBggStub(sheetGames));
    services.AddSingleton<RecordedCollections>();
    services.AddSingleton<IMemberCollectionImport>(sp => sp.GetRequiredService<RecordedCollections>());
}
else
{
    services.Configure<BggOptions>(config.GetSection("Bgg"));
    // Without the retries every other client gets: they would call BGG again inside one turn at its gate.
#pragma warning disable EXTEXP0001 // The only way to take the standard handler off one client.
    services.AddHttpClient<IGameReference, BggGameReference>(c => c.Timeout = TimeSpan.FromSeconds(30)).RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
    // Members' collections go through the same client, gate and throttle as every BGG call.
    services.AddTransient<IMemberCollectionImport>(sp => (BggGameReference)sp.GetRequiredService<IGameReference>());
}

// Backups (T195, T213): Azure Blob Storage when Storage:BlobEndpoint and Database:BackupContainer are set (a
// deployment, through the site's managed identity); otherwise a folder next to the SQLite file, or Backups:Folder.
var sqliteForBackups = config["Database:Sqlite"] ?? "Data Source=club.db";
services.AddSingleton<GameKnights.Membership.Contracts.IClubDatabase>(new SqliteClubDatabase(sqliteForBackups));
// A restore (T264): maintenance stops every save until the restored data is migrated and checked.
services.AddScoped<GameKnights.Membership.Contracts.IRecoveryHost, RecoveryHost>();
if (config["Storage:BlobEndpoint"] is { Length: > 0 } blobEndpoint && config["Database:BackupContainer"] is { Length: > 0 } backupContainer)
{
    services.AddSingleton<GameKnights.Membership.Contracts.IBackupStore>(new GameKnights.Membership.Backups.AzureBlob.AzureBlobBackupStore(new Uri(blobEndpoint), backupContainer));
}
else
{
    var backupFolder = config["Backups:Folder"]
        ?? Path.GetFullPath(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(sqliteForBackups).DataSource + ".backups");
    services.AddSingleton<GameKnights.Membership.Contracts.IBackupStore>(new FolderBackupStore(backupFolder));
}

// Workers: delivery and timers.
services.AddSingleton(new OutboxContexts(Database.ModuleContexts));
services.AddSingleton<OutboxDispatcher>();
// Readying the database; on App Service it runs after the app answers, and the workers wait for it (DatabasePreparation).
var preparation = new DatabasePreparation();
services.AddSingleton(preparation);
services.AddHealthChecks().AddCheck("database", preparation.Health);
if (config.GetValue("Workers:Enabled", true))
{
    void AddWorker<TWorker>() where TWorker : class, IHostedService
    {
        services.AddSingleton<TWorker>();
        services.AddSingleton<IHostedService>(sp => new AfterPreparation(preparation, sp.GetRequiredService<TWorker>()));
    }

    AddWorker<OutboxDispatcherService>();
    AddWorker<MinuteWorker>();
    AddWorker<MessageWorker>();
    AddWorker<BackupWorker>();
    // Stats (T249): recomputes the periods changes marked out of date, in the background.
    AddWorker<StatsWorker>();
}

// The API: sign-in, screens and the API description.
services.AddGameKnightsSignIn(config, useDevSignIn);
services.AddGameKnightsApi();

// The AI front end: the MCP server at /mcp, for account holders signed in with an access token (docs/archive/design.md, MCP for account holders).
services.AddGameKnightsMcp(new AuthenticationBuilder(services), ApiSetup.AccessTokenScheme(useDevSignIn), Auth0AccessToken.Authority(config),
    async (sp, ct) => (await sp.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetClubSettingsAsync(ct)).Name);

// The screens' front end: calls the API over HTTP as the signed-in member (docs/archive/design.md, Project layout).
services.AddCascadingAuthenticationState();
// The MCP server forwards its caller's account instead (McpSetup.IdentityFor).
// The name a browser gives during a live page session, forwarded with its own calls (FR-305-9).
services.AddScoped<GameKnights.GameNights.Contracts.AttendeeSession>();
services.AddScoped<ForwardSignIn>();
services.AddScoped<IApiIdentity>(McpSetup.IdentityFor<ForwardSignIn>);
// One pooled handler with no cookie jar (each call carries only its own member) and no retries, so a
// write is never sent twice; not from the client factory, whose defaults add a retrying handler.
services.AddSingleton(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) });
services.AddScoped<IClubApi>(sp => new HttpClubApi(
    // Says whether a screen or the MCP server is calling, for the audit trail (T263).
    RequestOrigin.Mark(new HttpClient(GameKnights.Host.Diagnostics.ServerTiming.Counting(sp.GetRequiredService<SocketsHttpHandler>()), disposeHandler: false) { BaseAddress = ApiAddress.Resolve(sp), Timeout = TimeSpan.FromSeconds(100) }, sp),
    sp.GetRequiredService<IApiIdentity>(),
    sp.GetRequiredService<GameKnights.SharedKernel.LiveUpdates.ILiveUpdates>()));
services.AddSingleton(GameKnights.Web.ScreenAssemblies.Areas(new Democracy().Name));
services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();

// An app with no selection mode cannot run a night, so it stops here, before it answers anything (#115).
SelectionModeForNight.RequireAtLeastOneSelectionMode(app.Services.GetRequiredService<GameKnights.SharedKernel.Options.OptionRegistry<ISelectionMode>>());

// One message kind has one owner, and Notifications knows it: two strategies declaring the same kind, or a kind
// Notifications doesn't know, stop the app here (#114).
using (var owners = app.Services.CreateScope())
{
    GameKnights.Notifications.Application.MessageKinds.CheckDeclared(
        owners.ServiceProvider.GetRequiredService<GameKnights.Selection.Application.PhaseMessageOwners>().DeclaredKinds);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}

// Every response says how long the server took before answering, and how much was database and own-API calls (UX-0001).
GameKnights.Host.Diagnostics.ServerTiming.UseServerTiming(app);
// Every response, /health included, says which build answered it (Build.ps1 stamps it from GitVersion).
app.Use((context, next) =>
{
    context.Response.Headers[GameKnights.SharedKernel.AppVersion.HeaderName] = GameKnights.SharedKernel.AppVersion.Current.Informational;
    return next(context);
});
// Until the database is ready: 503 with Retry-After, or a themed "starting up" page for screens.
app.UseStartingUp();
app.UseMaintenanceAnswers();
// Where each change comes from, for the audit trail (T263): a screen, an AI assistant (MCP) or the API called directly.
app.UseRequestOrigin();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
// The link is the key: remember a browser that came through the club link (docs/archive/design.md, Club link).
app.UseAttendeeCookie();
// The suggest operation's limit per link and caller (FR-101-4).
app.UseRateLimiter();
app.UseAntiforgery();
app.MapStaticAssets();
// The browser-notification service worker (board 19) must be served from the site's root to cover every page.
app.MapGet("/push-sw.js", (IWebHostEnvironment env) =>
    env.WebRootFileProvider.GetFileInfo("_content/Web/push-sw.js") is { Exists: true } file
        ? Results.Stream(file.CreateReadStream(), "text/javascript")
        : Results.NotFound()).AllowAnonymous().ExcludeFromDescription();

app.MapDefaultEndpoints();
app.MapGameKnightsApi(useDevSignIn);
app.MapLiveUpdates("/hubs/votes");
app.MapGameKnightsMcp();
app.MapRazorComponents<GameKnights.Web.App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies([.. GameKnights.Web.ScreenAssemblies.All]);

// Readying the database: migrations and, in development, seeding. Safe to run on every start.
async Task PrepareAsync(CancellationToken ct)
{
    if (useDevSignIn && config.GetValue("Database:ResetOnStart", false))
    {
        // Development only: start again from an empty club.
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>().Database.EnsureDeletedAsync(ct);
    }

    await Database.EnsureCreatedAsync(app.Services, ct);

    // Each module's upgrade steps fill what older data lacks (#55), each in its own scope, before any seeding.
    // Each step runs once, in its own scope, so its writes are its own: the scope resolves the steps however they
    // were registered (type, factory or instance) and runs the one at that index.
    var steps = builder.Services.Count(d => d.ServiceType == typeof(GameKnights.SharedKernel.Application.IUpgradeStep));
    for (var i = 0; i < steps; i++)
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetServices<GameKnights.SharedKernel.Application.IUpgradeStep>().ElementAt(i).RunAsync(ct);
    }

    if (!useDevSignIn && (config["Seed:TestAccounts"] is { Length: > 0 } || config["Seed:BggUsernames"] is { Length: > 0 }))
    {
        // Test sites only (FR-038d): the testers' links and scenario people's BGG usernames, from Key Vault settings,
        // added to the club the import gave the site. Adds only, so every start is safe.
        using var scope = app.Services.CreateScope();
        var applied = await scope.ServiceProvider.GetRequiredService<GameKnights.People.Contracts.IApplyTestSiteData>()
            .ApplyAsync(config["Seed:TestAccounts"], config["Seed:BggUsernames"], Auth0SignIn.Provider, ct);
        // Counts only: the warnings name people, so they are not logged.
        if (applied.Warnings.Count > 0 && app.Logger.IsEnabled(LogLevel.Warning))
        {
            app.Logger.LogWarning("Test site data: {Skipped} entr(ies) skipped (no such person, already an account, or refused).", applied.Warnings.Count);
        }

        if (app.Logger.IsEnabled(LogLevel.Information))
        {
            app.Logger.LogInformation("Test site data: {Prelinked} test account(s) linked, {Usernames} BGG username(s) set.", applied.Prelinked, applied.BggUsernamesSet);
        }
    }

    if (useDevSignIn && config.GetValue("Seed:SampleClub", true))
    {
        // "Sheet" seeds from a week of the club's sign-up sheet; tests keep the small sample club.
        if (config.GetValue<string>("Seed:Club") == "Sheet")
        {
            // Test seeding only: testers' accounts, from Seed:TestAccounts (a Key Vault setting holding the JSON) or Seed:TestAccountsFile.
            var testAccounts = config["Seed:TestAccounts"] is { Length: > 0 } accountsJson ? accountsJson
                : config["Seed:TestAccountsFile"] is { Length: > 0 } accountsFile && File.Exists(Path.Combine(builder.Environment.ContentRootPath, accountsFile))
                    ? await File.ReadAllTextAsync(Path.Combine(builder.Environment.ContentRootPath, accountsFile), ct)
                    : null;
            await SheetClub.SeedAsync(app.Services, sheetFile ?? throw new InvalidOperationException("Seed:SheetFile is not set."),
                testAccounts is null ? null : SheetClub.ParseTestAccounts(testAccounts),
                // Test seeding only: scenario people's BGG usernames, from the git-ignored file Seed:BggUsernamesFile names; none when it is missing.
                bggUsernames: SheetClub.ReadBggUsernames(config["Seed:BggUsernamesFile"] is { Length: > 0 } usernamesFile
                    ? Path.Combine(builder.Environment.ContentRootPath, usernamesFile) : null), ct: ct);
        }

        await SampleClub.SeedAsync(app.Services, ct);
        using var scope = app.Services.CreateScope();
        if (app.Logger.IsEnabled(LogLevel.Warning))
        {
            // Every start, so developers can find the link without digging.
            var link = await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IClubLink>().GetTokenAsync(ct);
            app.Logger.LogWarning("Development: the club link is /n/{Link}", link);
        }
    }
}

// App Service (Startup:PrepareInBackground, on in Production) answers its start-up probe at once and prepares just
// after; local runs, Aspire and tests prepare first, as before, so a failure stops the start.
if (config.GetValue("Startup:PrepareInBackground", app.Environment.IsProduction()))
{
    _ = preparation.StartInBackground(PrepareAsync, app.Logger, app.Lifetime.ApplicationStopping);
}
else
{
    await preparation.RunAsync(PrepareAsync, app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

/// <summary>Entry point, visible to integration and end-to-end tests.</summary>
public partial class Program;
