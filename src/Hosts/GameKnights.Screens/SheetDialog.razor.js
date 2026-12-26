// Keeps the keyboard with an open sheet: Escape closes it wherever focus is, focus lost to a button that was disabled or taken away
// stays in the sheet, and when the sheet goes focus returns to what opened it (or to `after`, when that has gone too).
const open_ = new WeakMap();

export function open(box, sheet, after) {
  if (!box?.isConnected || open_.has(box)) return;
  // On a slow connection the person may be typing in the sheet before this runs: their field keeps the focus.
  const inside = box.contains(document.activeElement);
  const opener = inside ? window.gkCameFrom?.(box) : document.activeElement;
  const state = { waiting: null };
  open_.set(box, state);
  let last = inside ? document.activeElement : null;

  const lost = () => { const a = document.activeElement; return !a || a === document.body || a.disabled === true; };

  const key = e => {
    if (e.key !== 'Escape' || e.defaultPrevented) return;
    const at = e.target;
    // Escape in a name list closes the list, and in an open drop-down the drop-down: not the sheet.
    if (at?.getAttribute?.('role') === 'combobox' && at.getAttribute('aria-expanded') === 'true') return;
    if (at?.closest?.('details[open]') && box.contains(at)) return;
    sheet.invokeMethodAsync('Escape').catch(() => { });
  };

  const focused = e => { if (box.contains(e.target) && e.target !== box) { last = e.target; state.waiting = null; } };

  const follow = new MutationObserver(() => {
    if (!box.isConnected) {
      follow.disconnect();
      document.removeEventListener('keydown', key);
      document.removeEventListener('focusin', focused);
      if (!lost()) return;
      const back = opener?.isConnected && opener !== document.body && !opener.disabled ? opener : after ? document.querySelector(after) : null;
      back?.focus({ preventScroll: true });
      return;
    }

    if (lost()) {
      // A button waiting for its save gets its focus back when it can be pressed again.
      state.waiting = last;
      box.focus({ preventScroll: true });
    } else if (state.waiting && document.activeElement === box && state.waiting.isConnected && !state.waiting.disabled) {
      state.waiting.focus({ preventScroll: true });
    }
  });

  document.addEventListener('keydown', key);
  document.addEventListener('focusin', focused);
  follow.observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['disabled'] });
  if (!inside) box.focus();
}

/** What was chosen shows at the sheet's top: the sheet goes there, and focus with it, on to `at` when there is one. */
export function top(box, at) {
  if (!box?.isConnected) return;
  const state = open_.get(box);
  const next = at ? box.querySelector(at) : null;
  // While the choice is being saved it can't take focus yet: it gets it when it can.
  if (state) state.waiting = next;
  box.scrollTop = 0;
  if (next && !next.disabled) { next.focus(); return; }
  box.focus({ preventScroll: true });
}
