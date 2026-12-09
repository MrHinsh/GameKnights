# Library.Reference: Bgg

## How it works

Reads game details, searches and expansions from the BGG XML API, at most one call per interval, retrying when BGG asks to wait.

## Settings

| Setting | Default |
| --- | --- |
| `Bgg:BaseUrl` | `https://boardgamegeek.com/xmlapi2/` |
| `Bgg:Token` | none |
| `Bgg:MinimumInterval` | 5 seconds |
| `Bgg:Retries` | 4 |
| `Bgg:RetryDelay` | 5 seconds |
| `Bgg:UseRecordedStub` | true (set false to use this strategy) |

## Front ends

None: the game search and the host call use it through Library.
