using GameKnights.Stats.Api;
using GameKnights.Api.Auth;
using GameKnights.Api.Endpoints;
using GameKnights.GameNights.Api;
using GameKnights.Library.Api;
using GameKnights.Membership.Api;
using GameKnights.Notifications.Api;
using GameKnights.Api.Screens;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Auth0;
using GameKnights.People.SignIn.Development;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace GameKnights.Api;

/// <summary>
/// The API: every capability's operations over HTTP, with sign-in, the open link, privacy and audit
/// enforced here; publishes its description at /openapi/v1.json.
/// </summary>
public static class ApiSetup
{
    /// <summary>Sign-in: a cookie per member; the deployment's Auth0 tenant in Azure, a dev picker locally.</summary>
    public static IServiceCollection AddGameKnightsSignIn(this IServiceCollection services, IConfiguration config, bool useDevSignIn)
    {
        services.AddHttpContextAccessor();
        var authentication = services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme);
        if (!useDevSignIn)
        {
            authentication.AddAuth0(config);
        }

        authentication
            .AddCookie(o =>
            {
                o.LoginPath = useDevSignIn ? DevelopmentSignIn.SignInPath : Auth0SignIn.SignInPath;
                o.Cookie.Name = "club";
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.ExpireTimeSpan = TimeSpan.FromDays(60);
                o.SlidingExpiration = true;
                // The role is read from the club on every request, so a person made an organiser or stepped
                // down (FR-042) gets the new role on their next request; a changed role reissues the cookie.
                o.Events.OnValidatePrincipal = RoleRefresh.ValidateAsync;
                // Signed in without the page's role (T229): an organiser or System admin page is refused
                // with the club's notice, not shown; the API answers 403.
                o.Events.OnRedirectToAccessDenied = context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api"))
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    }

                    context.Response.Redirect(context.Request.Path.StartsWithSegments("/admin") ? "/notice/not-system-admin" : "/notice/not-organiser");
                    return Task.CompletedTask;
                };
            });
        // Access tokens for the MCP server (account holders only): Auth0's in Azure, a development token locally.
        if (useDevSignIn)
        {
            authentication.AddDevelopmentToken();
        }
        else
        {
            authentication.AddAuth0AccessToken(config);
        }

        services.AddAuthorization();
        services.AddScoped<CurrentMember>();
        services.AddScoped<ICurrentMember>(sp => sp.GetRequiredService<CurrentMember>());
        services.AddScoped<IClubPrincipals, ClubPrincipals>();
        // The attendee cookie: a browser that came through the club's link (docs/archive/design.md, Open link).
        services.AddSingleton<AttendeeCookie>();
        services.AddSingleton<GameKnights.GameNights.Contracts.IAttendeePassReader>(sp => sp.GetRequiredService<AttendeeCookie>());
        if (useDevSignIn)
        {
            services.AddDevelopmentSignIn();
        }

        return services;
    }

    /// <summary>The bearer scheme that turns an MCP caller's access token into the club's claims.</summary>
    public static string AccessTokenScheme(bool useDevSignIn) => useDevSignIn ? DevelopmentToken.SchemeName : Auth0AccessToken.Scheme;

    /// <summary>The screens composed across capabilities and the API description.</summary>
    public static IServiceCollection AddGameKnightsApi(this IServiceCollection services)
    {
        services.AddScoped<OpenLinkScreen>();
        services.AddScoped<GameKnights.Api.Auth.MemberAsking>();
        services.AddScoped<NameSuggestScreen>();
        services.AddNameSuggestLimit();
        services.AddScoped<SeatingScreen>();
        services.AddScoped<HostCallScreen>();
        services.AddScoped<DemocracyNightScreen>();
        services.AddScoped<NightViewer>();
        services.AddScoped<ClubAccess>();
        services.AddScoped<GameKnights.Library.Contracts.ICollectionAccess>(sp => sp.GetRequiredService<ClubAccess>());
        services.AddScoped<AppFeedbackScreen>();
        services.AddScoped<WaitingListScreen>();
        services.AddScoped<WithdrawFromNightScreen>();
        services.AddScoped<OrganiserOverrides>();
        services.AddScoped<MembersScreen>();
        services.AddScoped<EmailSetupScreen>();
        services.AddScoped<DashboardScreen>();
        services.AddScoped<NightControlScreen>();
        services.AddScoped<MeScreen>();
        services.AddScoped<HomeScreen>();
        services.AddScoped<ClaimNameScreen>();
        services.AddScoped<PastNightsScreen>();
        services.AddScoped<ExportsScreen>();
        services.AddScoped<AuditScreen>();
        services.AddScoped<PlacementRulesScreen>();
        services.AddScoped<ClubDefaultsScreen>();
        services.AddScoped<GameKnights.Membership.Contracts.IClubCurrentNight, ClubCurrentNight>();
        services.AddScoped<GameKnights.GameNights.Contracts.IOfferedNightStrategies, OfferedNightStrategies>();
        services.AddScoped<StrategiesScreen>();
        services.AddScoped<ClubImport>();
        services.AddScoped<PastNightsHistory>();
        services.AddSingleton<ImportRuns>();
        services.AddScoped<ClubExportScreen>();
        services.AddScoped<BackupsScreen>();
        services.AddScoped<SystemAdminsScreen>();
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new NightPresentationInRequests()));
        // Read by a converter of its own, so the description is told its names.
        services.AddOpenApi(o => o.AddSchemaTransformer((schema, context, _) =>
        {
            if ((Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type) == typeof(NightPresentation))
            {
                schema.Enum = [NightPresentationName.WholeNight, NightPresentationName.Guided];
            }

            return Task.CompletedTask;
        }));
        return services;
    }

    public static IEndpointRouteBuilder MapGameKnightsApi(this IEndpointRouteBuilder app, bool useDevSignIn)
    {
        app.MapSignInEndpoints(useDevSignIn);
        if (!useDevSignIn)
        {
            app.MapAuth0Endpoints();
        }

        // Answers only when a setup token is configured (Key Vault on Azure), so development has none
        // unless a test sets one; it signs in through Auth0 or, without it, the development sign-in.
        app.MapFirstOrganiserLink();

        // Each capability's own operations, then the screens composed across capabilities.
        app.MapLibraryApi();
        app.MapMembershipApi();
        app.MapGameNightsApi();
        app.MapNotificationsApi();
        app.MapStatsApi();
        app.MapOpenLinkEndpoints();
        app.MapAttendeeCookieEndpoints();
        app.MapSeatingEndpoints();
        app.MapNominationEndpoints();
        app.MapMemberEndpoints();
        app.MapDashboardEndpoints();
        app.MapNightControlEndpoints();
        app.MapMeEndpoints();
        app.MapHomeEndpoints();
        app.MapDemocracyNightEndpoints();
        app.MapAppFeedbackEndpoints();
        app.MapWaitingListEndpoints();
        app.MapClaimNameEndpoints();
        app.MapPastNightsEndpoints();
        app.MapExportEndpoints();
        app.MapAuditEndpoints();
        app.MapPlacementRuleEndpoints();
        app.MapClubDefaultsEndpoints();
        app.MapStrategyEndpoints();
        app.MapEmailSetupEndpoints();
        app.MapImportEndpoints();
        app.MapSystemAdminEndpoints();
        app.MapClubExportEndpoints();
        app.MapBackupEndpoints();
        app.MapOpenApi();
        // Unknown API paths answer as an API (ProblemDetails 404), not with the themed HTML not-found page.
        app.Map("/api/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found"));
        return app;
    }
}
