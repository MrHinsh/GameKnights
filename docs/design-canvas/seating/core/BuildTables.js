/* Build tables: the one working board, drawn on desktop and phone, side by side on BuildTables.dc.html.
   what: the what-if with people on any game (GK.D.build.anyGame). The same build, figures, checks, wording and actions in both; only the layout differs. Data: GK.D.build. */
document.head.insertAdjacentHTML('beforeend', `<style>
.bt-layout{display:flex;gap:14px;align-items:flex-start}.bt-layout>[data-bt=tables]{flex:1;min-width:0}
.bt-panel{width:310px;flex:none;box-sizing:border-box;max-height:1100px;overflow-y:auto}.bt-panel[hidden]{display:none}.bt-panel .gk-sheet-foot{position:sticky;bottom:-14px;margin:0 -14px -14px;padding:10px 14px;align-items:center;background:var(--surface)}
.bt-panel .gk-cl-sum{padding-left:4px;padding-right:4px}.bt-panel .gk-cl-sum b,.bt-panel .gk-cl-sum small,.gk-ov .gk-cl-sum small{white-space:normal}
.bt-name{display:inline-flex;align-items:center;gap:4px;min-height:44px;background:none;border:0;padding:0;color:inherit;font:inherit;cursor:pointer}
.bt-x{min-width:44px;min-height:44px;background:none;border:0;padding:0;color:var(--ink-muted);font:inherit;cursor:pointer}
.bt-cap{height:5px;background:var(--line);border-radius:3px}.bt-cap i{display:block;height:5px;border-radius:3px;background:var(--ok)}.bt-cap i.low{background:var(--warn)}.bt-cap i.over{background:var(--no)}
.bt-preview{margin-top:10px;box-shadow:0 0 0 1px var(--link);background:color-mix(in srgb,var(--link) 12%,var(--surface))}.bt-out{margin-top:10px;box-shadow:0 0 0 1px var(--ok);background:color-mix(in srgb,var(--ok) 12%,var(--surface))}
.gk-cl-sum[data-open] b,.gk-cl-sum[data-other] b{white-space:normal}
.bt-dashed{box-shadow:none;border:1px dashed var(--ink-muted)}
[data-bt=publish]:disabled{opacity:.55;cursor:not-allowed}[data-bt=why][hidden]{display:none}
</style>`);
window.BuildTables = function (frame, mode, what) {
  const D = GK.D, B = D.build, LIMIT = D.club.tableLimit, PTS = D.club.points, PHONE = mode === 'phone';
  const ANY = new Set(what ? what.people : []); /* on any game: no ballot, so on no game's list and in no points */
  const anyW = p => (what && what.weight[p]) || 'Any', anyWords = p => anyW(p) === 'Any' ? 'any game' : `any ${anyW(p).toLowerCase()} game`;
  const BANDS = ['Light', 'Medium', 'Heavy'], fits = (p, g) => anyW(p) === 'Any' || (g.complexity != null && g.weight === anyW(p)), weightOf = g => g.complexity == null ? 'no complexity' : g.weight.toLowerCase();
  /* Tables for someone on any game: their weight first, then the nearest complexity, the lighter on a tie, then games with no complexity. */
  const apart = (p, g) => { const i = BANDS.indexOf(anyW(p)); return fits(p, g) ? -1 : g.complexity == null ? 99 : Math.round(10 * Math.abs(g.complexity - (g.complexity >= i + 2 ? i + 2 : i + 1))); };
  const nearer = (p, x, y) => apart(p, x) - apart(p, y) || (fits(p, x) ? 0 : (x.complexity || 0) - (y.complexity || 0));
  const off = l => l.filter(p => !ANY.has(p));
  const notFor = (p, g) => !!what && (what.notForMe[p] || []).includes(g.name);
  const P2 = p => G.some(g => g.r2.includes(p) || g.r3.includes(p) || g.ok.includes(p)); /* has a pick or OK other than a 1st */
  const G = D.games.map((g, i) => { const b = B.ballots[g.name].map(l => Array.isArray(l) ? off(l) : l); const [lo, hi] = g.players.split('–').map(Number);
    return { id: i, name: g.name, host: g.host, min: lo, max: hi || lo, r1: b[0], r2: b[1], r3: b[2], ok: b[3], runs: !!b[4],
      tutorial: g.tutorial, weight: g.weight, complexity: g.complexity, points: b[0].length * PTS.p1 + b[1].length * PTS.p2 + b[2].length * PTS.p3 + b[3].length * PTS.ok }; });
  const NEW = GK.newTag();
  const byName = n => G.find(g => g.name === n);
  const NEWC = new Set(B.newcomers);
  const people = new Set(); G.forEach(g => [g.r1, g.r2, g.r3, g.ok].forEach(l => l.forEach(p => people.add(p)))); G.forEach(g => { if (g.runs) people.add(g.host); }); ANY.forEach(p => people.add(p));
  const P = [...people].sort();
  const start = () => Object.keys(B.seating).map(n => ({ g: byName(n).id, seats: B.seating[n].slice() }));
  /* The what-if's own build: the same tables, with the people on any game seated last, where there is room. */
  const auto = () => { const t = start(); Object.keys(what.auto).forEach(p => t.find(x => x.g === byName(what.auto[p]).id).seats.push(p)); return t; };
  const official = () => what ? auto() : start(); /* what the method builds, choosing its own games */
  let S = { tables: official(), method: B.method, hand: 0 };
  let PV = null; /* a method's tables, shown before they are used: { m, tables } */
  const shown = () => PV ? PV.tables : S.tables; /* the tables on screen: every count and problem is theirs */
  /* While a preview is on screen, nothing that would change or publish the tables can be pressed. */
  const LOCK = '[data-seat],[data-other],[data-open],[data-firsts],[data-undo],[data-redo],[data-t=add],[data-t=clear],[data-run],[data-these],[data-restore]';
  const lock = () => { if (PV) frame.querySelectorAll(LOCK).forEach(b => { b.disabled = true; }); };
  let pub = null, told = null; /* the published tables, and who the last publish told */
  let left = false, right = null, openGame = null, onlyRunning = false; /* desktop side panels: Games by points on the left; Checks or History on the right */
  const sig = t => JSON.stringify(t);
  const isOut = () => pub !== null && sig(S.tables) === sig(pub);
  /* Why Publish is off, in the site's words; the preview's line is new. */
  const publishWhy = () => PV ? `Choose "Use this" or "Undo" before you publish or seat people. ${NEW}` : !S.tables.length ? 'Nothing to publish: no tables yet.' : isOut() ? 'Nothing to publish: no changes since it was published.' : '';
  /* A host runs one table and sits at it. */
  const hostRuns = (g, except) => shown().some((t, i) => i !== except && G[t.g].host === g.host);
  const hosting = p => shown().some(t => G[t.g].host === p);
  const list = a => a.join(', ').replace(/, ([^,]*)$/, ' and $1');
  const count = (n, one, many) => n + ' ' + (n === 1 ? one : many || one + 's');
  let hist = [], fut = [], focus = null, onlyFocus = false, openT = new Set(), trayOpen = !PHONE || !!what;
  const clone = o => JSON.parse(JSON.stringify(o));
  const $ = s => frame.querySelector(s);
  if (what) { hist.push(clone(S)); S.tables.forEach(t => t.seats = t.seats.filter(p => !what.movedBack.includes(p))); S.hand = what.movedBack.length; }
  const LBL = { h: 'Host', r1: '1st', r2: '2nd', r3: '3rd', ok: 'OK', any: 'any game', nf: 'Not for me', no: 'didn\'t pick' };
  const rankOf = (p, g) => p === g.host ? 'h' : g.r1.includes(p) ? 'r1' : g.r2.includes(p) ? 'r2' : g.r3.includes(p) ? 'r3' : g.ok.includes(p) ? 'ok' : ANY.has(p) ? (notFor(p, g) ? 'nf' : 'any') : 'no';
  const seatedSet = () => { const s = new Set(); shown().forEach(t => t.seats.forEach(p => s.add(p))); return s; };
  const unseated = () => { const s = seatedSet(); return P.filter(p => !s.has(p)); };
  /* A host seated at their own 1st choice counts as getting their 1st choice. */
  const firsts = tables => { let n = 0; (tables || shown()).forEach(t => t.seats.forEach(p => { if (G[t.g].r1.includes(p)) n++; })); return n; };
  const who = g => g.r1.length + g.r2.length + g.r3.length; /* who (n): 1st, 2nd and 3rd only */
  /* The method run on the games that are ticked, for "Rebuild with these games". */
  function withThese() {
    const ids = S.tables.map(t => t.g).sort().join(); if (ids === official().map(t => t.g).sort().join()) return official();
    const t = S.tables.map(x => G[x.g]).sort((a, b) => b.points - a.points).map(g => ({ g: g.id, seats: [g.host] })); const placed = new Set(t.map(x => x.seats[0]));
    for (const k of ['r1', 'r2', 'r3', 'ok']) for (const x of t) { const g = G[x.g]; for (const p of g[k]) { if (placed.has(p) || x.seats.length >= g.max) continue; x.seats.push(p); placed.add(p); } }
    [...ANY].filter(p => !placed.has(p)).forEach(p => { const x = t.filter(y => y.seats.length < G[y.g].max && !notFor(p, G[y.g])).sort((a, b) => nearer(p, G[a.g], G[b.g]))[0]; if (x) x.seats.push(p); });
    return t;
  }
  function checks() {
    const probs = [], sugs = [];
    unseated().forEach(p => probs.push({ t: `${p} is not seated`, fix: 'Choose a table', p, act: 'seat' }));
    shown().forEach((t, i) => { const g = G[t.g], n = t.seats.length;
      if (n > g.max) probs.push({ t: `Table ${i + 1}, ${g.name}: ${n} seated, more than its ${g.max}`, fix: 'Move someone', i });
      if (n < g.min) probs.push({ t: `Table ${i + 1}, ${g.name}: ${n} seated, below its minimum of ${g.min}`, fix: 'Seat someone', i });
      B.keepApart.forEach(([a, b]) => { if (t.seats.includes(a) && t.seats.includes(b)) probs.push({ t: `Table ${i + 1}: ${a} and ${b} are kept apart`, fix: 'Move ' + b, p: b, act: 'move', i, hard: [a, b] }); });
      if (n === 1) sugs.push({ t: `Table ${i + 1}, ${g.name}: only the host is seated`, i });
      else if (n >= g.min && n < B.fewest) sugs.push({ t: `Table ${i + 1}, ${g.name}: ${n} seated; you prefer at least ${B.fewest}`, i });
      if (g.complexity >= B.heavyFrom) t.seats.filter(p => NEWC.has(p) && ['no', 'ok', 'any', 'nf'].includes(rankOf(p, g)) && anyW(p) !== 'Heavy').forEach(p => sugs.push({ t: `Table ${i + 1}, ${g.name}: ${p} is new, and this is a heavy game`, i }));
    });
    return { probs, sugs };
  }
  const save = () => { hist.push(clone(S)); fut = []; };
  const change = fn => { save(); fn(); S.hand++; PV = null; draw(); };
  function bestFor(p) {
    const rows = shown().map((t, i) => { const g = G[t.g]; const k = ['r1', 'r2', 'r3'].indexOf(rankOf(p, g)); return { i, g, room: t.seats.length < g.max, pick: k }; });
    return { a: rows.filter(r => r.room && r.pick >= 0).sort((x, y) => x.pick - y.pick), b: rows.filter(r => r.room && r.pick < 0 && !notFor(p, r.g)).sort((x, y) => ANY.has(p) ? nearer(p, x.g, y.g) : 0), n: rows.filter(r => notFor(p, r.g)), c: rows.filter(r => !r.room && !notFor(p, r.g)) };
  }
  function seatAt(p, i) { change(() => { S.tables.forEach(t => t.seats = t.seats.filter(x => x !== p)); S.tables[i].seats.push(p); }); toast(`${p} seated at ${G[S.tables[i].g].name}.`); }
  function unseat(p) { change(() => S.tables.forEach(t => t.seats = t.seats.filter(x => x !== p))); toast(`${p} is not seated.`); }

  /* One dialog per frame: a sheet on a phone, a dialog on desktop (shell styles). */
  const ov = document.createElement('div'); ov.className = 'gk-ov'; ov.hidden = true; frame.appendChild(ov);
  function dialog(title, body, foot) {
    ov.innerHTML = `<div class="gk-scrim"><div class="gk-sheet" role="dialog" aria-label="${GK.esc(title)}"><div class="gk-sheet-head"><strong>${title}</strong><button type="button" class="gk-btn" data-x>Close</button></div>${body}${foot ? `<div class="gk-sheet-foot">${foot}</div>` : ''}</div></div>`;
    ov.hidden = false; lock();
  }
  const close = () => { ov.hidden = true; };
  /* A side panel beside the tables on desktop, which stays open while you work; the same content in a sheet on a phone. */
  function panel(key, title, body, foot) {
    if (PHONE) { dialog(title, body, foot); return; }
    const el = $(`[data-bt=${key}]`), at = el.scrollTop;
    el.innerHTML = `<div class="gk-sheet-head"><strong>${title}</strong><button type="button" class="gk-btn" data-closepanel="${key}">Close</button></div>${body}${foot ? `<div class="gk-sheet-foot">${foot}</div>` : ''}`;
    el.scrollTop = at; lock();
  }
  const tst = document.createElement('div'); tst.className = 'gk-card'; tst.setAttribute('role', 'status');
  tst.style.cssText = 'position:absolute;left:12px;right:12px;bottom:' + (PHONE ? '120px' : '24px') + ';z-index:5;flex-direction:row;align-items:center;background:var(--bar);color:var(--bar-ink)';
  tst.hidden = true; tst.style.display = 'none'; frame.appendChild(tst);
  function toast(m) { tst.innerHTML = `<span style="flex:1">${m}</span><button type="button" class="gk-btn gk-primary" data-undo>Undo</button>`; tst.hidden = false; tst.style.display = 'flex'; clearTimeout(tst._t); tst._t = setTimeout(() => { tst.hidden = true; tst.style.display = 'none'; }, 4000); }
  const opt = (t, s, attr, why) => `<button type="button" class="gk-cl-sum" ${attr || ''}${why ? ' disabled' : ''} style="border-top:1px solid var(--line)"><span class="gk-t"><b>${t}</b>${s ? `<small>${s}</small>` : ''}${why ? `<small style="color:var(--no)">${why}</small>` : ''}</span><span class="gk-ch" aria-hidden="true">›</span></button>`;
  const sec = t => `<p class="gk-eyebrow" style="color:var(--ink-muted);margin-top:8px">${t}</p>`;
  const badge = r => `<span class="gk-pill${r === 'h' ? ' gk-c1' : r === 'r1' ? ' gk-c2' : ''}">${LBL[r]}</span>`;

  const picksOf = p => ANY.has(p) ? D.anyGameOf(anyW(p)) : ['r1', 'r2', 'r3'].flatMap((k, i) => G.filter(g => g[k].includes(p)).map(g => ['1st', '2nd', '3rd'][i] + ' ' + g.name)).join(' · ') || 'No picks';

  /* Sheets shared by both layouts */
  function seatList(p) {
    const r = bestFor(p);
    const row = (x, note) => opt(`${x.i + 1}. ${x.g.name}`, `${note} · ${S.tables[x.i].seats.length}/${x.g.max}`, `data-seat="${p}" data-to="${x.i}"`);
    dialog('Seat ' + p + ' at… ' + NEW, `<p class="gk-muted gk-small" style="margin:0">${picksOf(p)}</p>` + (r.a.length ? sec('Their picks, with room') + r.a.map(x => row(x, ['1st', '2nd', '3rd'][x.pick] + ' pick')).join('') : '') +
      (r.b.length ? sec(ANY.has(p) ? anyWords(p).replace('a', 'A') + ': tables with room' + (anyW(p) === 'Any' ? '' : ', closest first') : 'Other tables with room') + r.b.map(x => row(x, ANY.has(p) ? 'Has room · ' + weightOf(x.g) : 'Didn\'t pick this')).join('') : '') +
      (r.c.length ? sec('Over the limit') + r.c.map(x => row(x, 'Full: seating here goes over ' + x.g.max)).join('') : '') +
      (r.n.length ? sec('Marked "Not for me"') + r.n.map(x => row(x, x.room ? 'Has room' : 'Full: seating here goes over ' + x.g.max)).join('') : '') +
      (seatedSet().has(p) ? opt('Not seated', 'Back to the tray', `data-unseat="${p}"`) : ''));
  }
  function methodSheet() {
    dialog('How to build the tables', '<p class="gk-muted gk-small">Choose a method to see its tables first. Your tables stay until you choose "Use this".</p>' +
      B.methods.map(([m, d]) => opt((m === S.method ? '● ' : '○ ') + m, d, `data-method="${m}"`)).join(''));
  }
  /* Trying a method shows its tables first, in place of yours. With no tables yet, they are the tables at once. */
  function tryMethod(m, tables) {
    close(); told = null;
    if (!S.tables.length) { save(); S.tables = m === 'By hand' ? [] : tables; S.method = m; S.hand = 0; draw(); return; }
    tst.hidden = true; tst.style.display = 'none'; /* its Undo is off during a preview */
    PV = { m, tables }; if (PHONE) trayOpen = false; draw();
  }
  const endPreview = () => { PV = null; trayOpen = !PHONE || !!what; };
  function usePreview() { const m = PV.m, t = PV.tables; save(); S.tables = clone(t); S.method = m; S.hand = 0; endPreview(); close(); draw(); toast('Using the ' + m + ' tables.'); }
  const seatedIn = t => t.reduce((n, x) => n + x.seats.length, 0);
  const previewBanner = () => `<div class="gk-card bt-preview" role="region" aria-label="Preview of ${PV.m}"><span><b>Preview from ${PV.m}:</b> ${count(PV.tables.length, 'table')} · ${seatedIn(PV.tables)} of ${P.length} seated · ${firsts(PV.tables)} first choices. Check the tables below, then use them or undo.${PV.m !== B.method ? ` Tonight's default is ${B.method}; using this is noted in the club log.` : ''}</span><div class="gk-line"><button type="button" class="gk-btn gk-primary" data-usepreview>Use this</button><button type="button" class="gk-btn" data-droppreview>Undo</button></div></div>`;
  const publishedBanner = () => `<div class="gk-card bt-out" role="status"><span><b>Published.</b> ${count(told.names.length, 'person', 'people')} told${told.names.length ? ': ' + list(told.names) : ''}.${told.missed.length ? ` The app can't reach ${list(told.missed).replace(/\.$/, '')}.` : ''}${told.breaks.length ? ` Seats that break a hard policy: ${told.breaks.join('; ')}.` : ''}</span><label class="gk-field">Tables on the club link<input class="gk-input" readonly value="${D.club.link}/nights/[night]/tables"></label></div>`;
  /* Who picked a game, to seat from: in the Games panel on desktop, and in "Who wants…". */
  function voterRows(g) {
    const ti = shown().findIndex(t => t.g === g.id);
    return ['r1', 'r2', 'r3', 'ok', 'any'].map(k => (k === 'any' ? [...ANY].filter(p => !notFor(p, g)) : g[k]).map(p => { const at = shown().findIndex(t => t.seats.includes(p));
      return `<div class="gk-line" style="border-top:1px solid var(--line);min-height:52px;flex-wrap:nowrap"><span style="flex:1">${p} ${k === 'any' ? `<span class="gk-pill">${anyWords(p)}</span>` : badge(k)}${NEWC.has(p) ? ' <span class="gk-pill gk-ok">New</span>' : ''}<br><small class="gk-muted">${at === ti && ti >= 0 ? 'here' : at < 0 ? 'not seated' : 'at ' + (at + 1) + '. ' + G[shown()[at].g].name}</small></span>${ti >= 0 && at !== ti && !hosting(p) ? `<button type="button" class="gk-btn" data-seat="${p}" data-to="${ti}" aria-label="Seat here: ${p}">Seat here</button>` : ''}</div>`; }).join('')).join('') || '<p class="gk-muted">Nobody picked it.</p>';
  }
  function gamesSheet() {
    const running = new Set(shown().map(t => t.g));
    panel('games', 'Games by points', sec('Games to run and points') + `<div class="gk-line" style="align-items:flex-end">${[['Games that run', shown().length], ['1st', PTS.p1], ['2nd', PTS.p2], ['3rd', PTS.p3], ['OK', PTS.ok]].map(([l, v]) => `<label class="gk-field" style="width:${l.length > 4 ? 110 : 64}px">${l}<input class="gk-input" type="number" value="${v}" inputmode="decimal"></label>`).join('')}</div><div class="gk-line"><button type="button" class="gk-btn">Save</button><button type="button" class="gk-link">Use the club's points</button></div>` +
      sec('Games, best points first') + `<p class="gk-muted gk-small" style="margin:0">${D.club.pointsLine}. Tick a game to run it; untick to drop its table. ${PHONE ? 'Tap a game to see who picked it.' : 'Click a row to see who picked it.'}</p><div class="gk-line"><label class="gk-check gk-small" style="flex:1"><input type="checkbox" data-onlyrunning ${onlyRunning ? 'checked' : ''}> Running only</label><span class="gk-muted gk-small">${running.size} of ${LIMIT} tables</span></div>` +
      [...G].sort((a, b) => b.points - a.points).filter(g => !onlyRunning || running.has(g.id)).map(g => { const on = running.has(g.id), full = !on && running.size >= LIMIT, dis = full || (!on && hostRuns(g)), open = !PHONE && openGame === g.id;
        return `<div class="gk-line" style="flex-wrap:nowrap;border-top:1px solid var(--line)"><input type="checkbox" data-run="${g.id}" ${on ? 'checked' : ''}${dis ? ' disabled' : ''} aria-label="Run ${GK.esc(g.name)}" style="width:22px;height:22px;flex:none;accent-color:var(--accent)"><button type="button" class="gk-cl-sum" ${PHONE ? 'data-voters' : `aria-expanded="${open}" data-game`}="${g.id}"><span class="gk-t"><b>${g.name}</b><small>${g.host} · ${g.min}–${g.max} players · ${g.points} points · who (${who(g)})${on ? ' · running' : ''}</small>${dis ? `<small>Not available: ${full ? 'tonight\'s limit is ' + LIMIT + ' tables' : g.host + ' already runs a table'}</small>` : ''}</span><span class="gk-ch">›</span></button></div>${open ? voterRows(g) : ''}`; }).join(''),
      `<button type="button" class="gk-btn gk-primary" data-these style="flex:1">Rebuild with these games</button>${NEW}`);
  }
  function votersSheet(id) {
    const g = G[id], rowsAny = [...ANY].filter(p => !notFor(p, g)).length, ti = shown().findIndex(t => t.g === id);
    const waiting = g.r1.filter(p => unseated().includes(p)).length, full = ti >= 0 && shown()[ti].seats.length >= g.max;
    dialog(`Who wants ${g.name}`, `<p class="gk-muted gk-small" style="margin:0">who (${who(g)}) picked it 1st, 2nd or 3rd; ${g.ok.length} marked it OK.${rowsAny ? ` ${rowsAny} ${rowsAny > 1 ? 'people are' : 'person is'} on any game: they can fill a seat here, and add no points.` : ''}</p>` +
      (ti < 0 ? '' : opt(`Seat all 1st choices (${waiting})`, '', `data-firsts="${ti}"`, full ? 'Not available: the table is full.' : waiting ? '' : 'Nothing to seat: no 1st choice is unseated.')) + voterRows(g));
  }
  function checksSheet() {
    const c = checks();
    panel('side', 'Checks ' + NEW, '<p class="gk-muted gk-small" style="margin:0">Problems are counted when you publish. Suggestions are hints. Nothing blocks publishing.</p>' + sec(`Problems (${c.probs.length})`) +
      (c.probs.map(x => opt('● ' + x.t, 'Fix: ' + x.fix, x.p ? `data-other="${x.p}"` : `data-open="${x.i}"`)).join('') || '<p class="gk-muted">None.</p>') + sec(`Suggestions (${c.sugs.length})`) +
      (c.sugs.map(s => opt('ⓘ ' + s.t, '', `data-open="${s.i}"`)).join('') || '<p class="gk-muted">None.</p>'));
  }
  /* The night's builds (GK.D.build.history), each with its time, method, tables, seated, first choices, problems and who. */
  const builds = [{ at: B.history[0][0], method: B.method, tables: official }, { at: B.history[1][0], method: 'By hand', tables: () => [] }, { at: B.history[2][0], method: B.method, tables: official }];
  const histSheet = () => panel('side', 'History ' + NEW, '<p class="gk-muted gk-small" style="margin:0">Each build, newest first. Restore puts it back; Undo brings back what you had.</p>' +
    builds.map((b, i) => { const t = b.tables(), n = seatedIn(t);
      return `<div class="gk-line" style="border-top:1px solid var(--line);min-height:52px;flex-wrap:nowrap;padding:6px 0"><span style="flex:1"><b>${b.at} · ${b.method}${t.length ? '' : ' · Cleared'}</b>${i ? '' : ', on the board'}<br><small class="gk-muted">${t.length ? `${count(t.length, 'table')} · ${n} seated · ${firsts(t)} got their 1st choice · ${count(P.length - n, 'problem')} · ` : ''}Robin</small></span><button type="button" class="gk-btn" data-restore="${i}">Restore</button></div>`; }).join(''));
  /* "Prefer tables of at least N", N set by the club; this night's is 3, the host counted once. */
  const policyLine = x => x.startsWith(D.policyNames.size) ? `<span>${x} ${NEW}</span>` : x;
  const polSheet = () => dialog('This night\'s policies', `<p class="gk-muted gk-small" style="margin:0">${B.policies.note.replace('Policies', GK.a('Policies'))}</p>` + B.policies.list.map(x => `<div style="border-top:1px solid var(--line);min-height:48px;display:flex;align-items:center">${policyLine(x)}</div>`).join(''));
  const paperSheet = () => dialog('On paper', opt('Download the tables (CSV)', '') + opt('Download the registrations (CSV)', '') + opt('Print the tables', 'One table a block, names large'));
  function tableSheet(i) {
    const g = G[S.tables[i].g];
    dialog(`Table ${i + 1}, ${g.name}`, opt(focus === i ? 'Stop focusing' : 'Focus', 'Seat people here by tapping their names in Not seated', `data-focus="${i}"`) +
      opt(`Who wants this (${who(g)})`, 'The people who picked it, to seat from there', `data-voters="${g.id}"`) + opt('Swap game…', 'The players stay; the game changes', `data-swap="${i}"`) +
      opt(g.tutorial ? 'Change the tutorial link…' : 'Add a tutorial link…', '') + opt('Remove table', 'Its players go back to Not seated', `data-remove="${i}"`));
  }
  function swapSheet(i) {
    const on = new Set(S.tables.map(t => t.g));
    dialog(`Swap ${G[S.tables[i].g].name} for… ${NEW}`, '<p class="gk-muted gk-small" style="margin:0">The players stay at the table; the game changes.</p>' +
      [...G].filter(g => !on.has(g.id)).sort((a, b) => hostRuns(a, i) - hostRuns(b, i) || b.points - a.points).map(g => opt(g.name, `${g.host} · ${g.points} points · not running`, `data-doswap="${i}" data-g="${g.id}"`, hostRuns(g, i) ? `Not available: ${g.host} already runs another table.` : '')).join(''));
  }
  const addSheet = () => { const on = new Set(S.tables.map(t => t.g)); dialog('Add a table for…', [...G].filter(g => !on.has(g.id)).sort((a, b) => hostRuns(a) - hostRuns(b) || b.points - a.points).map(g => opt(g.name, `${g.host} · ${g.points} points`, `data-add="${g.id}"`, hostRuns(g) ? `Not available: ${g.host} already runs a table.` : '')).join('')); };
  const confirmSheet = (title, text, label, attr) => dialog(title, `<p class="gk-muted" style="margin:0">${text}</p>`, `<button type="button" class="gk-btn gk-primary" ${attr} style="flex:1">${label}</button>`);
  function publishSheet() {
    const c = checks(), other = c.probs.filter(p => p.act !== 'seat'); /* the unseated are named once, in the sentence */
    dialog('Publish tonight\'s tables?', `<p style="margin:0">${S.tables.length} tables · ${P.length - unseated().length} of ${P.length} seated · ${firsts()} got their 1st choice.</p>${unseated().length ? `<p style="margin:0"><strong>${unseated().length} ${unseated().length > 1 ? 'people have' : 'person has'} no seat yet: ${list(unseated()).replace(/\.$/, '')}.</strong> They are told an organiser is sorting it out. ${NEW}</p>` : ''}${other.length ? `<p style="margin:0;color:var(--no)">${other.length}${unseated().length ? ' other' : ''} problem${other.length > 1 ? 's' : ''}:</p>` + other.map(p => `<p class="gk-small" style="margin:0">• ${p.t}</p>`).join('') : unseated().length ? '' : '<p class="gk-muted">No problems.</p>'}<p class="gk-muted gk-small" style="margin:0">Everyone sees their table on the Night page and the club link. You can still change tables and publish again.</p>`,
      `<button type="button" class="gk-btn" data-x>Keep editing</button><button type="button" class="gk-btn gk-primary" data-dopub style="flex:1">Publish${c.probs.length || unseated().length ? ' anyway' : ''}</button>`);
  }
  const nightSheet = () => dialog('Which night?', opt('Monday 28 December', 'Step 3, Building tables · this one', 'data-x') + opt('Thursday 31 December · one-off', 'Step 1, Offering games · Opens when picking closes, Wednesday 30 December at 20:00'));
  function toolsSheet() {
    const atLimit = S.tables.length >= LIMIT;
    dialog('Tools', opt('How to build…', 'Now: ' + S.method, 'data-t="method"') + opt('↻ Rebuild with ' + S.method, '', 'data-rebuild') +
      opt('↶ Undo', '', 'data-undo', hist.length ? '' : 'Nothing to undo yet.') + opt('↷ Redo', '', 'data-redo', fut.length ? '' : 'Nothing to redo.') +
      sec('Games') + opt('Games by points', 'Which games run, points, and who picked each', 'data-t="games"') + opt('＋ Add a table', 'For a game not running', 'data-t="add"', atLimit ? 'Not available: tonight\'s limit is ' + LIMIT + ' tables.' : '') +
      sec('Check and keep') + opt('Checks', 'Problems and suggestions', 'data-t="checks"') + opt('History', 'Earlier builds, to restore', 'data-t="hist"') + opt('This night\'s policies', 'Placement rules in force tonight', 'data-t="pol"') + opt('On paper', 'Download as CSV, print', 'data-t="paper"') +
      sec('More') + opt('Clear all tables', '', 'data-t="clear"'));
  }
  const helpSheet = () => dialog('Keyboard', '<p>Ctrl+Z undo · Ctrl+Shift+Z redo</p><p>M on a focused name opens "Seat at…"</p><p>1–9 focus a table · Esc clears focus</p><p>Drag a name onto a table or onto Not seated.</p>' + sec('How to build') + B.methods.map(([m, d]) => `<p style="margin:0"><b>${m}:</b> ${d}</p>`).join(''));

  /* Drawing */
  function statusHtml(c) {
    return `<div class="gk-line" style="gap:10px"><span><b class="gk-stat" style="font-size:1.2rem">${P.length - unseated().length} of ${P.length}</b> seated</span><span class="gk-pill">${!PV && isOut() ? 'Published' : 'Draft'}</span><button type="button" class="bt-name" data-t="checks"><span class="gk-pill ${c.probs.length ? 'gk-full' : 'gk-ok'}">${c.probs.length ? c.probs.length + ' problem' + (c.probs.length > 1 ? 's' : '') : 'No problems'}</span></button>${NEW}<span class="gk-muted gk-small"><b>${shown().length} of ${LIMIT} tables</b> · <b>${firsts()}</b> got their 1st choice${PV ? '' : ` · On the board: ${S.method}${S.hand ? ` + ${S.hand} change${S.hand > 1 ? 's' : ''} by hand` : ''}`}</span></div>`;
  }
  function cardHtml(t, i, c) {
    const g = G[t.g], n = t.seats.length, bad = n > g.max || n < g.min, o = !PHONE || openT.has(i);
    const hard = c.probs.filter(p => p.i === i && p.hard);
    const flags = c.probs.filter(p => p.i === i && !p.p).map(p => `<div class="gk-small" style="color:var(--no)">● ${p.t.replace(/^Table \d+(, [^:]+)?: /, '')}</div>`).join('');
    const seats = t.seats.map(p => { const r = rankOf(p, g); const h = hard.find(x => x.hard[1] === p);
      const inner = `${p}${NEWC.has(p) ? ' <span class="gk-pill gk-ok">New</span>' : ''} ${r === 'any' ? `<span class="gk-pill">${anyWords(p)}</span>` : badge(r)}`, wide = `style="width:${PHONE ? '100%' : 'auto'};min-height:44px;justify-content:flex-start${r === 'h' ? ';cursor:default' : ''}"`;
      return `<div>${r === 'h' ? `<span class="gk-chip" ${wide}>${inner}</span>` : PHONE ? `<button type="button" class="gk-chip" data-person="${p}" ${wide}>${inner}</button>` : `<span class="gk-chip" data-drag="${p}" draggable="true" style="padding-right:0"><button type="button" class="bt-name" data-other="${p}" aria-label="Seat ${p} at…">${inner}</button><button type="button" class="bt-x" data-unseat="${p}" aria-label="Unseat ${p}">✕</button></span>`}${h ? `<div class="gk-pill gk-full" style="margin-top:2px">⚠ Kept apart from ${h.hard[0]} (hard rule)</div>` : ''}</div>`; }).join('');
    const head = `<span class="gk-muted gk-small" style="width:18px">${i + 1}</span><strong style="flex:1;min-width:0;${PHONE ? 'white-space:nowrap;overflow:hidden;text-overflow:ellipsis' : ''}">${g.name}</strong>${hard.length ? '<span title="A hard rule is broken">⚠</span>' : ''}${PHONE ? `<span class="gk-pill ${bad ? 'gk-full' : n === g.max ? 'gk-ok' : 'gk-warn'}">${n}/${g.max}</span>` : ''}`;
    return `<article class="gk-tablecard" data-card="${i}" style="${focus === i ? 'box-shadow:0 0 0 3px var(--accent-2)' : ''}">
      <div class="gk-line" style="flex-wrap:nowrap">${PHONE ? `<button type="button" data-toggle="${i}" class="gk-line" style="flex:1;min-width:0;flex-wrap:nowrap;background:none;border:0;padding:0;color:inherit;font:inherit;min-height:44px;text-align:left">${head}<span aria-hidden="true">${o ? '⌄' : '›'}</span></button>` : head}<button type="button" class="gk-btn gk-ghost" data-menu="${i}" aria-label="Table ${i + 1} actions">⋯</button>${i ? '' : NEW}</div>
      ${o ? `<div class="gk-muted gk-small">${PHONE ? `${g.points} points · ${g.min}–${g.max} players` : `${n}/${g.max} seated · min ${g.min} · ${g.points} points`}${GK.tutorialLink(g)}</div>${PHONE ? '' : `<div class="bt-cap" aria-hidden="true"><i class="${n > g.max ? 'over' : n < g.min ? 'low' : ''}" style="width:${Math.min(100, n * 100 / g.max)}%"></i></div>`}<div class="gk-stack" style="gap:4px">${seats}</div>${flags}` : ''}</article>`;
  }
  /* A table of a preview: nothing on it can be changed. */
  function previewCard(t, i) {
    const g = G[t.g], o = !PHONE || openT.has(i), head = `<span class="gk-muted gk-small" style="width:18px">${i + 1}</span><strong style="flex:1;min-width:0;${PHONE ? 'white-space:nowrap;overflow:hidden;text-overflow:ellipsis' : ''}">${g.name}</strong><span class="gk-muted gk-small">${t.seats.length} seated</span>`;
    return `<article class="gk-tablecard bt-dashed" aria-label="Preview table ${i + 1}: ${GK.esc(g.name)}">${PHONE ? `<button type="button" data-toggle="${i}" class="gk-line" style="flex-wrap:nowrap;background:none;border:0;padding:0;color:inherit;font:inherit;min-height:44px;text-align:left">${head}<span aria-hidden="true">${o ? '⌄' : '›'}</span></button>` : `<div class="gk-line" style="flex-wrap:nowrap">${head}</div>`}${o ? `<div class="gk-chips">${t.seats.map(p => `<span class="gk-chip" style="cursor:default">${p}${p === g.host ? ' ' + badge('h') : ''}</span>`).join('')}</div>` : ''}</article>`;
  }
  function trayHtml() {
    const u = unseated(), at = PV ? null : focus, ff = at != null && onlyFocus ? G[shown()[at].g] : null;
    const rows = u.filter(p => !ff || ['r1', 'r2', 'r3', 'any'].includes(rankOf(p, ff)) );
    const item = p => { const r = bestFor(p), b = r.a[0] || r.b[0]; const pk = G.filter(g => g.r1.includes(p))[0]; const nr = pk && !shown().some(t => t.g === pk.id) ? pk.name : null;
      if (at != null) return `<button type="button" class="gk-btn gk-wide" data-seat="${p}" data-to="${at}" style="justify-content:flex-start"><b>${p}</b>&nbsp;<span class="gk-small gk-muted">Seat at ${G[shown()[at].g].name}${notFor(p, G[shown()[at].g]) ? ' · marked "Not for me"' : ''}</span></button>`;
      return `<div class="gk-card" data-person-tray="${p}" draggable="${!PV}" style="padding:8px;background:var(--surface-2);color:var(--ink)"><b>${p}${NEWC.has(p) ? ' <span class="gk-pill gk-ok">New</span>' : ''}</b><span class="gk-small gk-muted">${nr ? '1st pick ' + nr + ' is not running. ' : ANY.has(p) ? anyWords(p).replace('a', 'A') + '. ' : pk || P2(p) ? '' : 'No picks. '}${b && ANY.has(p) && !fits(p, b.g) ? `No ${anyW(p).toLowerCase()} table has room. Closest: ` : 'Best: '}${b ? b.g.name + (b.pick >= 0 ? ` (${['1st', '2nd', '3rd'][b.pick]} pick, has room)` : (ANY.has(p) && anyW(p) !== 'Any' ? ` (${weightOf(b.g)}, has room)` : ' (has room)')) : 'no room anywhere'}</span><div class="gk-line">${b ? `<button type="button" class="gk-btn gk-primary" data-seat="${p}" data-to="${b.i}" style="flex:1" aria-label="Seat at ${b.g.name}: ${p}">Seat at ${b.g.name}</button>` : ''}<button type="button" class="gk-btn" data-other="${p}" aria-label="Other table… ${p}">Other table…</button></div></div>`; };
    return `<button type="button" data-tray class="gk-line" style="width:100%;background:none;border:0;color:inherit;font:inherit;min-height:48px;padding:0;flex-wrap:nowrap"><b style="flex:1;text-align:left">Not seated (${u.length}) ${NEW}</b>${PHONE ? `<span>${trayOpen ? 'Hide ⌄' : 'Show ⌃'}</span>` : PV ? '' : '<span class="gk-muted gk-small">Drag a name onto a table, or tap it and pick a table. Drop a seated name here to unseat.</span>'}</button>` +
      (trayOpen || !PHONE ? `${at != null ? `<label class="gk-check gk-small"><input type="checkbox" data-onlyfocus ${onlyFocus ? 'checked' : ''}> Only those who picked Table ${at + 1}, ${G[shown()[at].g].name}${ANY.size ? ', or are on any game (not those who marked it "Not for me")' : ''}. Tap a name to seat them there.</label>` : ''}<div class="${PHONE ? 'gk-stack' : 'gk-grid3'}" style="gap:6px">${rows.map(item).join('') || `<p class="gk-muted gk-small">${u.length ? 'Nobody not seated picked this game.' : 'Everyone is seated.'}</p>`}</div>` : '');
  }
  function draw() {
    const c = checks();
    const why = publishWhy();
    $('[data-bt=status]').innerHTML = statusHtml(c) + (told && isOut() ? publishedBanner() : '') + (PV ? previewBanner() : '');
    frame.querySelectorAll('[data-bt=publish]').forEach(b => { b.textContent = c.probs.length ? `Publish (${c.probs.length} problem${c.probs.length > 1 ? 's' : ''})` : 'Publish'; b.disabled = !!why; });
    frame.querySelectorAll('[data-bt=why]').forEach(w => { w.innerHTML = why; w.hidden = !why; });
    const tb = $('[data-bt=toolbar]');
    if (tb) {
      const seg = B.methods.map(([m]) => `<button type="button" class="gk-chip" aria-pressed="${m === (PV ? PV.m : S.method)}" data-method="${m}">${m}</button>`).join('');
      tb.innerHTML = `<button type="button" class="gk-btn" data-t="games" aria-expanded="${left}">☰ Games by points · ${shown().length} running</button><span class="gk-muted gk-small">How to build</span><span class="gk-chips">${seg}</span><button type="button" class="gk-btn" data-rebuild>↻ Rebuild</button><span style="flex:1"></span><button type="button" class="gk-btn gk-ghost" data-undo${hist.length ? '' : ' disabled title="Nothing to undo yet"'}>↶ Undo</button><button type="button" class="gk-btn gk-ghost" data-redo${fut.length ? '' : ' disabled title="Nothing to redo"'}>↷ Redo</button><button type="button" class="gk-btn gk-ghost" data-t="add"${S.tables.length >= LIMIT ? ` disabled title="Not available: tonight's limit is ${LIMIT} tables"` : ''}>＋ Add a table</button><button type="button" class="gk-btn gk-ghost" data-t="clear">Clear all tables</button><button type="button" class="gk-btn" data-t="checks" aria-expanded="${right === 'checks'}">⚠ Checks ${c.probs.length} · ${c.sugs.length}</button><button type="button" class="gk-btn gk-ghost" data-t="hist" aria-expanded="${right === 'hist'}">History</button><button type="button" class="gk-btn gk-ghost" data-t="pol">This night's policies</button><button type="button" class="gk-btn gk-ghost" data-t="paper">On paper</button>${NEW}<button type="button" class="gk-btn gk-ghost" data-t="help" aria-label="Keyboard help">?</button>`;
    }
    if (!PHONE) {
      $('[data-bt=games]').hidden = !left; $('[data-bt=side]').hidden = !right;
      if (left) gamesSheet(); if (right) (right === 'hist' ? histSheet : checksSheet)();
      $('[data-bt=tables]').style.gridTemplateColumns = `repeat(${3 - !!left - !!right},minmax(0,1fr))`;
    }
    $('[data-bt=tables]').innerHTML = PV ? PV.tables.map(previewCard).join('') : S.tables.map((t, i) => cardHtml(t, i, c)).join('') || '<p class="gk-muted">No tables yet. Tick games in "Games by points", choose a method in "How to build", or add a table.</p>';
    $('[data-bt=tray]').innerHTML = trayHtml();
    lock();
  }

  /* Behaviour */
  const T = { method: methodSheet, games: gamesSheet, add: addSheet, checks: checksSheet, hist: histSheet, pol: polSheet, paper: paperSheet, help: helpSheet,
    clear: () => confirmSheet('Clear all tables?', 'Everyone goes back to Not seated and every table is removed. You can undo this.', 'Clear all tables', 'data-doclear') };
  const confirmReplace = () => dialog('Replace the tables?', `<p class="gk-muted" style="margin:0">Replace the tables with ${PV.m}? Your ${count(S.hand, 'change')} by hand will be lost; History keeps them.</p>`, '<button type="button" class="gk-btn" data-x>Keep my tables</button><button type="button" class="gk-btn gk-primary" data-doreplace style="flex:1">Replace</button>');
  /* The first publish tells everyone; a later one tells those whose table or game changed, or who lost their seat. Priya K. has no notifications on. */
  function publish() {
    const at = tables => { const m = {}; (tables || []).forEach((t, i) => t.seats.forEach(p => m[p] = i + '/' + t.g)); return m; };
    const was = at(pub), now = at(S.tables), all = P.filter(p => pub === null || was[p] !== now[p]), cannot = p => p === 'Priya K.' && !now[p];
    told = { names: all.filter(p => !cannot(p)), missed: all.filter(cannot), breaks: checks().probs.filter(x => x.hard).map(x => `${x.hard[1]} at ${G[S.tables[x.i].g].name}: Keep-apart pairs`) };
    pub = clone(S.tables); S.hand = 0; PV = null;
  }
  frame.addEventListener('click', e => {
    const t = e.target, q = s => t.closest(s);
    let b;
    if (q('[data-x]')) { close(); return; }
    if (t.classList.contains('gk-scrim')) { close(); return; }
    if ((b = q('[data-bt=tools]'))) { toolsSheet(); return; }
    if ((b = q('[data-bt=night]'))) { nightSheet(); return; }
    if ((b = q('[data-bt=publish]'))) { publishSheet(); return; }
    if ((b = q('[data-t]'))) { const k = b.dataset.t;
      if (!PHONE && k === 'games') { left = !left; draw(); return; }
      if (!PHONE && (k === 'checks' || k === 'hist')) { right = right === k ? null : k; draw(); return; }
      T[k](); return; }
    if ((b = q('[data-closepanel]'))) { if (b.dataset.closepanel === 'games') left = false; else right = null; draw(); return; }
    if ((b = q('[data-game]'))) { openGame = openGame === +b.dataset.game ? null : +b.dataset.game; gamesSheet(); return; }
    if ((b = q('[data-method]'))) { const m = b.dataset.method; tryMethod(m, m === 'By hand' ? clone(S.tables) : official()); return; }
    if (q('[data-usepreview]')) { if (S.hand) confirmReplace(); else usePreview(); return; }
    if (q('[data-doreplace]')) { usePreview(); return; }
    if (q('[data-droppreview]')) { endPreview(); draw(); return; }
    if (q('[data-rebuild],[data-these]')) { if (S.method === 'By hand') { close(); toast('By hand places nobody: choose Points (Borda) to fill the tables.'); return; } tryMethod(S.method, q('[data-these]') ? withThese() : official()); return; }
    if ((b = q('[data-firsts]'))) { const i = +b.dataset.firsts, g = G[S.tables[i].g], wait = g.r1.filter(p => unseated().includes(p)).slice(0, g.max - S.tables[i].seats.length); close(); change(() => S.tables[i].seats.push(...wait)); toast(`1st choices seated at ${g.name}.`); return; }
    if (q('[data-undo]')) { if (hist.length) { fut.push(clone(S)); S = hist.pop(); PV = null; } tst.hidden = true; tst.style.display = 'none'; close(); draw(); return; }
    if (q('[data-redo]')) { if (fut.length) { hist.push(clone(S)); S = fut.pop(); PV = null; } close(); draw(); return; }
    if ((b = q('[data-seat]'))) { close(); const to = +b.dataset.to; openT.add(to); seatAt(b.dataset.seat, to); return; }
    if ((b = q('[data-unseat]'))) { close(); unseat(b.dataset.unseat); return; }
    if ((b = q('[data-other]'))) { seatList(b.dataset.other); return; }
    if ((b = q('[data-open]'))) { close(); openT.add(+b.dataset.open); focus = +b.dataset.open; draw(); return; }
    if ((b = q('[data-voters]'))) { votersSheet(+b.dataset.voters); return; }
    if ((b = q('[data-menu]'))) { tableSheet(+b.dataset.menu); return; }
    if ((b = q('[data-focus]'))) { const i = +b.dataset.focus; focus = focus === i ? null : i; onlyFocus = focus != null; trayOpen = true; close(); draw(); return; }
    if ((b = q('[data-swap]'))) { swapSheet(+b.dataset.swap); return; }
    if ((b = q('[data-doswap]'))) { const i = +b.dataset.doswap, old = G[S.tables[i].g].name, g = G[+b.dataset.g]; /* the new host takes the first seat; the old host stays as a player */
      change(() => { const stay = S.tables[i].seats.filter(p => p !== g.host).slice(0, g.max - 1); S.tables.forEach(x => x.seats = x.seats.filter(p => p !== g.host)); S.tables[i] = { g: g.id, seats: [g.host, ...stay] }; }); close(); toast(`Table ${i + 1}: ${old} swapped for ${G[S.tables[i].g].name}.`); return; }
    if ((b = q('[data-remove]'))) { const i = +b.dataset.remove, n = S.tables[i].seats.length; confirmSheet(`Remove ${G[S.tables[i].g].name}?`, `Its ${n} ${n === 1 ? 'person goes' : 'people go'} back to Not seated. You can undo this.`, 'Remove table', `data-doremove="${i}"`); return; }
    if ((b = q('[data-doremove]'))) { change(() => S.tables.splice(+b.dataset.doremove, 1)); focus = null; close(); return; }
    if ((b = q('[data-add]'))) { const g = +b.dataset.add; change(() => { S.tables.forEach(x => x.seats = x.seats.filter(p => p !== G[g].host)); S.tables.push({ g, seats: [G[g].host] }); }); close(); return; }
    if (q('[data-doclear]')) { change(() => S.tables = []); close(); return; }
    if ((b = q('[data-restore]'))) { const h = builds[+b.dataset.restore]; save(); S.tables = clone(h.tables()); S.method = h.method; S.hand = 0; PV = null; close(); draw(); toast(`Restored the ${h.method} build from ${h.at}.`); return; }
    if (q('[data-dopub]')) { publish(); close(); draw(); return; }
    if ((b = q('[data-person]'))) { const p = b.dataset.person; dialog(p, opt('Move to…', '', `data-other="${p}"`) + opt('Not seated', 'Back to the tray', `data-unseat="${p}"`)); return; }
    if ((b = q('[data-toggle]'))) { const i = +b.dataset.toggle; openT.has(i) ? openT.delete(i) : openT.add(i); draw(); return; }
    if (q('[data-tray]')) { trayOpen = !trayOpen; draw(); return; }
  });
  frame.addEventListener('change', e => {
    const t = e.target;
    if (t.matches('[data-onlyfocus]')) { onlyFocus = t.checked; draw(); }
    if (t.matches('[data-onlyrunning]')) { onlyRunning = t.checked; gamesSheet(); }
    if (t.matches('[data-run]')) { const g = +t.dataset.run;
      if (t.checked) change(() => { S.tables.forEach(x => x.seats = x.seats.filter(p => p !== G[g].host)); S.tables.push({ g, seats: [G[g].host] }); });
      else { const i = S.tables.findIndex(x => x.g === g); change(() => S.tables.splice(i, 1)); }
      gamesSheet(); }
  });
  let drag = null;
  frame.addEventListener('dragstart', e => { const c = e.target.closest('[data-drag],[data-person-tray]'); if (!c) return; drag = c.dataset.drag || c.dataset.personTray; e.dataTransfer.setData('text/plain', drag); });
  frame.addEventListener('dragover', e => { if (drag && e.target.closest('[data-card],[data-bt=tray]')) e.preventDefault(); });
  frame.addEventListener('drop', e => { const c = e.target.closest('[data-card],[data-bt=tray]'); if (!c || !drag) return; e.preventDefault(); if (c.dataset.card != null) seatAt(drag, +c.dataset.card); else unseat(drag); drag = null; });
  frame.addEventListener('keydown', e => { if (e.key === 'Escape') { close(); focus = null; draw(); }
    const n = e.key.toLowerCase() === 'm' && !e.ctrlKey && e.target.closest('[data-other]'); if (n) seatList(n.dataset.other); });
  openT.add(2); draw();
};
