// The sheets drawn over a page (.np-ov: filters, sort and the like) and the keyboard: focus goes into a sheet as it opens and
// back to what opened it as it closes, and Escape closes the sheet on top only, as its scrim does. Loaded once by App.razor.
const shown = ov => ov.getClientRects().length > 0; // some are for a phone only
const openers = new Map();

// What had the focus before each sheet, for a person who moved into it before the sheet's own script was running.
const cameFrom = new WeakMap();
document.addEventListener('focusin', e => {
  const sheet = e.target.closest?.('[role=dialog]');
  if (sheet && e.relatedTarget && !sheet.contains(e.relatedTarget) && !cameFrom.has(sheet)) cameFrom.set(sheet, e.relatedTarget);
});
window.gkCameFrom = sheet => cameFrom.get(sheet) ?? null;

// Focus goes to `to` only when it is nowhere, as after what had it was replaced (LoadingContent.razor): never taken from
// where the person has moved to.
window.gkFocusIfLost = to => {
  const at = document.activeElement;
  if (!at || at === document.body) to?.focus({ preventScroll: true });
};

const settle = () => {
  for (const [ov, opener] of openers) {
    if (ov.isConnected) continue;
    openers.delete(ov);
    const at = document.activeElement;
    // Only when focus went with the sheet: never taken from where the person has moved to.
    if ((!at || at === document.body || at.matches('[role=dialog]')) && opener?.isConnected && !opener.disabled) opener.focus({ preventScroll: true });
  }

  for (const ov of document.querySelectorAll('.np-ov')) {
    if (openers.has(ov) || !shown(ov)) continue;
    const at = document.activeElement;
    const sheet = ov.querySelector('[role=dialog]');
    openers.set(ov, ov.contains(at) ? window.gkCameFrom(sheet) : at);
    if (!sheet || ov.contains(at)) continue;
    sheet.tabIndex = -1;
    sheet.focus({ preventScroll: true });
  }
};

new MutationObserver(settle).observe(document.body, { childList: true, subtree: true });

// Capture, so a sheet this one lies over (SheetDialog) sees the key as used.
document.addEventListener('keydown', e => {
  if (e.key !== 'Escape' || e.defaultPrevented) return;
  const top = [...document.querySelectorAll('.np-ov')].filter(shown).at(-1);
  if (!top) return;
  e.preventDefault();
  // An open drop-down in the sheet closes first (App.razor).
  if (top.contains(e.target) && e.target.closest('details[open]')) return;
  top.querySelector('.np-scrim')?.click();
}, true);
