# Library

Games, as a cache of BGG data, and later collections and loans. The Games capability lives here until it is split out.

## Projects

- `GameKnights.Library`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Library.Contracts`: the only code shared across the API: requests, responses, events, queries and extension point interfaces.
- Screens: `GameKnights.Library.Razor`: the game card used by the game night page and the host call.

## API

`MapLibraryApi`: game search.

## Extension points

| Extension point | What it decides |
| --- | --- |
| [Reference](Reference/README.md) | Where game data comes from |
