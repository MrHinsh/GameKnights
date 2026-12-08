# Notes for agents

This repository is public, and other groups host their own copies.

- All data in the repo that's private must be in the git-ignored `private/` folder; keys and a
  deployment's values (domains, client ids, secrets) go to Key Vault. Environment files hold public
  names only.
- Never overwrite or rewrite a file in `private/`. Read it first and change only the entry being
  added; never remove or blank a value someone else wrote.
- At no time lose anything.
