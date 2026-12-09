# People: SignIn

**Decides:** how someone proves who they are before the club's cookie (`club`) is issued.

**Who chooses:** the deployment, by configuration: the development sign-in in development (or `Auth:UseDevelopmentSignIn`), Auth0 otherwise.

**Interface:** each strategy signs a person in through `ISignIn` and builds the club's cookie with `IClubPrincipals` (People.Contracts); the host adds and maps it.

| Strategy | How it works |
| --- | --- |
| [Auth0](Auth0/README.md) | Sign in with the deployment's own Auth0 tenant: emailed code, Google or Microsoft. |
| [Development](Development/README.md) | Pick a seeded member, or sign in as someone new by email, without an identity provider. |
