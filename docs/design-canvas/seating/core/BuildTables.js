/* Build tables: the one working board, drawn on desktop and phone, side by side on BuildTables.dc.html.
   what: the what-if with people on any game (GK.D.build.anyGame). The same build, figures, checks, wording and actions in both; only the layout differs. Data: GK.D.build. */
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
  const byName = n => G.find(g => g.name === n);
  const NEWC = new Set(B.newcomers);
  const people = new Set(); G.forEach(g => [g.r1, g.r2, g.r3, g.ok].forEach(l => l.forEach(p => people.add(p)))); G.forEach(g => { if (g.runs) people.add(g.host); }); ANY.forEach(p => people.add(p));
  const P = [...people].sort();
  const start = () => Object.keys(B.seating).map(n => ({ g: byName(n).id, seats: B.seating[n].slice() }));
  /* The what-if's own build: the same tables, with the people on any game seated last, where there is room. */
  const auto = () => { const t = start(); Object.keys(what.auto).forEach(p => t.find(x => x.g === byName(what.auto[p]).id).seats.push(p)); return t; };
  let S = { tables: what ? auto() : start(), method: B.method, published: false, hand: 0 };
  let hist = [], fut = [], focus = null, onlyFocus = false, openT = new Set(), trayOpen = true;
  const clone = o => JSON.parse(JSON.stringify(o));
  const $ = s => frame.querySelector(s);
  if (what) { hist.push(clone(S)); S.tables.forEach(t => t.seats = t.seats.filter(p => !what.movedBack.includes(p))); S.hand = what.movedBack.length; }
  const LBL = { h: 'Host', r1: '1st', r2: '2nd', r3: '3rd', ok: 'OK', any: 'any game', nf: 'Not for me', no: 'didn\'t pick' };
  const rankOf = (p, g) => p === g.host ? 'h' : g.r1.includes(p) ? 'r1' : g.r2.includes(p) ? 'r2' : g.r3.includes(p) ? 'r3' : g.ok.includes(p) ? 'ok' : ANY.has(p) ? (notFor(p, g) ? 'nf' : 'any') : 'no';
  const seatedSet = () => { const s = new Set(); S.tables.forEach(t => t.seats.forEach(p => s.add(p))); return s; };
  const unseated = () => { const s = seatedSet(); return P.filter(p => !s.has(p)); };
  /* A host seated at their own 1st choice counts as getting their 1st choice. */
  const firsts = () => { let n = 0; S.tables.forEach(t => t.seats.forEach(p => { if (G[t.g].r1.includes(p)) n++; })); return n; };
  const who = g => g.r1.length + g.r2.length + g.r3.length; /* who (n): 1st, 2nd and 3rd only */
  function borda() {
    if (what) return auto();
    const run = G.filter(g => g.runs).sort((a, b) => b.points - a.points).slice(0, LIMIT);
    const t = run.map(g => ({ g: g.id, seats: [g.host] })); const placed = new Set(t.map(x => x.seats[0]));
    for (const k of ['r1', 'r2', 'r3', 'ok']) for (const x of t) { const g = G[x.g]; for (const p of g[k]) { if (placed.has(p) || x.seats.length >= g.max) continue; x.seats.push(p); placed.add(p); } }
    return t;
  }
  function checks() {
    const probs = [], sugs = [];
    unseated().forEach(p => probs.push({ t: `${p} is not seated`, fix: 'Choose a table', p, act: 'seat' }));
    S.tables.forEach((t, i) => { const g = G[t.g], n = t.seats.length;
      if (n > g.max) probs.push({ t: `Table ${i + 1}, ${g.name}: ${n} seated, more than its ${g.max}`, fix: 'Move someone', i });
      if (n < g.min) probs.push({ t: `Table ${i + 1}, ${g.name}: ${n} seated, below its minimum of ${g.min}`, fix: 'Seat someone', i });
      B.keepApart.forEach(([a, b]) => { if (t.seats.includes(a) && t.seats.includes(b)) probs.push({ t: `Table ${i + 1}: ${a} and ${b} are kept apart`, fix: 'Move ' + b, p: b, act: 'move', i, hard: [a, b] }); });
      if (n === 1) sugs.push({ t: `Table ${i + 1}, ${g.name}: only the host is seated`, i });
    });
    return { probs, sugs };
  }
  const save = () => { hist.push(clone(S)); fut = []; };
  const change = fn => { save(); fn(); S.hand++; S.published = false; draw(); };
  function bestFor(p) {
    const rows = S.tables.map((t, i) => { const g = G[t.g]; const k = ['r1', 'r2', 'r3'].indexOf(rankOf(p, g)); return { i, g, room: t.seats.length < g.max, pick: k }; });
    return { a: rows.filter(r => r.room && r.pick >= 0).sort((x, y) => x.pick - y.pick), b: rows.filter(r => r.room && r.pick < 0 && !notFor(p, r.g)).sort((x, y) => ANY.has(p) ? nearer(p, x.g, y.g) : 0), n: rows.filter(r => notFor(p, r.g)), c: rows.filter(r => !r.room && !notFor(p, r.g)) };
  }
  function seatAt(p, i) { change(() => { S.tables.forEach(t => t.seats = t.seats.filter(x => x !== p)); S.tables[i].seats.push(p); }); toast(`${p} seated at ${G[S.tables[i].g].name}.`); }
  function unseat(p) { change(() => S.tables.forEach(t => t.seats = t.seats.filter(x => x !== p))); toast(`${p} is not seated.`); }

  /* One dialog per frame: a sheet on a phone, a dialog on desktop (shell styles). */
  const ov = document.createElement('div'); ov.className = 'gk-ov'; ov.hidden = true; frame.appendChild(ov);
  function dialog(title, body, foot) {
    ov.innerHTML = `<div class="gk-scrim"><div class="gk-sheet" role="dialog" aria-label="${GK.esc(title)}"><div class="gk-sheet-head"><strong>${title}</strong><button type="button" class="gk-btn" data-x>Close</button></div>${body}${foot ? `<div class="gk-sheet-foot">${foot}</div>` : ''}</div></div>`;
    ov.hidden = false;
  }
  const close = () => { ov.hidden = true; };
  const tst = document.createElement('div'); tst.className = 'gk-card'; tst.setAttribute('role', 'status');
  tst.style.cssText = 'position:absolute;left:12px;right:12px;bottom:' + (PHONE ? '120px' : '24px') + ';z-index:5;flex-direction:row;align-items:center;background:var(--bar);color:var(--bar-ink)';
  tst.hidden = true; tst.style.display = 'none'; frame.appendChild(tst);
  function toast(m) { tst.innerHTML = `<span style="flex:1">${m}</span><button type="button" class="gk-btn gk-primary" data-undo>Undo</button>`; tst.hidden = false; tst.style.display = 'flex'; clearTimeout(tst._t); tst._t = setTimeout(() => { tst.hidden = true; tst.style.display = 'none'; }, 4000); }
  const opt = (t, s, attr, why) => `<button type="button" class="gk-cl-sum" ${attr || ''}${why ? ' disabled' : ''} style="border-top:1px solid var(--line)"><span class="gk-t"><b>${t}</b>${s ? `<small>${s}</small>` : ''}${why ? `<small style="color:var(--no)">${why}</small>` : ''}</span><span class="gk-ch" aria-hidden="true">›</span></button>`;
  const sec = t => `<p class="gk-eyebrow" style="color:var(--ink-muted);margin-top:8px">${t}</p>`;
  const badge = r => `<span class="gk-pill${r === 'h' ? ' gk-c1' : r === 'r1' ? ' gk-c2' : ''}">${LBL[r]}</span>`;

  /* Sheets shared by both layouts */
  function seatList(p) {
    const r = bestFor(p);
    const row = (x, note) => opt(`${x.i + 1}. ${x.g.name}`, `${note} · ${S.tables[x.i].seats.length}/${x.g.max}`, `data-seat="${p}" data-to="${x.i}"`);
    dialog('Seat ' + p + ' at…', (r.a.length ? sec('Their picks, with room') + r.a.map(x => row(x, ['1st', '2nd', '3rd'][x.pick] + ' pick')).join('') : '') +
      (r.b.length ? sec(ANY.has(p) ? anyWords(p).replace('a', 'A') + ': tables with room' + (anyW(p) === 'Any' ? '' : ', closest first') : 'Other tables with room') + r.b.map(x => row(x, ANY.has(p) ? 'Has room · ' + weightOf(x.g) : 'Didn\'t pick this')).join('') : '') +
      (r.c.length ? sec('Over the limit') + r.c.map(x => row(x, 'Full: seating here goes over ' + x.g.max)).join('') : '') +
      (r.n.length ? sec('Marked "Not for me"') + r.n.map(x => row(x, x.room ? 'Has room' : 'Full: seating here goes over ' + x.g.max)).join('') : '') +
      (seatedSet().has(p) ? opt('Not seated', 'Back to the tray', `data-unseat="${p}"`) : ''), '<button type="button" class="gk-btn" data-x>Cancel</button>');
  }
  function methodSheet() {
    dialog('How to build the tables', '<p class="gk-muted gk-small">Choose a method to see its tables as a preview. Your tables stay until you choose "Use these".</p>' +
      B.methods.map(([m, d]) => opt((m === S.method ? '● ' : '○ ') + m, d, `data-method="${m}"`)).join(''));
  }
  function previewSheet(m) {
    const u = m === 'By hand';
    dialog('Tables by ' + m, `<p class="gk-muted gk-small">Preview: ${u ? 'every table keeps only its host; everyone else is not seated.' : `13 tables, ${what ? 42 : 40} of ${P.length} seated, ${what ? '1 problem' : '3 problems'}.`} Now: ${P.length - unseated().length} of ${P.length} seated, ${checks().probs.length} problem${checks().probs.length === 1 ? '' : 's'}.</p>`,
      `<button type="button" class="gk-btn" data-x>Keep my tables</button><button type="button" class="gk-btn gk-primary" data-use="${m}" style="flex:1">Use these</button>`);
  }
  function gamesSheet() {
    const running = new Set(S.tables.map(t => t.g));
    dialog('Games by points', sec('Games to run and points') + `<div class="gk-line" style="align-items:flex-end">${[['Games that run', S.tables.length], ['1st', PTS.p1], ['2nd', PTS.p2], ['3rd', PTS.p3], ['OK', PTS.ok]].map(([l, v]) => `<label class="gk-field" style="width:${l.length > 4 ? 110 : 64}px">${l}<input class="gk-input" type="number" value="${v}" inputmode="decimal"></label>`).join('')}</div><div class="gk-line"><button type="button" class="gk-btn">Save</button><button type="button" class="gk-link">Use the club's points</button></div>` +
      sec('Games, best points first') + `<p class="gk-muted gk-small" style="margin:0">${D.club.pointsLine}. Tick a game to run it; untick to drop its table. ${PHONE ? 'Tap a game to see who picked it.' : 'Click a row to see who picked it.'} ${running.size} of ${LIMIT} tables.</p>` +
      [...G].sort((a, b) => b.points - a.points).map(g => { const on = running.has(g.id), dis = !on && running.size >= LIMIT;
        return `<div class="gk-line" style="flex-wrap:nowrap;border-top:1px solid var(--line)"><input type="checkbox" data-run="${g.id}" ${on ? 'checked' : ''}${dis ? ' disabled' : ''} aria-label="Run ${GK.esc(g.name)}" style="width:22px;height:22px;accent-color:var(--accent)"><button type="button" class="gk-cl-sum" data-voters="${g.id}"><span class="gk-t"><b>${g.name}</b><small>${g.host} · ${g.min}–${g.max} players · ${g.points} points · who (${who(g)})${on ? ' · running' : ''}${dis ? ' · Not available: tonight\'s limit is ' + LIMIT + ' tables' : ''}</small></span><span class="gk-ch">›</span></button></div>`; }).join(''),
      `<button type="button" class="gk-btn gk-primary gk-wide" data-rebuild>Rebuild with these games</button>`);
  }
  function votersSheet(id, seatHere) {
    const g = G[id], rowsAny = [...ANY].filter(p => !notFor(p, g)).length, ti = S.tables.findIndex(t => t.g === id);
    const rows = ['r1', 'r2', 'r3', 'ok', 'any'].map(k => (k === 'any' ? [...ANY].filter(p => !notFor(p, g)) : g[k]).map(p => { const at = S.tables.findIndex(t => t.seats.includes(p));
      return `<div class="gk-line" style="border-top:1px solid var(--line);min-height:52px;flex-wrap:nowrap"><span style="flex:1">${p} ${k === 'any' ? `<span class="gk-pill">${anyWords(p)}</span>` : badge(k)}${NEWC.has(p) ? ' <span class="gk-pill gk-ok">New</span>' : ''}<br><small class="gk-muted">${at === ti && ti >= 0 ? 'here' : at < 0 ? 'not seated' : 'at ' + (at + 1) + '. ' + G[S.tables[at].g].name}</small></span>${ti >= 0 && at !== ti ? `<button type="button" class="gk-btn" data-seat="${p}" data-to="${ti}">Seat here</button>` : ''}</div>`; }).join('')).join('');
    dialog(`Who wants ${g.name}`, `<p class="gk-muted gk-small" style="margin:0">who (${who(g)}) picked it 1st, 2nd or 3rd; ${g.ok.length} marked it OK.${rowsAny ? ` ${rowsAny} ${rowsAny > 1 ? 'people are' : 'person is'} on any game: they can fill a seat here, and add no points.` : ''}</p>` + (rows || '<p class="gk-muted">Nobody picked it.</p>'));
  }
  function checksSheet() {
    const c = checks();
    dialog('Checks', '<p class="gk-muted gk-small" style="margin:0">Problems are counted when you publish. Suggestions are hints. Nothing blocks publishing.</p>' + sec(`Problems (${c.probs.length})`) +
      (c.probs.map(x => opt('● ' + x.t, 'Fix: ' + x.fix, x.p ? `data-other="${x.p}"` : `data-open="${x.i}"`)).join('') || '<p class="gk-muted">None.</p>') + sec(`Suggestions (${c.sugs.length})`) +
      (c.sugs.map(s => opt('ⓘ ' + s.t, '', `data-open="${s.i}"`)).join('') || '<p class="gk-muted">None.</p>'));
  }
  const histSheet = () => dialog('History', '<p class="gk-muted gk-small" style="margin:0">Each build, newest first. Restore puts it back; Undo brings back what you had.</p>' +
    B.history.map(([t, d]) => [t, what ? d.replace('40 seated', '42 seated') : d]).map(([t, d]) => `<div class="gk-line" style="border-top:1px solid var(--line);min-height:52px;flex-wrap:nowrap"><span style="flex:1"><b>${t}</b><br><small class="gk-muted">${d}</small></span><button type="button" class="gk-btn" data-restore="${GK.esc(d)}">Restore</button></div>`).join(''));
  const polSheet = () => dialog('This night\'s policies', `<p class="gk-muted gk-small" style="margin:0">${B.policies.note.replace('Policies', GK.a('Policies'))}</p>` + B.policies.list.map(x => `<div style="border-top:1px solid var(--line);min-height:48px;display:flex;align-items:center">${x}</div>`).join(''));
  const paperSheet = () => dialog('On paper', opt('Download the tables (CSV)', '') + opt('Download the sign-ups (CSV)', '') + opt('Print the tables', 'One table a block, names large'));
  function tableSheet(i) {
    const g = G[S.tables[i].g];
    dialog(`Table ${i + 1}, ${g.name}`, opt(focus === i ? 'Stop focusing' : 'Focus', 'Seat people here by tapping their names in Not seated', `data-focus="${i}"`) +
      opt(`Who wants this (${who(g)})`, 'The people who picked it, to seat from there', `data-voters="${g.id}"`) + opt('Swap game…', 'The players stay; the game changes', `data-swap="${i}"`) +
      opt(g.tutorial ? 'Change the tutorial link…' : 'Add a tutorial link…', '') + opt('Remove table', 'Its players go back to Not seated', `data-remove="${i}"`));
  }
  function swapSheet(i) {
    const on = new Set(S.tables.map(t => t.g));
    dialog(`Swap ${G[S.tables[i].g].name} for…`, '<p class="gk-muted gk-small" style="margin:0">The players stay at the table; the game changes.</p>' +
      [...G].sort((a, b) => b.points - a.points).filter(g => !on.has(g.id)).map(g => opt(g.name, `${g.points} points · not running`, `data-doswap="${i}" data-g="${g.id}"`)).join(''));
  }
  const addSheet = () => { const on = new Set(S.tables.map(t => t.g)); dialog('Add a table for…', [...G].sort((a, b) => b.points - a.points).filter(g => !on.has(g.id)).map(g => opt(g.name, `${g.host} · ${g.points} points`, `data-add="${g.id}"`)).join('')); };
  const confirmSheet = (title, text, label, attr) => dialog(title, `<p class="gk-muted" style="margin:0">${text}</p>`, `<button type="button" class="gk-btn" data-x>Cancel</button><button type="button" class="gk-btn gk-primary" ${attr} style="flex:1">${label}</button>`);
  function publishSheet() {
    const c = checks();
    dialog('Publish tonight\'s tables?', `<p style="margin:0">${S.tables.length} tables · ${P.length - unseated().length} of ${P.length} seated · ${firsts()} got their 1st choice.</p>${unseated().length ? `<p style="margin:0"><strong>${unseated().length} ${unseated().length > 1 ? 'people have' : 'person has'} no seat yet: ${unseated().join(', ').replace(/, ([^,]*)$/, ' and $1')}.</strong> They are told an organiser is sorting it out.</p>` : ''}${c.probs.length ? `<p style="margin:0;color:var(--no)">${c.probs.length} problem${c.probs.length > 1 ? 's' : ''}:</p>` + c.probs.map(p => `<p class="gk-small" style="margin:0">• ${p.t}</p>`).join('') : '<p class="gk-muted">No problems.</p>'}<p class="gk-muted gk-small" style="margin:0">Everyone sees their table on the Night page and the club link. You can still change tables and publish again.</p>`,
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
  const helpSheet = () => dialog('Keyboard', '<p>Ctrl+Z undo · Ctrl+Shift+Z redo</p><p>1–9 focus a table · Esc clears focus</p><p>Drag a name onto a table or onto Not seated.</p>');

  /* Drawing */
  function statusHtml(c) {
    return `<div class="gk-line" style="gap:10px"><span><b class="gk-stat" style="font-size:1.2rem">${P.length - unseated().length} of ${P.length}</b> seated</span><span class="gk-pill">${S.published ? 'Published' : 'Draft'}</span><button type="button" class="gk-pill ${c.probs.length ? 'gk-full' : 'gk-ok'}" data-t="checks" style="border:0;min-height:36px;cursor:pointer">${c.probs.length ? c.probs.length + ' problem' + (c.probs.length > 1 ? 's' : '') : 'No problems'}</button><span class="gk-muted gk-small"><b>${S.tables.length} of ${LIMIT} tables</b> · <b>${firsts()}</b> got their 1st choice · On the board: ${S.method}${S.hand ? ` + ${S.hand} change${S.hand > 1 ? 's' : ''} by hand` : ''}</span></div>`;
  }
  function cardHtml(t, i, c) {
    const g = G[t.g], n = t.seats.length, bad = n > g.max || n < g.min, o = !PHONE || openT.has(i);
    const hard = c.probs.filter(p => p.i === i && p.hard);
    const flags = c.probs.filter(p => p.i === i && !p.p).map(p => `<div class="gk-small" style="color:var(--no)">● ${p.t.replace(/^Table \d+(, [^:]+)?: /, '')}</div>`).join('');
    const seats = t.seats.map(p => { const r = rankOf(p, g); const h = hard.find(x => x.hard[1] === p);
      return `<div><button type="button" class="gk-chip" data-person="${p}" draggable="true" title="${p}: ${({ r1: '1st', r2: '2nd', r3: '3rd', ok: 'OK', h: 'host', any: 'on any game, no pick', nf: 'marked Not for me' })[r] || 'not picked'} for ${g.name}${NEWC.has(p) ? ' · new to the club' : ''}" style="width:${PHONE ? '100%' : 'auto'};justify-content:flex-start">${p}${NEWC.has(p) ? ' <span class="gk-pill gk-ok">New</span>' : ''} ${r === 'any' ? `<span class="gk-pill">${anyWords(p)}</span>` : badge(r)}</button>${h ? `<div class="gk-pill gk-full" style="margin-top:2px">⚠ Kept apart from ${h.hard[0]} (hard rule)</div>` : ''}</div>`; }).join('');
    const head = `<span class="gk-muted gk-small" style="width:18px">${i + 1}</span><strong style="flex:1;min-width:0;${PHONE ? 'white-space:nowrap;overflow:hidden;text-overflow:ellipsis' : ''}">${g.name}</strong>${hard.length ? '<span title="A hard rule is broken">⚠</span>' : ''}<span class="gk-pill ${bad ? 'gk-full' : n === g.max ? 'gk-ok' : 'gk-warn'}">${n}/${g.max}</span>`;
    return `<article class="gk-tablecard" data-card="${i}" style="${focus === i ? 'box-shadow:0 0 0 3px var(--accent-2)' : ''}">
      <div class="gk-line" style="flex-wrap:nowrap">${PHONE ? `<button type="button" data-toggle="${i}" class="gk-line" style="flex:1;min-width:0;flex-wrap:nowrap;background:none;border:0;padding:0;color:inherit;font:inherit;min-height:44px;text-align:left">${head}<span aria-hidden="true">${o ? '⌄' : '›'}</span></button>` : head}<button type="button" class="gk-btn gk-ghost" data-menu="${i}" aria-label="Table ${i + 1} actions">⋯</button></div>
      ${o ? `<div class="gk-muted gk-small">${g.points} points · ${g.min}–${g.max} players${GK.tutorialLink(g)}</div><div class="gk-stack" style="gap:4px">${seats}</div>${flags}` : ''}</article>`;
  }
  function trayHtml() {
    const u = unseated(), ff = focus != null && onlyFocus ? G[S.tables[focus].g] : null;
    const shown = u.filter(p => !ff || ['r1', 'r2', 'r3', 'any'].includes(rankOf(p, ff)) );
    const item = p => { const r = bestFor(p), b = r.a[0] || r.b[0]; const pk = G.filter(g => g.r1.includes(p))[0]; const nr = pk && !S.tables.some(t => t.g === pk.id) ? pk.name : null;
      if (focus != null) return `<button type="button" class="gk-btn gk-wide" data-seat="${p}" data-to="${focus}" style="justify-content:flex-start"><b>${p}</b>&nbsp;<span class="gk-small gk-muted">Seat at ${G[S.tables[focus].g].name}${notFor(p, G[S.tables[focus].g]) ? ' · marked "Not for me"' : ''}</span></button>`;
      return `<div class="gk-card" data-person-tray="${p}" draggable="true" title="${G.filter(g => ['r1', 'r2', 'r3'].includes(rankOf(p, g))).map(g => ({ r1: '1st', r2: '2nd', r3: '3rd' })[rankOf(p, g)] + ' ' + g.name).join(' · ') || (ANY.has(p) ? D.anyGameOf(anyW(p)) : 'No picks')}" style="padding:8px;background:var(--surface-2);color:var(--ink)"><b>${p}${NEWC.has(p) ? ' <span class="gk-pill gk-ok">New</span>' : ''}</b><span class="gk-small gk-muted">${nr ? '1st pick ' + nr + ' is not running. ' : ANY.has(p) ? anyWords(p).replace('a', 'A') + '. ' : pk || P2(p) ? '' : 'No picks. '}${b && ANY.has(p) && !fits(p, b.g) ? `No ${anyW(p).toLowerCase()} table has room. Closest: ` : 'Best: '}${b ? b.g.name + (b.pick >= 0 ? ` (${['1st', '2nd', '3rd'][b.pick]} pick, has room)` : (ANY.has(p) && anyW(p) !== 'Any' ? ` (${weightOf(b.g)}, has room)` : ' (has room)')) : 'no room anywhere'}</span><div class="gk-line">${b ? `<button type="button" class="gk-btn gk-primary" data-seat="${p}" data-to="${b.i}" style="flex:1">Seat at ${b.g.name}</button>` : ''}<button type="button" class="gk-btn" data-other="${p}">Other table…</button></div></div>`; };
    return `<button type="button" data-tray class="gk-line" style="width:100%;background:none;border:0;color:inherit;font:inherit;min-height:48px;padding:0;flex-wrap:nowrap"><b style="flex:1;text-align:left">Not seated (${u.length})</b>${PHONE ? `<span>${trayOpen ? 'Hide ⌄' : 'Show ⌃'}</span>` : '<span class="gk-muted gk-small">Drag a name onto a table, or tap it and pick a table. Drop a seated name here to unseat.</span>'}</button>` +
      (trayOpen || !PHONE ? `${focus != null ? `<label class="gk-check gk-small"><input type="checkbox" data-onlyfocus ${onlyFocus ? 'checked' : ''}> Only those who picked Table ${focus + 1}, ${G[S.tables[focus].g].name}${ANY.size ? ', or are on any game (not those who marked it "Not for me")' : ''}. Tap a name to seat them there.</label>` : ''}<div class="${PHONE ? 'gk-stack' : 'gk-grid3'}" style="gap:6px">${shown.map(item).join('') || `<p class="gk-muted gk-small">${u.length ? 'Nobody not seated picked this game.' : 'Everyone is seated.'}</p>`}</div>` : '');
  }
  function draw() {
    const c = checks();
    $('[data-bt=status]').innerHTML = statusHtml(c);
    frame.querySelectorAll('[data-bt=publish]').forEach(b => b.textContent = c.probs.length ? `Publish (${c.probs.length} problem${c.probs.length > 1 ? 's' : ''})` : 'Publish');
    const tb = $('[data-bt=toolbar]');
    if (tb) {
      const seg = B.methods.map(([m]) => `<button type="button" class="gk-chip" aria-pressed="${m === S.method}" data-method="${m}">${m}</button>`).join('');
      tb.innerHTML = `<button type="button" class="gk-btn" data-t="games">☰ Games by points · ${S.tables.length} running</button><span class="gk-muted gk-small">How to build</span><span class="gk-chips">${seg}</span><button type="button" class="gk-btn" data-rebuild>↻ Rebuild</button><span style="flex:1"></span><button type="button" class="gk-btn gk-ghost" data-undo${hist.length ? '' : ' disabled title="Nothing to undo yet"'}>↶ Undo</button><button type="button" class="gk-btn gk-ghost" data-redo${fut.length ? '' : ' disabled title="Nothing to redo"'}>↷ Redo</button><button type="button" class="gk-btn gk-ghost" data-t="add"${S.tables.length >= LIMIT ? ` disabled title="Not available: tonight's limit is ${LIMIT} tables"` : ''}>＋ Add a table</button><button type="button" class="gk-btn gk-ghost" data-t="clear">Clear all tables</button><button type="button" class="gk-btn" data-t="checks">⚠ Checks ${c.probs.length} · ${c.sugs.length}</button><button type="button" class="gk-btn gk-ghost" data-t="hist">History</button><button type="button" class="gk-btn gk-ghost" data-t="pol">This night's policies</button><button type="button" class="gk-btn gk-ghost" data-t="paper">On paper</button><button type="button" class="gk-btn gk-ghost" data-t="help" aria-label="Keyboard help">?</button>`;
    }
    $('[data-bt=tables]').innerHTML = S.tables.map((t, i) => cardHtml(t, i, c)).join('') || '<p class="gk-muted">No tables yet. Tick games in "Games by points", run an auto build, or add a table.</p>';
    $('[data-bt=tray]').innerHTML = trayHtml();
  }

  /* Behaviour */
  const T = { method: methodSheet, games: gamesSheet, add: addSheet, checks: checksSheet, hist: histSheet, pol: polSheet, paper: paperSheet, help: helpSheet,
    clear: () => confirmSheet('Clear all tables?', 'Everyone goes back to Not seated and every table is removed. You can undo this.', 'Clear all tables', 'data-doclear') };
  frame.addEventListener('click', e => {
    const t = e.target, q = s => t.closest(s);
    let b;
    if (q('[data-x]')) { close(); return; }
    if (t.classList.contains('gk-scrim')) { close(); return; }
    if ((b = q('[data-bt=tools]'))) { toolsSheet(); return; }
    if ((b = q('[data-bt=night]'))) { nightSheet(); return; }
    if ((b = q('[data-bt=publish]'))) { publishSheet(); return; }
    if ((b = q('[data-t]'))) { T[b.dataset.t](); return; }
    if ((b = q('[data-method]'))) { previewSheet(b.dataset.method); return; }
    if ((b = q('[data-use]'))) { const m = b.dataset.use; save(); S.method = m; S.tables = m === 'By hand' ? S.tables.map(x => ({ g: x.g, seats: [G[x.g].host] })) : borda(); S.hand = 0; S.published = false; close(); draw(); toast('Tables built by ' + m + '.'); return; }
    if (q('[data-rebuild]')) { if (S.method === 'By hand') { close(); toast('By hand places nobody: choose Points (Borda) to fill the tables.'); return; } save(); S.tables = borda(); S.hand = 0; close(); draw(); toast('Rebuilt with ' + S.method + '.'); return; }
    if (q('[data-undo]')) { if (hist.length) { fut.push(clone(S)); S = hist.pop(); } tst.hidden = true; tst.style.display = 'none'; close(); draw(); return; }
    if (q('[data-redo]')) { if (fut.length) { hist.push(clone(S)); S = fut.pop(); } close(); draw(); return; }
    if ((b = q('[data-seat]'))) { close(); const to = +b.dataset.to; openT.add(to); seatAt(b.dataset.seat, to); return; }
    if ((b = q('[data-unseat]'))) { close(); unseat(b.dataset.unseat); return; }
    if ((b = q('[data-other]'))) { seatList(b.dataset.other); return; }
    if ((b = q('[data-open]'))) { close(); openT.add(+b.dataset.open); focus = +b.dataset.open; draw(); return; }
    if ((b = q('[data-voters]'))) { votersSheet(+b.dataset.voters); return; }
    if ((b = q('[data-menu]'))) { tableSheet(+b.dataset.menu); return; }
    if ((b = q('[data-focus]'))) { const i = +b.dataset.focus; focus = focus === i ? null : i; onlyFocus = focus != null; trayOpen = true; close(); draw(); return; }
    if ((b = q('[data-swap]'))) { swapSheet(+b.dataset.swap); return; }
    if ((b = q('[data-doswap]'))) { const i = +b.dataset.doswap, old = G[S.tables[i].g].name; change(() => S.tables[i].g = +b.dataset.g); close(); toast(`Table ${i + 1}: ${old} swapped for ${G[S.tables[i].g].name}.`); return; }
    if ((b = q('[data-remove]'))) { const i = +b.dataset.remove, n = S.tables[i].seats.length; confirmSheet(`Remove ${G[S.tables[i].g].name}?`, `Its ${n} ${n === 1 ? 'person goes' : 'people go'} back to Not seated. You can undo this.`, 'Remove table', `data-doremove="${i}"`); return; }
    if ((b = q('[data-doremove]'))) { change(() => S.tables.splice(+b.dataset.doremove, 1)); focus = null; close(); return; }
    if ((b = q('[data-add]'))) { const g = +b.dataset.add; change(() => { S.tables.forEach(x => x.seats = x.seats.filter(p => p !== G[g].host)); S.tables.push({ g, seats: [G[g].host] }); }); close(); return; }
    if (q('[data-doclear]')) { change(() => S.tables = []); close(); return; }
    if ((b = q('[data-restore]'))) { const d = b.dataset.restore; save(); S.tables = d.startsWith('By hand') ? [] : borda(); S.method = d.startsWith('By hand') ? 'By hand' : 'Points (Borda)'; S.hand = 0; close(); draw(); toast('Restored ' + d.split(' ·')[0] + '.'); return; }
    if (q('[data-dopub]')) { S.published = true; S.hand = 0; close(); draw(); toast('Published.'); return; }
    if ((b = q('[data-person]'))) { const p = b.dataset.person; dialog(p, opt('Move to…', '', `data-other="${p}"`) + opt('Not seated', 'Back to the tray', `data-unseat="${p}"`)); return; }
    if ((b = q('[data-toggle]'))) { const i = +b.dataset.toggle; openT.has(i) ? openT.delete(i) : openT.add(i); draw(); return; }
    if (q('[data-tray]')) { trayOpen = !trayOpen; draw(); return; }
  });
  frame.addEventListener('change', e => {
    const t = e.target;
    if (t.matches('[data-onlyfocus]')) { onlyFocus = t.checked; draw(); }
    if (t.matches('[data-run]')) { const g = +t.dataset.run;
      if (t.checked) change(() => { S.tables.forEach(x => x.seats = x.seats.filter(p => p !== G[g].host)); S.tables.push({ g, seats: [G[g].host] }); });
      else { const i = S.tables.findIndex(x => x.g === g); change(() => S.tables.splice(i, 1)); }
      gamesSheet(); }
  });
  let drag = null;
  frame.addEventListener('dragstart', e => { const c = e.target.closest('[data-person],[data-person-tray]'); if (!c) return; drag = c.dataset.person || c.dataset.personTray; e.dataTransfer.setData('text/plain', drag); });
  frame.addEventListener('dragover', e => { if (drag && e.target.closest('[data-card],[data-bt=tray]')) e.preventDefault(); });
  frame.addEventListener('drop', e => { const c = e.target.closest('[data-card],[data-bt=tray]'); if (!c || !drag) return; e.preventDefault(); if (c.dataset.card != null) seatAt(drag, +c.dataset.card); else unseat(drag); drag = null; });
  frame.addEventListener('keydown', e => { if (e.key === 'Escape') { close(); focus = null; draw(); } });
  openT.add(2); draw();
};
