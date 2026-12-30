/* The Stats page, drawn by Stats (desktop) and Stats on a phone from the one data file. Theme roles only. */
window.StatsPage = (function () {
  const S = GK.D.stats, MON1 = { Jan: 'J', Feb: 'F', Mar: 'M', Apr: 'A', May: 'M', Jun: 'J', Jul: 'J', Aug: 'A', Sep: 'S', Oct: 'O', Nov: 'N', Dec: 'D' };
  document.head.insertAdjacentHTML('beforeend', `<style>
.st-tabs2{display:flex;gap:4px;border-bottom:1px solid var(--line)}
.st-tabs2 button{all:unset;cursor:pointer;min-height:44px;padding:0 16px;display:flex;align-items:center;font-family:var(--font-head);font-weight:var(--head-weight);font-size:1.05rem;color:var(--ink-muted)}
.st-tabs2 button[aria-selected=true]{color:var(--ink);box-shadow:inset 0 -3px 0 var(--accent)}
.gk-phone .st-tabs2 button{padding:0 10px;font-size:.95rem}
.st-nums{display:grid;grid-template-columns:repeat(4,1fr);gap:14px}
.gk-phone .st-nums{grid-template-columns:1fr 1fr;gap:10px}
.st-bars{list-style:none;margin:0;padding:0;display:flex;flex-direction:column;gap:8px}
.st-bars li{display:grid;grid-template-columns:24px 1fr 56px;align-items:center;gap:10px;font-size:14px}
.st-bars .b{display:block;height:8px;border-radius:4px;background:var(--accent-2);margin-top:3px}
.st-list{list-style:none;margin:0;padding:0}
.st-list li{display:flex;justify-content:space-between;gap:12px;padding:8px 0;font-size:14px;border-top:1px solid var(--line)}
.st-list li:first-child{border-top:0}
.st-list li>strong{white-space:nowrap}
.st-stack{display:flex;height:32px;border-radius:8px;overflow:hidden}
.st-stack div{display:flex;align-items:center;justify-content:center;font-size:13px;font-weight:600}
.st-key{display:flex;flex-wrap:wrap;gap:14px;font-size:13px}
.st-key i{display:inline-block;width:12px;height:12px;border-radius:3px;margin-right:6px;vertical-align:-1px}
.st-cols{display:flex;align-items:flex-end;gap:3px;height:140px;border-bottom:1px solid var(--line)}
.st-cols div{flex:1;background:var(--accent-2);border-radius:2px 2px 0 0}
.st-mo{display:flex;gap:6px;align-items:flex-end;height:120px}
.st-mo div{flex:1;display:flex;flex-direction:column;align-items:center;justify-content:flex-end;gap:4px;font-size:12px;height:100%}
.st-mo b{display:block;width:100%;background:var(--accent);border-radius:3px 3px 0 0}
.st-mo .s{display:none}
.st-narrow .st-mo .l{display:none}.st-narrow .st-mo .s{display:inline}
@media (max-width:360px){.st-mo .l{display:none}.st-mo .s{display:inline}}
.st-scale{position:relative;height:44px;margin:8px 10px 0}
.st-scale .ln{position:absolute;left:0;right:0;top:20px;height:4px;border-radius:2px;background:linear-gradient(to right,var(--ok),var(--warn),var(--no))}
.st-scale .mk{position:absolute;top:8px;width:4px;height:28px;margin-left:-2px;border-radius:2px}
.st-scale .mk b{position:absolute;bottom:30px;left:50%;transform:translateX(-50%);font-size:12px;white-space:nowrap}
.st-scale .end{position:absolute;top:30px;font-size:11px;color:var(--ink-muted)}
.st-ach{display:grid;grid-template-columns:1.75rem minmax(0,1fr);column-gap:.5rem;margin-top:.75rem}
.st-yax{position:relative;height:140px;font-size:.75rem;color:var(--ink-muted)}
.st-yax span{position:absolute;right:0;transform:translateY(50%);line-height:1}
.st-spark{display:flex;align-items:center;gap:.75rem}
.st-spark svg{flex:1;height:2.25rem;overflow:visible}
.st-spark polyline{stroke:var(--link);stroke-width:2}
.st-note{background:var(--surface-2);border-radius:12px;padding:1rem 1.25rem;font-size:.8125rem}
.st-note ul{margin:.4rem 0 0;padding-left:1.1rem}
details.gk-card summary{min-height:44px;display:flex;align-items:center;cursor:pointer}
.st-ch{margin-left:auto;font-size:1.125rem;color:var(--ink-muted);transition:transform .15s}
details[open]>summary>.st-ch{transform:rotate(90deg)}
</style>`);
  /* All time: 2026 and 2025 together. */
  const merge = (a, b) => { const m = new Map(); (a || []).concat(b || []).forEach(([n, v]) => m.set(n, (m.get(n) || 0) + v)); return [...m].sort((x, y) => y[1] - x[1]).slice(0, Math.max((a || []).length, (b || []).length)); };
  /* A year shows only its own figures; a card with no figures for that year says so in a sentence. */
  const yearData = y => { const a = S.club['2026'], b = S.club['2025']; if (y !== 'all') return S.club[y];
    return Object.assign({}, a, { nights: a.nights + b.nights, plays: a.plays + b.plays, unique: 33, avg: ((a.plays + b.plays) / (a.nights + b.nights)).toFixed(1), most: merge(a.most, b.most), wanted: merge(a.wanted, b.wanted), att: b.att.concat(a.att), weight: b.weight.concat(a.weight), newCount: a.newCount + b.newCount, newGames: a.newGames }); };
  const none = t => `<p class="gk-muted gk-small" style="margin:0">${t}</p>`;
  const or = (rows, f, t) => rows && rows.length ? f(rows) : none(t);
  const spark = (ms, lo, hi) => { const w = 100 / ms.length; return `<div class="st-spark"><span class="gk-muted gk-small" style="white-space:nowrap">Monthly · ${lo}–${hi}</span><svg viewBox="0 0 100 100" preserveAspectRatio="none" role="img" aria-label="Your average weight by month, ${ms.map(m => m[0] + ' 2026 ' + m[1].toFixed(1)).join(', ')}"><polyline points="${ms.map((m, i) => `${(i * w + w / 2).toFixed(2)},${(100 - (m[1] - lo) / (hi - lo) * 100).toFixed(2)}`).join(' ')}" fill="none" vector-effect="non-scaling-stroke"></polyline></svg></div>`; };
  const NOT_YET = `<aside class="st-note"><strong>Not possible yet</strong> — these need data the app does not keep:<ul><li>Wins, win % and who beats you most: a winner recorded for each play.</li><li>Scores and personal bests: a score per player per play.</li><li>Top designers and most played publication year: designers and year on each game (BGG has them).</li><li>Hours played and longest game: how long each table actually played.</li><li>True attendance and newcomers coming back: check-in on the night.</li><li>Expansions played: expansions recorded as games, not free text.</li></ul></aside>`;
  const label = y => y === 'all' ? 'all time' : 'in ' + y;
  const num = (v, t) => `<div class="gk-card"><span class="gk-stat">${v}</span><span class="gk-muted gk-small">${t}</span></div>`;
  const bars = (rows, accent) => { const max = rows[0][1]; return `<ol class="st-bars">${rows.map((r, i) => `<li><span class="gk-muted">${i + 1}</span><span>${r[0]}<span class="b" style="width:${Math.round(r[1] / max * 100)}%${accent ? ';background:var(--accent)' : ''}"></span></span><strong style="text-align:right">${r[1]}</strong></li>`).join('')}</ol>`; };
  const list = rows => `<ul class="st-list">${rows.map(r => `<li><span>${r[0]}</span>${r[1]}</li>`).join('')}</ul>`;
  const stack = (p, keys) => { const bg = ['var(--accent)', 'var(--accent-2)', 'var(--ink-muted)', 'var(--line)'], fg = ['var(--accent-ink)', 'var(--accent-2-ink)', 'var(--paper)', 'var(--ink)'];
    return `<div class="st-stack" role="img" aria-label="${p[0]}% 1st, ${p[1]}% 2nd, ${p[2]}% 3rd, ${p[3]}% none">${p.map((v, i) => v ? `<div style="width:${v}%;background:${bg[i]};color:${fg[i]}">${v}%</div>` : '').join('')}</div><div class="st-key">${keys.map((k, i) => `<span><i style="background:${bg[i]}"></i>${k}</span>`).join('')}</div>`; };
  const chips = a => `<div class="gk-chips">${a.map(g => `<span class="gk-pill">${g}</span>`).join('')}</div>`;
  const tabs = t => `<div class="st-tabs2" role="tablist" aria-label="Whose stats">${[['club', 'Club'], ['me', 'My stats'], ['col', 'My collection']].map(([k, n]) => `<button role="tab" data-st-tab="${k}" aria-selected="${t === k}">${n}</button>`).join('')}</div>`;

  /* Cards: [title, help, body], or [key, html] for a plain block. */
  function cards(tab, y, who) {
    const c = yearData(y), L = label(y), me = S.me, k = S.myCollection, c26 = S.club['2026'], no = c.none || {};
    if (tab === 'club') return [
      ['nums', num(c.nights, 'nights') + num(c.plays, 'plays (tables run)') + num(c.unique, 'unique games') + num(c.avg, 'tables a night, on average')],
      ['Most played', `Tables run, ${L}.`, bars(c.most)],
      ['Most wanted', `Pick points (${GK.D.club.pointsLine}), ${L}. ${GK.newTag()}`, bars(c.wanted, 1)],
      ['Most offered', 'Times a host offered it.', or(c.nominated, r => list(r.map(x => [x[0], `<strong>${x[1]}</strong>`])), no.nominated) + (c.neverRun ? '<p class="gk-eyebrow" style="color:var(--ink-muted)">Offered but never run, by picks</p>' + (c.neverRun.length ? list(c.neverRun.map(r => [r[0], `<span class="gk-muted">${r[1]} pts</span>`])) : `<p class="gk-muted gk-small" style="margin:0">${c.neverRunNone}</p>`) : '')],
      ['Hidden gems', 'High points each time offered, rarely run. A tip for hosts.', or(c.gems, r => list(r.map(x => [x[0], `<span class="gk-muted">${x[1]} pts an offer · run ${x[2]}×</span>`])), no.gems)],
      ['New to the club', `${c.newCount} games had their first table ${L}. Newest first.`, chips(c.newGames)],
      ['Got their pick', `Of everyone seated who picked, ${L}: which of their choices they sat at.`, stack(c.pick, ['1st choice', '2nd choice', '3rd choice', 'None of their three'])],
      [`Attendance per night · ${y === 'all' ? 'All time' : y}`, `People signed up and not withdrawn, each night ${L}. Busiest: ${c.busiest}. ${GK.newTag()}`, `<div class="st-ach"><div class="st-yax" aria-hidden="true"><span style="bottom:100%">60</span><span style="bottom:50%">30</span><span style="bottom:0">0</span></div><div class="st-cols" role="group" aria-label="Attendance per night, on a scale of 0 to 60 people">${c.att.map(a => `<div style="height:${Math.round(a[1] / 60 * 100)}%" tabindex="0" title="Mon ${a[0]} · ${a[1]} people" aria-label="Mon ${a[0]} · ${a[1]} people"></div>`).join('')}</div></div>`],
      ['Weight trend', `Average BGG weight of the games run, by month (${L}).`, `<div class="st-mo" role="img" aria-label="Average weight by month">${c.weight.map(m => `<div><span>${m[1].toFixed(1)}</span><b style="height:${Math.round(m[1] / 3.2 * 80)}px;flex:none"></b><span class="gk-muted"><span class="l">${m[0]}</span><span class="s">${MON1[m[0]]}</span></span></div>`).join('')}</div>`],
      ['Top hosts', `Tables hosted, ${L}. Thank you. Top 5 only.`, or(c.hosts, r => list(r.map((h, i) => [`${i + 1}. ${h[0]}`, `<strong>${h[1]} tables</strong>`])), no.hosts)],
      ['Play streaks', 'Games run the most club nights in a row.', list(c.streaks.map(s => [s[0], `<span><strong>${s[1]} nights</strong> <span class="gk-muted">${s[2]}</span></span>`]))]
    ];
    if (y === '2025' && who !== 'sam') return [['p', `<p class="gk-muted gk-small" style="margin:0">Signed in as ${me.who}. Only you see this tab.</p>`], ['none', `<section class="gk-card"><h2 class="gk-h2">2025</h2><p class="gk-muted" style="margin:0">You came to no club night in 2025.</p></section>`]];
    if (tab === 'me') return [
      ['p', `<p class="gk-muted gk-small" style="margin:0">Signed in as ${me.who}. Only you see this tab.</p>`],
      ['nums', num(me.nights, 'nights attended') + num(me.longest, 'longest streak (nights in a row)') + num(me.current, 'current streak') + num(me.plays, 'games played')],
      ['My games', `H-index ${me.h}: you have played ${me.h} games at least ${me.h} times each.`, chips([`${me.unique} unique games`, `H-index ${me.h}`, `${me.fives} played 5+ times`, `${me.tens} played 10+ times`]) + bars(me.top)],
      ['Did I get my pick?', `The ${me.voted} nights you picked and were seated, ${L}.`, stack(me.pick, ['1st', '2nd', '3rd', 'None']) + `<p class="gk-muted gk-small" style="margin:0">The club as a whole: ${c26.pick[0]}% got their 1st choice.</p>`],
      ['My offered games', '', list([['Games offered', `<strong>${me.offered}</strong>`], ['Got a table', `<strong>${me.run}</strong>`], ['Hit rate', `<strong>${me.hit}%</strong>`]])],
      ['Hosted', '', list([['Tables hosted', `<strong>${me.hosted}</strong>`]])],
      ['Played with most', 'Only you see this list.', list(me.with.map((p, i) => [`${i + 1}. ${p[0]}`, `<span class="gk-muted">${p[1]} tables</span>`]))],
      ['New to me', `${me.newCount} games you first played at the club ${L}.`, chips(me.newGames)],
      ['My wish list', 'Games you picked but have never played here.', list(me.wish.map(w => [w[0], `<span class="gk-muted">ranked ${w[1]}×</span>`]))],
      [`Your weight · ${y === 'all' ? 'All time' : y}`, `Average BGG weight of the ${me.plays} tables you played ${L}, against the club's.`, `<p class="gk-h2" style="margin:0">You play heavier than ${me.weight.pct}% of members</p><div class="st-scale" role="img" aria-label="Your average ${me.weight.you} against the club average ${me.weight.club} on a 1 to 5 scale"><div class="ln"></div><span class="end" style="left:0">1 light</span><span class="end" style="right:0">5 heavy</span><div class="mk" style="left:${(me.weight.club - 1) / 4 * 100}%;background:var(--ink-muted)"><b class="gk-muted" style="left:auto;right:0;transform:none">Club ${me.weight.club}</b></div><div class="mk" style="left:${(me.weight.you - 1) / 4 * 100}%;background:var(--accent)"><b style="left:0;transform:none">You ${me.weight.you}</b></div></div>${spark(me.weight.months, 2.5, 3)}<p class="gk-muted gk-small" style="margin:0">${me.weight.ends}</p>`]
    ];
    if (who === 'sam') return [['p', '<p class="gk-muted gk-small" style="margin:0">Signed in as Sam. Only you see this tab.</p>'],
      ['nobgg', `<section class="gk-card" style="text-align:center;padding:32px;align-items:center"><h2 class="gk-h2">No BGG collection linked</h2><p style="margin:0">Link your BGG username in My account to see this.</p><a class="gk-btn gk-primary" href="${GK.href('My account')}">Go to My account</a></section>`]];
    return [['p', `<p class="gk-muted gk-small" style="margin:0">Signed in as ${me.who}. Only you see this tab.</p>`],
      ['tip', `<aside class="gk-card" style="box-shadow:inset 4px 0 0 var(--accent)"><span><strong>Bring next:</strong> ${k.tip}</span></aside>`],
      ['Played from your collection', `Games you own, by tables run at the club ${L}.`, list(k.played.map((g, i) => [`${i + 1}. ${g[0]} <span class="gk-muted">last ${g[2]}${g[3] ? ' · you hosted' : ''}</span>`, `<strong>${g[1]} tables</strong>`]))],
      ['In demand', 'Games you own, by demand: pick points while offered, plus members who want to play it.', `<ul class="st-list">${k.demand.map((g, i) => `<li style="flex-wrap:wrap"><span>${i + 1}. ${g[0]} <strong>${g[1]}</strong><br><span class="gk-muted">Wanted by ${g[2]}</span></span><a class="gk-btn gk-second" href="${GK.href('Host games')}">Offer it next week</a>${i ? '' : GK.newTag()}</li>`).join('')}</ul>`],
      ['On your shelf, never played here', 'Games you own that have never had a table at the club, by how many members want to play them.', list(k.never.map(g => [g[0], `<span class="gk-muted">${g[1]} want to play</span>`]))],
      ['p2', '<p class="gk-muted gk-small" style="margin:0">Ownership comes from your BGG collection; the club can\'t tell whose copy was on the table, so "played" means the game was run, not necessarily your copy.</p>']];
  }
  const block = c => c[0] === 'nums' ? `<div class="st-nums">${c[1]}</div>` : c[1];
  const help = h => h ? `<p class="gk-muted gk-small" style="margin:0">${h}</p>` : '';
  const card = c => c.length === 2 ? block(c) : `<section class="gk-card"><h2 class="gk-h2">${c[0]}</h2>${help(c[1])}${c[2]}</section>`;
  /* On a phone each card folds; the first is open. */
  const pcard = (c, i, cs) => c.length === 2 ? block(c) : `<details class="gk-card"${i === cs.findIndex(x => x.length > 2) ? ' open' : ''}><summary><h2 class="gk-h2">${c[0]}</h2><span class="st-ch" aria-hidden="true">›</span></summary>${help(c[1])}${c[2]}</details>`;
  const LAYOUT = { club: [1, 2, 3, 1, 2, 2], me: [1, 1, 2, 3, 2, 1], col: [1, 1, 2, 1, 1] };
  const grid = (cs, layout) => { let out = '', i = 0; layout.forEach(n => { const part = cs.slice(i, i + n); i += n; out += n === 1 ? card(part[0]) : `<div class="gk-grid${n}">${part.map(card).join('')}</div>`; }); return out + cs.slice(i).map(card).join(''); };
  function content(tab, y, who, phone) {
    const yr = `<label class="gk-field" style="width:${phone ? '100%' : '180px'}">Year<select class="gk-select" data-st-year>${[['2026', '2026'], ['2025', '2025'], ['all', 'All time']].map(([v, n]) => `<option value="${v}"${y === v ? ' selected' : ''}>${n}</option>`).join('')}</select></label>`;
    const head = `<div class="gk-line" style="align-items:flex-end"><div style="flex:1;min-width:200px"><p class="gk-eyebrow">${GK.D.club.name}</p><h1 class="gk-h1">Stats</h1>${GK.helpCard('Stats', GK.D.help.stats + ' ' + GK.newTag())}<p class="gk-muted" style="margin:6px 0 0">What the club has played, offered and picked, and how your own nights have gone.</p></div>${yr}</div>`;
    const cs = cards(tab, y, who);
    return head + tabs(tab) + `<p class="gk-muted gk-small" style="margin:0">Updated ${S.updated}</p>` + (phone ? cs.map(pcard).join('') : grid(cs, who === 'sam' ? [] : LAYOUT[tab])) + '<p class="gk-muted gk-small" style="margin:0">Nights before the app went live count only if they were imported. ' + GK.newTag() + '</p>' + NOT_YET;
  }
  /* content draws the Help card itself, so it stays when a tab or year redraws the frame. */
  const holder = (tab, who, phone) => `<div data-st data-tab="${tab}" data-year="2026" data-who="${who}"${phone ? ' data-phone="1"' : ''} class="gk-stack" style="gap:${phone ? 12 : 20}px">${content(tab, '2026', who, phone)}</div>`;
  function wire() {
    const b = document.getElementById('board');
    const draw = el => { el.innerHTML = content(el.dataset.tab, el.dataset.year, el.dataset.who, !!el.dataset.phone); };
    b.addEventListener('click', e => { const t = e.target.closest('[data-st-tab]'); if (!t) return; const el = t.closest('[data-st]'); el.dataset.tab = t.dataset.stTab; draw(el); });
    b.addEventListener('change', e => { if (!e.target.matches('[data-st-year]')) return; const el = e.target.closest('[data-st]'); el.dataset.year = e.target.value; draw(el); });
  }
  return { content, holder, wire };
})();
