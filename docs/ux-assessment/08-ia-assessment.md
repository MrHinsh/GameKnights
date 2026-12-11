# 08 Information architecture

## Observed structure (signed in as organiser and system admin)

- **Header:** Nights, Organise, Admin. At the right: Past nights, Collection, and the "MrHinsh ▾" menu.
- **Phone:** bottom tabs Nights, Organise, Me (layout C ✓).
- **Organise side menu:** Dashboard, Nights and series, Build tables, Members, Policies, Club settings, Audit trail (matches design.md:834).
- **Admin:** Theme, Email, Import and export, Backups, System admins.
- **Home:** three tile groups ("Your pages", Organise, Admin), 18 tiles in all. They repeat the menus.

## Assessment

- **Strengths:**
  - The groups follow roles clearly.
  - Breadcrumbs show on organiser pages ("Organise › Build tables").
  - Current pages are marked with a bar and bold text.
- **Labels that don't match addresses:**
  - "Policies" points to `/organiser/placement-rules`. That's harmless to users, but the address leaks the old name.
  - Admin's "Import and export" tile is one item, but its pages are separate (`/admin/import`, `/admin/export`).
- **Duplication:** Home's 18 tiles plus the header and side menu give three ways to reach the same pages. Tiles that carry a live status (e.g. "43 of 43 have picked") earn their place; the rest are noise (UX-0013).
- **The night page carries too much:**
  - the claim step;
  - sign-up;
  - who's coming, with picks;
  - games offered;
  - hosting;
  - footer tools.
  These make one long scroll (UX-0004). Recommended: tabs or anchored sections (Me / Who's coming / Games / Host), with the person's own status pinned at the top.
- **Not tested:** card sort and tree test with real members (see 11).
