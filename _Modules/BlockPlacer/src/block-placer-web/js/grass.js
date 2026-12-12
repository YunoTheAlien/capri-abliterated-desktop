// Grass that can spread: only grass touching dirt it could take. A chunk is looked through once the player stays near
// it, and a block change adds what is beside it, all on one queue worked a few a step; one number a cell, with when
// it began. Chunks the player has left pause; waking, each of their cells is queued with the time it missed.
import { AIR, CHUNK } from './world.js';

const OFF = 32768, SPAN = 65536;
export const pack = (x, y, z) => ((x + OFF) * SPAN + (z + OFF)) * SPAN + (y + OFF);
export const unpack = k => [Math.floor(k / SPAN / SPAN) - OFF, k % SPAN - OFF, Math.floor(k / SPAN) % SPAN - OFF];
// Cells checked and changes heard a step, grass cells of a chunk looked at a step, the seconds grass takes to grow; the
// seconds the player stays, within how many chunks, under what speed (blocks a second), before chunks wake.
export const GRASS = { cap: 64, look: 256, grown: 600, stay: 3, near: 2, slow: 8 };

// worldOf gives the world in use; a new world starts over. catchUp(cell, seconds), when given, hears each cell of a
// waking chunk and the time it missed as its turn on the queue comes; a cell ticks again only after that.
export function makeGrass(worldOf, opts, catchUp) {
  const o = Object.assign({}, GRASS, opts || {});
  const cells = new Map(), byChunk = new Map(), pending = new Map(), fresh = new Set(), catching = new Set();
  const chunks = [], looked = new Set(), stayed = new Map(), awake = new Set(), paused = new Map();
  let last = null, seen = 0, work = 0, checked = 0, head = 0, at = 0, grassId = -1, dirtId = -1, clockWas = null, where = null;
  const chunkOf = k => { const [x, y, z] = unpack(k); return last.key(Math.floor(x / CHUNK), Math.floor(y / CHUNK), Math.floor(z / CHUNK)); };
  const put = (k, t) => { cells.set(k, t); const c = chunkOf(k); if (!byChunk.has(c)) byChunk.set(c, new Set()); byChunk.get(c).add(k); };
  const drop = k => { if (!cells.delete(k)) return; const c = chunkOf(k), s = byChunk.get(c); if (s) { s.delete(k); if (!s.size) byChunk.delete(c); } };
  // One ordered queue: a cell to check, with the seconds it missed while paused (0 for none).
  const queue = (k, missed) => pending.set(k, Math.max(pending.get(k) || 0, missed || 0));
  // A cell as it stands, never making a chunk: -1 where none is made yet.
  const peek = (x, y, z) => { const w = last.where(x, y, z), c = last.chunks.get(last.key(w.cx, w.cy, w.cz)); return c ? c[w.i] : -1; };
  const open = id => id === AIR || id === -1 || !!last.blocks.list[id].plant;
  // Dirt beside it, a step up or down, with nothing solid on top.
  function canSpread(x, y, z) {
    for (const [dx, dz] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) for (let dy = -1; dy <= 1; dy++)
      if (peek(x + dx, y + dy, z + dz) === dirtId && open(peek(x + dx, y + dy + 1, z + dz))) return true;
    return false;
  }
  function attach() {
    last = worldOf(); seen = last.changed.length; cells.clear(); byChunk.clear(); pending.clear(); fresh.clear(); catching.clear();
    grassId = (last.blocks.byName.grass || { id: -2 }).id; dirtId = (last.blocks.byName.dirt || { id: -2 }).id;
    chunks.length = 0; head = 0; at = 0; looked.clear(); stayed.clear(); awake.clear(); paused.clear(); clockWas = null; where = null;
    last.onChunk = k => looked.delete(k);
  }
  // The chunks round the player: at speed, flying or jumping far, none stay; staying, each near one wakes after its
  // stay, looked through the first time and caught up on the time it was paused; those left behind pause.
  function watch(clock, p) {
    const dt = clockWas === null ? 0 : Math.max(0, clock - clockWas), moved = where && dt > 0 ? Math.hypot(p.x - where.x, p.z - where.z) / dt : 0;
    clockWas = clock; where = { x: p.x, z: p.z };
    const pcx = Math.floor(p.x / CHUNK), pcy = Math.floor(p.y / CHUNK), pcz = Math.floor(p.z / CHUNK), near = new Set();
    for (let dx = -o.near; dx <= o.near; dx++) for (let dz = -o.near; dz <= o.near; dz++) for (let dy = -1; dy <= 1; dy++) near.add(last.key(pcx + dx, pcy + dy, pcz + dz));
    for (const k of awake) if (!near.has(k)) { awake.delete(k); paused.set(k, clock); }
    for (const k of stayed.keys()) if (!near.has(k)) stayed.delete(k);
    if (p.flying || moved > o.slow) { stayed.clear(); return; }
    for (const k of near) {
      if (awake.has(k) || !last.chunks.has(k)) continue;
      const s = stayed.has(k) ? stayed.get(k) + dt : 0;
      if (s < o.stay) { stayed.set(k, s); continue; }
      stayed.delete(k); awake.add(k);
      if (!looked.has(k)) { looked.add(k); chunks.push(k); }
      if (paused.has(k)) { const missed = clock - paused.get(k); paused.delete(k); for (const c of byChunk.get(k) || []) { queue(c, missed); catching.add(c); } }
    }
  }
  // A change can only matter to grass within a step of it, or beside the cell under it.
  function heard(c) {
    for (let dx = -1; dx <= 1; dx++) for (let dz = -1; dz <= 1; dz++) for (let dy = -2; dy <= 1; dy++) queue(pack(c.x + dx, c.y + dy, c.z + dz));
    if (c.now === grassId) fresh.add(pack(c.x, c.y, c.z));
  }
  // Part of the front chunk looked through, grass found by the array's own search: grass that can spread is queued.
  function look() {
    let n = 0;
    while (head < chunks.length && n < o.look) {
      const k = chunks[head], c = last.chunks.get(k), [cx, cy, cz] = k.split(',').map(Number);
      while (c && n < o.look) {
        const i = c.indexOf(grassId, at);
        if (i < 0) { at = c.length; break; }
        at = i + 1; n++;
        const x = cx * CHUNK + i % CHUNK, z = cz * CHUNK + Math.floor(i / CHUNK) % CHUNK, y = cy * CHUNK + Math.floor(i / (CHUNK * CHUNK));
        if (canSpread(x, y, z)) queue(pack(x, y, z));
      }
      if (!c || at >= c.length) { head++; at = 0; n++; }
    }
    if (head === chunks.length) { chunks.length = 0; head = 0; }
    return n;
  }
  return {
    // One step: the chunks round the player (p: x, y, z and flying), changes heard, part of a chunk looked through, then
    // queued cells worked, each up to its cap: a cell's missed time heard first, then whether it can still spread.
    step(clock, p) {
      if (worldOf() !== last) attach();
      if (p) watch(clock, p);
      const changed = last.changed;
      work = 0;
      for (let n = 0; seen < changed.length && n < o.cap; seen++, n++) heard(changed[seen]);
      work += look();
      checked = 0;
      for (const [k, missed] of pending) {
        if (checked >= o.cap) break;
        pending.delete(k); checked++;
        if (missed > 0 && catchUp && cells.has(k)) catchUp(k, missed);
        catching.delete(k);
        const [x, y, z] = unpack(k);
        if (peek(x, y, z) === grassId && canSpread(x, y, z)) { if (fresh.has(k)) put(k, clock); else if (!cells.has(k)) put(k, -Infinity); }
        else drop(k);
        fresh.delete(k);
      }
      work += checked;
      return work;
    },
    // How grown a cell's grass is, 0 to 1; grass outside the set counts as grown.
    age(x, y, z, clock) { const t = cells.get(pack(x, y, z)); return t === undefined ? 1 : Math.min(1, Math.max(0, (clock - t) / o.grown)); },
    has: (x, y, z) => cells.has(pack(x, y, z)),
    // In the set, its chunk awake and the cell caught up, so it may tick.
    ready: (x, y, z) => { const k = pack(x, y, z); return cells.has(k) && !catching.has(k) && awake.has(chunkOf(k)); },
    awake: k => awake.has(k),
    size: () => cells.size,
    waiting: () => pending.size + (last ? last.changed.length - seen + chunks.length - head : 0),
    work: () => work,
    checked: () => checked,
    // Kept in a save as each cell and how long it has grown, grown ones as the whole time.
    save(clock) { return [...cells].map(([k, t]) => [k, Math.min(o.grown, clock - t)]); },
    load(list, clock) {
      attach();
      for (const one of Array.isArray(list) ? list : []) if (Array.isArray(one) && Number.isFinite(one[0]) && Number.isFinite(one[1])) put(one[0], clock - one[1]);
    },
    reset() { attach(); }
  };
}

// For the self-test: on a flat world, grass beside dirt joins, grass inside a patch never does, a still world costs
// nothing once settled, a covered edge leaves, a save keeps the set; the time a step takes, measured.
export function grassChecks(World, blocks) {
  const wrong = [], world = new World(1, blocks, { flat: true });
  const set = (x, y, z, n) => world.set(x, y, z, blocks.byName[n].id, 'test');
  const g = makeGrass(() => world, { cap: 16 });
  let clock = 0;
  const settle = () => { let steps = 0; do { g.step(clock); clock += 0.05; steps++; } while (g.waiting() && steps < 5000); return steps; };
  settle();
  for (let x = -2; x <= 2; x++) for (let z = -2; z <= 2; z++) set(x, 5, z, 'grass');
  for (let z = -2; z <= 2; z++) set(3, 5, z, 'dirt');
  settle();
  if (g.size() !== 5 || !g.has(2, 5, 0) || g.has(0, 5, 0)) wrong.push('grass beside dirt: ' + g.size() + ' in the set');
  if (g.age(2, 5, 0, clock) > 0.1 || g.age(0, 5, 0, clock) !== 1) wrong.push('new grass grown ' + g.age(2, 5, 0, clock));
  let idle = 0;
  for (let i = 0; i < 200; i++) { idle += g.step(clock); clock += 0.05; }
  if (idle) wrong.push('a still world did ' + idle + ' grass work');
  const saved = g.save(clock), again = makeGrass(() => world);
  again.load(saved, 0);
  if (again.size() !== 5 || Math.abs(again.age(2, 5, 0, 0) - g.age(2, 5, 0, clock)) > 1e-6) wrong.push('a save kept ' + again.size() + ' grown ' + again.age(2, 5, 0, 0));
  for (let z = -2; z <= 2; z++) set(3, 6, z, 'stone');
  settle();
  if (g.size() !== 0) wrong.push('covered dirt left ' + g.size() + ' grass in the set');
  // A fly-over at speed, and one in flight, queue nothing; standing a while near grass edges wakes them and finds them.
  // These, on a world of their own.
  const roam = new World(2, blocks, { flat: true }), put = (x, y, z, n) => roam.set(x, y, z, blocks.byName[n].id, 'test');
  for (let x = 0; x < 6; x++) for (let z = 0; z < 4; z++) put(200 + x, 5, 200 + z, x === 5 ? 'dirt' : 'grass');
  const over = makeGrass(() => roam);
  for (let k = 0, x = 120; x < 280; x += 1, k++) { over.step(k * 0.05, { x, y: 6, z: 201, flying: false }); }
  for (let k = 0; k < 200; k++) over.step(10 + k * 0.05, { x: 202, y: 6, z: 201, flying: true });
  if (over.size() || over.waiting()) wrong.push('a fly-over queued ' + over.waiting() + ' and found ' + over.size());
  for (let k = 0; k < 400; k++) over.step(20 + k * 0.05, { x: 202, y: 6, z: 201, flying: false });
  if (over.size() !== 4) wrong.push('standing near grass edges found ' + over.size());
  // Left a while and back: the chunk wakes with the time it missed, its grass as grown as grass that never paused.
  const missed = [], left = makeGrass(() => roam, null, (k, s) => missed.push(s)), stays = makeGrass(() => roam), here = { x: 202, y: 6, z: 201 };
  let tick = 0;
  for (; tick < 200; tick++) { left.step(tick * 0.05, here); stays.step(tick * 0.05, here); }
  for (let z = 0; z < 4; z++) put(204, 5, 200 + z, 'dirt');
  for (let z = 0; z < 4; z++) put(204, 5, 200 + z, 'grass');
  for (; tick < 400; tick++) { left.step(tick * 0.05, here); stays.step(tick * 0.05, here); }
  left.step(tick * 0.05, { x: 202, y: 6, z: 201, flying: true });
  left.step(tick * 0.05 + 0.05, { x: 900, y: 6, z: 900 });
  const back = tick * 0.05 + 300;
  for (let k = 0; k < 100; k++) { left.step(back + k * 0.05, here); stays.step(back + k * 0.05, here); }
  const now = back + 5, apart = Math.abs(left.age(204, 5, 201, now) - stays.age(204, 5, 201, now));
  if (!missed.length || missed.some(s => Math.abs(s - 300) > 5) || apart > 1e-6) wrong.push('caught up after a while away: missed ' + missed.join() + ' s, grown apart by ' + apart);
  // Many chunks waking at once: their cells caught up in turn, never more a step than the cap, ticking only after.
  for (let cx = 0; cx < 3; cx++) for (let cz = 0; cz < 3; cz++) for (let z = 0; z < 12; z++) { put(480 + cx * 16, 5, 480 + cz * 16 + z, 'grass'); put(481 + cx * 16, 5, 480 + cz * 16 + z, 'dirt'); }
  let worst = 0, early = 0;
  const heard = new Set(), many = makeGrass(() => roam, { cap: 16 }, k => heard.add(k)), mid = { x: 497, y: 6, z: 497 }, edges = [];
  for (let cx = 0; cx < 3; cx++) for (let cz = 0; cz < 3; cz++) for (let z = 0; z < 12; z++) edges.push([480 + cx * 16, 5, 480 + cz * 16 + z]);
  for (let k = 0; k < 200; k++) many.step(k * 0.05, mid);
  const found = many.size();
  many.step(10, { x: 5000, y: 6, z: 5000 });
  for (let k = 0; k < 200; k++) {
    many.step(100 + k * 0.05, mid); worst = Math.max(worst, many.checked());
    for (const [x, y, z] of edges) if (many.ready(x, y, z) && !heard.has(pack(x, y, z))) early++;
  }
  if (found !== 108 || heard.size !== found || worst > 16 || early) wrong.push('many chunks waking: ' + found + ' found, ' + heard.size + ' caught up, ' + worst + ' worked in a step, ' + early + ' ticking before their turn');
  // The cost: a wide field laid at once, then each step at its caps until it settles.
  const big = makeGrass(() => world);
  big.step(clock);
  for (let x = 100; x < 164; x++) for (let z = 100; z < 164; z++) set(x, 5, z, (x + z) % 7 ? 'grass' : 'dirt');
  let steps = 0, most = 0, total = 0;
  do { const t0 = performance.now(); big.step(clock); const took = performance.now() - t0; total += took; most = Math.max(most, took); steps++; } while (big.waiting() && steps < 100000);
  return { wrong, cost: 'grass step ' + (total / steps).toFixed(3) + ' ms mean, ' + most.toFixed(3) + ' ms most, caps ' + GRASS.cap + ' and ' + GRASS.look + ', ' + steps + ' steps to settle ' + big.size() + ' edge cells of 4096 laid' };
}
