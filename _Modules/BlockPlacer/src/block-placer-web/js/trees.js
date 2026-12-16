// A planted tree grows one complete stage at a time. The planted sapling waits as itself, then its cell becomes a bare
// starter log. Leaves begin only after that, so no grown tree keeps a sapling hidden inside it.

export const STAGES = ['sapling', 'starter', 'young', 'grown', 'old'];
export const TREE_KINDS = {
  oak: { log: 'log', leaf: 'leaves', heights: [1, 3, 5, 8] },
  birch: { log: 'trunk_white', leaf: 'leaves_orange', heights: [1, 3, 5, 7] },
  pine: { log: 'trunk_pine', leaf: 'needles_pine', heights: [1, 4, 7, 10] },
  jungle: { log: 'trunk_jungle', leaf: 'leaves_jungle', heights: [1, 4, 7, 10] },
  acacia: { log: 'trunk_acacia', leaf: 'leaves_acacia', heights: [1, 3, 5, 7] }
};

function pick(seed) { let s = (seed >>> 0) || 1; return () => { s ^= s << 13; s >>>= 0; s ^= s >> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; }; }
function crown(at, r, wood, into) {
  const [cx, cy, cz] = at, reach = Math.ceil(r);
  for (let dx = -reach; dx <= reach; dx++) for (let dy = -1; dy <= reach; dy++) for (let dz = -reach; dz <= reach; dz++) {
    if (dx * dx + dz * dz + (dy * 1.4) * (dy * 1.4) > r * r + 0.5) continue;
    const k = (cx + dx) + ',' + (cy + dy) + ',' + (cz + dz); if (!wood.has(k)) into.set(k, [cx + dx, cy + dy, cz + dz]);
  }
}

// Cells are relative to the ground under the sapling. A starter is one log and no leaves.
export function treeShape(stage, seed, kind = 'oak') {
  const def = TREE_KINDS[kind] || TREE_KINDS.oak, r = pick(seed || 1), logs = [], leaves = new Map(), wood = new Set();
  const log = (x, y, z) => { const k = x + ',' + y + ',' + z; if (!wood.has(k)) { wood.add(k); logs.push([x, y, z]); } };
  if (stage === 'sapling') return { logs: [], leaves: [], plant: 'sapling', log: def.log, leaf: def.leaf };
  const n = Math.max(0, STAGES.indexOf(stage) - 1), tall = def.heights[Math.min(n, def.heights.length - 1)];
  if (stage === 'starter') log(0, 1, 0);
  else if (stage === 'young') { for (let y = 1; y <= tall; y++) log(0, y, 0); crown([0, tall, 0], 1.6, wood, leaves); }
  else if (stage === 'grown') {
    for (let y = 1; y <= tall; y++) log(0, y, 0);
    for (let dx = -2; dx <= 2; dx++) for (let dz = -2; dz <= 2; dz++) for (let dy = -1; dy <= 1; dy++) {
      if (Math.abs(dx) + Math.abs(dz) + Math.abs(dy) > 3 || (dx === 0 && dz === 0 && dy < 1)) continue;
      leaves.set(dx + ',' + (tall + dy) + ',' + dz, [dx, tall + dy, dz]);
    }
  } else {
    const thick = kind === 'jungle', base = thick ? [[0, 0], [1, 0], [0, 1], [1, 1]] : [[0, 0]];
    for (let y = 1; y <= tall; y++) for (const [x, z] of base) log(x, y, z);
    const ways = [[-1, 0], [1, 0], [0, -1], [0, 1]], first = ways[Math.floor(r() * ways.length)], ends = [];
    for (const [way, from] of [[first, Math.max(3, tall - 3)], [[-first[0], -first[1]], Math.max(4, tall - 2)]]) {
      let x = 0, z = 0, y = from;
      for (let step = 1; step <= 2; step++) { x += way[0]; z += way[1]; if (step > 1) y++; log(x, y, z); }
      ends.push([x, y + 1, z]);
    }
    crown([0, tall + 1, 0], kind === 'pine' ? 2.4 : 3, wood, leaves); for (const end of ends) crown(end, 1.9, wood, leaves);
  }
  for (const [k] of leaves) if (wood.has(k)) leaves.delete(k);
  return { logs, leaves: [...leaves.values()], plant: null, log: def.log, leaf: def.leaf };
}

// Each planted tree stores its next due wall-clock time. The queue only wakes a capped number of records every few
// seconds, and an overdue tree only changes while its area is near the player. Distant trees therefore cost no
// per-frame work and catch up one visible stage at a time when their area is visited again.
// New worlds begin with this editable profile. Each stage is [minimum, maximum] seconds and is rolled once when the
// plant enters it. A species or planted record may supply its own seconds, rate or light curve. Light curves are
// [logical light level, rate] points; null light is neutral until the world has a logical light value to supply.
export const TREE_GROWTH_DEFAULTS = Object.freeze({
  seconds: Object.freeze([Object.freeze([120, 300]), Object.freeze([360, 900]), Object.freeze([360, 900]), Object.freeze([360, 900])]),
  light: Object.freeze([Object.freeze([0, 0]), Object.freeze([15, 1])]),
  rate: 1, reach: 48, sky: 16, wake: 5, work: 32
});
export function makeGrowth(treesOf, name, put, initialRules, environmentAt) {
  let scanWait = 0, scan = null;
  const positive = (v, fallback) => Number.isFinite(Number(v)) && Number(v) > 0 ? Number(v) : fallback;
  const rangeOf = (v, fallback) => {
    const a = Array.isArray(v) ? v : [v, v], lo = positive(a[0], fallback[0]), hi = positive(a[1], fallback[1]);
    return [Math.min(lo, hi), Math.max(lo, hi)];
  };
  const curveOf = (v, fallback) => {
    if (!Array.isArray(v)) return fallback.map(p => p.slice());
    const out = v.filter(p => Array.isArray(p) && Number.isFinite(Number(p[0])) && Number.isFinite(Number(p[1]))).map(p => [Number(p[0]), Math.max(0, Number(p[1]))]).sort((a, b) => a[0] - b[0]);
    return out.length ? out : fallback.map(p => p.slice());
  };
  function normalRules(from) {
    const raw = from && typeof from === 'object' ? from : {}, times = Array.isArray(raw.seconds) ? raw.seconds : [raw.seconds];
    return {
      seconds: TREE_GROWTH_DEFAULTS.seconds.map((v, i) => rangeOf(times[i], v)), light: curveOf(raw.light, TREE_GROWTH_DEFAULTS.light),
      rate: positive(raw.rate, TREE_GROWTH_DEFAULTS.rate), reach: positive(raw.reach, TREE_GROWTH_DEFAULTS.reach),
      sky: positive(raw.sky, TREE_GROWTH_DEFAULTS.sky), wake: positive(raw.wake, TREE_GROWTH_DEFAULTS.wake), work: Math.max(1, Math.floor(positive(raw.work, TREE_GROWTH_DEFAULTS.work)))
    };
  }
  let rules = normalRules(initialRules);
  function secondsOf(t) {
    const def = TREE_KINDS[t.kind] || TREE_KINDS.oak, own = Array.isArray(t.seconds) ? t.seconds : [], kind = Array.isArray(def.seconds) ? def.seconds : [];
    return rangeOf(own[t.stage], rangeOf(kind[t.stage], rules.seconds[Math.min(t.stage, rules.seconds.length - 1)]));
  }
  function conditions(key, t) {
    if (typeof environmentAt !== 'function') return { rate: 1, light: null };
    const got = environmentAt(key, t), o = got && typeof got === 'object' ? got : { rate: got };
    return { rate: Number.isFinite(Number(o.rate)) ? Math.max(0, Number(o.rate)) : 1, light: Number.isFinite(Number(o.light)) ? Number(o.light) : null };
  }
  function lightRate(t, light) {
    if (light === null) return 1;
    const def = TREE_KINDS[t.kind] || TREE_KINDS.oak, curve = curveOf(t.light, curveOf(def.light, rules.light));
    if (light <= curve[0][0]) return curve[0][1];
    for (let i = 1; i < curve.length; i++) if (light <= curve[i][0]) {
      const a = curve[i - 1], b = curve[i], share = b[0] === a[0] ? 1 : (light - a[0]) / (b[0] - a[0]);
      return a[1] + (b[1] - a[1]) * share;
    }
    return curve[curve.length - 1][1];
  }
  function rateOf(key, t) {
    const def = TREE_KINDS[t.kind] || TREE_KINDS.oak, c = conditions(key, t);
    return positive(rules.rate, 1) * positive(def.rate, 1) * positive(t.rate, 1) * c.rate * lightRate(t, c.light);
  }
  function settle(t, now) {
    if (Number.isFinite(t.growthAt) && Number.isFinite(t.left) && t.growthRate > 0) t.left = Math.max(0, t.left - Math.max(0, now - t.growthAt) * t.growthRate / 1000);
    t.growthAt = now;
  }
  function plan(now, key, t, reroll) {
    settle(t, now);
    if (reroll || t.waitStage !== t.stage || !Number.isFinite(t.wait) || !Number.isFinite(t.left)) {
      const range = secondsOf(t), dice = pick(((t.seed >>> 0) ^ Math.imul(t.stage + 1, 2654435761)) >>> 0)();
      t.wait = range[0] + (range[1] - range[0]) * dice; t.left = t.wait; t.waitStage = t.stage;
    }
    t.growthRate = rateOf(key, t); t.growthAt = now;
    t.due = t.growthRate > 0 ? now + t.left * 1000 / t.growthRate : null;
    delete t.near;
  }
  function grow(key, t, now = Date.now()) {
    const [x, y, z] = key.split(',').map(Number), kind = TREE_KINDS[t.kind] ? t.kind : 'oak';
    const was = treeShape(STAGES[t.stage], t.seed, kind), here = name(x, y, z);
    if (here !== (t.stage ? was.log : 'sapling')) { treesOf().delete(key); return false; }
    const next = treeShape(STAGES[t.stage + 1], t.seed, kind), at = ([dx, dy, dz]) => [x + dx, y - 1 + dy, z + dz];
    const own = new Set(was.logs.concat(was.leaves).map(c => at(c).join(',')));
    for (const c of next.logs) { const p = at(c), n = name(...p); if (!own.has(p.join(',')) && n !== 'air' && n !== 'sapling' && n !== was.leaf) return false; }
    const keep = new Set(next.logs.concat(next.leaves).map(c => at(c).join(',')));
    for (const c of was.leaves) { const p = at(c); if (!keep.has(p.join(',')) && name(...p) === was.leaf) put(...p, null); }
    if (t.stage === 0) put(x, y, z, null);
    for (const c of next.logs) { const p = at(c); if (name(...p) !== next.log) put(...p, next.log); }
    for (const c of next.leaves) { const p = at(c); if (name(...p) === 'air') put(...p, next.leaf); }
    t.stage++; plan(now, key, t, true); return true;
  }
  return {
    plant(x, y, z, kind = 'oak', options) {
      const key = x + ',' + y + ',' + z;
      const t = { stage: 0, kind: TREE_KINDS[kind] ? kind : 'oak', seed: (Math.imul(x, 73856093) ^ Math.imul(y, 19349663) ^ Math.imul(z, 83492791)) >>> 0 || 1 };
      if (options && Number.isFinite(Number(options.rate)) && Number(options.rate) > 0) t.rate = Number(options.rate);
      if (options && Array.isArray(options.seconds)) t.seconds = options.seconds.map(v => Array.isArray(v) ? v.map(Number) : Number(v));
      if (options && Array.isArray(options.light)) t.light = options.light.map(p => p.slice());
      treesOf().set(key, t); plan(Date.now(), key, t, true);
    },
    grow(key) { const t = treesOf().get(key); return !!t && t.stage + 1 < STAGES.length && grow(key, t); },
    rate(key, value) {
      const t = treesOf().get(key); if (!t) return null;
      if (value !== undefined) { const now = Date.now(); settle(t, now); t.rate = positive(value, 1); plan(now, key, t, false); }
      return rateOf(key, t);
    },
    wake(key) { const t = treesOf().get(key); if (!t) return false; plan(Date.now(), key, t, false); return true; },
    conditions(key) { const t = treesOf().get(key); return t ? Object.assign(conditions(key, t), { rate: rateOf(key, t) }) : null; },
    rules(set, replace = false) {
      if (set && typeof set === 'object') {
        const now = Date.now(); for (const t of treesOf().values()) settle(t, now);
        rules = normalRules(replace ? set : Object.assign({}, rules, set));
        for (const [key, t] of treesOf()) if (t.stage + 1 < STAGES.length) plan(now, key, t, false);
        scan = null; scanWait = 0;
      }
      return { seconds: rules.seconds.map(r => r.slice()), light: rules.light.map(p => p.slice()), rate: rules.rate, reach: rules.reach, sky: rules.sky, wake: rules.wake, work: rules.work };
    },
    tick(dt, at) {
      scanWait -= dt; if (scanWait > 0) return;
      scanWait = rules.wake; if (!scan) scan = treesOf().entries();
      const now = Date.now();
      for (let n = 0; n < rules.work; n++) {
        const next = scan.next(); if (next.done) { scan = null; break; }
        const [key, t] = next.value;
        if (!t || t.stage + 1 >= STAGES.length) continue;
        if (t.waitStage !== t.stage || !Number.isFinite(t.wait) || !Number.isFinite(t.left)) { plan(now, key, t, true); continue; }
        if (t.due === null) continue;
        if (!Number.isFinite(t.due)) { plan(now, key, t, false); continue; }
        if (now < t.due) continue;
        const [x, y, z] = key.split(',').map(Number);
        if (Math.abs(x - at.x) > rules.reach || Math.abs(z - at.z) > rules.reach || Math.abs(y - at.y) > rules.reach) continue;
        plan(now, key, t, false);
        if (t.due === null || t.left > 1e-6) continue;
        if (!grow(key, t, now) && treesOf().has(key)) { t.left = t.wait; plan(now, key, t, false); }
      }
    }
  };
}
