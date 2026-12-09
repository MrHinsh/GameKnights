# SignIn

## Why it exists

Some screens need to know who someone is, such as nominating games or building tables. Each club must be able to choose how people prove who they are, without changing code.

## What choosing it decides

How someone proves who they are before the club's `club` cookie is issued. The deployment chooses, by configuration: Development in the Development environment (or with `Auth:UseDevelopmentSignIn`), Auth0 otherwise.

## How the choices differ

Auth0 is for real clubs: emailed code, Google or Microsoft. Development is for developers and tests only, and never runs outside development.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Auth0](Auth0/README.md) | Sign in with the club's own Auth0 tenant: emailed code, Google or Microsoft. | Built |
| [Development](Development/README.md) | Pick a seeded member, or sign in as someone new by email, with no identity provider. | Built |
