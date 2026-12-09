# People.SignIn: Auth0

## How it works

Each deployment uses its own Auth0 tenant, set up by `Setup-Environment.ps1`. `/auth/sign-in` sends the person to Auth0 (emailed code, Google or Microsoft); Auth0 returns to `/signin-oidc`, the person is found or created by verified email, and the club's own `club` cookie carries who they are here. Signing out also ends the Auth0 session (`/signout-callback-oidc`). A sign-in method that fails shows `/auth/sign-in-failed`.

## Settings

| Setting | Default |
| --- | --- |
| `Auth0:Domain` | none; without it Auth0 is not added |
| `Auth0:ClientId` | none |
| `Auth0:ClientSecret` | none (Key Vault) |

## Front ends

None of its own: the API maps its endpoints; screens link to `/auth/sign-in`.
