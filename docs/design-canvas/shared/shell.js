/* GameKnights design canvas: the one shell. Every board loads data.js, then this file, and draws only its
   own page content. The header, tabs, menus, footer, save bar, hero, pills, sheets, compact list, NEW tag,
   back link, table card and frame sizes are drawn here, once. Styles: shell.css (app.css theme roles only).
   Shared parts:
     GK.pageInfo(name)                 -> {route, parent, parents} from pages.md
     GK.parentTab(page, via?)          -> {tab, current}: the phone tab and desktop header link of the page's parent
     GK.previous(name, text)           -> the one Previous link ("‹ Previous: text"); plain text when name is null
     GK.complexityFilter(on, k)        -> the one Complexity filter (the filter sheet's form)
     GK.reservesButton()               -> "+ Join the reserves", which opens Join name
     GK.compactList({... desk})        -> desktop form: the same list, wider rows; "Show more" as on a phone
     GK.boardHead(name)                -> eyebrow text "Page name · route · parent X"
     GK.lock(name)                     -> the name, with the padlock after it when that person has an account
     GK.back(name?, text?)             -> one back link; with no text it reads "← Back to <parent>"
     GK.backToParent(page, via?)       -> back link to the pages.md parent of page (via picks one of several)
     GK.board({help: key, ...})        -> draws the page's help note D.help[key] with the one Help card in every frame
     GK.statusPill(text, kind?)        -> status pill (kind: ok|warn|no|muted), never a rank colour
     GK.rankPills(list)                -> rank pills, for ranks only
     GK.signedOutTop()                 -> phone top bar for signed-out frames, with "Sign in" in one style
     GK.toast(text, {k, open})         -> toast inside a frame (hidden until opened with data-gk-open=k)
     GK.helpCard(page, html)           -> the one Help card, closed: "Help · {page}", tap to open
     GK.whoPickedBody(game)            -> the who-picked list for a game
     GK.whoPicked(game, {phone, open, k}) -> pop-over beside the card on desktop, sheet on a phone
     GK.notifTypes                     -> a member's notification types (D.notifyTypes, held once in data.js)
     GK.compactList({... total, shown, phone}) -> "Showing n of N", "Show more", 25 a page on a phone, 50 on desktop
     GK.board({page, ...})             -> with page set, the eyebrow comes from boardHead(page) */
window.GK = (function () {
  const D = window.GKD;
  const ROOT = new URL('..', document.currentScript.src).href; /* the design canvas folder */

  /* Every page, by its pages.md name, and the board that draws it. */
  const PAGES = {
    'Home': 'game-nights/core/Home.dc.html',
    'Home (signed out)': 'game-nights/core/Welcome.dc.html',
    'Nights': 'game-nights/core/NightsList.dc.html',
    'Night page': 'game-nights/core/NightPage.html',
    'My picks': 'selection/participant-choice/ranked-choice/MyPicks.html',
    'Tables': 'game-nights/core/Tables.dc.html',
    'Past nights': 'game-nights/core/PastNights.dc.html',
    'Past night': 'game-nights/core/PastNight.dc.html',
    'Collection': 'library/core/Collection.dc.html',
    'Stats': 'stats/core/Stats.dc.html',
    'My account': 'hosts/core/MyAccount.dc.html',
    'Notifications': 'notifications/core/Notifications.html',
    'AI assistant': 'hosts/core/AiAssistant.dc.html',
    'Organise': 'game-nights/core/Organise.html',
    'Night control': 'game-nights/core/NightControl.dc.html',
    'New night': 'game-nights/core/NewNight.dc.html',
    'Build tables': 'seating/core/BuildTables.dc.html',
    'Policies': 'seating/core/Policies.html',
    'Series': 'game-nights/core/Series.dc.html',
    'Club settings': 'game-nights/core/ClubSettings.dc.html',
    'Members': 'membership/core/Members.dc.html',
    'Audit trail': 'membership/core/AuditTrail.dc.html',
    'Admin': 'hosts/core/AdminTheme.dc.html',
    'Theme': 'hosts/core/AdminTheme.dc.html',
    'Email': 'notifications/core/AdminEmail.dc.html',
    'Import': 'membership/core/AdminImport.dc.html',
    'Export': 'membership/core/AdminExport.dc.html',
    'Backups': 'membership/core/AdminBackups.dc.html',
    'System admins': 'membership/core/AdminSystemAdmins.html',
    'Sign out': 'game-nights/core/Welcome.dc.html',
    'Sign in': 'game-nights/core/Welcome.dc.html',
    'Join name': 'game-nights/core/JoinName.dc.html',
    'Host games': 'selection/game-offering/host-picks/HostGames.html',
    'Sheet view': 'selection/modes/democracy/SheetView.dc.html',
    'Navigation': 'shared/Navigation.dc.html',
    'Footer': 'shared/Footer.dc.html',
    'Save bar': 'shared/SaveBar.dc.html',
    'Compact list': 'shared/CompactList.dc.html',
    'Organiser and admin on a phone': 'shared/OrganiserPhone.dc.html',
    'Filter sheet': 'shared/FilterSheet.dc.html',
    'Loading': 'shared/Loading.dc.html'
  };
  /* Route and parent of every page, from pages.md. */
  const INFO = {
    'Home': ['/', null], 'Home (signed out)': ['/', null],
    'Nights': ['/n/{link}', 'Home'], 'Night page': ['/n/{link}/nights/{nightId}', 'Nights'],
    'My picks': ['/n/{link}/nights/{nightId}/picks/{personId}', 'Night page'], 'Tables': ['/n/{link}/nights/{nightId}/tables', ['Night page', 'Past night']],
    'Past nights': ['/past-nights', 'Home'], 'Past night': ['/past-nights/{date}', 'Past nights'],
    'Collection': ['/collection', 'Home'], 'Stats': ['/stats', 'Home'], 'My account': ['/me', 'Home'],
    'Notifications': ['/me/notifications', 'My account'], 'AI assistant': ['/me/ai-assistant', 'My account'],
    'Organise': ['/organiser', 'Home'], 'Night control': ['/organiser/nights', 'Organise'],
    'New night': ['/organiser/nights/new', ['Night control', 'Series']], 'Build tables': ['/organiser/build-tables', 'Organise'],
    'Policies': ['/organiser/policies', 'Organise'], 'Series': ['/organiser/series', 'Organise'],
    'Club settings': ['/organiser/club', 'Organise'], 'Members': ['/organiser/members', 'Organise'], 'Audit trail': ['/organiser/audit', 'Organise'],
    'Theme': ['/admin/theme', 'Admin'], 'Email': ['/admin/email', 'Admin'], 'Import': ['/admin/import', 'Admin'],
    'Export': ['/admin/export', 'Admin'], 'Backups': ['/admin/backups', 'Admin'], 'System admins': ['/admin/people', 'Admin']
  };
  /* parent is the first parent; parents lists them all (Tables has two: Night page and Past night). */
  const pageInfo = name => { const i = INFO[name]; if (!i) return { route: null, parent: null, parents: [] }; const ps = Array.isArray(i[1]) ? i[1] : (i[1] ? [i[1]] : []); return { route: i[0], parent: ps[0] || null, parents: ps }; };
  const boardHead = name => { const i = pageInfo(name); return [name, i.route, i.parents.length ? (i.parents.length > 1 ? 'parents ' : 'parent ') + i.parents.join(', ') : null].filter(Boolean).join(' · '); };
  const href = name => ROOT + (PAGES[name] || name);
  const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const a = (name, text, attrs) => `<a href="${href(name)}"${attrs || ''}>${text == null ? name : text}</a>`;

  /* who: 'sam' (member), 'robin' (organiser and system admin), 'martin' (system admin), 'visitor' (member with no account, no name yet),
     'visitorNamed' (member with no account who has given a name on this device: Kim), 'jo' (signed in, not a member), 'signedOut' */
  const roleOf = who => who === 'jo' ? 'notMember' : who === 'sam' || who === 'ellis' || (D.people[who] && D.people[who].role === 'member') ? 'member' : who === 'robin' || who === 'martin' ? 'admin' : who === 'visitor' ? 'visitor' : who === 'visitorNamed' ? 'visitorNamed' : 'signedOut';
  /* Someone who is not a member has no club link, so Nights opens Home. */
  const nightsOf = who => roleOf(who) === 'notMember' ? 'Home' : 'Nights';
  const nameOf = who => D.people[who] && D.people[who].name;

  const newTag = () => '<span class="gk-new">NEW</span>';
  /* The brand goes to Home: signed in, Home (signed in); signed out or with no account, Home (signed out). */
  const brand = who => `<a class="gk-brand" href="${href(who && D.roles[roleOf(who)] && !D.roles[roleOf(who)].signIn ? 'Home' : 'Home (signed out)')}"><span class="gk-mark">${D.club.mark}</span>${D.club.name}</a>`;

  /* Desktop header: brand · Nights · Past nights · Collection · Stats · Organise · Admin (system admins) · name ▾ */
  function header(who, current) {
    const r = D.roles[roleOf(who)];
    const items = r.header.map(n => `<a href="${href(n === 'Nights' ? nightsOf(who) : n)}"${n === current ? ' aria-current="page"' : ''}>${n}</a>`).join('');
    const right = r.signIn && who !== 'visitorNamed' ? a('Sign in', 'Sign in', ' class="gk-who"') : `<a class="gk-who" href="${href(who === 'visitorNamed' ? 'Notifications' : 'My account')}">${nameOf(who)} ▾</a>`;
    return `<header class="gk-header">${brand(who)}<nav class="gk-nav" aria-label="Main">${items}</nav>${right}</header>`;
  }
  const top = who => `<div class="gk-top">${brand(who)}</div>`;

  /* Phone tab bar: Nights · (Organise) · Me. Signed out: no tabs. */
  function tabs(who, current) {
    const r = D.roles[roleOf(who)];
    if (!r.tabs.length) return '';
    return `<nav class="gk-tabs" aria-label="Tabs">${r.tabs.map(t => {
      const cur = t === current ? ' aria-current="page"' : '';
      return t === 'Nights' ? `<a href="${href(nightsOf(who))}"${cur}>Nights</a>` : `<button type="button" data-gk-open="${t === 'Me' ? 'me' : 'organise'}"${cur}>${t}</button>`;
    }).join('')}</nav>`;
  }

  /* Me menu: one list per role. */
  function meMenu(who, current) {
    const r = D.roles[roleOf(who)];
    return `<nav class="gk-menu" aria-label="Me">${r.me.map(n =>
      n === '{name}' ? `<strong class="gk-menu-name">${nameOf(who)}</strong><span class="gk-muted gk-small">On this device</span>`
      : n === 'Forget me on this device' ? `<button type="button" class="gk-plain">${n}</button>`
      : `<a href="${href(n)}"${n === current ? ' aria-current="page"' : ''}${n === 'Sign out' ? ' class="gk-plain"' : ''}>${n}</a>`).join('')}</nav>`;
  }
  /* Organise menu (phone list) and side menu (desktop), in the approved order. */
  const organiseMenu = current => `<nav class="gk-menu" aria-label="Organise">${D.organiseMenu.map(n => `<a href="${href(n)}"${n === current ? ' aria-current="page"' : ''}>${n}</a>`).join('')}</nav>`;
  /* Admin selector (phone), in the approved order; it opens on Theme. */
  const adminSelect = current => `<label class="gk-field">Admin<select class="gk-select" data-gk-admin>${D.adminMenu.map(n => `<option${n === (current || 'Theme') ? ' selected' : ''}>${n}</option>`).join('')}</select></label>`;
  function side(kind, current) {
    const list = kind === 'admin' ? D.adminMenu : D.organiseMenu;
    return `<nav class="gk-side" aria-label="${kind === 'admin' ? 'Admin' : 'Organise'}"><span class="gk-side-title">${kind === 'admin' ? 'Admin' : 'Organise'}</span>${list.map(n => `<a href="${href(n)}"${n === current ? ' aria-current="page"' : ''}>${n}</a>`).join('')}</nav>`;
  }

  function footer() {
    return `<footer class="gk-foot"><div class="gk-foot-in"><span class="gk-bgg">Powered by BGG</span><div class="gk-talk"><a href="https://github.com/MrHinsh/GameKnights/discussions" target="_blank" rel="noopener noreferrer" aria-label="Feedback and issues on GitHub (opens in a new tab)">Feedback and issues on GitHub ↗</a><p class="gk-cue">Posts there are public: no names, emails or club links.</p></div><p>Built with <a href="https://github.com/MrHinsh/GameKnights" target="_blank" rel="noopener noreferrer">GameKnights</a> · open source on GitHub · ${D.club.version}</p></div></footer>`;
  }

  /* Save bar: hidden until a change; "Save"; leaving with changes asks "Leave without saving?". */
  const saveBar = () => `<div class="gk-savebar" role="region" aria-label="Unsaved changes"><span class="gk-msg" aria-live="polite"></span><button type="button" class="gk-btn" data-gk-cancel>Cancel</button><button type="button" class="gk-btn gk-primary" data-gk-save>Save</button></div>`;
  const changed = () => '<span class="gk-changed">Changed</span>';
  const leavePrompt = () => `<div class="gk-ov" data-gk-k="leave" hidden><div class="gk-scrim" style="align-items:center;justify-content:center"><div class="gk-browser-prompt" role="dialog" aria-modal="true" aria-label="Leave without saving?"><strong>Leave without saving?</strong><p class="gk-muted gk-small" style="margin:0">Changes you made may not be saved.</p><div class="gk-line" style="justify-content:flex-end"><button type="button" class="gk-btn" data-gk-stay>Cancel</button><button type="button" class="gk-btn gk-on" data-gk-leave>Leave</button></div></div></div></div>`;

  /* Overlays inside a frame: a sheet on a phone, a dialog on desktop. Hidden until opened with data-gk-open. */
  const sheet = (k, title, body, foot, open) => `<div class="gk-ov" data-gk-k="${k}"${open ? '' : ' hidden'}><div class="gk-scrim"><div class="gk-sheet" role="dialog" aria-label="${esc(title)}"><div class="gk-sheet-head"><strong>${title}</strong><button type="button" class="gk-btn" data-gk-close>Close</button></div>${body}${foot ? `<div class="gk-sheet-foot">${foot}</div>` : ''}</div></div></div>`;

  /* Phone frame, 390×844. opts: who, tab, body, overlay, top (default the club bar), saveBar, tall, label */
  function phone(o) {
    const menus = (D.roles[roleOf(o.who)].tabs.length ? sheet('me', 'Me', meMenu(o.who, o.meCurrent)) : '') +
      (roleOf(o.who) === 'admin' ? sheet('organise', 'Organise', organiseMenu(o.organiseCurrent)) : '');
    return openOv(`<div class="gk-frame gk-phone${o.tall ? ' gk-tall' : ''}" data-theme="board"><div class="gk-scroll">${o.top === false ? '' : (o.top || top(o.who))}${o.before || ''}<div class="gk-main">${o.body || ''}</div>${o.saveBar ? saveBar() : ''}${footer()}</div>${tabs(o.who, o.tab)}${menus}${o.overlay || ''}${o.saveBar ? leavePrompt() : ''}</div>`, o.open);
  }
  /* Draw a frame with one of its overlays already open (o.open = its key). */
  const openOv = (html, k) => k ? html.replace(`data-gk-k="${k}" hidden`, `data-gk-k="${k}"`) : html;
  /* Desktop frame, 1280 wide. opts: who, current, side ('organise'|'admin'), sideCurrent, body, before, overlay, saveBar */
  function desktop(o) {
    const main = `<div class="gk-main">${o.body || ''}${o.saveBar ? saveBar() : ''}</div>`;
    return openOv(`<div class="gk-frame gk-desktop" data-theme="board">${header(o.who, o.current)}${o.before || ''}${o.side ? `<div class="gk-body">${side(o.side, o.sideCurrent)}${main}</div>` : main}${footer()}${o.overlay || ''}${o.saveBar ? leavePrompt() : ''}</div>`, o.open);
  }

  /* Pills: one colour each. */
  const phasePill = n => `<span class="gk-pill gk-phase">${(typeof n === 'string' ? D.night(n) : n).phase}</span>`;
  const fullPill = n => `<span class="gk-pill gk-full">${(typeof n === 'string' ? D.night(n) : n).fullLine}</span>`;
  const comingPill = () => `<span class="gk-pill gk-coming">You're coming ✓</span><a class="gk-change" href="#change" data-gk-open="change">Can't come?</a>`;
  /* Under the page heading wherever a name is remembered on this device. The only form of this line. */
  const rememberedLine = name => `<p class="gk-remembered">You're ${name} on this device. <a href="#forget">Not you? Forget me on this device</a></p>`;
  /* Signed-out frames of Nights, Night page and Join name. */
  const signInLine = () => `<p class="gk-signin-line">Already have an account? <a class="gk-tap" href="${href('Home (signed out)')}">Sign in</a></p>`;
  /* A long name ends in "…", with the full name as its tooltip. */
  const rankPills = list => list.map((g, i) => `<span class="gk-pill gk-c${i + 1} gk-rank" title="${esc(g)}">${i + 1} ${g}</span>`).join('');
  /* Status pill: its own class, never a rank colour. kind: ok | warn | no | muted */
  const statusPill = (text, kind) => `<span class="gk-pill gk-status${kind ? ' gk-s-' + kind : ''}">${text}</span>`;

  /* Signed-out phone top bar: the club, and Sign in in the one style. */
  const signedOutTop = () => `<div class="gk-top">${brand()}${a('Sign in', 'Sign in', ' class="gk-signin"')}</div>`;

  /* Toast, inside a frame. Hidden until opened (data-gk-open=k); shown at once with open. */
  const toast = (text, o) => { o = o || {}; return `<div class="gk-ov gk-toast-ov" data-gk-k="${o.k || 'toast'}"${o.open ? '' : ' hidden'}><div class="gk-toast" role="status">${text}<button type="button" class="gk-link" data-gk-close>Close</button></div></div>`; };

  /* The one Help card. */
  const helpCard = (name, html) => `<details class="gk-card gk-help"><summary><strong>Help · ${name}</strong></summary><div class="gk-small">${html}</div></details>`;

  /* The one feedback sheet: the switch from the Night page back to Sheet view asks it first. "Just switch" is the lesser choice, so it comes first. */
  const feedbackSheet = (open, k) => sheet(k || 'fb', 'How can we make the app better?', `<textarea class="gk-input" aria-label="How can we make the app better?"></textarea><label class="gk-check"><input type="checkbox"> It's okay to contact me for more details on my comments.</label>`, `<a class="gk-btn" href="${href('Sheet view')}" style="flex:1">Just switch</a><a class="gk-btn gk-primary" href="${href('Sheet view')}" style="flex:1">Send and switch</a>`, open);
  /* The one Previous link. With no page to go to, it is plain text. */
  const previous = (name, text) => name ? `<a class="gk-btn gk-prev" href="${href(name)}">‹ Previous: ${text}</a>` : `<span class="gk-muted gk-small gk-prev">‹ Previous: ${text}</span>`;
  /* The one "Can't come?" sheet (Night page and Sheet view). o.day; o.reserve: their place on the Reserves List; o.hosting: they have a game on the night; o.kept: someone is on the Reserves List, so the place goes to them; o.out: tables are out and they have a seat; o.late: tables are out. */
  const leaveSheet = (o, open) => sheet('change', 'Can\'t come?', o.hosting
    ? `<p style="margin:0">${o.late ? 'You\'re hosting a table. Ask an organiser, so they can sort out your table.' : o.closed ? 'You\'re hosting on this night. Ask an organiser.' : 'You\'re hosting on this night. Withdraw your games first, or ask an organiser.'}</p>`
    : o.reserve
    ? `<p style="margin:0">You\'re ${o.reserve} on the Reserves List for ${o.day}.</p><button type="button" class="gk-btn gk-danger">Leave the Reserves List</button><p class="gk-muted gk-small" style="margin:0">You can join it again while the night is open.</p>`
    : `<p style="margin:0">You\'re coming to ${o.day}.</p><button type="button" class="gk-btn gk-danger">Withdraw from this night</button><p class="gk-muted gk-small" style="margin:0">Your picks are removed with you. ${o.out ? (o.kept ? 'Your seat is freed, and your place is kept for the reserves.' : 'Your seat is freed for someone else. You can come back, but not always to the same seat.') + ' ' + newTag() : o.kept ? 'Your place is kept for the reserves.' : 'You can say you\'re coming again while the night is open.'}</p>`, '', open);
  /* "+ Join the reserves" opens Join name, everywhere, with no name in this browser. */
  const reservesButton = () => '<button type="button" class="gk-btn gk-primary" data-gk-open="join">+ Join the reserves</button>';

  /* Who picked a game: one body; a pop-over beside the card on desktop, a sheet on a phone. */
  function whoPickedBody(game) {
    const p = (D.whoPicked && D.whoPicked[game]) || (D.picks && D.picks.who && D.picks.who[game]) || [];
    return `<ul class="gk-who-list">${p.map(x => Array.isArray(x) ? `<li>${x[0]}${x[1] ? ` <span class="gk-muted gk-small">${x[1]}</span>` : ''}</li>` : `<li>${x}</li>`).join('')}</ul>`;
  }
  function whoPicked(game, o) {
    o = o || {};
    const k = o.k || 'who';
    const n = ((D.whoPicked && D.whoPicked[game]) || (D.picks && D.picks.who && D.picks.who[game]) || []).length;
    const title = `Who picked ${game}${n ? ' (' + n + ')' : ''}`;
    if (o.phone) return sheet(k, title, whoPickedBody(game), '', o.open);
    return `<div class="gk-popover" role="dialog" aria-label="${esc(title)}" data-gk-k="${k}"${o.open ? '' : ' hidden'}><div class="gk-sheet-head"><strong>${title}</strong><button type="button" class="gk-btn" data-gk-close>Close</button></div>${whoPickedBody(game)}</div>`;
  }

  /* A member's notification types. */
  const notifTypes = D.notifyTypes;

  /* The padlock after the name of everyone with an account, wherever participants are listed. It is in the text's own colour; a screen reader says "has an account". */
  const NAME_ONLY = D.nameOnly.filter(n => !D.nameOnlyMatching.includes(n)).map(n => n.split(' ')[0]);
  const hasAccount = name => !NAME_ONLY.includes(name);
  const lock = name => esc(name) + (hasAccount(name) ? ' <svg class="gk-lock" width="12" height="12" viewBox="0 0 16 16" fill="currentColor" aria-hidden="true" focusable="false"><path d="M5 7V5a3 3 0 0 1 6 0v2h1a1 1 0 0 1 1 1v6a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1h1zm1.5 0h3V5a1.5 1.5 0 0 0-3 0v2z"/></svg><span class="gk-sr"> has an account</span>' : '');

  /* The night's four steps, the same words on every page. A four-part bar shows where the night is. */
  const STEPS = ['Offering games', 'Picking games', 'Building tables', 'Tables out'];
  const stepLine = i => `<p class="gk-step-label">Step ${i + 1} of 4 · ${STEPS[i]}</p><div class="gk-steps" aria-hidden="true">${STEPS.map((_, k) => `<span${k <= i ? ' class="on"' : ''}></span>`).join('')}</div>`;
  /* One line and at most one main button for where the night is, for the person looking.
     o.coming: Sam is coming. o.picks: another person's 3 picks. o.picked: they have made 3 picks (default: on when coming). o.step: draw another step. */
  function heroState(n, o) {
    const step = o.step != null ? o.step : n.step;
    const picked = o.picked != null ? o.picked : !!o.coming;
    const s = D.sam28;
    /* A step with no closing time stays open until an organiser closes it. */
    const untilClosed = 'Picking is open until an organiser closes it.';
    const ghost = (t, page) => `<a class="gk-btn gk-ghost" style="color:var(--bar-ink)" href="${href(page)}">${t}</a>`;
    if (n.full && !o.coming) return { step, line: `${n.fullLine}. ${step < 2 ? 'Join the reserves and you get the next place that frees up.' : 'Join the reserves, and an organiser can give you a place if one frees up.'}`, act: reservesButton() };
    if (step === 0) return o.coming ? { step, line: n.opens ? `You're in. Picking opens ${n.opens}; we'll let you know.` : 'You\'re in. Picking opens when an organiser closes offering; we\'ll let you know.', act: ghost(o.hostLabel || 'Offer a game', 'Host games') }
      : { step, line: `Hosts are offering games. Picking opens ${n.opens || 'when an organiser closes offering'}.`, act: '<button type="button" class="gk-btn gk-primary" data-gk-open="join">I\'m coming</button>' };
    if (step === 1) return !o.coming ? { step, line: n.closes ? `Pick 3 games you'd like to play, by ${n.closes}.` : `Pick 3 games you'd like to play. ${untilClosed}`, act: '<button type="button" class="gk-btn gk-primary" data-gk-open="join">I\'m coming</button>' }
      : picked ? { step, line: `You're done. Tables are out ${n.tablesBy}.`, extra: `<div class="gk-line">${rankPills(o.picks || [s.p1, s.p2, s.p3])}</div>`, act: ghost('Edit my picks', 'My picks') }
        : { step, line: n.closes ? `Pick your 3 games by ${n.closes}.` : `Pick your 3 games. ${untilClosed}`, act: `<a class="gk-btn gk-primary" href="${href('My picks')}">Pick your games</a>` };
    if (step === 2) return { step, line: `Picking has closed. ${o.coming ? 'Your table is' : 'Tables are'} out ${n.tablesBy}.`, extra: o.coming ? `<div class="gk-line">${rankPills(o.picks || [s.p1, s.p2, s.p3])}</div>` : '<p class="gk-small" style="margin:0">You can still come: you\'ll have no picks, and an organiser finds you a seat.</p>', act: o.coming ? '' : '<button type="button" class="gk-btn gk-primary" data-gk-open="join">I\'m coming</button>' };
    /* Spare seats, o.spare. Some go first: 'first' (Zach, no table), 'ben' (Ben, at a table) or 'wait' (Sam, not going first). Open to everyone: 'open' (Sam at Table 1), 'none' (Olivia, no table), 'moved' (Sam has moved to Table 6), 'host' (Hannah) or, not coming, 'open'. */
    const small = t => `<p class="gk-small" style="margin:0">${t}</p>`, choose = `<a class="gk-btn gk-primary" href="${href('Tables')}">Choose a seat</a>`;
    if (!o.coming && o.spare === 'open') return { step, line: 'Tables are out, and the spare seats are open.', extra: small('Say you\'re coming, then choose a seat.'), act: '<button type="button" class="gk-btn gk-primary" data-gk-open="join">I\'m coming</button>' + ghost('See the tables', 'Tables') };
    if (o.coming && o.spare === 'first') return { step, line: 'You don\'t have a table yet. Choose a spare seat.', extra: small('You go first, before the spare seats open to everyone.'), act: choose };
    if (o.coming && o.spare === 'ben') return { step, line: 'You\'re at Table 7: Rebirth.', extra: small('Hosted by Lily · with Rory L.') + small('None of your picks is running, so you can move first, before the spare seats open to everyone. Or stay where you are.'), act: ghost('See the spare seats', 'Tables') };
    if (o.coming && o.spare === 'wait') return { step, line: 'You\'re at Table 1: Galactic Cruise.', extra: small('Hosted by Hannah · with William and Katie') + small('The spare seats open to everyone later, once the people going first have chosen.'), act: ghost('See all tables', 'Tables') };
    if (o.coming && o.spare === 'host') return { step, line: 'You\'re hosting Table 1: Galactic Cruise.', extra: small('With Sam, William and Katie'), act: ghost('See all tables', 'Tables') };
    if (o.coming && o.spare === 'none') return { step, line: 'You don\'t have a table yet. Choose a spare seat.', extra: small('The spare seats are open: first come, first served.'), act: choose };
    if (o.coming && o.spare === 'open') return { step, line: 'You\'re at Table 1: Galactic Cruise.', extra: small('Hosted by Hannah · with William and Katie') + small('The spare seats are open: you can move to one if you like.'), act: ghost('See the spare seats', 'Tables') };
    if (o.coming && o.spare === 'moved') return { step, line: 'You\'re at Table 6: Planet Unknown.', extra: small('Hosted by Alex · with Violet and Zach') + small('The spare seats are open: you can move to one if you like.'), act: ghost('See the spare seats', 'Tables') };
    /* A2: o.seat 'none' (no table yet), 'seated' (seated after publishing), 'swapped' (the table's game changed) or 'moved'; otherwise seated. */
    if (o.coming && o.seat === 'none') return { step, line: 'You don\'t have a table yet.', extra: '<p class="gk-small" style="margin:0">An organiser is sorting it out; you\'ll get a message when you do.</p>', act: ghost('See all tables', 'Tables') };
    if (o.coming && o.seat === 'seated') return { step, line: 'You have a seat now. You\'re at Table 4: Luthier.', extra: '<p class="gk-small" style="margin:0">Hosted by Ethan · with Maya and Dylan</p>', act: ghost('See all tables', 'Tables') };
    if (o.coming && o.seat === 'swapped') return { step, line: 'Your table\'s game changed. You\'re now playing Space Cadets at Table 1.', extra: '<p class="gk-small" style="margin:0">Hosted by Hannah · with William and Katie · was Galactic Cruise</p>', act: ghost('See all tables', 'Tables') };
    if (o.coming && o.seat === 'moved') return { step, line: 'Your table changed. You\'re now at Table 6: Planet Unknown.', extra: '<p class="gk-small" style="margin:0">Hosted by Alex · with Violet · you were at Table 1</p>', act: ghost('See all tables', 'Tables') };
    return o.coming ? { step, line: 'You\'re at Table 1: Galactic Cruise.', extra: '<p class="gk-small" style="margin:0">Hosted by Hannah · with William and Katie</p>', act: ghost('See all tables', 'Tables') }
      : { step, line: `Tables are out: ${n.tablesLine.replace(' of about 3', '')}.`, extra: '<p class="gk-small" style="margin:0">You can still come: an organiser finds you a seat.</p>', act: `<a class="gk-btn gk-primary" href="${href('Tables')}">See the tables</a><button type="button" class="gk-btn gk-ghost" style="color:var(--bar-ink)" data-gk-open="join">I'm coming</button>` };
  }
  /* Night hero. opts: night id, coming (Sam is coming), picked, step, phone, bare (Sheet view: the facts and the step only) */
  function hero(o) {
    const n = D.night(o.night || '2026-12-28');
    const count = n.full ? n.coming : o.coming ? n.coming : (n.comingWithoutSam || n.coming);
    const venue = n.oneOff ? D.club.oneOffLine : D.club.venueLine;
    const st = heroState(n, o);
    const you = o.coming && !n.full && !o.bare ? comingPill() : '';
    const act = o.bare ? '' : st.act;
    const top = `${stepLine(st.step)}${o.bare ? (n.full ? `<div class="gk-line">${fullPill(n)}</div>` : '') : `<p class="gk-step-line">${st.line}</p>${st.extra || ''}`}`;
    /* The table estimate: labelled, only while tables aren't out, and only on a night with enough people coming. Not on Sheet view. */
    const est = !o.bare && !n.full && st.step < 3 && n.tablesLine ? 'Estimate: ' + n.tablesLine : '';
    const title = `<h2>${n.day} <span>${n.date}</span></h2>`;
    if (o.phone) return `<section class="gk-hero${o.bare ? ' gk-hero-bare' : ''}">${title}<p>${venue} · ${count} coming${est ? ` · ${est}` : ''}</p>${top}${you ? `<div class="gk-line">${you}</div>` : ''}${act ? `<div class="gk-line">${act}</div>` : ''}</section>`;
    return `<section class="gk-hero${o.bare ? ' gk-hero-bare' : ''}"><div style="flex:1;max-width:680px">${title}<p>${venue}</p>${top}</div><div class="gk-hero-side"><div class="gk-stat">${count} <span style="font-size:16px">coming</span></div>${est ? `<p>${est}</p>` : ''}<div class="gk-line">${you}${act}</div></div></section>`;
  }

  /* Democracy view line: "Democracy night · view" with Sheet view | Night page. */
  const viewLine = cur => `<div class="gk-viewline"><span class="gk-muted">Democracy night · view</span><span class="gk-seg2"><a href="${href('Sheet view')}"${cur === 'Sheet view' ? ' aria-current="page"' : ' data-gk-open="fb"'}>Sheet view</a><a href="${href('Night page')}"${cur === 'Night page' ? ' aria-current="page"' : ''}>Night page</a></span></div>`;

  /* Join name sheet, with Close. state: 'typing' (suggestions and confirm) or 'welcome'. */
  function joinBody(state) {
    const j = D.join;
    if (state === 'welcome') return `<div class="gk-confirm"><strong>${j.welcomeBack}</strong></div>`;
    return `<p class="gk-muted gk-small" style="margin:0">No account needed. Start typing your name; if you've been before, pick it.</p><label class="gk-field">Your name<span class="gk-input">${j.typed}</span></label><ul class="gk-suggest">${j.suggestions.map(s => `<li>${s[0]}<small>${s[1]}</small></li>`).join('')}<li class="gk-newname">${j.newLine}</li></ul><div class="gk-confirm"><span>${j.confirm.replace('Sam Pike', '<b>Sam Pike</b>')}</span><button type="button" class="gk-btn gk-wide" style="background:var(--ok);color:var(--paper);border-color:var(--ok)">That's me</button><button type="button" class="gk-link" style="align-self:flex-start;min-height:44px">Not me</button></div>`;
  }
  const joinSheet = (state, open) => sheet('join', 'Join name', joinBody(state), '', open);

  /* Filter sheet. groups: [[legend, [values], [values on]]]; count: 'Show n games'. o.wait: 'loading' or 'failed', while the count isn't known: the button says 'Show games' and can still be pressed. */
  const chipGroup = (legend, vals, on) => `<fieldset class="gk-fgroup"><legend>${legend}</legend><div class="gk-chips">${vals.map(v => `<button type="button" class="gk-chip" aria-pressed="${(on || []).includes(v)}">${v}</button>`).join('')}</div></fieldset>`;
  function filterSheet(o) {
    const body = o.groups.map(g => chipGroup(g[0], g[1], g[2])).join('') + (o.more ? `<details><summary>More filters</summary>${o.more.map(g => chipGroup(g[0], g[1], g[2])).join('')}</details>` : '');
    return `<div class="gk-ov" data-gk-k="${o.k || 'fs'}"${o.open ? '' : ' hidden'}><div class="gk-scrim"><div class="gk-sheet" role="dialog" aria-label="Filters"><div class="gk-sheet-head"><strong>Filters</strong><button type="button" class="gk-link">Clear</button></div>${body}<div class="gk-sheet-foot"><button type="button" class="gk-btn" data-gk-close>Cancel</button><button type="button" class="gk-btn gk-primary" data-gk-close style="flex:1${o.wait === 'failed' ? ';flex-direction:column;gap:0;line-height:1.25' : ''}">${o.wait === 'loading' ? 'Show games <span class="gk-spin" aria-hidden="true"></span>' : o.wait === 'failed' ? '<span>Show games</span><span style="font-size:12px;font-weight:500">The count didn\'t load</span>' : o.count}</button></div></div></div></div>`;
  }
  /* The filters in use, each a removable chip ("4+ ✕", "Up to 60 min ✕"), under the search on a list. */
  const activeChips = list => list.length ? `<div class="gk-chips" aria-label="Filters in use">${list.map(v => `<button type="button" class="gk-chip" aria-pressed="true" aria-label="Remove ${esc(v)}">${v} ✕</button>`).join('')}</div>` : '';
  /* The one Sort sheet: the sort chip ("Most wanted ▾", or "By name ▾" on Collection) opens it; the chip shows the order in use. */
  const SORTS = ['Most wanted', 'By name', 'Complexity', 'Playing time'];
  let sortN = 0;
  const sortSheet = (cur, open, k) => { const nm = 'sort' + (++sortN); return sheet(k || 'sort', 'Sort', SORTS.map(s => `<label class="gk-check"><input type="radio" name="${nm}"${s === (cur || 'Most wanted') ? ' checked' : ''}> ${s}</label>`).join(''), '', open); };  /* The standard game filters (Night page, My picks, Collection). */
  const COMPLEXITY = ['Light (1–2)', 'Medium (2–3)', 'Heavy (3+)'];
  /* Collection splits Heavy, and adds the games BGG has no rating for (on.all). */
  const COMPLEXITY_ALL = ['Light (1–2)', 'Medium (2–3)', 'Heavy (3–4)', 'Very heavy (4+)', 'Not rated'];
  const gameFilterGroups = on => [['Game type', D.gameTypes, on && on.type], ['Players', ['2+', '3+', '4+', '5+'], on && on.players], ['Playing time', ['Up to 30 min', 'Up to 60 min', 'Up to 120 min'], on && on.time], ['Complexity', on && on.all ? COMPLEXITY_ALL : COMPLEXITY, on && on.weight]];
  /* The one Complexity filter: the filter sheet's chip group, alone in a sheet (phone) or dialog (desktop). on: values on. */
  const complexityFilter = (on, k) => filterSheet({ k: k || 'cx', groups: [['Complexity', COMPLEXITY, on || ['Light (1–2)', 'Medium (2–3)']]], count: 'Show games' });
  /* The parent's tab: a child page highlights the phone tab and desktop header link of its parent. */
  const TAB = { 'Nights': ['Nights', 'Nights'], 'Night page': ['Nights', 'Nights'], 'Past nights': ['Me', 'Past nights'], 'Past night': ['Me', 'Past nights'], 'My account': ['Me', null], 'Organise': ['Organise', 'Organise'] };
  const parentTab = (page, via) => { const i = pageInfo(page); let p = via && i.parents.includes(via) ? via : i.parent; while (p && !TAB[p]) p = pageInfo(p).parent; const t = TAB[p] || ['Nights', 'Nights']; return { tab: t[0], current: t[1] }; };

  /* Compact list: count, one summary row per item that expands, "Show more" (25 a page on a phone, 50 on desktop). */
  function compactList(o) {
    const size = o.phone ? 25 : 50;
    const shown = Math.min(o.total, o.shown || size);
    if (!o.rows.length) return `<div class="gk-cl${o.desk ? ' gk-cl-desk' : ''}"><p class="gk-cl-empty">${o.empty || 'Nothing matches. <button type="button" class="gk-link">Clear filters</button>'}</p></div>`;
    return `<div class="gk-cl${o.desk ? ' gk-cl-desk' : ''}">${o.search === false ? '' : `<span class="gk-input gk-ph">${o.search || 'Search'}</span>`}${o.chips ? `<div class="gk-chips gk-scrollx">${o.chips.map((c, i) => `<button type="button" class="gk-chip" aria-pressed="${c === (o.chip || o.chips[0])}">${c}</button>`).join('')}</div>` : ''}<span class="gk-cl-count" aria-live="polite">Showing ${shown} of ${o.total}</span><div class="gk-cl-list" role="list">${o.rows.map((r, i) => `<div class="gk-cl-item" role="listitem"><button type="button" class="gk-cl-sum" aria-expanded="${!!r.open}" data-gk-expand><span class="gk-t"><b>${r.title}</b>${r.sub ? `<small>${r.sub}</small>` : ''}</span>${r.tag ? `<span class="gk-pill">${r.tag}</span>` : ''}<span class="gk-ch" aria-hidden="true">›</span></button><div class="gk-cl-det"${r.open ? '' : ' hidden'}>${r.detail || ''}</div></div>`).join('')}</div>${o.total > shown ? `<div class="gk-cl-foot"><button type="button" class="gk-btn">Show more</button><span class="gk-cl-size">${size} a page</span></div>` : ''}</div>`;
  }

  /* Back link: one form, "← Back to <page>". */
  const back = (name, text) => `<a class="gk-back" href="${href(name)}">← ${text || 'Back to ' + name}</a>`;
  /* via: which parent this frame was opened from, for a page with more than one. */
  const backToParent = (page, via) => { const i = pageInfo(page); const p = via && i.parents.includes(via) ? via : i.parent; return p ? back(p === 'Admin' ? 'Theme' : p, 'Back to ' + p) : ''; };

  /* The one spare-seat sheet (Tables and Sheet view). o: n, game, host, with; o.from: the table they leave, if they have one. */
  const sitSheet = (o, open) => sheet('sit', `${o.from ? 'Move to' : 'Sit at'} Table ${o.n}?`, `<p style="margin:0"><strong>${o.game}</strong>, hosted by ${o.host}, with ${o.with}.</p>${o.from ? `<p class="gk-small" style="margin:0">You leave ${o.from}, and your seat there becomes a spare seat.</p>` : ''}`, `<button type="button" class="gk-btn" data-gk-close style="flex:1">${o.from ? 'Stay where I am' : 'Not yet'}</button><button type="button" class="gk-btn gk-primary" data-gk-close style="flex:1">${o.from ? 'Move here' : 'Sit here'}</button>`, open);
  /* Table card: "Table n", game, "Hosted by X · n players", players. While spare seats are open: o.free, how many (0 reads "Full"), o.act, its button, and o.mark, how the person marked its game. */
  const tableCard = o => `<article class="gk-tablecard${o.mine ? ' gk-mine' : ''}"><span class="gk-tn">Table ${o.n}${o.mine ? ' · Your table' : ''}</span><strong>${o.game}</strong>${o.mark ? `<span><span class="gk-tag">${o.mark}</span></span>` : ''}<span class="gk-muted gk-small">Hosted by ${o.host} · ${o.seated} players</span>${o.people ? `<span class="gk-small">${o.people.join(', ')}</span>` : ''}${o.free != null ? `<div class="gk-line"><span class="gk-pill ${o.free ? 'gk-ok' : ''}">${o.free ? o.free + ' spare seat' + (o.free > 1 ? 's' : '') : 'Full'}</span>${o.act || ''}</div>` : ''}</article>`;

  /* Game card. An offered game whose host gave a tutorial link ends its details line with "Tutorial", which opens it in a new tab. */
  const tutorialLink = g => g.tutorial ? ` · <a class="gk-link gk-tap" style="white-space:nowrap" href="#tutorial" target="_blank" rel="noopener" aria-label="Tutorial for ${esc(String(g.name).replace(/<[^>]+>/g, ''))} (opens in a new tab)">Tutorial ↗</a>` : '';
  const gameCard = (g, act) => `<li class="gk-game"><span class="gk-art" style="background:${g.art || 'var(--surface-2)'}"></span><strong>${g.name}</strong><span class="gk-meta">${g.meta}${tutorialLink(g)}</span>${act ? `<div class="gk-act">${act}</div>` : ''}</li>`;

  /* The one pick card (My picks, and Sheet view's picks popup): the game card with Sam's marks and "who (n)". dem: Democracy (Pick) or Ranked choice (1st/2nd/3rd). */
  const PRK = { p1: '1st', p2: '2nd', p3: '3rd' };
  const markOf = n => { const S = D.sam28; return n === S.p1 ? 'p1' : n === S.p2 ? 'p2' : n === S.p3 ? 'p3' : S.ok.includes(n) ? 'ok' : S.notForMe.includes(n) ? 'no' : ''; };
  const pbtn = (t, on) => `<button type="button" class="gk-btn${on ? ' gk-on' : ''}">${t}</button>`;
  const pickMarks = (s, dem) => (dem
    ? (PRK[s] ? `<button type="button" class="gk-btn gk-primary">Picked · ${PRK[s]} ✓</button>` : D.sam28.p3 ? '<button type="button" class="gk-btn" disabled title="Remove one to pick another">Pick</button>' : pbtn('Pick'))
    : ['1st', '2nd', '3rd'].map(r => PRK[s] === r ? `<button type="button" class="gk-btn gk-primary">${r} ✓</button>` : pbtn(r)).join(''))
    + pbtn('OK' + (s === 'ok' ? ' ✓' : ''), s === 'ok') + pbtn('Not for me' + (s === 'no' ? ' ✓' : ''), s === 'no');
  const pickWho = n => !D.picks[n] ? '' : `<button type="button" class="gk-link" data-gk-open="who" style="margin-left:auto;font-size:12px">who (${D.picks[n].who})</button>`;
  /* The details line adds the game type and, for a game marked OK last time, "OK from last time"; the name shows the BGG mechanism and description on hover, focus or tap. */
  const pickCard = (n, dem) => { const g = D.game(n), s = markOf(n); const last = s === 'ok' ? ' · OK from last time' : ''; return gameCard({ ...g, name: `<span tabindex="0" title="BGG: ${g.mechanism}. ${g.type} game." style="text-decoration:underline dotted">${g.name}</span>`, meta: g.meta + ' · ' + g.type + last }, pickMarks(s, dem) + pickWho(n)).replace('<li class="gk-game"', `<li class="gk-game"${s === 'no' ? ' style="opacity:.7"' : ''}`); };

  /* The one game finder (Host games, and Sheet view's Host card popup): search, filters, the club's games at once, then BoardGameGeek's at the end. */
  function findGame(phone, free, asking) { /* free: this host still has room, so Offer works and there is no "3 of 3" line. asking: BoardGameGeek hasn't answered yet */
    const Q = D.hostGames.search, found = asking ? Q.club : Q.club.concat(Q.bgg);
    const result = `<ul class="gk-games">${found.map(g => `<li class="gk-card"><b>${g.name}</b><span class="gk-muted gk-small">${g.meta}</span><div class="gk-chips" aria-label="Game type"><span class="gk-pill">${g.type}</span></div><span>Want to play: ${g.want} · Owned by: ${g.owners} members</span><button type="button" class="gk-btn" aria-label="Offer ${esc(g.name)}"${free ? '' : ' disabled'}>Offer</button></li>`).join('')}</ul>`;
    /* The one line above the results: how many, and BoardGameGeek's part. It keeps room for two lines, so the games under it don't move when it changes. */
    const line = `<p class="gk-small" style="margin:0;min-height:44px">${asking ? `<b>${Q.countAsking}</b> ${Q.asking}` : `<b>${Q.count}</b>`} ${newTag()}</p>`;
    const full = free ? '' : '<span class="gk-small" style="color:var(--warn);font-weight:600">You host 3 of 3, the most a host can bring; withdraw one to offer another.</span>';
    const tail = `<button type="button" class="gk-link" style="align-self:flex-start">Not on BGG? Add it yourself</button><label class="gk-check"><input type="checkbox"> Make the next game my preferred one</label>${full}${line}${result}<span class="gk-muted gk-small">Expansions are not listed as games to host; add them to an offered game.</span>`;
    return phone
      ? `<div class="gk-card"><h3 class="gk-h2">Find a game</h3><div class="gk-line" style="flex-wrap:nowrap"><span class="gk-input">${Q.q}</span><button type="button" class="gk-btn gk-on" data-gk-open="fs">Filters</button></div>${tail}</div>`
      : `<div class="gk-card"><h3 class="gk-h2">Find a game</h3><div class="gk-line" style="flex-wrap:nowrap"><span class="gk-input">${Q.q}</span><button type="button" class="gk-btn gk-primary">Search</button></div><div class="gk-chips">${['Game type', 'Players', 'Playing time', 'Complexity', 'Owner', 'Mechanisms'].map(c => `<button type="button" class="gk-chip">${c} ▾</button>`).join('')}</div>${tail}</div>`;
  }

  /* Board: title, pages.md line, then rows of frames. rows: [{label, frames:[{label, html}], notes}] or html strings */
  /* A page's help note (D.help[key]) in one frame: after the page heading in the frame's main area, or at its
     top when the heading sits above it. A frame that already draws a Help card keeps its own. */
  function withHelp(html, key, name) {
    if (!key || html.includes('gk-help')) return html;
    const card = helpCard(name, D.help[key]);
    const m = html.indexOf('<div class="gk-main">');
    if (m < 0) return html;
    const start = m + '<div class="gk-main">'.length;
    const h = html.indexOf('</h1>', start);
    const at = h > -1 && (html.lastIndexOf('<div class="gk-main">', h) === m) ? h + 5 : start;
    return html.slice(0, at) + card + html.slice(at);
  }
  function board(o) {
    document.title = o.title + ' – ' + D.club.name;
    const rows = (o.rows || []).map(r => typeof r === 'string' ? r : `<section class="gk-stack" style="gap:10px">${r.label ? `<h2 class="gk-section-label">${r.label}</h2>` : ''}<div class="gk-row">${r.frames.map(f => `<div class="gk-frame-wrap">${f.label ? `<p class="gk-frame-label">${f.label}</p>` : ''}${withHelp(f.html, f.help === false ? null : o.help, (o.helpName || o.title || '').replace(/\s*\(.*\)$/, ''))}</div>`).join('')}${r.notes ? `<aside class="gk-notes">${r.notes}</aside>` : ''}</div></section>`).join('');
    const el = document.getElementById('board') || document.body.appendChild(document.createElement('main'));
    el.className = 'gk-board';
    if (o.page && !o.eyebrow) o.eyebrow = boardHead(o.page);
    el.innerHTML = `<div class="gk-board-head">${o.eyebrow ?`<p class="gk-eyebrow-b">${o.eyebrow}${o.isNew ? newTag() : ''}</p>` : ''}<h1>${o.title}${!o.eyebrow && o.isNew ? newTag() : ''}</h1>${o.intro ? `<p>${o.intro}</p>` : ''}</div>${rows}`;
    wire(el);
  }

  /* Behaviour: overlays, menus, expanding rows, the save bar and the Admin selector. */
  function wire(root) {
    root.addEventListener('click', e => {
      const close = e.target.closest('[data-gk-close]');
      if (close) { const ov = close.closest('.gk-ov,.gk-popover'); if (ov) ov.hidden = true; return; }
      const open = e.target.closest('[data-gk-open]');
      if (open) {
        const fr = open.closest('.gk-frame');
        const ov = fr && (fr.querySelector(`:scope > .gk-ov[data-gk-k="${open.dataset.gkOpen}"]`) || fr.querySelector(`.gk-popover[data-gk-k="${open.dataset.gkOpen}"],.gk-ov[data-gk-k="${open.dataset.gkOpen}"]`));
        if (ov) {
          e.preventDefault();
          /* A tab menu (Me, Organise) closes whatever sheet is open, so it is never drawn under it. */
          if (open.closest('.gk-tabs')) fr.querySelectorAll(':scope > .gk-ov').forEach(o => { if (o !== ov) o.hidden = true; });
          ov.hidden = !ov.hidden;
        }
        return;
      }
      const ex = e.target.closest('[data-gk-expand]');
      if (ex && ex.nextElementSibling) { const o = ex.getAttribute('aria-expanded') !== 'true'; ex.setAttribute('aria-expanded', o); ex.nextElementSibling.hidden = !o; }
      const scrim = e.target.classList && e.target.classList.contains('gk-scrim') ? e.target : null;
      if (scrim) scrim.closest('.gk-ov').hidden = true;
    });
    root.addEventListener('change', e => {
      if (e.target.matches('[data-gk-admin]')) location.href = href(e.target.value);
    });
    root.querySelectorAll('.gk-frame').forEach(fr => {
      const bar = fr.querySelector('.gk-savebar');
      if (!bar) return;
      /* The form's own fields: not the Admin selector, not fields inside sheets and dialogs (they confirm on their own). */
      const fields = [...fr.querySelectorAll('input,select,textarea')].filter(f => !f.matches('[data-gk-admin]') && !f.closest('.gk-ov'));
      const val = f => f.type === 'checkbox' || f.type === 'radio' ? f.checked : f.value;
      const orig = new Map(fields.map(f => [f, val(f)]));
      const msg = bar.querySelector('.gk-msg');
      let timer;
      const update = () => {
        let n = 0;
        const groups = new Set(); /* a radio group is one setting: count it once */
        fields.forEach(f => { const d = val(f) !== orig.get(f); const w = f.closest('label,.gk-field,.gk-check'); if (w) w.classList.toggle('gk-dirty', d && !(f.type === 'radio' && !f.checked)); if (d) { if (f.type === 'radio') { if (!groups.has(f.name)) { groups.add(f.name); n++; } } else n++; } });
        clearTimeout(timer); bar.classList.remove('gk-done');
        if (n) { msg.textContent = n + ' unsaved change' + (n > 1 ? 's' : ''); bar.classList.add('gk-show'); } else bar.classList.remove('gk-show');
        return n;
      };
      fields.forEach(f => f.addEventListener(f.type === 'checkbox' || f.type === 'radio' || f.tagName === 'SELECT' ? 'change' : 'input', update));
      bar.querySelector('[data-gk-save]').onclick = () => { fields.forEach(f => orig.set(f, val(f))); update(); msg.textContent = 'Saved ✓'; bar.classList.add('gk-show', 'gk-done'); timer = setTimeout(() => bar.classList.remove('gk-show', 'gk-done'), 1600); };
      bar.querySelector('[data-gk-cancel]').onclick = () => { fields.forEach(f => { if (f.type === 'checkbox' || f.type === 'radio') f.checked = orig.get(f); else f.value = orig.get(f); }); update(); };
      const leave = fr.querySelector(':scope > .gk-ov[data-gk-k="leave"]');
      if (!leave) return; /* a save bar drawn without its frame's leave prompt: nothing to guard */
      fr.querySelectorAll('.gk-header a,.gk-side a,.gk-tabs a,.gk-menu a,.gk-back').forEach(l => l.addEventListener('click', e => { if (update()) { e.preventDefault(); leave.hidden = false; } }));
      leave.querySelector('[data-gk-stay]').onclick = () => { leave.hidden = true; };
      leave.querySelector('[data-gk-leave]').onclick = () => { bar.querySelector('[data-gk-cancel]').click(); leave.hidden = true; };
    });
  }

  return { D, ROOT, PAGES, href, a, esc, roleOf, newTag, header, top, tabs, meMenu, organiseMenu, adminSelect, side, footer,
    saveBar, changed, sheet, phone, desktop, phasePill, fullPill, comingPill, rememberedLine, signInLine, rankPills, hero, stepLine, STEPS, viewLine, joinBody, joinSheet,
    chipGroup, filterSheet, gameFilterGroups, activeChips, sortSheet, compactList, back, tableCard, gameCard, tutorialLink, board,
    pageInfo, boardHead, lock, hasAccount, backToParent, statusPill, signedOutTop, toast, helpCard, feedbackSheet, pickCard, pickMarks, findGame,
    whoPickedBody, whoPicked, notifTypes, previous, reservesButton, leaveSheet, sitSheet, complexityFilter, parentTab };
})();
