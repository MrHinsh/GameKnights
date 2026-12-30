// The save bar's leave check (board S1): with unsaved changes, a link (a menu link or a tab) or the browser's back asks first.
// Links and back are caught here because a page's own links are followed by the browser's enhanced navigation, which
// the page's circuit is not told about.
//
// The page counts its changes on the server, one trip away. So when a field changes or a button is pressed, the browser
// asks the page at once whether anything is unsaved, and a link or back pressed before the answer is held until it comes
// (#115). A reload can't be held: until the answer comes, or while a field is still being typed in, the browser asks.
let guarded = null;

export function guard(dotnetRef, bar) {
  unguard();
  // The sentinel may already be the current entry: one left on the history by an earlier visit, clean.
  // typing: the field typed in and not left yet; checks: answers on their way; held: what waits for them.
  const state = {
    dirty: false, sentinel: isSentinel(history.state), ref: dotnetRef, bar, page: bar.closest('main') ?? document.body,
    typing: null, checks: 0, held: null, pass: false,
  };

  // A reload, a typed address or a script's location change (the phone Admin selector): the browser asks first.
  state.unload = e => {
    if (!state.dirty && !state.checks && !state.typing?.isConnected) return;
    e.preventDefault();
    e.returnValue = '';
  };

  const onPage = el => el instanceof Element && state.page.contains(el) && !el.closest('.save-bar, .save-bar-leave');

  state.input = e => {
    if (!onPage(e.target)) return;
    state.typing = e.target;
    arm(state);
  };

  state.change = e => {
    if (!onPage(e.target)) return;
    state.typing = null;
    check(state);
  };

  // A field left with no change event of its own (its value was put back, or filled in for the person) is asked about too.
  state.focusout = () => leaveField(state);

  state.click = e => {
    if (state.pass) return;
    const pressed = e.target instanceof Element ? e.target.closest('button') : null;
    if (pressed && onPage(pressed)) check(state);
    if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
    const a = e.target instanceof Element ? e.target.closest('a[href]') : null;
    if (!a || (a.target && a.target !== '_self') || a.hasAttribute('download')) return;
    const url = new URL(a.href, location.href);
    if (url.origin !== location.origin || (url.pathname === location.pathname && url.search === location.search)) return;
    finishTyping(state);
    if (!state.dirty && !state.checks) return;
    e.preventDefault();
    e.stopImmediatePropagation();
    if (state.checks) state.held = { link: a, url: url.href };
    else state.ref.invokeMethodAsync('Leaving', url.href);
  };

  // Back: while there are or may be changes an extra entry for this page is on the history, so back stays here and asks.
  state.pop = e => {
    finishTyping(state);
    if ((state.dirty || state.checks) && state.sentinel) {
      e.stopImmediatePropagation();
      // The entry goes back on at once, so a second back pressed before the answer stops here too.
      pushSentinel(state);
      if (state.checks) state.held = { link: null, url: null };
      else state.ref.invokeMethodAsync('Leaving', null);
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

  document.addEventListener('input', state.input, true);
  document.addEventListener('change', state.change, true);
  document.addEventListener('focusout', state.focusout, true);
  document.addEventListener('click', state.click, true);
  window.addEventListener('popstate', state.pop, true);
  guarded = state;
  // Says the check is in place, as data-live says the page is; the tests wait for it.
  bar.dataset.guarded = 'true';
}

// There are, or may be, changes: back has an entry to stop at, and a reload is asked about.
function arm(state) {
  window.addEventListener('beforeunload', state.unload);
  if (!state.sentinel) pushSentinel(state);
}

// Leaves the field being typed in, so the page is told what is in it.
function finishTyping(state) {
  state.typing?.blur?.();
  leaveField(state);
}

function leaveField(state) {
  if (!state.typing) return;
  state.typing = null;
  check(state);
}

// Asks the page whether anything is unsaved, after it has been told of the change itself.
function check(state) {
  state.checks++;
  arm(state);
  setTimeout(async () => {
    const lost = connectionLost();
    // null: the page has gone. Blazor leaves the question waiting while the connection is down, so an answer that comes
    // after the person was let go on still says whether anything is unsaved.
    const answer = state.ref.invokeMethodAsync('HasUnsavedChanges').catch(() => null);
    let waiting = true;
    answer.then(changes => {
      if (!waiting && changes !== null && guarded === state) setDirty(changes);
    });
    const changes = await Promise.race([answer, lost.promise]);
    waiting = false;
    lost.stop();
    if (guarded !== state) return;
    state.checks--;
    if (changes !== null) setDirty(changes);
    // With no answer, what was held goes on unless changes are already known.
    if (!state.checks) release(state, changes !== null);
  });
}

// Gives null once the page has lost its connection, as Blazor marks it on the reconnect banner (App.razor).
function connectionLost() {
  const banner = document.getElementById('components-reconnect-modal');
  const down = () => /\bcomponents-reconnect-(show|retrying|failed|rejected|paused|resume-failed)\b/.test(banner?.className ?? '');
  let watch = null;
  const promise = new Promise(resolve => {
    if (down()) { resolve(null); return; }
    if (!banner) return;
    watch = new MutationObserver(() => { if (down()) resolve(null); });
    watch.observe(banner, { attributes: true, attributeFilter: ['class'] });
  });
  return { promise, stop: () => watch?.disconnect() };
}

// The last answer is in: a held link or back asks, or goes on.
function release(state, answered) {
  const held = state.held;
  state.held = null;
  if (!held) return;
  if (state.dirty) {
    if (answered) state.ref.invokeMethodAsync('Leaving', held.url);
  } else if (!held.url) {
    // From the extra entry to the page's own, and on from there (pop).
    history.back();
  } else if (held.link.isConnected) {
    state.pass = true;
    held.link.click();
    state.pass = false;
  } else {
    window.Blazor.navigateTo(held.url);
  }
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
  const state = guarded;
  if (!state) return;
  state.dirty = dirty;
  keepClear(dirty ? state.bar : null);
  if (dirty) arm(state);
  // Clean again (Save or Cancel) leaves the sentinel where it is: a later edit reuses it, and back skips it (pop).
  else if (!state.checks && !state.typing) window.removeEventListener('beforeunload', state.unload);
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
  document.removeEventListener('input', guarded.input, true);
  document.removeEventListener('change', guarded.change, true);
  document.removeEventListener('focusout', guarded.focusout, true);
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
