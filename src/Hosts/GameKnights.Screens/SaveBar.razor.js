// The save bar's leave check (board S1): with unsaved changes, a link (a menu link or a tab) or the browser's back asks first.
// Links and back are caught here because a page's own links are followed by the browser's enhanced navigation, which
// the page's circuit is not told about.
let guarded = null;

export function guard(dotnetRef) {
  unguard();
  const state = { dirty: false, sentinel: false, unwinding: false, ref: dotnetRef };

  // A reload, a typed address or a script's location change (the phone Admin selector): the browser asks first.
  state.unload = e => { e.preventDefault(); e.returnValue = ''; };

  state.click = e => {
    if (!state.dirty || e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
    const a = e.target instanceof Element ? e.target.closest('a[href]') : null;
    if (!a || (a.target && a.target !== '_self') || a.hasAttribute('download')) return;
    const url = new URL(a.href, location.href);
    if (url.origin !== location.origin || (url.pathname === location.pathname && url.search === location.search)) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    state.ref.invokeMethodAsync('Leaving', url.href);
  };

  // Back: while there are changes an extra entry for this page is on the history, so back stays here and asks.
  state.pop = e => {
    // The sentinel taken off after Save or Cancel: the page stays as it is, so nothing else hears it.
    if (state.unwinding) {
      state.unwinding = false;
      state.sentinel = isSentinel(history.state);
      e.stopImmediatePropagation();
      return;
    }

    if (state.dirty && state.sentinel) {
      state.sentinel = false;
      e.stopImmediatePropagation();
      state.ref.invokeMethodAsync('Leaving', null);
      return;
    }

    // Any other traversal: the flag follows whether the entry now current is the sentinel.
    state.sentinel = isSentinel(history.state);
  };


  document.addEventListener('click', state.click, true);
  window.addEventListener('popstate', state.pop, true);
  guarded = state;
}

const SENTINEL = 'gkSaveBarSentinel';

function isSentinel(s) {
  return !!(s && typeof s === 'object' && s[SENTINEL]);
}

function pushSentinel(state) {
  const s = history.state && typeof history.state === 'object' ? history.state : {};
  history.pushState({ ...s, [SENTINEL]: true }, '', location.href);
  state.sentinel = true;
}

export function setDirty(dirty) {
  if (!guarded) return;
  guarded.dirty = dirty;
  if (dirty) window.addEventListener('beforeunload', guarded.unload);
  else window.removeEventListener('beforeunload', guarded.unload);
  if (dirty && !guarded.sentinel) {
    pushSentinel(guarded);
  } else if (!dirty && guarded.sentinel && isSentinel(history.state)) {
    // Clean again (Save or Cancel): take the sentinel off, so back leaves the page and a later edit pushes a fresh one.
    guarded.unwinding = true;
    guarded.sentinel = false;
    history.back();
  }
}

/// Stay: put the extra entry back so the next back asks again.
export function stay() {
  if (guarded && guarded.dirty && !guarded.sentinel) {
    pushSentinel(guarded);
  }
}

/// Leave to a link's address, or back (null).
export function leave(url) {
  const state = guarded;
  unguard();
  if (url) {
    if (window.Blazor && typeof window.Blazor.navigateTo === 'function') window.Blazor.navigateTo(url);
    else location.assign(url);
  } else {
    history.go(state && state.sentinel ? -2 : -1);
  }
}

export function unguard() {
  if (!guarded) return;
  document.removeEventListener('click', guarded.click, true);
  window.removeEventListener('popstate', guarded.pop, true);
  window.removeEventListener('beforeunload', guarded.unload);
  guarded = null;
}

export function open(dialog) {
  if (!dialog || dialog.open) return;
  // Escape is the same as Stay.
  dialog.addEventListener('cancel', () => stay(), { once: true });
  dialog.showModal();
}

export function close(dialog) {
  if (dialog?.open) dialog.close();
}
