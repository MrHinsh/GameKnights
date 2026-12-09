# Notes for agents

This repository is public, and other groups host their own copies.

- All data in the repo that's private must be in the git-ignored `private/` folder; keys and a
  deployment's values (domains, client ids, secrets) go to Key Vault. Environment files hold public
  names only.
- Never overwrite or rewrite a file in `private/`. Read it first and change only the entry being
  added; never remove or blank a value someone else wrote.
- At no time lose anything.
- Every page uses the shared layout and the theme roles in src/Hosts/GameKnights.Web/wwwroot/app.css, and follows the
  design canvas. No page is built or added until Martin has approved its design. No page names a colour or font directly; a new page is not done until it matches the
  design.
- Any change to `docs/` reconciles the whole spec with it (spec, plan, data model, contracts and
  tasks, then `/speckit-analyze`) and updates every README.md it affects: the root README and those
  under `src/`. The change isn't done until they all agree.
- No work goes in without parity: every commit that adds or changes a screen or a journey moment also
  adds or changes its API operation and its MCP tool, unless the journey list exempts that moment with a
  reason. The parity test must pass on every commit.
