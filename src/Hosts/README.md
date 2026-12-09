# Hosts

The projects that run the app and wire it together. Only hosts reference strategies.

| Project | What it does |
| --- | --- |
| `GameKnights.Api` | Maps every capability's API (`Map<Capability>Api`) and the screens composed across capabilities (`Screens/`, `Endpoints/`); owns the club's cookie sign-in, the one sign-in address (`/sign-in`, which goes on to the configured sign-in strategy), the first-organiser link, the redirects to a notice (`/notice/{code}`) when a link can't be used, and the API description at `/openapi/v1.json`. An unknown `/api` path answers problem details with 404. |
| `GameKnights.Api.Client` | `IClubApi` and `HttpClubApi`, the front ends' only way in; views of cross-capability screens in `Screens/`. Each capability's own responses are in its Contracts. |
| `GameKnights.Web` | The screen host: App, Routes, layout, Home (the public welcome, with the club's logo and what to do), the notice, Page not found and error pages, "Sign in first", the organiser dashboard and Club settings (`/organiser/club`, the club's defaults for new nights), and the organiser menu as the design canvas has it (Dashboard, Seating — the Build tables page —, Members, Nominate games; behind a Menu button on a phone); serves every `.Razor` project's pages (`ScreenAssemblies`). The theme roles and both themes are in `wwwroot/app.css`, served at `/_content/Web/app.css`. Each theme has a folder, `wwwroot/themes/<theme>/`, with `theme.json` (its main colour, page background and logo file) and its logo if it has one, served at `/_content/Web/themes/<theme>/`; the fonts are in `wwwroot/fonts/`. |
| `GameKnights.Mcp` | The MCP server host (the AI front end): `/mcp` over Streamable HTTP, for account holders only. Serves every `.Mcp` project's tools, resources and prompts (`McpAssemblies`); `/mcp` needs an access token (Auth0's, or `Bearer dev-{personId}` in development), answering 401 with its protected resource metadata without one; `ForwardAccessToken` carries the caller's account to the API as the screens do. |
| `GameKnights.Workers` | The minute worker (opens each series' next night, announces phases that open or close on a schedule and never closes one an organiser closes by hand, and refreshes stale BGG games), the message worker and the outbox dispatcher. |
| `GameKnights.Host` | The one deployable: runs the API, the screens and the workers together, and wires each extension point's strategy. |
| `GameKnights.AppHost`, `GameKnights.ServiceDefaults` | Local orchestration with .NET Aspire, and shared telemetry and health settings. |
