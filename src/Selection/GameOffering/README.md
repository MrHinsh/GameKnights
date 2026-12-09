# Selection: GameOffering

**Decides:** which games are offered for a night, and the rules for offering them.

**Who chooses:** the night's selection mode (Democracy names HostPicks).

**Interface:** `IGameOfferingPolicy` in `GameKnights.Selection.Contracts`.

| Strategy | How it works |
| --- | --- |
| [HostPicks](HostPicks/README.md) | Each host nominates up to a few games they will bring, marks one as preferred, and sets the player range and expansions. |
