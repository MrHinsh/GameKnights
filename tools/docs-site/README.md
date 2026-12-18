# Docs site

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

The Hugo site behind <https://mrhinsh.github.io/GameKnights/>. It shows `docs/` (not `docs/archive/`), the root README on the home page, and the READMEs under `src/` as Code.

- **Markdown files** become pages, and links between them keep working: `.md` links point at the `.html` pages.
- **Everything else**, such as the design canvas boards and images, is served as it is.
- **The app's theme** (`src/Hosts/GameKnights.Web/wwwroot`) is served under `wwwroot/`, and the boards are pointed at it when the site is published.

The site is published by `.github/workflows/docs-pages.yml` on every push to `main` that touches docs, specs, this folder or the theme.

To build it locally (Hugo extended, the version pinned in the workflow):

```powershell
hugo --destination "$env:TEMP\docs-public"
```

Run it from this folder. Locally the boards look for the theme at `../src/...`, so open them from the repo, not from the build folder.
