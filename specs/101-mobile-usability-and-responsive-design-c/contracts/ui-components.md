# UI component contracts: #101

All in `src/Hosts/GameKnights.Web/Shared/`, styled only through theme roles in `app.css`, each with help that passes `HelpTests`.

## SaveBar (board S1)
- Inputs: `IsDirty`, `IsSaving`, `OnSave`, `OnDiscard`, optional `Message`.
- Sticky at the bottom of the viewport on a phone, at the form's end on desktop; one per page; Save is at least 44 px tall.
- Announces save result in a live region.

## CompactList<TItem> (board S2)
- Inputs: `Load(search, filter, page, pageSize)` returning items and `total`; `Row` template; filter chips; `RememberKey`.
- 25 rows by default, 50 on request; empty state "Nothing matches" with Clear filters; search debounced.

## BottomSheet ("sheet")
- Used for filters, row actions, the person sheet and table menu; focus trapped, Escape and a Close button dismiss; a button for every drag.

## Admin page selector (board S3)
- Under 768 px the Admin side menu renders as a labelled select of the same links.
