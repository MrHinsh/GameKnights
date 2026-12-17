// The save bar's leave check (board S1): with unsaved changes, a link (a menu link or a tab) or the browser's back asks first.
// Links and back are caught here because a page's own links are followed by the browser's enhanced navigation, which
// the page's circuit is not told about.
let guarded = null;

export function guard(dotnetRef) {
  unguard();
  const state = { dirty: false, sentinel: false, ref: dotnetRef };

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
    if (!state.dirty || !state.sentinel) return;
    state.sentinel = false;
    e.stopImmediatePropagation();
    state.ref.invokeMethodAsync('Leaving', null);
  };


  document.addEventListener('click', state.click, true);
  window.addEventListener('popstate', state.pop, true);
  guarded = state;
}

export function setDirty(dirty) {
  if (!guarded) return;
  guarded.dirty = dirty;
  if (dirty && !guarded.sentinel) {
    history.pushState(history.state, '', location.href);
    guarded.sentinel = true;
  }
}

/// Stay: put the extra entry back so the next back asks again.
export function stay() {
  if (guarded && guarded.dirty && !guarded.sentinel) {
    history.pushState(history.state, '', location.href);
    guarded.sentinel = true;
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
