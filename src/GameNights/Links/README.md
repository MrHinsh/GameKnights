# GameNights: Links

**Decides:** how signed links (the open link, tables links, invites, the setup link) are made and read.

**Who chooses:** the deployment; one strategy today.

**Interface:** `IGameNightLinks` (GameNights.Contracts), with `ITableLinks` (Seating) and `IInviteLinks` (Membership).

| Strategy | How it works |
| --- | --- |
| [DataProtection](DataProtection/README.md) | Links signed with ASP.NET Core Data Protection keys. |
