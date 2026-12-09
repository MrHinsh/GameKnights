# Library: Reference

**Decides:** where game data (names, players, weight, expansions) comes from.

**Who chooses:** the deployment, by configuration (`Bgg:UseRecordedStub`).

**Interface:** `IGameReference` (Library.Contracts).

| Strategy | How it works |
| --- | --- |
| [Bgg](Bgg/README.md) | Reads the BGG XML API, politely spaced and retried. |
| [Recorded](Recorded/README.md) | A recorded catalogue, so development and tests never call BGG. |
