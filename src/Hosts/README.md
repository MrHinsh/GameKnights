# Hosts

The projects that run the app and wire it together. Only hosts reference strategies.

| Project | What it does |
| --- | --- |
| `GameKnights.Api` | Maps every capability's API (`Map<Capability>Api`) and the screens composed across capabilities (`Screens/`, `Endpoints/`); owns the club's cookie sign-in, the sign-in strategies, the first-organiser link and the API description at `/openapi/v1.json`. |
| `GameKnights.Api.Client` | `IClubApi` and `HttpClubApi`, the front ends' only way in; views of cross-capability screens in `Screens/`. Each capability's own responses are in its Contracts. |
| `GameKnights.Web` | The screen host: App, Routes, layout, Home and the organiser dashboard; serves every `.Razor` project's pages (`ScreenAssemblies`). The theme is `wwwroot/app.css`, served at `/_content/Web/app.css`. |
| `GameKnights.Workers` | The minute worker (phases), the message worker and the outbox dispatcher. |
| `GameKnights.Host` | The one deployable: runs the API, the screens and the workers together, and wires each extension point's strategy. |
| `GameKnights.AppHost`, `GameKnights.ServiceDefaults` | Local orchestration with .NET Aspire, and shared telemetry and health settings. |
