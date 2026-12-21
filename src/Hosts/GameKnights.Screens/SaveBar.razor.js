// The save bar's leave check (board S1): with unsaved changes, a link (a menu link or a tab) or the browser's back asks first.
// Links and back are caught here because a page's own links are followed by the browser's enhanced navigation, which
// the page's circuit is not told about.
let guarded = null;

export function guard(dotnetRef) {
  unguard();
  // The sentinel may already be the current entry: one left on the history by an earlier visit, clean.
  const state = { dirty: false, sentinel: isSentinel(history.state), ref: dotnetRef };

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
    if (state.dirty && state.sentinel) {
      state.sentinel = false;
      e.stopImmediatePropagation();
      state.ref.invokeMethodAsync('Leaving', null);
      return;
    }

    // Back from a clean sentinel (left after Save or Cancel) lands on this same page's own entry: go on back, so one
    // back still leaves the page. The sentinel comes off only here, when the person goes back, never by a script
    // traversal on Save, which a reload or a link straight after Save would cut short.
    if (!state.dirty && state.sentinel && !isSentinel(history.state)) {
      state.sentinel = false;
      e.stopImmediatePropagation();
      history.back();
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

export function setDirty(dirty, bar) {
  if (!guarded) return;
  guarded.dirty = dirty;
  keepClear(dirty ? bar : null);
  if (dirty) window.addEventListener('beforeunload', guarded.unload);
  else window.removeEventListener('beforeunload', guarded.unload);
  // Clean again (Save or Cancel) leaves the sentinel where it is: a later edit reuses it, and back skips it (pop).
  if (dirty && !guarded.sentinel) {
    pushSentinel(guarded);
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

// While the bar shows (board S1: "fields scroll clear of it"), the page's foot is padded by the bar's height, and the
// field being edited is scrolled into view whenever the docked bar would cover it.
let clear = null;

function keepClear(bar) {
  if (clear && clear.bar === bar) return;
  if (clear) {
    document.removeEventListener('focusin', clear.check, true);
    document.removeEventListener('input', clear.check, true);
    window.visualViewport?.removeEventListener('resize', clear.check);
    clear.resize?.disconnect();
    document.documentElement.style.removeProperty('--save-bar-h');
    document.documentElement.classList.remove('save-bar-on');
    clear = null;
  }
  if (!bar) return;
  const setHeight = () => document.documentElement.style.setProperty('--save-bar-h', `${bar.offsetHeight}px`);
  const check = () => requestAnimationFrame(() => {
    setHeight();
    const field = document.activeElement;
    if (!(field instanceof HTMLElement) || bar.contains(field) || field === document.body) return;
    const top = Math.min(bar.getBoundingClientRect().top, window.visualViewport ? window.visualViewport.height : innerHeight);
    const r = field.getBoundingClientRect();
    if (r.bottom > top - 8 || r.top < 0) field.scrollIntoView({ block: 'center' });
  });
  clear = { bar, check, resize: typeof ResizeObserver === 'function' ? new ResizeObserver(setHeight) : null };
  clear.resize?.observe(bar);
  document.documentElement.classList.add('save-bar-on');
  setHeight();
  document.addEventListener('focusin', check, true);
  document.addEventListener('input', check, true);
  window.visualViewport?.addEventListener('resize', check);
  check();
}

export function unguard() {
  keepClear(null);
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
