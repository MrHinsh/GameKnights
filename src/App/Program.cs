using BoardGameClub.App.Dispatch;
using BoardGameClub.App.Endpoints;
using BoardGameClub.App.Persistence;
using BoardGameClub.App.Screens;
using BoardGameClub.App.Workers;
using BoardGameClub.GameNights.Adapters;
using BoardGameClub.GameNights.Application;
using BoardGameClub.Games.Adapters;
using BoardGameClub.Games.Application;
using BoardGameClub.Infrastructure.Bgg;
using BoardGameClub.Infrastructure.DataProtection;
using BoardGameClub.Infrastructure.Development;
using BoardGameClub.Membership.Adapters;
using BoardGameClub.Notifications.Adapters;
using BoardGameClub.Infrastructure.Email;
using BoardGameClub.People.Adapters;
using BoardGameClub.Infrastructure.SignalR;
using BoardGameClub.Seating.Adapters;
using BoardGameClub.Seating.Application;
using BoardGameClub.Selection.Adapters;
using BoardGameClub.Selection.Application;
using BoardGameClub.Selection.Contracts;
using BoardGameClub.SharedKernel.Events;
using BoardGameClub.Web.Api;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

var config = builder.Configuration;
var services = builder.Services;
var useDevSignIn = builder.Environment.IsDevelopment() || config.GetValue<bool>("Auth:UseDevelopmentSignIn");

// Modules, in dependency order. Only the App wires driven ports to adapters.
services
    .AddModuleDbContext<PeopleDbContext>(config)
    .AddModuleDbContext<MembershipDbContext>(config)
    .AddModuleDbContext<GamesDbContext>(config)
    .AddModuleDbContext<GameNightsDbContext>(config)
    .AddModuleDbContext<SelectionDbContext>(config)
    .AddModuleDbContext<SeatingDbContext>(config)
    .AddModuleDbContext<NotificationsDbContext>(config);
services
    .AddPeopleModule()
    .AddMembershipModule()
    .AddGamesModule()
    .AddGameNightsModule()
    .AddSelectionModule()
    .AddSeatingModule()
    .AddNotificationsModule();

services.AddSingleton(TimeProvider.System);
services.AddDataProtection();
services.AddSingleton<IGameNightLinks, GameNightLinks>();
services.AddSingleton<TableLinkTokens>();
services.AddSingleton<ITableLinks>(sp => sp.GetRequiredService<TableLinkTokens>());

// Live ranked counts: SignalR hub for clients, an in-process feed for server-rendered pages.
services.AddSignalR();
services.AddSingleton<RankedCountsFeed>();
services.AddSingleton<ILiveVotes, SignalRLiveVotes>();
services.AddScoped<PublishRankedCounts>();
services.AddScoped<IDomainEventHandler<VotesChanged>>(sp => sp.GetRequiredService<PublishRankedCounts>());
services.AddScoped<IDomainEventHandler<GamesOffered>>(sp => sp.GetRequiredService<PublishRankedCounts>());
services.AddScoped<IDomainEventHandler<NominationWithdrawn>>(sp => sp.GetRequiredService<PublishRankedCounts>());
services.AddScoped<IDomainEventHandler<NominationChanged>>(sp => sp.GetRequiredService<PublishRankedCounts>());
services.Configure<EmailOptions>(config.GetSection("Email"));
services.AddSingleton<BoardGameClub.Notifications.Application.INotificationChannel, EmailChannel>();
services.AddScoped<BoardGameClub.Notifications.Application.IMessageLinks, MessageLinks>();
services.AddSingleton<SetupLinkTokens>();
services.AddSingleton<BoardGameClub.Membership.Application.Joining.IInviteLinks, InviteLinkTokens>();
if (config.GetValue("Bgg:UseRecordedStub", true))
{
    services.AddSingleton<IGameReference, RecordedBggStub>();
}
else
{
    services.Configure<BggOptions>(config.GetSection("Bgg"));
    services.AddHttpClient<IGameReference, BggGameReference>(c => c.Timeout = TimeSpan.FromSeconds(30));
}

// Delivery and timers.
services.AddSingleton<OutboxDispatcher>();
if (config.GetValue("Workers:Enabled", true))
{
    services.AddHostedService<OutboxDispatcherService>();
    services.AddHostedService<MinuteWorker>();
    services.AddHostedService<MessageWorker>();
}

// Sign-in: a cookie per member; the deployment's Auth0 tenant in Azure, a dev picker locally.
services.AddHttpContextAccessor();
var authentication = services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme);
if (!useDevSignIn)
{
    authentication.AddAuth0(config);
}

authentication
    .AddCookie(o =>
    {
        o.LoginPath = useDevSignIn ? "/dev/sign-in" : "/auth/sign-in";
        o.Cookie.Name = "club";
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromDays(60);
        o.SlidingExpiration = true;
    });
services.AddAuthorization();
services.AddCascadingAuthenticationState();
services.AddScoped<CurrentMember>();
services.AddSingleton<DevAccounts>();

// Screens (composed endpoints) and the UI.
services.AddScoped<OpenLinkScreen>();
services.AddScoped<SeatingScreen>();
services.AddScoped<HostCallScreen>();
services.AddScoped<OrganiserOverrides>();
services.AddScoped<MembersScreen>();
services.AddScoped<DashboardScreen>();
services.AddScoped<ChannelsScreen>();
services.AddScoped<ClubLookScreen>();
services.AddScoped<IClubApi, ClubApi>();
services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets();

app.MapDefaultEndpoints();
app.MapSignInEndpoints(useDevSignIn);
if (!useDevSignIn)
{
    app.MapAuth0Endpoints();
    app.MapFirstOrganiserLink();
}
app.MapOpenLinkEndpoints();
app.MapSeatingEndpoints();
app.MapNominationEndpoints();
app.MapMemberEndpoints();
app.MapDashboardEndpoints();
app.MapHub<VotesHub>(VotesHub.Path);
app.MapRazorComponents<BoardGameClub.Web.App>()
    .AddInteractiveServerRenderMode();

if (useDevSignIn && config.GetValue("Database:ResetOnStart", false))
{
    // Development only: there are no migrations, so new columns need a fresh database.
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<BoardGameClub.Selection.Adapters.SelectionDbContext>().Database.EnsureDeletedAsync();
}

await Database.EnsureCreatedAsync(app.Services);
if (useDevSignIn && config.GetValue("Seed:SampleClub", true))
{
    // "Sheet" seeds from a week of the club's sign-up sheet; tests keep the small sample club.
    if (config.GetValue<string>("Seed:Club") == "Sheet")
    {
        await SheetClub.SeedAsync(app.Services, config["Seed:SheetFile"] ?? throw new InvalidOperationException("Seed:SheetFile is not set."));
    }

    await SampleClub.SeedAsync(app.Services);
    using var scope = app.Services.CreateScope();
    var nights = scope.ServiceProvider.GetRequiredService<BoardGameClub.GameNights.Contracts.IGameNightQueries>();
    if (await nights.GetCurrentAsync(default) is { } current && app.Logger.IsEnabled(LogLevel.Warning))
    {
        // Every start, so developers can find the link without digging (the WhatsApp reminder comes in US5).
        app.Logger.LogWarning("Development: open link for {Date} is /n/{Link}", current.Date, await nights.GetOpenLinkTokenAsync(current.Id, default));
    }
}

await app.RunAsync();

/// <summary>Entry point, visible to integration and end-to-end tests.</summary>
public partial class Program;
