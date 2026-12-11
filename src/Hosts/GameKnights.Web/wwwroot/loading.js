// Shows that something is loading (Martin, 2026-12-10: "When I click something and it takes a while to load
// there is no indication that it's loading"). Loaded once by App.razor; the pieces it drives are in app.css.
//
// 1. Page loads: the thin bar under the header (.nav-progress in MainLayout) shows when a navigation has
//    taken more than 150 ms, and clears when the page arrives. Blazor's enhanced navigation pushes or
//    replaces the history entry and then fetches the page, raising "enhancedload" when it is in; a full
//    load starts with "beforeunload" and ends with a fresh page.
// 2. Buttons that wait on the server: the pages disable their buttons while busy; the one that was
//    clicked gets aria-busy="true" (a small spinner in app.css) until it is enabled again, the page
//    announces the result in its live status or alert, or it leaves the page.
const delay = 150;
let timer = 0;
let safety = 0;

const where = () => location.pathname + location.search;

function start() {
  clearTimeout(timer);
  timer = setTimeout(() => {
    document.querySelectorAll('.nav-progress').forEach(b => b.classList.add('on'));
    document.getElementById('main')?.setAttribute('aria-busy', 'true');
  }, delay);
  clearTimeout(safety);
  safety = setTimeout(done, 30000);
}

function done() {
  clearTimeout(timer);
  clearTimeout(safety);
  document.querySelectorAll('.nav-progress.on').forEach(b => b.classList.remove('on'));
  document.getElementById('main')?.removeAttribute('aria-busy');
}

for (const name of ['pushState', 'replaceState']) {
  const original = history[name];
  history[name] = function (...args) {
    const before = where();
    const result = original.apply(this, args);
    if (where() !== before) {
      start();
    }
    return result;
  };
}

addEventListener('popstate', start);
addEventListener('beforeunload', start);
addEventListener('pageshow', done);
window.Blazor?.addEventListener?.('enhancedload', done);

// Buttons.
let clicked = null;
let clickedAt = 0;

document.addEventListener('click', e => {
  const b = e.target.closest?.('button');
  if (b && !b.disabled) {
    clicked = b;
    clickedAt = performance.now();
  }
}, true);

function clearBusy() {
  document.querySelectorAll('button[aria-busy="true"]').forEach(b => b.removeAttribute('aria-busy'));
}

new MutationObserver(changes => {
  for (const c of changes) {
    const t = c.target;
    if (c.type === 'attributes' && t instanceof HTMLButtonElement) {
      if (t.disabled && t === clicked && performance.now() - clickedAt < 2000) {
        t.setAttribute('aria-busy', 'true');
      } else if (!t.disabled && t.getAttribute('aria-busy') === 'true') {
        t.removeAttribute('aria-busy');
      }
    } else if (c.type !== 'attributes') {
      const node = t.nodeType === Node.ELEMENT_NODE ? t : t.parentElement;
      const added = [...c.addedNodes].some(n => n.nodeType === Node.ELEMENT_NODE && n.matches?.('[role=alert]'));
      if (added || node?.closest?.('[aria-live], [role=alert]')) {
        clearBusy();
      }
    }
  }
}).observe(document.body, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ['disabled'] });
