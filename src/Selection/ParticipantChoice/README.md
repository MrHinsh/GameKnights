# Selection: ParticipantChoice

**Decides:** how participants say what they want to play. It only collects ballots; they are assessed at table building.

**Who chooses:** the night's selection mode (Democracy names RankedChoice).

**Interface:** `IParticipantChoicePolicy` in `GameKnights.Selection.Contracts`.

| Strategy | How it works |
| --- | --- |
| [RankedChoice](RankedChoice/README.md) | Each participant ranks the games they most want to play, in order, and can tick others they'd be happy to play. |
