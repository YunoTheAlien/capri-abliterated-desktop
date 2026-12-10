// The Blueprinting window (chapter 60, pictured _Check/1846, 1847, 1850): a graph's pages as boxes on a grid with plain
// coloured wires. Each box comes from its node's definition: pins, INPUT (what it took in, live, with a capture log),
// SETTINGS (what it sends and its own values).
import { NODES, TYPES, newGraph, newPage, newId, pinsOf, fits, shown, limbsOf, CAPTURE_SECONDS } from './graph.js';
import { makeWindow } from './shared/win.js';

const TYPE_COLOUR = { exec: '#ececec', number: '#6ec6ff', 'yes/no': '#ff6e6e', text: '#f0a6ff', place: '#ffd25a', creature: '#6edc8c', item: '#ff9e4a', list: '#bebebe', any: '#c8b8a8' };
const GROUPS = ['Events', 'States', 'Flow', 'Actions', 'Body', 'Values', 'Variables', 'Lists', 'Functions'];
const KINDS = ['', 'body', 'spider', 'chicken', 'fox', 'ferret'];
const esc = t => String(t == null ? '' : t).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));

// ctx: readFile, writeFile, graphNames(), creatures() giving { id, kind, name, brain }, clips(kind), joints(kind),
// blocks(), capture { picks(), pick(id), drop(id), clear(), dropAll(), warning(), max }, attach(graph), project(id),
// show(on).
export function makeBlueprinting(ctx) {
  const root = document.getElementById('bpw'), tag = document.getElementById('bpwTag');
  const st = { on: false, graph: null, page: null, sel: null, view: { x: 0, y: 0, z: 1 }, watch: null, saveAt: 0, logOpen: new Set() };
  root.innerHTML = '<div class="wt"><span class="tt">BLUEPRINTING</span><span class="cr" data-a="crumbs"></span>'
    + '<select data-a="graph"></select><span class="l">Runs on</span><select data-a="kind">' + KINDS.map(k => '<option value="' + k + '">' + (k || 'none') + '</option>').join('') + '</select>'
    + '<span class="l">Watch</span><select data-a="watch"></select><button data-a="run">Run</button><button data-a="step">Step</button><button data-a="pause">Pause</button><span class="x" data-close data-a="close">x</span></div>'
    + '<div class="bw"><div class="side" data-a="side"></div><div class="cv" data-a="cv"><div class="vw" data-a="vw"><svg class="wires" data-a="wires"></svg><div data-a="nodes"></div></div>'
    + '<div class="menu" data-a="menu" hidden><input data-a="find" spellcheck="false"><div data-a="list"></div></div></div></div>'
    + '<div class="sl"><span data-a="status"></span><span class="pr" data-a="prio"></span></div>';
  const el = a => root.querySelector('[data-a="' + a + '"]');
  const cv = el('cv'), vw = el('vw'), wires = el('wires'), nodesEl = el('nodes'), menu = el('menu');
  makeWindow(root, () => close());

  // ---- the graph and its file ----
  const saveSoon = () => { st.saveAt = performance.now() + 500; };
  function saveNow() { st.saveAt = 0; if (st.graph) { ctx.writeFile('graphs', st.graph.name, st.graph); ctx.attach(st.graph); } }
  function load(name, then) {
    ctx.readFile('graphs', name, data => {
      st.graph = data && data.pages ? data : newGraph(name, '');
      st.page = st.graph.pages[0]; st.sel = null; st.view = { x: 0, y: 0, z: 1 };
      ctx.attach(st.graph); draw(); if (then) then();
    });
  }
  const states = () => st.graph.pages.filter(p => p.kind === 'state');
  const fns = () => st.graph.pages.filter(p => p.kind === 'function');
  const brain = () => { const c = ctx.creatures().find(c => c.id === st.watch); return c && c.brain && c.brain.graph === st.graph ? c.brain : null; };

  // ---- the boxes ----
  // A settings field by its row's type; a pick lists what the graph or the world offers.
  function choices(s, n) {
    if (Array.isArray(s.from)) return s.from;
    const g = st.graph, kind = g.kind || 'body';
    return { states: states().map(p => p.name), vars: [''].concat(g.vars.map(v => v.name)), functions: fns().map(p => p.name), events: [''].concat(g.events),
      clips: ctx.clips(kind), joints: [''].concat(ctx.joints(kind)), blocks: ctx.blocks() }[s.from] || [];
  }
  function field(n, s) {
    const v = n.set[s.key] != null ? n.set[s.key] : s.def;
    const k = 'data-k="' + esc(s.key) + '"';
    if (s.type === 'yes/no') return '<button class="yn' + (v ? ' on' : '') + '" ' + k + '>' + (v ? 'yes' : 'no') + '</button>';
    if (s.type === 'pick') return '<select ' + k + '>' + choices(s, n).map(c => '<option' + (c === v ? ' selected' : '') + ' value="' + esc(c) + '">' + esc(c || 'none') + '</option>').join('') + '</select>';
    if (s.type === 'limbs') return '<span class="chips">' + limbsOf.map(l => '<button class="chip' + ((v || []).includes(l) ? '' : ' on') + '" data-limb="' + esc(l) + '">' + esc(l) + '</button>').join('') + '</span>';
    let html = '<input ' + k + ' value="' + esc(v) + '" spellcheck="false">';
    if (s.clamp) { const c = n.set[s.key + ' clamp'] || s.clamp; html += '<span class="cl">clamp <input data-c="0" data-k="' + esc(s.key) + '" value="' + c[0] + '"> to <input data-c="1" data-k="' + esc(s.key) + '" value="' + c[1] + '"></span>'; }
    else if (s.unit) html += '<span class="un">' + esc(s.unit) + '</span>';
    return html;
  }
  function boxHtml(n) {
    const def = NODES[n.type], { ins, outs } = pinsOf(n, st.graph, st.page), rows = Math.max(ins.length, outs.length);
    const title = def.titleOf ? def.titleOf(n) : def.title;
    const sub = n.type === 'state' ? st.page.name : n.type === 'fnin' || n.type === 'fnout' ? st.page.name : '';
    let h = '<div class="nh k-' + def.kind + '"><b>' + esc(title) + '</b>' + (sub ? '<i>' + esc(sub) + '</i>' : '') + '</div><div class="np">';
    for (let i = 0; i < rows; i++) {
      const a = ins[i], b = outs[i];
      h += '<div class="pr">' + (a ? '<span class="pi" data-pin="in" data-n="' + esc(a[0]) + '" data-t="' + a[1] + '"><i class="d t-' + a[1].replace('/', '') + '"></i>' + esc(a[0]) + '</span>' : '<span></span>')
        + (b ? '<span class="po" data-pin="out" data-n="' + esc(b[0]) + '" data-t="' + b[1] + '">' + esc(b[0]) + '<i class="d t-' + b[1].replace('/', '') + '"></i></span>' : '<span></span>') + '</div>';
    }
    h += '</div>';
    const input = def.input.length ? def.input : ins.filter(p => p[1] !== 'exec').map(p => p[0]).concat(outs.filter(p => p[1] !== 'exec' && def.event).map(p => p[0]));
    if (input.length) {
      h += '<div class="ns"><div class="sh in">INPUT<button class="cap' + (n.capture ? ' on' : '') + '" data-cap>capture</button>' + (n.capture ? '<button class="lg' + (st.logOpen.has(n.id) ? ' on' : '') + '" data-log>log</button>' : '') + '</div>'
        + input.map(k => '<div class="ir"><span>' + esc(k) + '</span><b data-in="' + esc(k) + '"></b></div>').join('') + '<div class="log" data-logrows' + (st.logOpen.has(n.id) && n.capture ? '' : ' hidden') + '></div></div>';
    }
    if (def.set.length) h += '<div class="ns"><div class="sh">SETTINGS</div>' + def.set.map(s => '<div class="sr"><span>' + esc(s.key) + '</span>' + field(n, s) + '</div>').join('')
      + (def.more ? '<div class="sr"><span></span><button class="more" data-more>+ layer ' + (Math.round(n.set.layer != null ? n.set.layer : 0) + 1) + '</button></div>' : '') + '</div>';
    return h;
  }
  function drawNodes() {
    nodesEl.innerHTML = '';
    for (const n of st.page.nodes) {
      const d = document.createElement('div');
      d.className = 'nd' + (st.sel === n.id ? ' sel' : ''); d.dataset.id = n.id;
      d.style.left = n.x + 'px'; d.style.top = n.y + 'px';
      d.innerHTML = boxHtml(n);
      nodesEl.appendChild(d);
    }
    live(); drawWires();
  }
  const boxOf = id => nodesEl.querySelector('.nd[data-id="' + id + '"]');
  // A pin's centre in the view's own units.
  function pinAt(id, side, name) {
    const box = boxOf(id); if (!box) return null;
    const p = box.querySelector('[data-pin="' + side + '"][data-n="' + CSS.escape(name) + '"] .d'); if (!p) return null;
    const r = p.getBoundingClientRect(), v = vw.getBoundingClientRect();
    return [(r.left + r.width / 2 - v.left) / st.view.z, (r.top + r.height / 2 - v.top) / st.view.z];
  }
  const curve = (a, b) => { const dx = Math.max(40, Math.abs(b[0] - a[0]) * 0.5); return 'M' + a[0] + ' ' + a[1] + ' C' + (a[0] + dx) + ' ' + a[1] + ' ' + (b[0] - dx) + ' ' + b[1] + ' ' + b[0] + ' ' + b[1]; };
  // A box's edges in the view's own units.
  const rectOf = id => { const n = node(id), box = boxOf(id); return n && box ? [n.x, n.y, n.x + box.offsetWidth, n.y + box.offsetHeight] : null; };
  // A wire back to a pin left of its start goes out, along the gap between the two boxes (or past both), and in, with
  // rounded corners, so none of it runs under a box.
  function back(a, b, ra, rb) {
    const x1 = a[0] + 20, x2 = b[0] - 20;
    const gy = b[1] >= a[1] ? (ra[3] < rb[1] ? (ra[3] + rb[1]) / 2 : Math.max(ra[3], rb[3]) + 16) : (rb[3] < ra[1] ? (rb[3] + ra[1]) / 2 : Math.min(ra[1], rb[1]) - 16);
    const pts = [a, [x1, a[1]], [x1, gy], [x2, gy], [x2, b[1]], b];
    let d = 'M' + a[0] + ' ' + a[1];
    for (let i = 1; i < pts.length - 1; i++) {
      const p = pts[i], q = pts[i - 1], s = pts[i + 1], r = Math.min(8, Math.hypot(p[0] - q[0], p[1] - q[1]) / 2, Math.hypot(s[0] - p[0], s[1] - p[1]) / 2);
      const u = (f, t) => { const l = Math.hypot(t[0] - f[0], t[1] - f[1]) || 1; return [(t[0] - f[0]) / l, (t[1] - f[1]) / l]; }, i1 = u(p, q), o1 = u(p, s);
      d += ' L' + (p[0] + i1[0] * r) + ' ' + (p[1] + i1[1] * r) + ' Q' + p[0] + ' ' + p[1] + ' ' + (p[0] + o1[0] * r) + ' ' + (p[1] + o1[1] * r);
    }
    return d + ' L' + b[0] + ' ' + b[1];
  }
  function drawWires(extra) {
    let h = '';
    for (const w of st.page.wires) {
      const a = pinAt(w.from[0], 'out', w.from[1]), b = pinAt(w.to[0], 'in', w.to[1]); if (!a || !b) continue;
      const from = st.page.nodes.find(n => n.id === w.from[0]), t = from && (pinsOf(from, st.graph, st.page).outs.find(p => p[0] === w.from[1]) || [])[1] || 'any';
      const ra = rectOf(w.from[0]), rb = rectOf(w.to[0]);
      h += '<path d="' + (b[0] < a[0] + 30 && ra && rb ? back(a, b, ra, rb) : curve(a, b)) + '" stroke="' + (TYPE_COLOUR[t] || '#ccc') + '" stroke-width="' + (t === 'exec' ? 3 : 2) + '" fill="none"/>';
    }
    if (extra) h += '<path d="' + curve(extra[0], extra[1]) + '" stroke="#e5a93a" stroke-width="2" fill="none" stroke-dasharray="6 4"/>';
    wires.innerHTML = h;
  }
  function applyView() { vw.style.transform = 'translate(' + st.view.x + 'px,' + st.view.y + 'px) scale(' + st.view.z + ')'; }

  // ---- live values: the watched creature's INPUT rows, its running box lit, its logs, the status line ----
  function live() {
    const b = brain();
    for (const box of nodesEl.querySelectorAll('.nd')) {
      const id = Number(box.dataset.id), n = st.page.nodes.find(x => x.id === id); if (!n) continue;
      box.classList.toggle('run', !!b && b.running.has(id));
      const seen = (b && b.seen.get(id)) || {};
      for (const cell of box.querySelectorAll('[data-in]')) { const k = cell.dataset.in, v = k in seen ? shown(seen[k]) : ''; if (cell.textContent !== v) cell.textContent = v; }
      const logEl = box.querySelector('[data-logrows]');
      if (logEl && !logEl.hidden) logEl.innerHTML = logRows(n).slice(0, 40).map(e => '<div><i>' + esc(e.who) + '</i><span>' + Math.round(e.ago) + ' s</span><b>' + esc(e.k) + '</b>' + esc(e.v) + '</div>').join('') || '<div class="none">none</div>';
    }
    const now = b && b.nowNode();
    el('status').textContent = b ? ctx.nameOf(st.watch) + '    ' + (b.state || '') + '    ' + (now ? (NODES[now.type].titleOf ? NODES[now.type].titleOf(now) : NODES[now.type].title) : 'waiting') + '    '
      + Object.entries(b.flags()).map(([k, v]) => k + ' ' + v).join('    ') + (b.paused ? '    paused' : '') : '';
    el('prio').textContent = 'Priority  ' + states().map(p => p.name).join(' > ');
    el('pause').classList.toggle('on', !!b && b.paused); el('run').classList.toggle('on', !!b && !b.paused);
    for (const k of ['run', 'step', 'pause']) el(k).disabled = !b;
  }
  // Every picked creature running this graph: its rows for the box, newest first, each naming its creature.
  function logRows(n) {
    const out = [];
    for (const c of ctx.creatures()) if (c.brain && c.brain.graph === st.graph && c.brain.captured) for (const e of c.brain.logOf(n)) out.push({ who: ctx.nameOf(c.id), ago: c.brain.time - e.t, k: e.k, v: e.v });
    return out.sort((a, b) => a.ago - b.ago);
  }

  // ---- the side: states by priority, variables, functions (or the open function's inputs and outputs), events,
  // and the capture ----
  function drawSide() {
    const g = st.graph, b = brain(), side = el('side');
    let h = '';
    const head = (t, add) => '<div class="sh2">' + t + (add ? '<button data-add="' + add + '">+</button>' : '') + '</div>';
    if (st.page.kind === 'function') {
      for (const [label, list] of [['Inputs', 'ins'], ['Outputs', 'outs']]) {
        h += head(label, list);
        h += st.page[list].map(([name, t], i) => '<div class="row"><input data-io="' + list + '" data-i="' + i + '" value="' + esc(name) + '"><select data-iot="' + list + '" data-i="' + i + '">' + TYPES.concat(['any']).map(x => '<option' + (x === t ? ' selected' : '') + '>' + x + '</option>').join('') + '</select><button data-iodel="' + list + '" data-i="' + i + '">x</button></div>').join('');
      }
      h += '<div class="row"><button data-back>Back to the graph</button></div>';
    } else {
      h += head('States', 'state');
      h += states().map((p, i) => '<div class="row st' + (p === st.page ? ' on' : '') + '" data-page="' + esc(p.name) + '"><b>' + (i + 1) + '</b><span>' + esc(p.name) + '</span>'
        + (b && b.state === p.name ? '<i class="dot"></i>' : '') + (i ? '<button data-up="' + i + '">^</button>' : '') + (states().length > 1 ? '<button data-delpage="' + esc(p.name) + '">x</button>' : '') + '</div>').join('');
      h += head('Variables', 'var');
      const valueOf = v => esc(b && b.vars.has(v.name) ? shown(b.vars.get(v.name)) : shown(v.value));
      h += g.vars.map((v, i) => '<div class="row"><i class="d t-' + v.type.replace('/', '') + '"></i><input data-vname="' + i + '" value="' + esc(v.name) + '"><select data-vtype="' + i + '">' + TYPES.map(t => '<option' + (t === v.type ? ' selected' : '') + '>' + t + '</option>').join('') + '</select>'
        + '<span class="vv" title="' + valueOf(v) + '">' + valueOf(v) + '</span><button data-vdel="' + i + '">x</button></div>').join('');
      h += head('Functions', 'fn');
      h += fns().map(p => '<div class="row fn' + (p === st.page ? ' on' : '') + '" data-page="' + esc(p.name) + '"><i class="d fnd"></i><span>' + esc(p.name) + '</span><button data-delpage="' + esc(p.name) + '">x</button></div>').join('');
      h += head('Events', 'event');
      h += g.events.map((e, i) => '<div class="row"><i class="d evd"></i><input data-ev="' + i + '" value="' + esc(e) + '"><button data-evdel="' + i + '">x</button></div>').join('');
    }
    const picks = ctx.capture.picks();
    h += head('Capture', '') + '<div class="row cap"><span>' + picks.length + ' of ' + ctx.capture.max + (picks.length ? ': ' + picks.map(id => esc(ctx.nameOf(id))).join(', ') : '') + '</span></div>';
    h += picks.map(id => '<div class="row"><span>' + esc(ctx.nameOf(id)) + '</span><button data-drop="' + id + '">x</button></div>').join('');
    const warn = ctx.capture.warning();
    if (warn) h += '<div class="row warn">' + esc(warn) + '</div>';
    h += '<div class="row"><button data-pick' + (st.watch == null ? ' disabled' : '') + '>Pick watched</button><button data-clear>Clear</button><button data-dropall>Remove all</button></div>';
    side.innerHTML = h;
  }
  function drawTop() {
    const names = ctx.graphNames(); if (st.graph && !names.includes(st.graph.name)) names.push(st.graph.name);
    el('graph').innerHTML = names.map(n => '<option' + (st.graph && n === st.graph.name ? ' selected' : '') + '>' + esc(n) + '</option>').join('') + '<option value="+">+ New graph</option>';
    el('kind').value = st.graph ? st.graph.kind || '' : '';
    const mine = ctx.creatures().filter(c => c.brain && c.brain.graph === st.graph);
    if (st.watch != null && !mine.some(c => c.id === st.watch)) st.watch = null;
    if (st.watch == null && mine.length) st.watch = mine[0].id;
    el('watch').innerHTML = '<option value="">none</option>' + mine.map(c => '<option value="' + c.id + '"' + (c.id === st.watch ? ' selected' : '') + '>' + esc(ctx.nameOf(c.id)) + '</option>').join('');
    el('crumbs').textContent = st.graph ? st.graph.name + '  >  ' + (st.page.kind === 'function' ? 'Functions  >  ' : '') + st.page.name : '';
  }
  // The view moved first, so the wires are measured where the boxes are.
  function draw() { if (!st.on || !st.graph) return; drawTop(); drawSide(); applyView(); drawNodes(); }

  // ---- editing ----
  const node = id => st.page.nodes.find(n => n.id === id);
  function addNode(type, x, y, from) {
    const def = NODES[type]; if (!def) return null;
    const n = { id: newId(st.graph), type, x: Math.round(x), y: Math.round(y), set: {} };
    for (const s of def.set) if (s.def != null) n.set[s.key] = Array.isArray(s.def) ? s.def.slice() : s.def;
    if (type === 'callfn' && fns().length) n.set.fn = fns()[0].name;
    st.page.nodes.push(n);
    // From a dragged pin: joined to the first pin of the new box that fits.
    if (from) {
      const { ins, outs } = pinsOf(n, st.graph, st.page);
      if (from.side === 'out') { const p = ins.find(p => fits(from.t, p[1])); if (p) join([from.id, from.n], [n.id, p[0]]); }
      else { const p = outs.find(p => fits(p[1], from.t)); if (p) join([n.id, p[0]], [from.id, from.n]); }
    }
    st.sel = n.id; saveSoon(); drawNodes();
    return n;
  }
  // A wire out to in: an exec out leads one way, a value in takes one wire.
  function join(a, b) {
    const from = node(a[0]), to = node(b[0]); if (!from || !to || a[0] === b[0]) return false;
    const ta = (pinsOf(from, st.graph, st.page).outs.find(p => p[0] === a[1]) || [])[1], tb = (pinsOf(to, st.graph, st.page).ins.find(p => p[0] === b[1]) || [])[1];
    if (!ta || !tb || !fits(ta, tb)) return false;
    st.page.wires = st.page.wires.filter(w => !(ta === 'exec' ? w.from[0] === a[0] && w.from[1] === a[1] : w.to[0] === b[0] && w.to[1] === b[1]));
    st.page.wires.push({ from: a.slice(), to: b.slice() });
    saveSoon(); return true;
  }
  function dropNode(id) {
    const n = node(id); if (!n || NODES[n.type].fixed) return;
    st.page.nodes = st.page.nodes.filter(x => x !== n); st.page.wires = st.page.wires.filter(w => w.from[0] !== id && w.to[0] !== id);
    st.sel = null; saveSoon(); drawNodes();
  }
  // Play animation's +: another Play on the next layer up, put in after it.
  function moreLayer(n) {
    const box = boxOf(n.id), m = addNode('play', n.x, n.y + (box ? box.offsetHeight : 200) + 24);
    m.set.layer = Math.round(n.set.layer || 0) + 1; m.set.clip = n.set.clip;
    const after = st.page.wires.find(w => w.from[0] === n.id && w.from[1] === '');
    if (after) { st.page.wires = st.page.wires.filter(w => w !== after); st.page.wires.push({ from: [m.id, ''], to: after.to.slice() }); }
    st.page.wires.push({ from: [n.id, ''], to: [m.id, ''] });
    saveSoon(); drawNodes();
  }
  function setValue(n, key, raw, c) {
    const s = NODES[n.type].set.find(x => x.key === key); if (!s) return;
    if (c != null) { const pair = (n.set[key + ' clamp'] || s.clamp).slice(); pair[+c] = Number(raw) || 0; n.set[key + ' clamp'] = pair; }
    else if (s.type === 'number') { let v = Number(raw); if (!Number.isFinite(v)) v = s.def; if (s.min != null) v = Math.max(s.min, v); if (s.max != null) v = Math.min(s.max, v); if (s.whole) v = Math.round(v); n.set[key] = v; }
    else n.set[key] = raw;
    saveSoon();
    // Settings that change the pins (a variable, a function, how many ways) redraw the box and drop wires gone.
    if (['var', 'fn', 'steps', 'ways'].includes(key)) { tidy(); drawNodes(); }
  }
  function tidy() {
    for (const p of st.graph.pages) p.wires = p.wires.filter(w => {
      const a = p.nodes.find(n => n.id === w.from[0]), b = p.nodes.find(n => n.id === w.to[0]);
      return a && b && pinsOf(a, st.graph, p).outs.some(x => x[0] === w.from[1]) && pinsOf(b, st.graph, p).ins.some(x => x[0] === w.to[1]);
    });
  }
  const uniq = (base, taken) => { let n = 1, name = base; while (taken.includes(name)) name = base + ' ' + ++n; return name; };

  // ---- the mouse on the grid: pan, zoom, move boxes, wires from pins, the add menu ----
  let drag = null;
  const viewAt = e => { const v = cv.getBoundingClientRect(); return [(e.clientX - v.left - st.view.x) / st.view.z, (e.clientY - v.top - st.view.y) / st.view.z]; };
  cv.addEventListener('mousedown', e => {
    if (e.target.closest('.menu')) return;
    menu.hidden = true;
    const pin = e.target.closest('[data-pin]'), box = e.target.closest('.nd');
    if (pin && box) {
      e.preventDefault();
      const id = Number(box.dataset.id), side = pin.dataset.pin, n = pin.dataset.n, t = pin.dataset.t;
      if (e.button === 2 || e.altKey) { st.page.wires = st.page.wires.filter(w => !(side === 'out' ? w.from[0] === id && w.from[1] === n : w.to[0] === id && w.to[1] === n)); saveSoon(); drawWires(); return; }
      drag = { wire: { id, side, n, t }, at: pinAt(id, side, n) }; return;
    }
    if (box) {
      const id = Number(box.dataset.id);
      if (st.sel !== id) { st.sel = id; for (const b of nodesEl.querySelectorAll('.nd')) b.classList.toggle('sel', Number(b.dataset.id) === id); }
      if (e.target.closest('.nh') && e.button === 0) { e.preventDefault(); const n = node(id); drag = { box: n, x0: e.clientX, y0: e.clientY, nx: n.x, ny: n.y }; }
      return;
    }
    if (e.button === 2) return;
    st.sel = null; for (const b of nodesEl.querySelectorAll('.nd.sel')) b.classList.remove('sel');
    drag = { pan: true, x0: e.clientX, y0: e.clientY, vx: st.view.x, vy: st.view.y };
  });
  addEventListener('mousemove', e => {
    if (!drag || !st.on) return;
    if (drag.pan) { st.view.x = drag.vx + e.clientX - drag.x0; st.view.y = drag.vy + e.clientY - drag.y0; applyView(); }
    else if (drag.box) { drag.box.x = Math.round(drag.nx + (e.clientX - drag.x0) / st.view.z); drag.box.y = Math.round(drag.ny + (e.clientY - drag.y0) / st.view.z); const b = boxOf(drag.box.id); b.style.left = drag.box.x + 'px'; b.style.top = drag.box.y + 'px'; drawWires(); }
    else if (drag.wire) { const p = viewAt(e); drawWires(drag.wire.side === 'out' ? [drag.at, p] : [p, drag.at]); }
  });
  addEventListener('mouseup', e => {
    if (!drag || !st.on) return;
    const d = drag; drag = null;
    if (d.box) { saveSoon(); return; }
    if (!d.wire) return;
    const pin = e.target.closest && e.target.closest('[data-pin]'), box = e.target.closest && e.target.closest('.nd');
    if (pin && box && pin.dataset.pin !== d.wire.side) {
      const other = [Number(box.dataset.id), pin.dataset.n];
      if (d.wire.side === 'out') join([d.wire.id, d.wire.n], other); else join(other, [d.wire.id, d.wire.n]);
      drawWires(); return;
    }
    drawWires();
    if (!box && e.target.closest && e.target.closest('[data-a="cv"]')) openMenu(e, d.wire);
  });
  cv.addEventListener('wheel', e => {
    e.preventDefault();
    const v = cv.getBoundingClientRect(), mx = e.clientX - v.left, my = e.clientY - v.top, z = Math.max(0.3, Math.min(2, st.view.z * (e.deltaY < 0 ? 1.1 : 0.9)));
    st.view.x = mx - (mx - st.view.x) * z / st.view.z; st.view.y = my - (my - st.view.y) * z / st.view.z; st.view.z = z; applyView(); drawWires();
  }, { passive: false });
  cv.addEventListener('contextmenu', e => { e.preventDefault(); if (!e.target.closest('.nd')) openMenu(e, null); });
  cv.addEventListener('dblclick', e => { if (!e.target.closest('.nd') && !e.target.closest('.menu')) openMenu(e, null); });
  // The add menu: every node by group, the ones fitting a dragged pin only, narrowed by what is typed.
  function openMenu(e, from) {
    const v = cv.getBoundingClientRect();
    menu.hidden = false; menu.style.left = Math.min(e.clientX - v.left, v.width - 230) + 'px'; menu.style.top = Math.min(e.clientY - v.top, v.height - 300) + 'px';
    menu.dataset.at = JSON.stringify(viewAt(e)); menu.from = from;
    el('find').value = ''; listMenu(); el('find').focus();
  }
  function listMenu() {
    const q = el('find').value.trim().toLowerCase(), from = menu.from, page = st.page;
    const ok = type => {
      const def = NODES[type];
      if (def.fixed || (def.group === 'Functions' && type !== 'callfn') || (type === 'callfn' && !fns().length)) return false;
      if (q && !def.title.toLowerCase().includes(q) && !def.group.toLowerCase().includes(q)) return false;
      if (!from) return true;
      const p = pinsOf({ type, set: {} }, st.graph, page);
      return from.side === 'out' ? p.ins.some(x => fits(from.t, x[1])) : p.outs.some(x => fits(x[1], from.t));
    };
    el('list').innerHTML = GROUPS.map(g => { const ts = Object.keys(NODES).filter(t => NODES[t].group === g && ok(t)); return ts.length ? '<div class="mg">' + g + '</div>' + ts.map(t => '<div class="mi" data-type="' + t + '">' + esc(NODES[t].title) + '</div>').join('') : ''; }).join('');
  }
  el('find').addEventListener('input', listMenu);
  el('find').addEventListener('keydown', e => { if (e.code === 'Enter') { const first = el('list').querySelector('.mi'); if (first) first.click(); } if (e.code === 'Escape') { e.stopPropagation(); menu.hidden = true; } });
  el('list').addEventListener('click', e => { const it = e.target.closest('.mi'); if (!it) return; const at = JSON.parse(menu.dataset.at); menu.hidden = true; addNode(it.dataset.type, at[0], at[1], menu.from); });

  // ---- clicks and edits on the boxes and the side ----
  nodesEl.addEventListener('change', e => {
    const box = e.target.closest('.nd'); if (!box) return;
    const n = node(Number(box.dataset.id)), k = e.target.dataset.k; if (!n || k == null) return;
    setValue(n, k, e.target.value, e.target.dataset.c);
  });
  nodesEl.addEventListener('click', e => {
    const box = e.target.closest('.nd'); if (!box) return;
    const n = node(Number(box.dataset.id)); if (!n) return;
    if (e.target.closest('.yn')) { const k = e.target.dataset.k; n.set[k] = !(n.set[k] != null ? n.set[k] : NODES[n.type].set.find(s => s.key === k).def); saveSoon(); drawNodes(); }
    else if (e.target.dataset.limb) { const l = e.target.dataset.limb, off = (n.set.limbs || []).slice(); n.set.limbs = off.includes(l) ? off.filter(x => x !== l) : off.concat([l]); saveSoon(); drawNodes(); }
    else if (e.target.closest('[data-more]')) moreLayer(n);
    else if (e.target.closest('[data-cap]')) { n.capture = !n.capture; if (!n.capture) st.logOpen.delete(n.id); saveSoon(); drawNodes(); }
    else if (e.target.closest('[data-log]')) { if (st.logOpen.has(n.id)) st.logOpen.delete(n.id); else st.logOpen.add(n.id); drawNodes(); }
  });
  el('side').addEventListener('click', e => {
    const t = e.target, g = st.graph, d = t.dataset;
    if (d.add === 'state') newPage(g, 'state', uniq('State', states().map(p => p.name)));
    else if (d.add === 'fn') st.page = newPage(g, 'function', uniq('Function', fns().map(p => p.name)));
    else if (d.add === 'var') g.vars.push({ name: uniq('var', g.vars.map(v => v.name)), type: 'number', value: 0 });
    else if (d.add === 'event') g.events.push(uniq('Event', g.events));
    else if (d.add === 'ins' || d.add === 'outs') st.page[d.add].push([uniq(d.add === 'ins' ? 'in' : 'out', st.page[d.add].map(x => x[0])), 'number']);
    else if (d.iodel) { st.page[d.iodel].splice(+d.i, 1); tidy(); }
    else if (d.up) { const list = states(), i = +d.up, a = g.pages.indexOf(list[i - 1]), b = g.pages.indexOf(list[i]); [g.pages[a], g.pages[b]] = [g.pages[b], g.pages[a]]; }
    else if (d.delpage) { const p = g.pages.find(p => p.name === d.delpage); if (p && !(p.kind === 'state' && states().length < 2)) { g.pages = g.pages.filter(x => x !== p); if (st.page === p) st.page = states()[0]; } }
    else if (d.vdel) g.vars.splice(+d.vdel, 1);
    else if (d.evdel) g.events.splice(+d.evdel, 1);
    else if (t.closest('[data-back]')) st.page = states()[0];
    else if (t.closest('[data-page]') && !t.closest('button')) { st.page = g.pages.find(p => p.name === t.closest('[data-page]').dataset.page) || st.page; st.sel = null; }
    else if (d.drop) ctx.capture.drop(Number(d.drop));
    else if (t.closest('[data-pick]')) { if (st.watch != null) ctx.capture.pick(st.watch); }
    else if (t.closest('[data-clear]')) ctx.capture.clear();
    else if (t.closest('[data-dropall]')) ctx.capture.dropAll();
    else return;
    saveSoon(); draw();
  });
  el('side').addEventListener('change', e => {
    const t = e.target, g = st.graph, d = t.dataset;
    if (d.vname != null) { const v = g.vars[+d.vname], was = v.name, now = t.value.trim().slice(0, 40); if (now && !g.vars.some(x => x !== v && x.name === now)) { v.name = now; for (const p of g.pages) for (const n of p.nodes) { if (n.set.var === was) n.set.var = now; if (n.set.flag === was) n.set.flag = now; } } }
    else if (d.vtype != null) { const v = g.vars[+d.vtype]; v.type = t.value; v.value = t.value === 'list' ? [] : t.value === 'number' ? 0 : t.value === 'yes/no' ? false : t.value === 'text' ? '' : null; tidy(); }
    else if (d.ev != null) { const was = g.events[+d.ev], now = t.value.trim().slice(0, 40); if (now) { g.events[+d.ev] = now; for (const p of g.pages) for (const n of p.nodes) if (n.set.event === was) n.set.event = now; } }
    else if (d.io) { st.page[d.io][+d.i][0] = t.value.trim().slice(0, 30) || 'in'; tidy(); }
    else if (d.iot) { st.page[d.iot][+d.i][1] = t.value; tidy(); }
    else return;
    saveSoon(); draw();
  });
  // A state renamed by a double click on its row.
  el('side').addEventListener('dblclick', e => {
    const row = e.target.closest('[data-page]'); if (!row) return;
    const p = st.graph.pages.find(p => p.name === row.dataset.page); if (!p) return;
    const span = row.querySelector('span'), input = document.createElement('input'); input.value = p.name; span.replaceWith(input); input.focus(); input.select();
    const done = () => { const now = input.value.trim().slice(0, 40), was = p.name; if (now && !st.graph.pages.some(x => x !== p && x.name === now)) { p.name = now; for (const q of st.graph.pages) for (const n of q.nodes) { if (n.set.state === was) n.set.state = now; if (n.set.fn === was) n.set.fn = now; } saveSoon(); } draw(); };
    input.addEventListener('blur', done); input.addEventListener('keydown', ev => { if (ev.code === 'Enter') input.blur(); ev.stopPropagation(); });
  });
  root.addEventListener('change', e => {
    const a = e.target.dataset.a;
    if (a === 'graph') { if (e.target.value === '+') { const name = uniq('Graph', ctx.graphNames()); st.graph = newGraph(name, ''); st.page = st.graph.pages[0]; saveNow(); draw(); } else { saveNow(); load(e.target.value); } }
    else if (a === 'kind') { st.graph.kind = e.target.value; saveNow(); draw(); }
    else if (a === 'watch') { st.watch = e.target.value === '' ? null : Number(e.target.value); draw(); }
  });
  root.addEventListener('click', e => {
    const a = e.target.dataset && e.target.dataset.a, b = brain();
    if (a === 'run' && b) b.paused = false;
    else if (a === 'pause' && b) b.paused = true;
    else if (a === 'step' && b) { b.paused = true; b.step(); }
    else return;
    live();
  });
  root.addEventListener('mousedown', e => e.stopPropagation());
  root.addEventListener('keydown', e => e.stopPropagation());

  function open(name) {
    st.on = true; root.hidden = false; ctx.show(false);
    const then = () => draw();
    if (st.graph && (!name || name === st.graph.name)) then(); else load(name || ctx.graphNames()[0] || 'Graph', then);
  }
  function close() { if (!st.on) return; if (st.saveAt) saveNow(); st.on = false; root.hidden = true; tag.hidden = true; menu.hidden = true; ctx.show(true); }
  // Each frame: the live values a few times a second, the save after a pause, the tag over the watched creature.
  let liveAt = 0;
  function tick() {
    if (!st.on) return;
    if (st.saveAt && performance.now() > st.saveAt) saveNow();
    if (performance.now() - liveAt > 150) { liveAt = performance.now(); live(); if (!el('side').contains(document.activeElement)) drawSide(); }
    const b = brain(), at = b && ctx.project(st.watch);
    tag.hidden = !at;
    if (at) {
      const now = b.nowNode();
      tag.style.left = at[0] + 'px'; tag.style.top = at[1] + 'px';
      tag.innerHTML = '<b>' + esc(b.state || '') + '</b><span>' + esc(now ? (NODES[now.type].titleOf ? NODES[now.type].titleOf(now) : NODES[now.type].title) : 'waiting') + '</span><i>'
        + esc(Object.entries(b.flags()).slice(0, 4).map(([k, v]) => k + ' ' + v).join('   ')) + '</i>';
    }
  }
  return {
    get on() { return st.on; }, st, open, close, tick, draw,
    // For the self-test and her calls: a graph made from a plain object, boxes added and joined, a page opened.
    use(graph) { st.graph = graph; st.page = graph.pages[0]; st.sel = null; ctx.attach(graph); draw(); },
    add(type, x, y) { return addNode(type, x, y); }, join, page(name) { const p = st.graph.pages.find(p => p.name === name); if (p) { st.page = p; draw(); } return !!p; },
    watch(id) { st.watch = id; draw(); }, saveNow, box: boxOf, wireCount: () => wires.querySelectorAll('path').length,
    // The wires' points that fall inside a box (the ends' own boxes not counted near the ends), and the ends' distance
    // from their pins.
    wireFaults() {
      const out = [], paths = [...wires.querySelectorAll('path')], list = st.page.wires.filter(w => pinAt(w.from[0], 'out', w.from[1]) && pinAt(w.to[0], 'in', w.to[1]));
      paths.forEach((p, i) => {
        const w = list[i], a = pinAt(w.from[0], 'out', w.from[1]), b = pinAt(w.to[0], 'in', w.to[1]), L = p.getTotalLength(), s = p.getPointAtLength(0), e = p.getPointAtLength(L);
        if (Math.hypot(s.x - a[0], s.y - a[1]) > 1 || Math.hypot(e.x - b[0], e.y - b[1]) > 1) out.push('wire ' + w.from[0] + ' to ' + w.to[0] + ' not on its pins');
        for (let k = 1; k < 60; k++) {
          const q = p.getPointAtLength(L * k / 60);
          if (Math.hypot(q.x - a[0], q.y - a[1]) < 14 || Math.hypot(q.x - b[0], q.y - b[1]) < 14) continue;
          if (st.page.nodes.some(n => { const r = rectOf(n.id); return r && q.x > r[0] + 2 && q.x < r[2] - 2 && q.y > r[1] + 2 && q.y < r[3] - 2; })) { out.push('wire ' + w.from[0] + ' to ' + w.to[0] + ' under a box'); break; }
        }
      });
      return out;
    },
  };
}
