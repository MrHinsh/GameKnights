# 14 Issue drafts

Drafts for GitHub issues from the open findings, as of the re-check on 2026-12-15. None have been filed.
Fixed findings are left out: UX-0002, -0003, -0005, -0006, -0007 and -0012.
Labels come from the repo's existing set only.

**Before filing:** the repo is public.
- UX-0015 names no one on purpose. Keep the name out of the issue.
- UX-0016 concerns a sign-in route. Check it privately first, then file it.

---

## 1. Show a loading state that screen readers announce, and cut slow first-byte times
**Labels:** `bug`, `accessibility`
**Finding:** UX-0001 (High)

A 3 px progress bar now shows while a page loads, but it is `aria-hidden`, so screen readers aren't told anything is loading. The server is also slow: the night page took 6.6 s for its first byte, Export 4.8 s, Home 3.4 s and Past nights 2.7 s.

**Acceptance criteria**
- [ ] Any navigation or action over 300 ms shows visible progress within 100 ms.
- [ ] That progress is announced to assistive technology, for example through a polite live region.
- [ ] Pages over 1 s render their shell first.
- [ ] On a throttled 4G phone, every route shows progress.

---

## 2. Keep the night page short on a phone once people sign up
**Labels:** `enhancement`
**Finding:** UX-0004 (High)

On 11 Dec, with 43 people coming, the page was 22,305 px tall at 390 px wide, with 320 controls. Today's night is empty, so this couldn't be re-measured. The page still renders every person and every game in full.

**Acceptance criteria**
- [ ] On a 390 px phone, the member's own status and main action show without scrolling.
- [ ] The people and games lists are collapsed or paged, and search is kept.

---

## 3. Give the club one short, stable link with a Copy button
**Labels:** `enhancement`
**Finding:** UX-0008 (Medium)

The club link is a 137-character token. The header and the Home tile each carry a different token. The README promises a short link.

**Acceptance criteria**
- [ ] One short club link that doesn't change between page loads.
- [ ] It is shown with a Copy button.

---

## 4. Decide whether visitors may see every member's full name
**Labels:** `question`
**Finding:** UX-0009 (Medium, privacy)

Without signing in, the "Pick your name" list shows 273 full names.

**Acceptance criteria**
- [ ] The decision is recorded in the spec.
- [ ] If names stay visible, the welcome text says so.

---

## 5. Page and search the Members list
**Labels:** `enhancement`, `accessibility`
**Finding:** UX-0011 (Medium)

The Members page renders all 276 people at once: 830 controls, 208 KB of HTML, and 39,733 px tall on a phone.

**Acceptance criteria**
- [ ] It shows the first 25, with search and filters (new, organisers).
- [ ] It responds in under 1 s.
- [ ] Keyboard users don't have to tab through hundreds of controls.

---

## 6. Make the header match layout C, or record why it doesn't
**Labels:** `enhancement`, `documentation`
**Finding:** UX-0013 (Low)

On desktop, Past nights, Collection and Stats sit in the right of the header. Layout C puts Past nights under Nights, and has no Collection or Stats item.

**Acceptance criteria**
- [ ] The header matches layout C, or the difference is recorded as a design decision.

---

## 7. Record what Home does when two nights are active
**Labels:** `documentation`
**Finding:** UX-0014 (Low)

**Acceptance criteria**
- [ ] The design states what Home does when two nights are active.

---

## 8. Check a name on the live site that isn't from the scenario
**Labels:** `bug`, `question`
**Finding:** UX-0015 (High, privacy)

An organiser account on the live site carries a name that isn't in `tests/assets/senario-democracy-01.json`. It may be a real person's sign-in name. The name is in the private assessment notes. Don't write it here.

**Acceptance criteria**
- [ ] Martin confirms who it is.
- [ ] If it's real, the live site shows only placeholder names.
- [ ] New account holders choose a display name rather than taking the name from their sign-in provider.

---

## 9. Show one name for an account everywhere, and check for development sign-in accounts on the live site
**Labels:** `bug`
**Finding:** UX-0016 (Medium)

The header calls the signed-in account "Hannah Hughes", while Members and System admins call it "MrHinsh". The `/me` page says the account uses the development sign-in, and it holds organiser and admin rights. For a visitor who isn't signed in, `/dev/sign-in` returns 404.

**Acceptance criteria**
- [ ] An account shows the same display name everywhere.
- [ ] The live site holds no development sign-in accounts.
- [ ] The development sign-in can't be turned on in the live environment.

---

## 10. Say "Nobody has signed up yet" when the tray is empty
**Labels:** `bug`, `good first issue`
**Finding:** UX-0017 (Low)

With 0 people coming, the Build tables tray says "Everyone has a seat."

**Acceptance criteria**
- [ ] With 0 people coming, the tray says "Nobody has signed up yet."

---

## 11. Show the Past nights count once
**Labels:** `bug`, `good first issue`
**Finding:** UX-0018 (Low)

"102 past nights." appears above the heading and again under the filters.

**Acceptance criteria**
- [ ] The count appears once, or its first copy is visually hidden as a live region.

---

## 12. Fix the skipped heading level on Collection, and the small "‹ Past nights" target
**Labels:** `accessibility`, `good first issue`
**Findings:** the structure re-check, and the rest of UX-0010

`/collection` skips a heading level. "‹ Past nights" is 23 px tall at 390 px wide, under the 24 px minimum in WCAG 2.2 SC 2.5.8.

**Acceptance criteria**
- [ ] Headings on `/collection` don't skip a level.
- [ ] "‹ Past nights" is at least 24 × 24 px.
