# 09 Systemic opportunities

1. **A rule for progress and feedback across the whole app.** It fixes UX-0001 on every page at once:
   - a global navigation progress bar;
   - a disabled, busy state on buttons while an action runs;
   - a shell-first render on pages slower than 1 s.
2. **A list pattern that scales.** One shared component for long lists of people and games, with search, collapse and paging. It serves the night page, Members, the claim step and the Build tables tray (UX-0003, -0004, -0005, -0011).
3. **One rule for "who am I" on every page.** A single place decides whether the browser is a signed-in member, a name-only member, or a visitor with no name. Every page asks it, so copy like "No account needed" can't leak to the wrong person (UX-0002, -0003).
4. **One component for showing a person.** It shows the first name, adding a surname or initial whenever two names clash, and is used everywhere (UX-0007).
5. **Check guardrails for irreversible actions.** Publishing, restoring and resetting the club link should all confirm in the same way, giving a count of who is affected (UX-0006).
6. **Performance budgets in the spec**, with an automated check of server response time (TTFB) for each route in E2E.
