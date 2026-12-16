// The world: 16 x 16 x 16 pieces made the same way in every direction as people go there (662 A). Above the ground is
// air; below it stone, caves and ores carry on down, rarer and finer deeper. Heights come from FastNoiseLite's fBm, with
// water below the sea line and snow above the tree line. A cell can also hold bits: a 16x16x16 grid of its own, and a
// placed block can face one of six ways. Only
// pieces that were changed are saved; the rest are made again from the seed.
import FastNoiseLite from '../vendor/FastNoiseLite.js';
import { SINCE_V2, SINCE_V2_COUNT } from './kenney.js';

export const CHUNK = 16, SEA = 10, SNOW = 26, BITS = 16;
// Far out of reach, where positions are still exact.
export const CAP = 30000;
export const AIR = 0;
// The blueprint world: flat for ever, its floor's top at this level, nothing at or below it changed.
export const FLOOR = 0;

// A bit's material is its top byte: 0 empty, 255 matter (every bit in older files), 1 to 254 the block it was cut from,
// by its place in this session's list. Files keep that list as names, mapped back to this session's places when read.
export const MATTER = 255;
const matNames = [], matIds = new Map();
export function materialId(name) {
  if (!name || name === 'matter') return MATTER;
  let id = matIds.get(name);
  if (id === undefined) { if (matNames.length >= 254) return MATTER; matNames.push(name); id = matNames.length; matIds.set(name, id); }
  return id;
}
export const materialName = id => (id > 0 && id <= matNames.length ? matNames[id - 1] : 'matter');
export const materialsSaved = () => matNames.slice();
// The list cut back to its first n, for checks that add names no bit keeps.
export function materialsDrop(n) { for (const name of matNames.splice(n)) matIds.delete(name); }
export const withMaterial = (colour, id) => (((id & 255) << 24) | (colour & 0xffffff)) >>> 0;
// A grid read from a file with its own list: each bit moved to this session's place for its name; unknown names, or
// none listed, leave matter.
export function materialsIn(grid, names, known) {
  if (!grid || !Array.isArray(names) || !names.length) return grid;
  if (names.every((n, i) => matNames[i] === n)) return grid;
  const to = new Uint8Array(256).fill(MATTER); to[0] = 0;
  names.forEach((n, i) => { if (i < 254) to[i + 1] = known && !known(n) ? MATTER : materialId(n); });
  for (let i = 0; i < grid.length; i++) { const v = grid[i]; if (v) grid[i] = withMaterial(v, to[v >>> 24]); }
  return grid;
}

export function rng(seed) {
  let s = (seed >>> 0) || 1;
  return () => { s ^= s << 13; s >>>= 0; s ^= s >> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; };
}
export function childSeed(seed, name) {
  let h = seed >>> 0;
  for (let i = 0; i < name.length; i++) h = Math.imul(h ^ name.charCodeAt(i), 16777619) >>> 0;
  return h;
}

const ORES = [['stone_coal', 0.020, 0], ['stone_iron', 0.012, 4], ['stone_copper', 0.011, 6], ['stone_tin', 0.009, 8], ['stone_browniron', 0.008, 6], ['stone_silver', 0.006, 10],
              ['stone_gold', 0.004, 14], ['stone_diamond', 0.0025, 20], ['redstone_emerald', 0.002, 16], ['greystone_ruby', 0.002, 16],
              ['stone_crystal_yellow', 0.0015, 40], ['crystal_yellow_block', 0.0002, 60]];
// Stone blobs from Too Many Stones' numbers: [name, blobs per million cells, size, climate, deepest below ground].
// Stones of wet ground, jungle, sand, sandstone or water wait for those places; they are placed by hand only.
const ROCKS = [['andesite', 5.7, 10, 'hot'], ['basalt', 2.7, 14, 'hotdry'], ['basalt_columnar', 2.7, 14, 'hotdry'],
  ['calcite_grey', 5.7, 10, 'cold'], ['calcite', 5.7, 7, 'any'], ['calcite', 3.2, 7, 'mild'], ['calcite_orange', 5.7, 10, 'hotdry'],
  ['diorite', 2.7, 20, 'hot'], ['gabbro', 2.7, 20, 'hot'], ['gneiss', 3.8, 8, 'any', 35],
  ['granite_black', 2.7, 14, 'cold'], ['granite_gray', 2.7, 14, 'any'], ['granite_gray', 2.9, 14, 'mild'], ['granite_pink', 2.7, 14, 'cold'],
  ['granite_red', 5.7, 7, 'hot', 30], ['granite_white', 2.7, 14, 'any', 25], ['granite_white', 2.9, 14, 'mild', 25], ['granite_yellow', 2.7, 14, 'cold'],
  ['pumice', 2.7, 10, 'dry'], ['scoria', 5.7, 7, 'dry', 16], ['shale', 2.7, 14, 'any', 16], ['shale', 2.9, 14, 'mild', 16],
  ['slate', 2.7, 14, 'any', 16], ['slate', 2.9, 14, 'mild', 16], ['soapstone', 2.7, 14, 'cold'],
  ['travertine', 2.7, 14, 'any'], ['travertine', 2.9, 14, 'mild'], ['travertine_yellow', 2.7, 14, 'hot'],
  ['tuff_beige', 2.7, 14, 'hot'], ['tuff_grey', 2.7, 14, 'hot'], ['tuff_red', 2.7, 14, 'hot'],
  // Gems, crystal stones and metal ores after the rocks, so the rocks keep their places; the last number is the
  // shallowest, for the cave, deep and very deep ones.
  ['aegirine', 2.7, 7, 'dry'], ['aegirine_budding', 2.0, 5, 'cold'], ['amber', 2.7, 7, 'any'], ['amber', 2.9, 7, 'mild'],
  ['amethyst', 2.7, 7, 'any'], ['amethyst', 2.9, 7, 'mild'], ['ammolite', 2.7, 7, 'any'], ['black_moonstone', 2.7, 7, 'any'],
  ['black_moonstone', 2.9, 7, 'mild'], ['carnotite', 5.7, 7, 'dry', Infinity, 25], ['chalcanthite', 5.4, 14, 'hotdry'],
  ['chrysoprase', 2.7, 14, 'any', 40], ['chrysoprase', 2.7, 14, 'mild', 40], ['crocoite', 2.7, 7, 'hot'], ['erythrite', 2.7, 7, 'dry'],
  ['eudialite', 2.7, 7, 'dry'], ['fluorite', 2.7, 7, 'dry'], ['heliodor', 2.7, 7, 'any', Infinity, 16], ['heliodor', 2.9, 7, 'mild', Infinity, 16],
  ['howlite', 5.7, 7, 'cold'], ['ilvaite', 5.7, 7, 'cold', 20], ['jade', 2.7, 14, 'any'], ['jade', 2.7, 14, 'mild'], ['jasper_red', 2.7, 14, 'dry'],
  ['lepidolite', 2.7, 14, 'cold'], ['morion_quartz', 5.7, 7, 'cold', Infinity, 25], ['black_opal', 2.0, 4, 'any', Infinity, 40],
  ['fire_opal', 2.0, 4, 'any', Infinity, 40], ['opal', 2.0, 4, 'any', Infinity, 40], ['picture_jasper', 2.0, 4, 'any', Infinity, 40],
  ['prasiolite', 5.7, 7, 'dry', 40], ['quartz', 5.7, 7, 'any', Infinity, 25], ['quartz', 3.2, 7, 'mild', Infinity, 25],
  ['rose_quartz', 5.7, 7, 'cold', Infinity, 25], ['sodalite', 2.7, 14, 'cold'], ['sugilite', 5.7, 7, 'any'], ['sugilite', 3.2, 7, 'mild'],
  ['tourmaline_green', 5.7, 10, 'cold'], ['tourmaline_paraiba', 5.7, 10, 'cold'], ['tourmaline_pink', 5.7, 10, 'cold'],
  ['pyroxene', 2.7, 7, 'dry'], ['pyroxene_budding', 2.0, 5, 'hotdry'], ['galena', 2.7, 14, 'any'], ['galena', 2.9, 14, 'mild'],
  ['pyrite', 9.0, 7, 'any', Infinity, 16], ['hematite', 2.7, 14, 'any']];
// Geodes, by Too Many Stones' numbers: one place in each 80 cube, 1 in 10 made, its middle 16 down at least, a ball
// of radius 2 to 10 in layers from outside: its rock, its calcite, its gem (1 in 100 the other inner stone, a budding
// one where the gem has one), hollow inside, a crystal in each hollow cell beside a budding stone.
// [gem, other inner stone, rock, calcite]
const GEODES = [
  ['aegirine', 'aegirine_budding', 'basalt', 'calcite_grey'], ['agate_blue', 'agate_blue', 'limestone_white', 'calcite_grey'], ['agate_gray', 'agate_gray', 'pumice', 'calcite_grey'], ['agate_green', 'agate_green', 'basalt', 'calcite'],
  ['agate_moss', 'agate_moss', 'mudstone', 'calcite'], ['agate_orange', 'agate_orange', 'limestone_blue', 'calcite_orange'], ['agate_purple', 'agate_purple', 'gabbro', 'calcite_grey'], ['agate_red', 'agate_red', 'limestone_white', 'calcite'],
  ['celestine', 'celestine_budding', 'geyserite', 'calcite'], ['calcite', 'calcite_grey', 'geyserite', 'calcite_grey'], ['black_opal', 'black_opal', 'travertine', 'calcite'], ['fire_opal', 'fire_opal', 'basalt', 'calcite'],
  ['amazonite', 'amazonite_budding', 'mudstone', 'calcite'], ['amethyst', 'amethyst_budding', 'gabbro', 'calcite_grey'], ['chalcanthite', 'chalcanthite_budding', 'basalt', 'calcite_grey'], ['citrine', 'citrine_budding', 'basalt', 'calcite'],
  ['crocoite', 'crocoite_budding', 'basalt', 'calcite_orange'], ['eudialite', 'eudialite_budding', 'mudstone', 'calcite'], ['kyanite', 'kyanite_budding', 'mudstone', 'calcite'], ['moonstone', 'moonstone_budding', 'limestone_white', 'calcite_grey'],
  ['rose_quartz', 'rose_quartz_budding', 'travertine', 'calcite'], ['smokey_quartz', 'smokey_quartz_budding', 'serpentine', 'calcite'], ['tourmaline_green', 'tourmaline_green_budding', 'serpentine', 'calcite_grey'], ['tourmaline_paraiba', 'tourmaline_paraiba_budding', 'granite_pink', 'calcite_grey'],
  ['tourmaline_pink', 'tourmaline_pink_budding', 'serpentine', 'calcite'], ['vivianite', 'vivianite_budding', 'travertine', 'calcite_grey'], ['opal', 'opal', 'travertine', 'calcite_grey'], ['heliodor', 'heliodor_budding', 'serpentine', 'calcite'],
  ['celestine', 'celestine_budding', 'pumice', 'calcite_grey'], ['quartz', 'quartz_budding', 'pumice', 'calcite_grey'], ['prasiolite', 'prasiolite_budding', 'limestone_white', 'calcite_grey'], ['morion_quartz', 'morion_quartz_budding', 'travertine_yellow', 'calcite_grey']
];
const GEODE_REGION = 80, SIX = [[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]];
const ROCK_REGION = 16, CLIMATE = { any: () => true, mild: c => !c.dry && !c.frost && c.hot <= 0.25, hot: c => c.hot > 0.25,
  hotdry: c => c.dry, cold: c => c.frost, dry: c => c.dry || c.frost };
// What the seed grows, and the ground each one grows on.
const FERNS = ['fern1', 'fern2', 'fern3'], MARRAM = ['marram1', 'marram2', 'marram3'], REEF = ['coral_brown', 'coral_orange', 'coral_skeleton'];
const CORALS = ['coral_cyan', 'coral_green', 'coral_pink'], FLOWERS = ['flower_rose', 'flower_tulip', 'flower_tulip_black', 'flower_dandelion_yellow',
  'flower_dandelion_white', 'flower_geranium', 'flower_viola', 'flower_chrysanthemum_green'];
// A crystal or flowstone stands up from what holds it: each side it can be held from (the floor first), and the turn
// that points its tip away from there.
// Too Many Stones' flowstone stones: a cave's ceiling or floor of one, 16 or more down, grows its flowstones, each
// length 1 to 4 at its own share of the cells; a section by its place from the tip (4 tip, 3 narrow, 2 middle, 1 root).
const FLOW_STONES = ['calcite', 'calcite_grey', 'calcite_orange', 'geyserite', 'limestone_blue', 'limestone_white', 'travertine', 'travertine_yellow'];
export const FLOW_FILL = [0.04, 0.03, 0.02, 0.01];
export const flowSection = (i, n) => (i === 1 ? 4 : i === 2 ? 3 : i === n && n >= 4 ? 1 : 2);
const FOOT_TURNS = [[0, -1, 0, 0], [0, 1, 0, 12], [1, 0, 0, 6], [-1, 0, 0, 8], [0, 0, 1, 4], [0, 0, -1, 5]];
export const footTurn = d => { const t = FOOT_TURNS.find(f => f[0] === d[0] && f[1] === d[1] && f[2] === d[2]); return t ? t[3] : 0; };
const forageGround = ['sand','gravel_dirt','snow','redsand','stone_snow','grass','permafrost','permafrost_stones','permafrost_moss'];
export const GROWS_ON = { rock: forageGround, fallen_branch: forageGround, cactus: ['redsand'], dry_shrub: ['redsand'], kelp: ['sand'], blueberry_bush_ripe: ['grass'] };
for (const n of ['mushroom_red', 'mushroom_brown', 'mushroom_tan', 'grass_brown', 'grass_tan', 'grass1', 'grass2', 'grass3', 'grass4', 'wheat1', 'wheat2',
  'wheat3', 'wheat4', ...FERNS, ...FLOWERS]) GROWS_ON[n] = ['grass'];
for (const n of MARRAM) GROWS_ON[n] = ['sand'];
for (const n of CORALS) GROWS_ON[n] = REEF;

export class World {
  constructor(seed, blocks, opts) {
    this.seed = seed >>> 0;
    this.flat = !!(opts && opts.flat);
    this.forage = !this.flat && opts?.forage === true;
    this.vines = !this.flat && opts?.vines === true;
    this.terrain = !this.flat && opts?.terrain === 'riverside-v1' ? 'riverside-v1' : undefined;
    this.blocks = blocks;
    this.chunks = new Map();
    this.changedChunks = new Set();
    this.bits = new Map();
    // Which way a placed block lies, 1 to 23 (six facings, four spins each); 0 (as drawn) is not kept.
    this.facing = new Map();
    this.built = new Set();
    // Trees planted by hand and their current growth stage (trees.js).
    this.trees = new Map();
    this.changed = [];
    const noise = (name, f, fractal) => {
      const n = new FastNoiseLite(childSeed(this.seed, name));
      n.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2); n.SetFrequency(f);
      if (fractal) { n.SetFractalType(FastNoiseLite.FractalType.FBm); n.SetFractalOctaves(4); }
      return n;
    };
    this.noise = { ground: noise('ground', 0.012, true), hills: noise('hills', 0.004), caves: noise('caves', 0.06), heat: noise('heat', 0.006), wet: noise('wet', 0.008) };
    this.river = noise('river-course', 0.009);
    this.columns = new Map();
    this.rocks = new Map();
    this.geodes = new Map();
  }

  key(cx, cy, cz) { return cx + ',' + cy + ',' + cz; }
  id(name) { const b = this.blocks.byName[name]; return b ? b.id : this.blocks.byName.stone.id; }

  // A hash of a cell and a salt: the same seed always makes the same choice there.
  hash(x, y, z, salt) { return (Math.imul(x * 73856093 ^ y * 19349663 ^ z * 83492791 ^ salt ^ this.seed, 2654435761) >>> 0) / 4294967296; }

  // A continuous watercourse with an accessible floodplain near the starting bank.
  // One cached cross-section serves the columns in each row while generating a chunk.
  riverSection(z) {
    if (this.riverRow?.z !== z) this.riverRow = {
      z, centre: 64 + 34 * this.river.GetNoise(0, z) + 9 * this.river.GetNoise(0, z * 2.7),
      width: 5.5 + 1.8 * this.river.GetNoise(182, z)
    };
    return this.riverRow;
  }

  surface(x, z) {
    const n = this.noise.ground.GetNoise(x, z), big = this.noise.hills.GetNoise(x, z);
    const highland = SEA + 2 + n * 7 + Math.max(0, big) * 14;
    if (!this.terrain) return Math.round(highland);
    const river = this.riverSection(z), bank = Math.abs(x - river.centre) - river.width;
    if (bank < 0) return SEA - 1 - Math.floor(Math.min(3,-bank*.65));
    const meadow = SEA + Math.min(4, bank*.25) + n*Math.min(2,bank*.12);
    const t = Math.min(1,bank/29), blend = t*t*(3-2*t);
    return Math.round(meadow*(1-blend) + highland*blend);
  }

  // What a column is: its ground's height, its biome and what grows on it. Kept a while, as pieces above and below ask too.
  column(x, z) {
    if (this.flat) return { top: FLOOR, dry: false, skin: 'bp_floor', grows: null, tree: null };
    const k = x + ',' + z;
    let c = this.columns.get(k);
    if (c) return c;
    const top = this.surface(x, z), hot = this.noise.heat.GetNoise(x, z), damp = this.noise.wet.GetNoise(x, z);
    // Cold wins over dry: the dry red sand stays below the snowy tops.
    const cold = top >= SNOW - 3 && top < SNOW, dry = hot > 0.25 && damp < -0.1 && top > SEA + 1 && top < SNOW - 3;
    let skin = top <= SEA ? 'sand' : top >= SNOW ? (this.hash(x, 0, z, 7) < 0.15 ? 'ice' : 'snow') : dry ? 'redsand' : cold ? 'stone_snow' : 'grass';
    // Clay in patches under shallow water. Permafrost under all the snow, and on the row below it, where no snow lies,
    // bare, mossy or stony in patches with grass between.
    if (skin === 'sand' && top < SEA && top >= SEA - 4 && this.hash(x >> 2, 0, z >> 2, 51) < 0.22) skin = 'clay';
    if (this.terrain && skin === 'sand' && top >= SEA - 2) {
      const river = this.riverSection(z);
      if (Math.abs(Math.abs(x-river.centre)-river.width) < 4 && damp > 0) skin = 'gravel_dirt';
    }
    const frost = top >= SNOW - 4 && !dry, p = this.hash(x >> 2, 0, z >> 2, 53);
    if (frost && top === SNOW - 4) skin = p < 0.3 ? 'permafrost_moss' : p < 0.5 ? 'permafrost' : p < 0.65 ? 'permafrost_stones' : skin;
    let grows = null, tree = null, lily = false;
    const r = this.hash(x, 0, z, 23), pick = (list, salt) => list[Math.floor(this.hash(x, 0, z, salt) * list.length)];
    // The cool foot of the snowy tops: pines, pine bushes and ferns in place of the leafy trees and grasses.
    const cool = top >= SNOW - 8 && top < SNOW - 3 && !dry, depth = SEA - top;
    if (top > SEA) {
      // What grows follows the ground it's on: cactus and dry shrubs only on red sand; trees, mushrooms, grasses, wheat,
      // flowers and bushes only on grass.
      if (skin === 'redsand') { if (r < 0.02) grows = { block: 'cactus', tall: 2 + Math.floor(this.hash(x, 0, z, 29) * 2) }; else if (r < 0.035) grows = { block: 'dry_shrub', tall: 1 }; }
      else if (skin === 'grass' && cool) {
        if (r < 0.03) { tree = { trunk: 'trunk_pine', leaf: 'needles_pine', tall: 5 + Math.floor(this.hash(x, 0, z, 31) * 3), shape: 'cone' }; skin = 'dirt'; }
        else if (r < 0.036) { tree = { trunk: 'pine_bush_stem', leaf: 'needles_pine', tall: 1, shape: 'bush' }; skin = 'dirt'; }
        else if (r < 0.1) grows = { block: pick(FERNS, 41), tall: 1 };
      }
      else if (skin === 'grass') {
        if (r < 0.012) {
          // Some birches are aspens, some oaks carry apples.
          const birch = hot < -0.1, aspen = birch && this.hash(x, 0, z, 61) < 0.25, apples = !birch && this.hash(x, 0, z, 63) < 0.3;
          tree = { trunk: birch ? 'trunk_white' : 'log', leaf: aspen ? 'leaves_aspen' : birch ? 'leaves_orange' : 'leaves', tall: 4 + Math.floor(this.hash(x, 0, z, 31) * 2), apples }; skin = 'dirt';
        }
        else if (r < 0.03) grows = { block: ['mushroom_red', 'mushroom_brown', 'mushroom_tan'][Math.floor(this.hash(x, 0, z, 37) * 3)], tall: 1 };
        else if (r < 0.09) grows = { block: (hot > 0.15 ? ['grass_brown', 'grass1', 'grass2'] : hot < -0.3 ? ['grass_tan', 'grass3', 'grass4'] : ['grass1', 'grass2', 'grass3'])[Math.floor(this.hash(x, 0, z, 41) * 3)], tall: 1 };
        else if (r < 0.12 && top <= SEA + 2) grows = { block: ['wheat1', 'wheat2', 'wheat3', 'wheat4'][Math.floor(this.hash(x, 0, z, 43) * 4)], tall: 1 };
        else if (r >= 0.12 && r < 0.125) { tree = { trunk: 'bush_stem', leaf: 'bush_leaves', tall: 1, shape: 'bush' }; skin = 'dirt'; }
        else if (r >= 0.125 && r < 0.128) grows = { block: 'blueberry_bush_ripe', tall: 1 };
        // Flowers in patches, one kind to a patch.
        else if (r >= 0.128 && r < 0.17 && this.hash(x >> 3, 0, z >> 3, 67) < 0.4) grows = { block: FLOWERS[Math.floor(this.hash(x >> 3, 1, z >> 3, 69) * FLOWERS.length)], tall: 1 };
      }
    }
    // Marram grass on the sand just above the sea, away from the hot coasts.
    else if (top === SEA && skin === 'sand' && hot < 0.25) { if (this.hash(x >> 2, 0, z >> 2, 71) < 0.35 && r < 0.4) grows = { block: pick(MARRAM, 41), tall: 1 }; }
    // Under the sea: reefs off the hot coasts, kelp off the cool ones (always water above it), lilies in the shallows.
    else if (hot > 0.25 && depth >= 2 && depth <= 8 && this.hash(x >> 2, 0, z >> 2, 73) < 0.35) { skin = pick(REEF, 37); if (r < 0.4 && depth >= 3) grows = { block: pick(CORALS, 41), tall: 1 }; }
    else if (hot < 0.1 && skin === 'sand' && depth >= 3 && depth <= 8 && this.hash(x >> 3, 0, z >> 3, 75) < 0.35) { if (r < 0.3) grows = { block: 'kelp', tall: 1 + Math.floor(this.hash(x, 0, z, 29) * (depth - 2)) }; }
    else if (hot <= 0.25 && depth >= 1 && depth <= 2 && this.hash(x >> 2, 0, z >> 2, 77) < 0.25 && r < 0.35) lily = true;
    if (this.forage && top >= SEA && !tree && !grows && forageGround.includes(skin)) {
      const loose = this.hash(x, 0, z, 117);
      if (loose < (skin === 'gravel_dirt' ? 0.13 : 0.048)) grows = { block: 'rock', tall: 1 };
      else if (loose > 0.957) grows = { block: 'fallen_branch', tall: 1 };
    }
    c = { top, dry, cold, frost, hot, skin, grows, tree, lily };
    if (this.columns.size > 40000) this.columns.clear();
    this.columns.set(k, c);
    return c;
  }

  // A region's rock blob, if any: one at most, its kind picked by how common each is at its middle, at least 6 down.
  rockBlob(rx, ry, rz) {
    const k = rx + ',' + ry + ',' + rz;
    let b = this.rocks.get(k);
    if (b !== undefined) return b;
    const R = ROCK_REGION, cx = rx * R + 6 + Math.floor(this.hash(rx, ry, rz, 83) * 4), cy = ry * R + 6 + Math.floor(this.hash(rx, ry, rz, 85) * 4);
    const cz = rz * R + 6 + Math.floor(this.hash(rx, ry, rz, 87) * 4), col = this.column(cx, cz), depth = col.top - cy, u = this.hash(rx, ry, rz, 81);
    b = null;
    let sum = 0;
    if (depth >= 6) for (const [name, rate, size, where, deepest = Infinity, shallowest = 0] of ROCKS) {
      if (depth > deepest || depth < shallowest || !CLIMATE[where](col)) continue;
      sum += rate * R ** 3 / 1e6;
      if (u < sum) { const r = Math.min(size * 0.4, 6); b = { cx, cy, cz, r2: r * r, id: this.id(name) }; break; }
    }
    if (this.rocks.size > 20000) this.rocks.clear();
    this.rocks.set(k, b);
    return b;
  }

  // The rock at a cell, or 0: inside its region's blob, a ball with a rough edge.
  rockAt(x, y, z) {
    const R = ROCK_REGION, b = this.rockBlob(Math.floor(x / R), Math.floor(y / R), Math.floor(z / R));
    if (!b) return 0;
    const dx = x - b.cx, dy = y - b.cy, dz = z - b.cz;
    return dx * dx + dy * dy + dz * dz < b.r2 * (0.8 + 0.4 * this.hash(x, y, z, 89)) ? b.id : 0;
  }

  // The geode a region holds, made the first time it is asked for, or null.
  geode(gx, gy, gz) {
    const k = gx + ',' + gy + ',' + gz;
    let g = this.geodes.get(k);
    if (g !== undefined) return g;
    g = null;
    const R = GEODE_REGION, r = 2 + Math.floor(this.hash(gx, gy, gz, 91) * 9);
    if (this.hash(gx, gy, gz, 93) < 0.1) {
      const at = salt => r + Math.floor(this.hash(gx, gy, gz, salt) * (R - 2 * r));
      const cx = gx * R + at(95), cy = gy * R + at(97), cz = gz * R + at(99), kind = GEODES[Math.floor(this.hash(gx, gy, gz, 101) * GEODES.length)];
      if (this.column(cx, cz).top - cy >= 16 + r) {
        const has = n => !!this.blocks.byName[n], other = kind[1] !== kind[0] && has(kind[1]) ? kind[1] : null;
        g = { cx, cy, cz, r, gem: this.id(kind[0]), other: other ? this.id(other) : 0, rock: this.id(kind[2]), calcite: this.id(kind[3]),
          crystal: other && /_budding$/.test(other) && has(kind[0] + '_crystal') ? this.id(kind[0] + '_crystal') : 0 };
      }
    }
    if (this.geodes.size > 20000) this.geodes.clear();
    this.geodes.set(k, g);
    return g;
  }

  // A geode's cell, or -1 outside every geode.
  geodeAt(x, y, z) {
    const R = GEODE_REGION, g = this.geode(Math.floor(x / R), Math.floor(y / R), Math.floor(z / R));
    if (!g) return -1;
    const far = (a, b, c) => Math.hypot(a - g.cx, b - g.cy, c - g.cz), d = far(x, y, z);
    if (d > g.r) return -1;
    if (d > g.r - 1) return g.rock;
    if (d > g.r - 2) return g.calcite;
    const inner = (a, b, c) => g.other && this.hash(a, b, c, 103) < 0.01 ? g.other : g.gem;
    if (d > g.r - 3) return inner(x, y, z);
    if (g.crystal) for (const [dx, dy, dz] of SIX) {
      const a = x + dx, b = y + dy, c = z + dz, e = far(a, b, c);
      if (e > g.r - 3 && e <= g.r - 2 && inner(a, b, c) === g.other) return g.crystal;
    }
    return AIR;
  }

  // Which way a cell lies: as turned; given its block, a crystal or flowstone not turned stands up from what holds it.
  facingAt(x, y, z, b) {
    const f = this.facing.size ? this.facing.get(x + ',' + y + ',' + z) : undefined, d = b === undefined ? null : this.blocks.list[b];
    if (f !== undefined || !d || !d.footed) return f || 0;
    // In a column of footed blocks, from the end that rests on something.
    for (const [dy, t] of [[-1, 0], [1, 12]]) {
      let k = 1, n = this.blocks.list[this.get(x, y + dy, z)];
      while (k < 8 && n && n.footed) n = this.blocks.list[this.get(x, y + dy * ++k, z)];
      if (k > 1 && n && n.id !== AIR && !n.liquid && !n.plant) return t;
    }
    for (const [dx, dy, dz, t] of FOOT_TURNS) { const n = this.blocks.list[this.get(x + dx, y + dy, z + dz)]; if (n && n.id !== AIR && !n.liquid && !n.plant) return t; }
    return 0;
  }

  // A flowstone stone's sections, 1 to 4, by its id, or null.
  flowOf(b) {
    if (!this.flows) {
      this.flows = new Map();
      for (const n of FLOW_STONES) if (this.blocks.byName[n] && this.blocks.byName[n + '_flowstone_4']) this.flows.set(this.id(n), [1, 2, 3, 4].map(i => this.id(n + '_flowstone_' + i)));
    }
    return this.flows.get(b) || null;
  }

  // Whether a flowstone stone may lie within 4 above or below: a rock blob or geode of one in those regions.
  flowNear(x, y, z) {
    const R = ROCK_REGION, G = GEODE_REGION;
    for (const yy of new Set([y - 4, y + 4].map(v => Math.floor(v / R)))) { const b = this.rockBlob(Math.floor(x / R), yy, Math.floor(z / R)); if (b && this.flowOf(b.id)) return true; }
    for (const yy of new Set([y - 4, y + 4].map(v => Math.floor(v / G)))) { const g = this.geode(Math.floor(x / G), yy, Math.floor(z / G)); if (g && (this.flowOf(g.rock) || this.flowOf(g.calcite))) return true; }
    return false;
  }

  // A cave cell's flowstone, or air: hung from a flowstone stone above first, else stood on one below, its length cut
  // short by the cave, the section by its place from the tip.
  flowstoneAt(x, y, z, col) {
    if (!this.flowNear(x, y, z)) return AIR;
    for (const dir of [1, -1]) for (let k = 1; k <= 4; k++) {
      const b = this.natural(x, y + dir * k, z, col, true);
      if (b === AIR) continue;
      const f = this.flowOf(b); if (!f) break;
      const at = y + dir * k, r = this.hash(x, at, z, dir > 0 ? 107 : 109);
      let n = 0, sum = 0;
      for (let L = 1; L <= 4 && !n; L++) { sum += FLOW_FILL[L - 1]; if (r < sum) n = L; }
      if (k > n) break;
      let len = k;
      while (len < n && this.natural(x, at - dir * (len + 1), z, col, true) === AIR) len++;
      return f[flowSection(len - k + 1, len) - 1];
    }
    return AIR;
  }

  // The block the seed puts at a cell, before anyone changed anything; bare, a cave cell is air without its flowstones.
  natural(x, y, z, col, bare) {
    if (this.flat) return y <= FLOOR ? this.id('bp_floor') : AIR;
    const top = col.top;
    if (y > top) {
      if (col.grows && y <= top + col.grows.tall) return this.id(col.grows.block);
      if (col.tree && y <= top + col.tree.tall) return this.id(col.tree.trunk);
      if (col.lily && y === SEA + 1) return this.id('waterlily');
      return y <= SEA ? this.id('water') : AIR;
    }
    if (y === top) return this.id(col.skin);
    if (y >= top - 3) return this.id(col.dry ? 'redstone_sand' : col.frost ? 'permafrost' : col.skin === 'clay' && y === top - 1 ? 'clay' : 'dirt');
    // Underground, forever down: caves as bands of 3D noise, ores rarer and finer the deeper they lie.
    const geode = y < top - 4 ? this.geodeAt(x, y, z) : -1;
    if (geode >= 0) return geode;
    if (y < top - 4 && Math.abs(this.noise.caves.GetNoise(x, y * 1.6, z)) < 0.08) return bare || top - y < 16 ? AIR : this.flowstoneAt(x, y, z, col);
    const depth = top - y, r = this.hash(x, y, z, 11);
    let sum = 0;
    for (const [name, p, from] of ORES) { sum += p * Math.min(1, depth / 40 + 0.4); if (r < sum && depth >= from) return this.id(this.hash(x, y, z, 13) < 0.5 || !this.blocks.byName[name + '_alt'] ? name : name + '_alt'); }
    const rock = this.rockAt(x, y, z);
    if (rock) return rock;
    if (this.hash(x, y, z, 17) < 0.01) return this.id('gravel_dirt');
    return this.id('stone');
  }

  // A piece, made the first time it is asked for: its cells from the seed, then the tree crowns that reach into it.
  chunk(cx, cy, cz) {
    const k = this.key(cx, cy, cz);
    let c = this.chunks.get(k);
    if (c) return c;
    c = new Uint16Array(CHUNK * CHUNK * CHUNK);
    const y0 = cy * CHUNK;
    for (let lx = 0; lx < CHUNK; lx++) for (let lz = 0; lz < CHUNK; lz++) {
      const x = cx * CHUNK + lx, z = cz * CHUNK + lz, col = this.column(x, z);
      if (y0 > col.top + 8 && y0 > SEA) continue;
      for (let ly = 0; ly < CHUNK; ly++) c[(ly * CHUNK + lz) * CHUNK + lx] = this.natural(x, y0 + ly, z, col);
    }
    for (let tx = cx * CHUNK - 2; tx < cx * CHUNK + CHUNK + 2; tx++) for (let tz = cz * CHUNK - 2; tz < cz * CHUNK + CHUNK + 2; tz++) {
      const col = this.column(tx, tz);
      if (!col.tree) continue;
      const crown = col.top + col.tree.tall, leaf = this.id(col.tree.leaf), shape = col.tree.shape, apple = this.id('apple_hanging');
      const hang = this.vines && !shape && !col.tree.apples && this.blocks.byName.vine;
      for (let dx = -2; dx <= 2; dx++) for (let dz = -2; dz <= 2; dz++) for (let dy = -3; dy <= 1; dy++) {
        if (dx === 0 && dz === 0 && dy < 1) continue;
        // A pine's crown narrows to a point; a bush is a small mound round its stem; the rest are round.
        const across = Math.hypot(dx, dz), side = Math.abs(dx) + Math.abs(dz);
        // At the outer edge under an ordinary broadleaf crown, never through a neighbouring trunk.
        const vine = hang && dy === -2 && side === 2 && this.hash(tx+dx,crown,tz+dz,93)<0.12;
        if (!vine && (shape === 'cone' ? across > [2.5, 2.2, 1.5, 1, 0][dy + 3] : shape === 'bush' ? dy < 0 || side > 1 : dy < -1 || side + Math.abs(dy) > 3)) continue;
        const x = tx + dx, y = crown + dy, z = tz + dz;
        if (x < cx * CHUNK || x >= cx * CHUNK + CHUNK || z < cz * CHUNK || z >= cz * CHUNK + CHUNK || y < y0 || y >= y0 + CHUNK) continue;
        const i = ((y - y0) * CHUNK + (z - cz * CHUNK)) * CHUNK + (x - cx * CHUNK);
        // An apple tree's apples hang in the lowest leaves.
        if (c[i] === AIR) c[i] = vine ? hang.id : col.tree.apples && dy === -1 && this.hash(x, y, z, 79) < 0.2 ? apple : leaf;
      }
    }
    this.chunks.set(k, c);
    this.trim(k);
    if (this.onChunk) this.onChunk(k);
    return c;
  }

  // Far pieces nobody changed are let go, and made again if asked; keep is the one just made. A cell holds a block in
  // 16 bits, so fewer pieces are kept than when it held 8.
  trim(keep) {
    if (this.chunks.size > 1500) for (const [old] of this.chunks) { if (this.chunks.size <= 1250) break; if (!this.changedChunks.has(old) && old !== keep) this.chunks.delete(old); }
  }

  // A piece made elsewhere from the same seed, taken as it is unless this world has it already. Whatever watches new
  // chunks (onChunk) hears of each made here or taken.
  adopt(cx, cy, cz, cells) {
    const k = this.key(cx, cy, cz);
    if (this.chunks.has(k) || cells.length !== CHUNK * CHUNK * CHUNK) return false;
    this.chunks.set(k, cells); this.trim(k); if (this.onChunk) this.onChunk(k); return true;
  }

  where(x, y, z) {
    const cx = Math.floor(x / CHUNK), cy = Math.floor(y / CHUNK), cz = Math.floor(z / CHUNK);
    return { cx, cy, cz, i: ((y - cy * CHUNK) * CHUNK + (z - cz * CHUNK)) * CHUNK + (x - cx * CHUNK) };
  }

  get(x, y, z) {
    if (Math.abs(x) > CAP || Math.abs(y) > CAP || Math.abs(z) > CAP) return AIR;
    const w = this.where(x, y, z);
    return this.chunk(w.cx, w.cy, w.cz)[w.i];
  }

  // A page-frame read that must never make terrain. Movement, aiming and the minimap use this while the worker is
  // preparing the next piece; undefined means that piece is not ready yet. Editing and explicit generation use get.
  peek(x, y, z) {
    if (Math.abs(x) > CAP || Math.abs(y) > CAP || Math.abs(z) > CAP) return AIR;
    const w = this.where(x, y, z), c = this.chunks.get(this.key(w.cx, w.cy, w.cz));
    return c ? c[w.i] : undefined;
  }

  // The blueprint world's floor stays as it is.
  floor(y) { return this.flat && y <= FLOOR; }

  set(x, y, z, b, by) {
    if (Math.abs(x) > CAP || Math.abs(y) > CAP || Math.abs(z) > CAP || this.floor(y)) return false;
    const w = this.where(x, y, z), c = this.chunk(w.cx, w.cy, w.cz), was = c[w.i];
    if (was === b) return false;
    c[w.i] = b;
    this.changedChunks.add(this.key(w.cx, w.cy, w.cz));
    const cell = x + ',' + y + ',' + z;
    this.facing.delete(cell);
    if (b === AIR) { this.built.delete(cell); this.bits.delete(cell); } else this.built.add(cell);
    this.changed.push({ x, y, z, was, now: b, by: by || 'you', at: Date.now() });
    return true;
  }

  solid(x, y, z) {
    const b = this.get(x, y, z), d = this.blocks.list[b];
    if (b !== AIR && !d.liquid && !d.marker && !d.plant) return true;
    return this.bits.has(x + ',' + y + ',' + z);
  }

  setBit(x, y, z, bx, by, bz, colour) {
    if (this.floor(y)) return false;
    const cell = x + ',' + y + ',' + z, here = this.get(x, y, z);
    if (here !== AIR && !this.blocks.list[here].liquid) return false;
    let grid = this.bits.get(cell);
    if (!grid) { grid = new Uint32Array(BITS * BITS * BITS); this.bits.set(cell, grid); }
    // A colour alone keeps the material of a bit already there (painted), else is matter; a whole bit is kept as given.
    const i = (by * BITS + bz) * BITS + bx;
    grid[i] = colour === null ? 0 : colour > 0xffffff ? colour >>> 0 : withMaterial(colour, grid[i] ? grid[i] >>> 24 : MATTER);
    if (!grid.some(v => v)) this.bits.delete(cell); else this.built.add(cell);
    this.changed.push({ x, y, z, bit: [bx, by, bz], now: colour, by: 'you', at: Date.now() });
    return true;
  }

  // A whole grid of bits into one cell, in place of what was there: a block cut into, or a copied piece placed.
  fill(x, y, z, grid, by) {
    if (this.floor(y)) return false;
    const cell = x + ',' + y + ',' + z;
    if (this.get(x, y, z) !== AIR) this.set(x, y, z, AIR, by);
    if (grid && grid.some(v => v)) { this.bits.set(cell, grid); this.built.add(cell); } else { this.bits.delete(cell); this.built.delete(cell); }
    this.changed.push({ x, y, z, fill: true, by: by || 'you', at: Date.now() });
    return true;
  }

  turn(x, y, z, f, by) {
    if (this.floor(y)) return false;
    const cell = x + ',' + y + ',' + z, b = this.get(x, y, z);
    if (b === AIR && !this.bits.has(cell) || this.blocks.list[b].liquid) return false;
    f = ((f | 0) % 24 + 24) % 24;
    if (f) this.facing.set(cell, f); else this.facing.delete(cell);
    this.changed.push({ x, y, z, turn: f, by: by || 'you', at: Date.now() });
    return true;
  }

  // Where it is safe to stand: just above the ground, or the water's top.
  spawn(x, z) {
    const top = this.column(x, z).top;
    for (let y = Math.max(top, SEA) + 8; y > top - 64; y--) if (this.solid(x, y, z)) return { x: x + 0.5, y: y + 1, z: z + 0.5 };
    return { x: x + 0.5, y: Math.max(top, SEA) + 1, z: z + 0.5 };
  }

  // Only changed pieces are saved, as the cells that differ from the seed's.
  save() {
    const edits = [];
    const fresh = this.changedChunks.size ? new World(this.seed, this.blocks, this) : null;
    for (const k of this.changedChunks) {
      const c = this.chunks.get(k); if (!c) continue;
      const [cx, cy, cz] = k.split(',').map(Number), f = fresh.chunk(cx, cy, cz);
      for (let i = 0; i < c.length; i++) if (c[i] !== f[i]) edits.push([k, i, c[i]]);
    }
    const bits = [];
    for (const [cell, grid] of this.bits) bits.push([cell, Array.from(grid)]);
    // Blocks by name (version 3), so blocks added to the page later never change what a save holds.
    return { seed: this.seed, version: 3, flat: this.flat || undefined, terrain: this.terrain, forage: this.forage || undefined, vines: this.vines || undefined, names: this.blocks.list.map(b => b.name), edits, bits, materials: materialsSaved(), facing: [...this.facing], trees: this.trees.size ? [...this.trees] : undefined };
  }

  load(data) {
    this.chunks.clear(); this.bits.clear(); this.built.clear(); this.changedChunks.clear(); this.facing.clear(); this.trees.clear();
    if (data.version !== 2 && data.version !== 3) return;
    this.forage = !this.flat && data.forage === true;
    this.vines = !this.flat && data.vines === true;
    this.terrain = !this.flat && data.terrain === 'riverside-v1' ? data.terrain : undefined;
    this.columns.clear(); this.rocks.clear(); this.geodes.clear();
    const since = this.blocks.byName[SINCE_V2].id;
    const idOf = data.version === 3 ? data.names.map(n => this.blocks.byName[n] ? this.blocks.byName[n].id : this.id('stone')) : null;
    for (const [k, i, n] of data.edits || []) {
      const b = idOf ? idOf[n] : n >= since ? n + SINCE_V2_COUNT : n;
      const [cx, cy, cz] = k.split(',').map(Number), c = this.chunk(cx, cy, cz);
      c[i] = b; this.changedChunks.add(k);
      const lx = i % CHUNK, lz = Math.floor(i / CHUNK) % CHUNK, ly = Math.floor(i / (CHUNK * CHUNK));
      if (b !== AIR) this.built.add((cx * CHUNK + lx) + ',' + (cy * CHUNK + ly) + ',' + (cz * CHUNK + lz));
    }
    const known = n => !!this.blocks.byName[n];
    for (const [cell, grid] of data.bits || []) { this.bits.set(cell, materialsIn(Uint32Array.from(grid), data.materials, known)); this.built.add(cell); }
    for (const [cell, f] of data.facing || []) this.facing.set(cell, f);
    for (const [cell, t] of data.trees || []) if (typeof cell === 'string' && t && typeof t === 'object') this.trees.set(cell, Object.assign({}, t));
  }
}
