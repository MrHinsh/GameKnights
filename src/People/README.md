# People

Who someone is: person, profile (BGG and BGA usernames) and sign-in identities, merged by verified email.

## Projects

- `GameKnights.People`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.People.Contracts`: the only code shared across the API: requests, responses, events, queries and extension point interfaces.
- Screens: none of its own yet.

## API

None of its own yet; its operations are in the cross-capability screens of `GameKnights.Api`.

## Extension points

| Extension point | What it decides |
| --- | --- |
| [SignIn](SignIn/README.md) | How someone proves who they are |
