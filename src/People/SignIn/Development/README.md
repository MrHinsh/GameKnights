# People.SignIn: Development

## How it works

A stand-in for the identity provider in development. `/dev/sign-in` lists the seeded members to sign in as, and a form to sign in as someone new by email, as if their one-time code was entered. Never mapped outside development.

## Settings

| Setting | Default |
| --- | --- |
| `Auth:UseDevelopmentSignIn` | false (always on in the Development environment) |

## Front ends

None of its own: the API maps `/dev/sign-in`.
