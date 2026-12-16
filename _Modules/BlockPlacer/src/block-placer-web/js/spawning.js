// Creatures in the world: zones 150 blocks square, each rolling a few creatures from its ground, big kinds on a grid
// that keeps them at least 900 apart, bosses rarer still and only at their own den. Every zone rerolls a day after its
// last roll; a creature gone leaves its spot empty for 10 to 40 minutes. One list ordered by when each zone is next due.
import { SEA, SNOW, rng } from './world.js';

export const SPAWN = {
  zone: 150, bigCell: 1800, bigGap: 900, bossCell: 5400, bossGap: 2700, bigOdds: 0.7, bossOdds: 0.2, denOdds: 0.12,
  small: [1, 3], denSmall: [2, 4], smallMost: 12, spreadSmall: 4, spreadBig: 8, still: 320, side: 160, ahead: 480, live: 176, away: 224, led: 260, moving: 1.5,
  reroll: 24 * 3600e3, refillMin: 10 * 60e3, refillMax: 40 * 60e3, every: 0.5, makeEach: 2, fishStock: 10, keepZones: 4000
};

// Each kind: its size (s small, b big, x boss), the ground it lives on, how common among its neighbours, and the den
// it only comes from. Bosses come only from their own den, on the boss grid.
const K = (size, lands, weight, den) => ({ size, lands, weight, den: den || null });
const DINO = ['warm', 'jungle', 'meadow'];
export const KINDS = {
  spider: K('s', ['woods', 'meadow', 'desert', 'jungle', 'warm'], 3), chicken: K('s', ['meadow', 'warm'], 4),
  fox: K('s', ['meadow', 'woods', 'pines', 'frost'], 3), ferret: K('s', ['meadow', 'woods'], 2), crab: K('s', ['shore'], 4),
  cerbear: K('s', ['pines', 'woods', 'frost'], 1), raptor: K('s', ['warm', 'jungle', 'desert'], 2), crested: K('s', ['jungle', 'woods', 'warm'], 1),
  flyer: K('s', ['shore', 'warm'], 1), shadowStalker: K('s', ['woods', 'pines'], 1), splitSlime: K('s', ['jungle', 'woods', 'shore'], 1),
  zoog: K('s', ['woods'], 1),
  trex: K('b', DINO, 1), sailBack: K('b', ['desert', 'warm'], 1), clubTail: K('b', ['warm', 'meadow'], 3), threeHorn: K('b', ['meadow', 'warm'], 3),
  platedBack: K('b', ['woods', 'meadow'], 3), longNeck: K('b', ['jungle', 'woods', 'meadow'], 3),
  crystalRaptor: K('s', [], 3, 'grove'), crystalCrested: K('s', [], 2, 'grove'), crystalFlyer: K('s', [], 2, 'grove'),
  crystalRex: K('b', [], 2, 'grove'), crystalSailBack: K('b', [], 1, 'grove'), crystalClubTail: K('b', [], 1, 'grove'),
  crystalThreeHorn: K('b', [], 1, 'grove'), crystalPlatedBack: K('b', [], 1, 'grove'), crystalLongNeck: K('b', [], 1, 'grove'),
  imp: K('s', [], 3, 'scar'), hellhound: K('s', [], 3, 'scar'), demonBoar: K('s', [], 2, 'scar'), emberWisp: K('s', [], 2, 'scar'),
  boneCrawler: K('s', [], 2, 'scar'), wingedFiend: K('s', [], 1, 'scar'), hornedBrute: K('b', [], 2, 'scar'), gargoyle: K('s', [], 2, 'ruin'),
  hornedColossus: K('x', [], 1, 'scar'), ashDrake: K('x', [], 1, 'scar'), broodMother: K('x', [], 1, 'scar'), abyssSerpent: K('x', [], 1, 'sunken'),
  deepOne: K('s', [], 4, 'sunken'), dagon: K('b', [], 2, 'sunken'), starSpawn: K('b', [], 1, 'sunken'), cthulhu: K('x', [], 1, 'sunken'),
  ghoul: K('s', [], 3, 'ruin'), ghast: K('s', [], 2, 'ruin'), haunter: K('s', [], 1, 'ruin'), brownJenkin: K('s', [], 2, 'ruin'),
  festivalFlyer: K('s', [], 1, 'ruin'), nightGaunt: K('s', [], 2, 'ruin'), caveBeast: K('s', [], 1, 'ruin'), dunwichHorror: K('b', [], 1, 'ruin'),
  gug: K('b', [], 1, 'ruin'), moonBeast: K('b', [], 1, 'ruin'), greatRace: K('b', [], 1, 'ruin'), flyingPolyp: K('b', [], 1, 'ruin'),
  yogSothoth: K('x', [], 1, 'ruin'), miGo: K('s', [], 2, 'iceRuin'), elderThing: K('s', [], 2, 'iceRuin'), penguinKing: K('s', [], 3, 'iceRuin'),
  shoggoth: K('b', [], 1, 'iceRuin'), colourOutOfSpace: K('b', [], 1, 'blight')
};

// How a kind keeps company on the surface: its word and the fewest and most of a group that walks with its leader.
// A kind not named here lives alone; den kinds keep their den's own count.
export const COMPANY = {
  crab: ['group', 3, 6], chicken: ['group', 3, 6], ferret: ['group', 2, 3], splitSlime: ['group', 2, 3], flyer: ['flock', 3, 5],
  raptor: ['pack', 3, 5], crested: ['pack', 2, 4],
  threeHorn: ['herd', 3, 5], longNeck: ['herd', 3, 5], clubTail: ['herd', 2, 4], platedBack: ['herd', 2, 4]
};
export const companyOf = kind => (COMPANY[kind] ? COMPANY[kind][0] : 'alone');
// Each ground's life: how many small groups a zone rolls, the most small creatures it holds, and how likely each way of
// keeping company is there; herds on open plains and savanna, packs at forest edges and in jungle, crabs on beaches.
export const BIOME_LIFE = {
  meadow: { small: [2, 4], most: 12, herd: 1.5, pack: 0.3, group: 1, flock: 0.4, alone: 1 },
  warm: { small: [2, 3], most: 10, herd: 1.5, pack: 1, group: 0.8, flock: 0.8, alone: 1 },
  jungle: { small: [2, 4], most: 12, herd: 0.4, pack: 1.5, group: 1, flock: 0.5, alone: 1 },
  woods: { small: [1, 3], most: 10, herd: 0.3, pack: 1, group: 1, flock: 0.3, alone: 1 },
  pines: { small: [1, 2], most: 6, herd: 0, pack: 0.4, group: 0.6, flock: 0, alone: 1 },
  desert: { small: [0, 2], most: 5, herd: 0, pack: 1, group: 0.5, flock: 0.3, alone: 1 },
  shore: { small: [1, 3], most: 10, herd: 0, pack: 0, group: 1.5, flock: 1, alone: 0.6 },
  frost: { small: [0, 2], most: 4, herd: 0, pack: 0, group: 0.3, flock: 0, alone: 1 },
  snow: { small: [0, 1], most: 3, herd: 0, pack: 0, group: 0, flock: 0, alone: 1 }
};
const LIFE_ELSE = { small: [1, 3], most: 10, herd: 1, pack: 1, group: 1, flock: 1, alone: 1 };
export const lifeOf = land => BIOME_LIFE[land] || LIFE_ELSE;
// A kind's weight on a ground: its own weight times how likely its way of keeping company is there.
export const weightOn = (kind, land) => KINDS[kind].weight * (lifeOf(land)[companyOf(kind)] ?? 1);
// The eldritch kinds, kept for the world under the ground: never rolled on the surface, nor their dens.
export const UNDER = new Set(['zoog', 'deepOne', 'dagon', 'starSpawn', 'cthulhu', 'abyssSerpent', 'ghoul', 'ghast', 'haunter', 'brownJenkin', 'festivalFlyer',
  'nightGaunt', 'caveBeast', 'dunwichHorror', 'gug', 'moonBeast', 'greatRace', 'flyingPolyp', 'yogSothoth', 'miGo', 'elderThing', 'penguinKing', 'shoggoth', 'colourOutOfSpace']);

// Dens: built once from the world's own blocks where a den zone's middle has the ground for it; horrors have their own.
export const DENS = {
  scar: { lands: ['desert', 'warm'], weight: 2 }, ruin: { lands: ['meadow', 'woods', 'warm', 'desert', 'pines'], weight: 3 },
  sunken: { lands: ['shore'], weight: 3, under: true }, iceRuin: { lands: ['snow', 'frost'], weight: 3, under: true }, grove: { lands: ['pines', 'frost', 'woods', 'meadow'], weight: 1 },
  blight: { lands: ['meadow', 'woods'], weight: 1, under: true }
};

// Fish by the water they live in and how warm it is: catches come from the zone's stock, the zone's roll favouring two.
const F = (label, waters, temps, weight, body, belly, mark) => ({ label, waters, temps, weight, body, belly, mark });
export const FISH_TYPES = {
  cod: F('Cod', ['sea', 'kelp', 'deep'], ['cold', 'mild'], 3, '#8a8a5c', '#e4e0c8', 'spots'),
  herring: F('Herring', ['sea', 'kelp'], ['cold', 'mild'], 3, '#5d7f9a', '#e8eef2', 'none'),
  mackerel: F('Mackerel', ['sea', 'shallows'], ['mild', 'warm'], 3, '#2f7a6a', '#e8eef0', 'stripes'),
  tuna: F('Tuna', ['deep'], ['mild', 'warm'], 2, '#2b3e66', '#c8ccd4', 'none'),
  anglerfish: F('Anglerfish', ['deep'], ['cold', 'mild', 'warm'], 1, '#4a3a34', '#6e5a50', 'lure'),
  clownfish: F('Clownfish', ['reef'], ['warm'], 3, '#f07a1e', '#f4a050', 'bands'),
  parrotfish: F('Parrotfish', ['reef'], ['warm'], 2, '#3cb8a0', '#8ad8c4', 'spots'),
  pufferfish: F('Pufferfish', ['reef', 'sea'], ['warm'], 1, '#d8c060', '#f4ecc0', 'spots'),
  salmon: F('Salmon', ['shallows', 'kelp'], ['cold'], 3, '#8a96a4', '#f08a6a', 'spots'),
  trout: F('Trout', ['shallows', 'pond'], ['cold', 'mild'], 3, '#6e8a5a', '#e8c8b0', 'spots'),
  carp: F('Carp', ['pond', 'shallows'], ['mild', 'warm'], 3, '#b0863a', '#e8d090', 'none'),
  perch: F('Perch', ['shallows', 'pond'], ['mild'], 2, '#7a9a3a', '#e8e0a0', 'bands'),
  catfish: F('Catfish', ['shallows', 'pond'], ['mild', 'warm'], 2, '#5a5048', '#b8aa98', 'whiskers'),
  pike: F('Pike', ['kelp', 'pond'], ['cold', 'mild'], 2, '#4e6a3a', '#d8dcb0', 'spots'),
  eel: F('Eel', ['kelp', 'shallows'], ['mild', 'warm'], 1, '#3a3a2a', '#8a8a60', 'none'),
  icefish: F('Icefish', ['icewater'], ['cold'], 3, '#c8dce8', '#f4f8fc', 'none')
};
export const fishItem = type => 'fish_' + type;

// The ground a column is: water kinds by depth and bed, land kinds by skin, cold and heat (a biome, where the world
// gives one, decides first).
export function habitatOf(world, x, z) {
  const c = world.column(x, z), top = c.top, hot = c.hot || 0;
  if (top < SEA) {
    const depth = SEA - top;
    if (c.iced || hot < -0.45) return 'icewater';
    if (depth > 8) return 'deep';
    if (/^coral/.test(c.skin || '')) return 'reef';
    if (c.grows && c.grows.block === 'kelp') return 'kelp';
    return depth <= 2 ? (c.lily || c.skin === 'clay' ? 'pond' : 'shallows') : 'sea';
  }
  const b = c.biome, skin = c.skin || '';
  if (skin === 'snow' || skin === 'ice' || b === 'frozen') return 'snow';
  if (c.frost || skin === 'stone_snow' || /^permafrost/.test(skin)) return 'frost';
  if (skin === 'redsand' || b === 'desert') return 'desert';
  if (top === SEA && (skin === 'sand' || skin === 'clay')) return 'shore';
  if (c.cool || b === 'cool' || (top >= SNOW - 8 && top < SNOW - 3 && !c.dry)) return 'pines';
  if (b === 'rainforest') return 'jungle';
  if (b === 'forest') return 'woods';
  if (b === 'savanna' || hot > 0.15) return 'warm';
  return (c.damp || 0) > 0.2 ? 'woods' : 'meadow';
}
export const waterTemp = (world, x, z) => { const h = world.column(x, z).hot || 0; return h < -0.15 ? 'cold' : h > 0.25 ? 'warm' : 'mild'; };

// One number from a few, the same on every machine for the same world.
function mix(...n) { let h = 2166136261; for (const v of n) h = Math.imul(h ^ (v | 0), 16777619) >>> 0, h = Math.imul(h ^ (h >>> 15), 2246822507) >>> 0; return h || 1; }
const pickBy = (list, w, r) => { let t = 0; for (const k of list) t += w(k); let u = r() * t; for (const k of list) if ((u -= w(k)) < 0) return k; return list[list.length - 1]; };
const range = (r, [a, b]) => a + Math.floor(r() * (b - a + 1));

// A site in its grid cell, kept gap/2 in from each side, so any two sites stand at least gap apart.
export function siteOf(seed, salt, cell, gap, cx, cz) {
  const r = rng(mix(seed, salt, cx, cz)), m = gap / 2;
  return { x: cx * cell + m + r() * (cell - gap), z: cz * cell + m + r() * (cell - gap), r };
}

// The den kinds and the kinds of a ground by size.
const kindsFor = (size, land, den) => Object.keys(KINDS).filter(k => { const d = KINDS[k]; return d.size === size && !UNDER.has(k) && (den ? d.den === den : !d.den && d.lands.includes(land)); });

// Den shapes: cells across and up from the ground at the den's middle, each following the ground where it stands.
export function denCells(type, r) {
  const out = [], disc = (rad, f) => { for (let dx = -rad; dx <= rad; dx++) for (let dz = -rad; dz <= rad; dz++) if (dx * dx + dz * dz <= rad * rad + 1) f(dx, dz); };
  const ring = (rad, n) => Array.from({ length: n }, (_, i) => [Math.round(Math.cos(i / n * Math.PI * 2) * rad), Math.round(Math.sin(i / n * Math.PI * 2) * rad)]);
  const pillar = (dx, dz, h, b) => { for (let y = 1; y <= h; y++) out.push([dx, y, dz, b]); };
  if (type === 'scar') {
    disc(5, (dx, dz) => out.push([dx, 0, dz, dx * dx + dz * dz <= 2 ? 'lava' : r() < 0.55 ? 'obsidian' : 'basalt']));
    for (const [dx, dz] of ring(4, 5)) pillar(dx, dz, 2 + Math.floor(r() * 3), 'basalt_columnar');
  } else if (type === 'ruin') {
    disc(4, (dx, dz) => out.push([dx, 0, dz, r() < 0.5 ? 'cobble_mossy' : 'flagstone']));
    for (const [dx, dz] of ring(4, 8)) pillar(dx, dz, 1 + Math.floor(r() * 3), 'cobble_mossy');
    pillar(0, 0, 5, 'obsidian');
  } else if (type === 'sunken') {
    disc(3, (dx, dz) => out.push([dx, 0, dz, r() < 0.6 ? 'cobble_mossy' : 'basalt']));
    pillar(0, 0, 4, 'basalt'); pillar(2, -1, 2, 'obsidian'); pillar(-2, 1, 1, 'obsidian');
  } else if (type === 'iceRuin') {
    disc(4, (dx, dz) => out.push([dx, 0, dz, r() < 0.5 ? 'ice' : 'flagstone']));
    for (const [dx, dz] of ring(4, 6)) pillar(dx, dz, 2 + Math.floor(r() * 3), 'ice');
  } else if (type === 'grove') {
    disc(3, (dx, dz) => { out.push([dx, 0, dz, r() < 0.5 ? 'amethyst_budding' : 'celestine_budding']); if (r() < 0.45) out.push([dx, 1, dz, ['amethyst_crystal', 'celestine_crystal', 'quartz_crystal'][Math.floor(r() * 3)]]); });
  } else if (type === 'blight') {
    disc(5, (dx, dz) => { out.push([dx, 0, dz, r() < 0.6 ? 'andesite' : 'cobble']); if (r() < 0.1) out.push([dx, 1, dz, 'dry_shrub']); });
  }
  return out;
}

// The spawner. host: world(), now(), place(kind, x, z, headingDeg, rec) -> id or null, alive(id), at(id) -> {x, z,
// heading}, record(id), putAway(id) -> its record, build(cells) -> cells set, ground(x, z) -> the top block's y, free(x, z).
export function makeSpawner(host, opts = {}) {
  const S = Object.assign({}, SPAWN, opts);
  const zones = new Map(), heap = [], seen = { rolled: 0, rerolled: 0, made: 0, away: 0, gone: 0, refilled: 0, dens: 0, ticks: 0, ms: 0 };
  let wait = 0, last = null, on = true;
  const seed = () => host.world().seed | 0;
  const key = (zx, zz) => zx + ',' + zz;
  const mid = z => ({ x: (z.zx + 0.5) * S.zone, z: (z.zz + 0.5) * S.zone });

  // The due list: a heap of [due, key]; a zone's own due says which entry still counts.
  const up = i => { while (i > 0) { const p = (i - 1) >> 1; if (heap[p][0] <= heap[i][0]) break; [heap[p], heap[i]] = [heap[i], heap[p]]; i = p; } };
  const down = i => { for (;;) { const l = i * 2 + 1, r = l + 1; let m = i; if (l < heap.length && heap[l][0] < heap[m][0]) m = l; if (r < heap.length && heap[r][0] < heap[m][0]) m = r; if (m === i) return; [heap[m], heap[i]] = [heap[i], heap[m]]; i = m; } };
  const push = z => { const t = S.reroll + z.rolledAt; z.due = Math.min(t, ...z.slots.filter(s => s.refill).map(s => s.refill), ...z.fish.refills); heap.push([z.due, key(z.zx, z.zz)]); up(heap.length - 1); };
  const pop = () => { const top = heap[0], end = heap.pop(); if (heap.length) { heap[0] = end; down(0); } return top; };

  // A spot in the zone (or near a point) on one of the grounds, tried a few times; null if none.
  function spotIn(z, r, lands, near, reach) {
    const w = host.world();
    for (let i = 0; i < 24; i++) {
      // Near a point the spot is in a disc of the reach, so no corner sits past it.
      const a = near ? r() * Math.PI * 2 : 0, d = near ? Math.sqrt(r()) * reach : 0;
      const x = Math.floor(near ? near.x + Math.cos(a) * d : z.zx * S.zone + r() * S.zone), zz = Math.floor(near ? near.z + Math.sin(a) * d : z.zz * S.zone + r() * S.zone);
      const column = w.column(x, zz);
      // Natural slots stay on the ground. A tree's own column and a neighbouring crown must not become a spawn floor.
      if (column.tree || typeof w.spawn === 'function' && w.spawn(x, zz).y > column.top + 1) continue;
      const land = habitatOf(w, x, zz);
      if (!lands || lands.includes(land)) return { x: x + 0.5, z: zz + 0.5, land };
    }
    return null;
  }
  const slot = (kind, at, r, group, lead) => ({ kind, x: at.x, z: at.z, heading: Math.floor(r() * 360), id: null, rec: null, refill: 0, tries: 0, group: group || null, lead: !!lead, ledBy: null });
  // A kind's group from one spot: its leader there, the rest round it on the kind's ground, as many as the room left.
  function company(z, r, kind, at, group, room) {
    const c = COMPANY[kind], n = c ? Math.min(room, range(r, [c[1], c[2]])) : 1, d = KINDS[kind], spread = d.size === 's' ? S.spreadSmall : S.spreadBig;
    if (n < 1) return 0;
    z.slots.push(slot(kind, at, r, n > 1 ? group : null, n > 1));
    for (let i = 1; i < n; i++) z.slots.push(slot(kind, spotIn(z, r, d.lands.length ? d.lands : null, at, spread) || at, r, group, false));
    return n;
  }

  // A zone's den: its kind by the ground at a flat spot near its middle, built once.
  function denOf(z, r, force) {
    if (z.den !== undefined && !force) return z.den;
    z.den = null;
    if (!force && r() >= S.denOdds) return null;
    const w = host.world(), m = mid(z);
    for (let i = 0; i < 16; i++) {
      const x = Math.floor(m.x + (r() * 2 - 1) * 50), zz = Math.floor(m.z + (r() * 2 - 1) * 50), land = habitatOf(w, x, zz);
      const types = Object.keys(DENS).filter(t => DENS[t].lands.includes(land) && (force ? t === force : !DENS[t].under));
      if (!types.length || !host.free(x, zz)) continue;
      z.den = { type: pickBy(types, t => DENS[t].weight, r), x: x + 0.5, z: zz + 0.5, cells: null };
      return z.den;
    }
    return null;
  }
  function buildDen(z) {
    const d = z.den; if (!d || d.cells) return;
    const r = rng(mix(seed(), 77, z.zx, z.zz)), cx = Math.floor(d.x), cz = Math.floor(d.z);
    d.cells = host.build(denCells(d.type, r).map(([dx, dy, dz, b]) => [cx + dx, host.ground(cx + dx, cz + dz) + dy, cz + dz, b])) || [];
    seen.dens++;
  }

  // A roll: a few small kinds from the zone's own grounds (or its den's), the big one if the big grid's site is here,
  // the boss if the boss grid's is. Spots still living carry over.
  function roll(z, now) {
    const r = rng(mix(seed(), 11, z.zx, z.zz, z.rolls)), keep = z.slots.filter(s => s.id != null);
    z.rolls++; z.rolledAt = now; z.slots = keep.map(s => Object.assign(s, { left: true }));
    const bossC = [Math.floor(mid(z).x / S.bossCell), Math.floor(mid(z).z / S.bossCell)], boss = siteOf(seed(), 31, S.bossCell, S.bossGap, ...bossC);
    const bossHere = Math.floor(boss.x / S.zone) === z.zx && Math.floor(boss.z / S.zone) === z.zz && boss.r() < S.bossOdds;
    if (bossHere) {
      const land = habitatOf(host.world(), Math.floor(boss.x), Math.floor(boss.z));
      const fits = Object.keys(KINDS).filter(k => KINDS[k].size === 'x' && !UNDER.has(k) && DENS[KINDS[k].den].lands.includes(land));
      if (fits.length) { const kind = pickBy(fits, k => KINDS[k].weight, r); if (!z.den || z.den.type !== KINDS[kind].den) { if (!z.den || !z.den.cells) denOf(z, r, KINDS[kind].den); } if (z.den && z.den.type === KINDS[kind].den) z.slots.push(slot(kind, { x: z.den.x, z: z.den.z + 3 }, r)); }
    } else denOf(z, r);
    const den = z.den && z.den.type, m = mid(z);
    const big = siteOf(seed(), 21, S.bigCell, S.bigGap, Math.floor(m.x / S.bigCell), Math.floor(m.z / S.bigCell));
    if (Math.floor(big.x / S.zone) === z.zx && Math.floor(big.z / S.zone) === z.zz && big.r() < S.bigOdds) {
      const at = den ? { x: z.den.x + 4, z: z.den.z + 4, land: null } : spotIn(z, r, null, big, 24);
      const fits = at && kindsFor('b', at.land, den).filter(k => den || weightOn(k, at.land) > 0);
      if (fits && fits.length) company(z, r, pickBy(fits, k => (den ? KINDS[k].weight : weightOn(k, at.land)), r), at, z.rolls + ':b', den ? 1 : Infinity);
    }
    const life = lifeOf(habitatOf(host.world(), Math.floor(m.x), Math.floor(m.z))), n = range(r, den ? S.denSmall : life.small);
    for (let i = 0, room = Math.min(S.smallMost, den ? S.smallMost : life.most); i < n && room > 0; i++) {
      const at = den ? spotIn(z, r, null, z.den, 10) : spotIn(z, r, null);
      const fits = at && kindsFor('s', at.land, den).filter(k => den || weightOn(k, at.land) > 0);
      if (fits && fits.length) room -= company(z, r, pickBy(fits, k => (den ? KINDS[k].weight : weightOn(k, at.land)), r), at, z.rolls + ':' + i, den ? 1 : room);
    }
    z.fish = { left: S.fishStock, refills: [], likes: Object.keys(FISH_TYPES).sort(() => r() - 0.5).slice(0, 2) };
    if (z.rolls > 1) seen.rerolled++; else seen.rolled++;
    push(z);
  }
  function zoneAt(zx, zz, now) {
    const k = key(zx, zz); let z = zones.get(k);
    if (!z) { z = { zx, zz, rolls: 0, rolledAt: 0, slots: [], fish: { left: 0, refills: [], likes: [] }, due: 0 }; zones.set(k, z); roll(z, now); }
    return z;
  }

  // Due zones off the head of the list: rerolled after a day, empty spots refilled, fish back.
  function due(now) {
    while (heap.length && heap[0][0] <= now) {
      const [t, k] = pop(), z = zones.get(k); if (!z || z.due !== t) continue;
      if (now >= z.rolledAt + S.reroll) { roll(z, now); continue; }
      const r = rng(mix(seed(), 13, z.zx, z.zz, z.rolls, now % 100000)), heads = new Map();
      // Each group's head is picked once, before any member comes back: a living one first, then the leader's spot.
      for (const o of z.slots) if (o.group && !o.refill) {
        const h = heads.get(o.group), rank = o => (o.id != null ? 2 : 0) + (o.lead ? 1 : 0);
        if (!h || rank(o) > rank(h)) heads.set(o.group, o);
      }
      for (const s of z.slots) if (s.refill && s.refill <= now) {
        // A group's member comes back within its spread of where the group's head is now.
        const d = KINDS[s.kind], head = s.group && heads.get(s.group), near = head && (head.id != null && host.at(head.id) || head);
        const at = near ? spotIn(z, r, d.lands.length ? d.lands : null, near, d.size === 's' ? S.spreadSmall : S.spreadBig) || spotIn(z, r, null, near, 2)
          : d.den && z.den ? spotIn(z, r, null, z.den, 10) : spotIn(z, r, d.lands.length ? d.lands : null);
        s.refill = 0; s.rec = null; if (at) Object.assign(s, { x: at.x, z: at.z }); seen.refilled++;
      }
      z.fish.left += z.fish.refills.filter(f => f <= now).length; z.fish.refills = z.fish.refills.filter(f => f > now);
      push(z);
    }
  }

  // Which zones are wanted: standing, all within 320; moving, 160 round and further ahead the way of travel.
  function wanted(p, way) {
    const out = [], reach = way ? S.ahead : S.still, n = Math.ceil(reach / S.zone) + 1, px = Math.floor(p.x / S.zone), pz = Math.floor(p.z / S.zone);
    for (let a = px - n; a <= px + n; a++) for (let b = pz - n; b <= pz + n; b++) {
      const dx = (a + 0.5) * S.zone - p.x, dz = (b + 0.5) * S.zone - p.z, d = Math.hypot(dx, dz);
      if (!way ? d <= S.still : d <= S.side || (dx * way.x + dz * way.z > 0 && d <= S.ahead && Math.abs(dx * way.z - dz * way.x) <= S.side * 1.5)) out.push([a, b]);
    }
    return out;
  }

  // The step: due zones, wanted zones rolled ahead of the player, spots near made, far ones put away, gone ones emptied.
  function tick(dt, p) {
    if (!on || host.world().flat) return;
    wait -= dt; if (wait > 0) return; wait = S.every;
    const t0 = performance.now(), now = host.now(), moved = last ? Math.hypot(p.x - last.x, p.z - last.z) / Math.max(dt, S.every) : 0;
    const way = last && moved > S.moving ? { x: (p.x - last.x) / (moved * Math.max(dt, S.every)), z: (p.z - last.z) / (moved * Math.max(dt, S.every)) } : null;
    last = { x: p.x, z: p.z }; seen.ticks++;
    due(now);
    for (const [a, b] of wanted(p, way)) zoneAt(a, b, now);
    let made = 0;
    for (const z of zones.values()) {
      const m = mid(z); if (Math.hypot(m.x - p.x, m.z - p.z) > S.away + S.zone) { if (!z.slots.some(s => s.id != null)) continue; }
      if (z.den && !z.den.cells && Math.hypot(z.den.x - p.x, z.den.z - p.z) <= S.still) buildDen(z);
      for (const s of z.slots) {
        if (s.id != null) {
          if (!host.alive(s.id)) { s.id = null; s.rec = null; emptied(s, now, z); continue; }
          const at = host.at(s.id); if (!at) { s.id = null; continue; }
          if (Math.hypot(at.x - m.x, at.z - m.z) > S.led) { s.id = null; emptied(s, now, z); continue; }
          if (Math.hypot(at.x - p.x, at.z - p.z) > S.away) { s.rec = Object.assign(host.putAway(s.id) || {}, { x: at.x, z: at.z }); s.x = at.x; s.z = at.z; s.heading = at.heading * 180 / Math.PI; s.id = null; seen.away++; if (s.left) s.gone = true; }
          continue;
        }
        if (s.refill || s.gone || made >= S.makeEach || Math.hypot(s.x - p.x, s.z - p.z) > S.live) continue;
        s.id = host.place(s.kind, s.x, s.z, s.heading, s.rec); s.ledBy = null; made++;
        if (s.id == null && ++s.tries >= 3) emptied(s, now, z); else if (s.id != null) seen.made++;
      }
      if (z.slots.some(s => s.gone)) z.slots = z.slots.filter(s => !s.gone);
      if (host.lead) follow(z);
    }
    if (zones.size > S.keepZones) for (const [k, z] of zones) { if (zones.size <= S.keepZones) break; if (!z.slots.some(s => s.id != null) && !(z.den && z.den.cells)) zones.delete(k); }
    seen.ms += performance.now() - t0;
  }
  // Each group's members told whom to keep near: its leader while it lives here, else the first member still here; a
  // tamed one is neither led nor leads.
  function follow(z) {
    const heads = new Map(), wild = s => s.id != null && !(host.tamed && host.tamed(s.id));
    for (const s of z.slots) if (s.group && wild(s) && (!heads.has(s.group) || s.lead)) heads.set(s.group, s);
    for (const s of z.slots) {
      if (!s.group || !wild(s)) continue;
      const h = heads.get(s.group), to = h && h !== s ? h.id : null;
      if (s.ledBy !== to) { s.ledBy = to; host.lead(s.id, to, KINDS[s.kind].size === 's' ? S.spreadSmall : S.spreadBig); }
    }
  }
  function emptied(s, now, z) { if (s.left) { s.gone = true; return; } s.tries = 0; s.refill = now + S.refillMin + Math.random() * (S.refillMax - S.refillMin); seen.gone++; push(z); }

  // A fish from the water at x, z: its type by the water and how warm it is, the zone's two favourites likelier; one
  // from the zone's stock, back 10 to 40 minutes later. Null when the zone is fished out; '' for water of no kind (built).
  function fishFrom(x, z) {
    const now = host.now(), zn = zoneAt(Math.floor(x / S.zone), Math.floor(z / S.zone), now), w = host.world();
    if (zn.fish.left <= 0) return null;
    const water = habitatOf(w, Math.floor(x), Math.floor(z)), temp = waterTemp(w, Math.floor(x), Math.floor(z));
    let fits = Object.keys(FISH_TYPES).filter(f => FISH_TYPES[f].waters.includes(water) && FISH_TYPES[f].temps.includes(temp));
    if (!fits.length) fits = Object.keys(FISH_TYPES).filter(f => FISH_TYPES[f].waters.includes(water));
    if (!fits.length) return '';
    zn.fish.left--; zn.fish.refills.push(now + S.refillMin + Math.random() * (S.refillMax - S.refillMin)); push(zn);
    return pickBy(fits, f => FISH_TYPES[f].weight * (zn.fish.likes.includes(f) ? 3 : 1), Math.random);
  }

  // Kept with the world: zones rolled within the last day, each spot's kind, place and what was put away; dens built.
  function save() {
    const now = host.now(), out = [];
    for (const z of zones.values()) {
      if (now - z.rolledAt > S.reroll && !(z.den && z.den.cells)) continue;
      out.push({ zx: z.zx, zz: z.zz, rolls: z.rolls, at: z.rolledAt, den: z.den || null, fish: z.fish,
        slots: z.slots.filter(s => !s.left).map(s => {
          const a = s.id != null && host.at(s.id), rec = a ? host.record(s.id) : s.rec;
          return { kind: s.kind, x: a ? a.x : s.x, z: a ? a.z : s.z, heading: a ? a.heading * 180 / Math.PI : s.heading, refill: s.refill, rec, group: s.group, lead: s.lead };
        }) });
    }
    return out;
  }
  function load(list) {
    zones.clear(); heap.length = 0; last = null;
    for (const d of Array.isArray(list) ? list : []) {
      if (!d || !Number.isInteger(d.zx) || !Number.isInteger(d.zz)) continue;
      const z = { zx: d.zx, zz: d.zz, rolls: d.rolls | 0, rolledAt: Number(d.at) || 0, den: d.den || null, fish: d.fish || { left: 0, refills: [], likes: [] }, due: 0,
        slots: (d.slots || []).filter(s => s && KINDS[s.kind] && !UNDER.has(s.kind)).map(s => ({ kind: s.kind, x: +s.x, z: +s.z, heading: +s.heading || 0, id: null, rec: s.rec || null, refill: +s.refill || 0, tries: 0,
          group: typeof s.group === 'string' ? s.group : null, lead: !!s.lead, ledBy: null })) };
      if (z.den && z.den.cells && host.unbuilt) host.unbuilt(z.den.cells);
      zones.set(key(z.zx, z.zz), z); push(z);
    }
  }
  return {
    tick, fishFrom, save, load, zones, seen, settings: S, wanted, due,
    on: v => (v === undefined ? on : (on = !!v)),
    // Every spot made now gone from the world, its zone keeping it, for a fresh start.
    clear() { for (const z of zones.values()) for (const s of z.slots) if (s.id != null) { host.putAway(s.id); s.id = null; } zones.clear(); heap.length = 0; last = null; },
    heapSize: () => heap.length, roll: (zx, zz) => zoneAt(zx, zz, host.now()),
    // A den of one type set in a zone now, where its ground allows; null if none can stand there.
    forceDen(zx, zz, type) { const z = zoneAt(zx, zz, host.now()); if (z.den && z.den.cells) return z.den.type === type ? z.den : null; denOf(z, rng(mix(seed(), 91, zx, zz)), type); if (z.den) buildDen(z); return z.den; }
  };
}
