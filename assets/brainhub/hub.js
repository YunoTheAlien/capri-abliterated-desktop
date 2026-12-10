// The brain hub's window: drawn from the state her side sends, every change sent back as a message.
'use strict';
const host = window.chrome && window.chrome.webview;
const $ = id => document.getElementById(id);
let state = null, picked = null, dragging = -1;
function tell(msg) { if (host) host.postMessage(msg); }
function esc(s) { return String(s == null ? '' : s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]); }

const STATE = { ready: ['ok', 'READY'], off: ['off', 'OFF'], 'out of quota': ['out', 'OUT OF QUOTA'] };
function stateChip(s) {
  if (STATE[s]) return '<span class="st ' + STATE[s][0] + '">' + STATE[s][1] + '</span>';
  return '<span class="st cool">' + esc(s.toUpperCase()) + '</span>';
}
function limits(l) {
  if (l.local) return 'none';
  const parts = [];
  if (l.minute > 0) parts.push(l.minute + ' a minute');
  if (l.day > 0) parts.push(l.day.toLocaleString('en') + ' a day');
  return parts.length ? parts.join(', ') : 'none';
}
function today(l) {
  if (l.day > 0) {
    const used = Math.min(1, l.today / l.day);
    return l.today.toLocaleString('en') + ' of ' + l.day.toLocaleString('en') + '<div class="bar"><i style="width:' + Math.round(used * 100) + '%' + (used >= 1 ? ';background:var(--bad)' : '') + '"></i></div>';
  }
  return l.today + (l.today === 1 ? ' ask' : ' asks') + '<div class="bar"><i style="width:0"></i></div>';
}

function draw() {
  if (!state) return;
  const s = state;
  $('state').className = 'pill' + (s.running ? '' : ' off');
  $('state').querySelector('span').textContent = s.running ? 'Running' : 'Stopped';
  $('run').textContent = s.running ? 'Stop' : 'Start';
  $('address').textContent = s.address;
  $('token').textContent = s.token;
  $('problem').hidden = !s.problem;
  $('problem').textContent = s.problem || '';
  const rows = s.links.map((l, i) =>
    '<div class="link' + (l.id === picked ? ' sel' : '') + '" draggable="true" data-i="' + i + '" data-id="' + esc(l.id) + '">' +
    '<span class="grip">&#8942;&#8942;</span><span class="n">' + (i + 1) + '</span>' +
    '<div class="who"><b>' + esc(l.name) + '</b><span>' + esc(l.model) + (l.provider === 'her' ? '' : ' &#183; ' + esc(l.local ? l.base.replace(/^https?:\/\//, '').replace(/\/v1$/, '') : (l.key || 'no key'))) + '</span></div>' +
    '<div class="lim">' + limits(l) + '</div><div class="lim">' + today(l) + '</div>' + stateChip(l.state) +
    '<div class="sw' + (l.on ? ' on' : '') + '" data-on="' + esc(l.id) + '"></div></div>').join('');
  $('links').innerHTML = rows || '<div class="empty">No links yet</div>';
  drawDetail();
  $('asks').innerHTML = s.asks.map(a =>
    '<div class="ask"><div class="l1"><time>' + esc(a.at) + '</time><span class="from">' + esc(a.from) + '</span><span class="fmt">' + esc(a.format.toUpperCase()) + '</span><span>' + (a.stream ? 'stream' : 'once') + '</span><span class="ms">' + (a.ms / 1000).toFixed(1) + ' s</span></div>' +
    '<div class="by">' + (a.answered ? '<b>' + esc(a.answered) + '</b>' : '<b class="none">No link</b>') + ' answered</div>' +
    a.passed.map(p => '<div class="pass">' + esc(p[0]) + ' <i' + (/^refusal/.test(p[1]) ? ' class="bad"' : '') + '>' + esc(p[1]) + '</i></div>').join('') + '</div>').join('');
}

function drawDetail() {
  const l = state.links.find(x => x.id === picked);
  $('detail').hidden = !l;
  if (!l) return;
  const n = state.links.indexOf(l) + 1;
  $('dTitle').textContent = 'LINK ' + n + ' · ' + l.name.toUpperCase();
  const sel = $('dProvider');
  if (!sel.options.length) sel.innerHTML = state.providers.map(p => '<option value="' + esc(p.id) + '">' + esc(p.name) + '</option>').join('');
  const keep = (el, v) => { if (document.activeElement !== el) el.value = v; };
  keep(sel, l.provider); keep($('dModel'), l.model); keep($('dBase'), l.provider === 'her' ? 'her own, while it runs' : l.base);
  $('dBase').disabled = l.provider === 'her';
  keep($('dMinute'), l.minute); keep($('dDay'), l.day); keep($('dFormat'), l.format);
  $('keyBox').hidden = l.local;
  if (document.activeElement !== $('dKey')) { $('dKey').value = ''; $('dKey').placeholder = l.key || 'Paste the key'; }
  $('passes').innerHTML = state.passes.map(p => '<span data-pass="' + esc(p.why) + '"' + (p.on ? '' : ' class="off"') + '>' + esc(p.why[0].toUpperCase() + p.why.slice(1)) + '</span>').join('');
  $('openings').innerHTML = state.openings.map(o => '<span data-opening="' + esc(o) + '">"' + esc(o) + '"<b>&#215;</b></span>').join('') + '<span class="plus" id="addOpening">+</span>';
}

// Her side's word: the whole state, or a link's test.
if (host) host.addEventListener('message', e => {
  const m = e.data;
  if (m && m.state) { state = m.state; if (picked && !state.links.some(l => l.id === picked)) picked = null; draw(); }
  if (m && m.tested && m.tested.id === picked) $('tested').textContent = m.tested.said;
});

document.addEventListener('click', e => {
  const t = e.target.closest('[data-copy],[data-add],[data-on],[data-pass],[data-opening],.link,#addOpening,button');
  if (!t) return;
  if (t.dataset.copy) return tell({ copy: t.dataset.copy });
  if (t.dataset.add) return tell({ add: t.dataset.add });
  if (t.dataset.on) { const l = state.links.find(x => x.id === t.dataset.on); return tell({ id: l.id, on: !l.on }); }
  if (t.dataset.pass) { const p = state.passes.find(x => x.why === t.dataset.pass); return tell({ pass: p.why, on: !p.on }); }
  if (t.dataset.opening !== undefined) return tell({ 'opening remove': t.dataset.opening });
  if (t.id === 'addOpening') {
    const box = document.createElement('input');
    box.placeholder = 'Opening';
    t.replaceWith(box); box.focus();
    box.addEventListener('keydown', k => { if (k.key === 'Enter' && box.value.trim()) tell({ 'opening add': box.value.trim() }); if (k.key === 'Escape') draw(); });
    box.addEventListener('blur', () => draw());
    return;
  }
  if (t.classList.contains('link')) { picked = t.dataset.id; $('tested').textContent = ''; return draw(); }
  switch (t.id) {
    case 'newToken': return tell({ 'new token': 1 });
    case 'saveContinue': return tell({ 'save continue': 1 });
    case 'run': return tell(state && state.running ? { stop: 1 } : { start: 1 });
    case 'rules': return tell({ rules: 'open' });
    case 'clear': return tell({ clear: 1 });
    case 'test': $('tested').textContent = 'Asking...'; return tell({ test: picked });
    case 'remove': { const id = picked; picked = null; return tell({ remove: id }); }
  }
});

// The picked link's fields, each sent when it changes.
function field(id, make) { $(id).addEventListener('change', () => { if (picked) tell(Object.assign({ id: picked }, make($(id).value))); }); }
field('dProvider', v => ({ provider: v }));
field('dModel', v => ({ model: v }));
field('dBase', v => ({ base: v }));
field('dFormat', v => ({ format: v }));
field('dMinute', v => ({ minute: Math.max(0, parseInt(v, 10) || 0) }));
field('dDay', v => ({ day: Math.max(0, parseInt(v, 10) || 0) }));
$('dKey').addEventListener('change', () => { if (picked && $('dKey').value.trim()) { tell({ id: picked, key: $('dKey').value.trim() }); $('dKey').value = ''; $('dKey').blur(); } });

// The chain's order by dragging a row.
$('links').addEventListener('dragstart', e => { const r = e.target.closest('.link'); if (!r) return; dragging = +r.dataset.i; r.classList.add('drag'); });
$('links').addEventListener('dragover', e => { const r = e.target.closest('.link'); if (!r || dragging < 0) return; e.preventDefault(); document.querySelectorAll('.link.over').forEach(x => x.classList.remove('over')); r.classList.add('over'); });
$('links').addEventListener('drop', e => { const r = e.target.closest('.link'); if (!r || dragging < 0) return; e.preventDefault(); tell({ move: [dragging, +r.dataset.i] }); dragging = -1; });
$('links').addEventListener('dragend', () => { dragging = -1; document.querySelectorAll('.link.drag,.link.over').forEach(x => x.classList.remove('drag', 'over')); });

tell({ ready: 1 });
