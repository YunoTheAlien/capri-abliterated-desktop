import { ROCK_NAMES } from './kenney.js';
import { mineralDrops } from './harvest-materials.js';

export function harvestRules(blocks) {
  // What a broken block gives by its matter: what always comes as [item, least, most], what may come as [item, least,
  // most, chance], or with two chances, from fresh grass to fully grown. An item counts once it is drawn.
  const ROCKY = [['rocks', 2, 4]], PARTS = {
    grass: [['dirt', 1, 1], ['seeds', 1, 1, 0.05, 0.25], ['flower', 1, 1, 0.02, 0.1]],
    dirt: [['dirt', 1, 1], ['worm', 1, 1, 0.05], ['small_stone', 1, 1, 0.1]], dirt_sand: [['dirt', 1, 1], ['worm', 1, 1, 0.05], ['small_stone', 1, 1, 0.1]],
    dirt_snow: [['dirt', 1, 1], ['snowball', 1, 1, 0.5]], sand: [['sand', 1, 1], ['shell', 1, 1, 0.03]],
    gravel_dirt: [['gravel', 2, 4], ['flint', 1, 1, 0.15], ['bone_fragments', 1, 1, 0.12]], snow: [['snowball', 2, 4]], ice: [['ice_shard', 1, 3]],
    stone: ROCKY, cobble: ROCKY, flagstone: ROCKY, greystone: ROCKY, redstone: ROCKY, cobble_desert: ROCKY, cobble_mossy: [['rocks', 2, 4], ['moss', 1, 1, 0.5]], fence_stone: [['rocks', 1, 3]],
    rock: [['rocks', 2, 4], ['flint', 1, 1, 0.1]], rock_moss: [['rocks', 2, 3], ['moss', 1, 1]], stone_dirt: [['rocks', 1, 2], ['dirt', 1, 1]],
    stone_grass: [['rocks', 1, 2], ['seeds', 1, 1, 0.1]], stone_snow: [['rocks', 1, 2], ['snowball', 1, 1]],
    stone_sand: [['sand', 1, 3], ['rocks', 1, 1]], redstone_sand: [['redsand', 1, 3], ['rocks', 1, 1]], greystone_sand: [['greysand', 1, 3], ['rocks', 1, 1]],
    leaves: [['stick', 1, 2], ['sapling', 1, 1, 0.1], ['apple', 1, 1, 0.03], ['leaf_litter', 1, 2]],
    leaves_orange: [['stick', 1, 2], ['sapling', 1, 1, 0.1], ['leaf_litter', 1, 2]],
    cactus: [['fibre', 1, 2], ['cactus_fruit', 1, 1, 0.1]], wheat4: [['wheat', 1, 2], ['seeds', 1, 2]],
    brick: [['loose_brick', 2, 4]], brick_grey: [['loose_brick', 2, 4]], glass: [['glass_shard', 2, 4]], glass_clear: [['glass_shard', 2, 4]],
    fence_wood: [['stick', 2, 3]], table: [['planks', 2, 3], ['stick', 1, 2]], oven: [['rocks', 3, 5], ['raw_iron', 1, 1, 0.2]]
  };
  PARTS.leaves_solid = PARTS.leaves; PARTS.leaves_orange_solid = PARTS.leaves_orange;
  for (const n of ['log', 'trunk_white', 'trunk_mid']) PARTS[n] = [[n, 1, 1], ['bark', 1, 1, 0.2]];
  for (const n of ['grass1', 'grass2', 'grass3', 'grass4', 'grass_brown', 'grass_tan']) PARTS[n] = [['seeds', 1, 1, 0.15, 0.5], ['flower', 1, 1, 0.05, 0.15], ['fibre', 1, 1, 0.3]];
  for (const n of ['wheat1', 'wheat2', 'wheat3']) PARTS[n] = [['seeds', 1, 1]];
  for (const n of ['mushroom_brown', 'mushroom_red', 'mushroom_tan']) PARTS[n] = [[n, 1, 1], ['spores', 1, 1, 0.1]];
  for (const n of ['trunk_pine', 'trunk_jungle', 'trunk_acacia']) PARTS[n] = [[n, 1, 1], ['bark', 1, 1, 0.2]];
  for (const n of ['leaves_aspen', 'leaves_jungle', 'leaves_acacia', 'needles_pine', 'bush_leaves', 'acacia_bush_leaves', 'blueberry_bush']) { PARTS[n] = PARTS.leaves_orange; }
  PARTS.blueberry_bush_ripe = [['stick', 1, 1], ['berries', 1, 3]];
  for (const n of ['fern1', 'fern2', 'fern3', 'marram1', 'marram2', 'marram3', 'jungle_grass']) PARTS[n] = [['seeds', 1, 1, 0.15, 0.5], ['fibre', 1, 1, 0.3]];
  PARTS.fallen_branch = [['stick', 1, 2]];
  PARTS.dry_shrub = [['stick', 1, 2]]; PARTS.apple_hanging = [['apple', 1, 1]];
  // Rocks break to rocks; the soft ones go sooner, the hard ones later.
  for (const n of ROCK_NAMES) PARTS[n] = ROCKY;
  for (const n of ['calcite','calcite_grey','calcite_orange','limestone_blue','limestone_white'])
    PARTS[n] = [['rocks',1,2],['calcite_chip',1,2]];
  for (const [ore, piece] of [['stone_coal', 'coal'], ['stone_iron', 'raw_iron'], ['stone_browniron', 'raw_browniron'], ['stone_gold', 'raw_gold'], ['stone_silver', 'raw_silver'], ['stone_diamond', 'diamond'], ['redstone_emerald', 'emerald'], ['greystone_ruby', 'ruby'], ['stone_copper', 'raw_copper'], ['stone_tin', 'raw_tin']])
    for (const n of [ore, ore + '_alt']) PARTS[n] = [['rocks', 1, 2], [piece, 1, 1]];
  for (const n of ['track_straight', 'track_straight_alt', 'track_corner', 'track_corner_alt']) PARTS[n] = [['iron_bit', 1, 1], ['stick', 1, 1]];
  Object.assign(PARTS, mineralDrops, {
    dry_dirt:[['dry_dirt',1,1],['small_stone',1,1,.15]],
    permafrost:[['dirt',1,1],['ice_shard',1,2]],
    permafrost_stones:[['dirt',1,1],['rocks',1,2],['ice_shard',1,1]],
    permafrost_moss:[['dirt',1,1],['moss',1,1],['ice_shard',1,1]],
    litter_coniferous:[['dirt',1,1],['leaf_litter',1,2]],
    litter_rainforest:[['dirt',1,1],['leaf_litter',1,2],['stick',1,1,.25]],
    obsidian:[['obsidian_shard',2,4]],
    trunk_bottom:[['log',1,1],['bark',1,1,.2]]
  });
  for (const name of ['clay','greysand','redsand','sapling','log_stripped','wood_red','planks',
                      'planks_pine','planks_aspen','planks_jungle','planks_acacia']) PARTS[name]=[[name,1,1]];
  for (const name of ['pine_bush_stem','acacia_bush_stem','bush_stem']) PARTS[name]=[['stick',1,2]];
  // Clippers preserve the precise block variant. Ordinary harvesting uses the part table.
  const clippedParts = new Set();
  for (const b of blocks.list) {
    if (!b) continue;
    const n=b.name;
    if (n.startsWith('coral_')) { PARTS[n]=[['coral_fragment',1,2]]; continue; }
    else if (n.startsWith('flower_')) PARTS[n]=[['flower',1,1],['seeds',1,1,.25]];
    else if (/^cotton(?:_|$)|^wool(?:_|$)/.test(n)) PARTS[n]=[['wool',1,1]];
    else if (n==='dry_grass') PARTS[n]=[['dry_dirt',1,1]];
    else if (/^(?:leaves|needles_|bush_leaves|acacia_bush_leaves)/.test(n)) PARTS[n] ||= PARTS.leaves_orange;
    else if (!b.clippable && !/^(?:grass(?:[1-4]|_brown|_tan)?|fern[1-3]|marram[1-3]|jungle_grass|papyrus|kelp|waterlily|dry_shrub|cactus|blueberry_bush(?:_ripe)?|vines?(?:_.*)?|.*_vines?|flower(?:_.*)?)$/.test(n)) continue;
    PARTS[n] ||= [['fibre',1,2]];
    clippedParts.add(n);
  }
  return {parts:PARTS, clippedParts};
}

// Index the stock rules once. Looking at a material should never roll loot or scan the world.
export function harvestGuide(blocks, parts, clippedParts, usesParts) {
  const sources = new Map();
  for (const b of blocks.list) {
    if (!b || b.hidden || b.name.endsWith('_alt')) continue;
    for (const [item,...amount] of parts[b.name] || []) {
      if (item===b.name) continue;
      if (!sources.has(item)) sources.set(item,[]);
      sources.get(item).push([b.name,...amount]);
    }
  }
  for (const rows of sources.values()) rows.sort((a,b)=>(b[4]??b[3]??1)-(a[4]??a[3]??1));
  return name => {
    const block=blocks.byName[name], clip=clippedParts.has(name);
    const rows=block ? (usesParts(name) ? parts[name] || [] : []) :
      (sources.get(name) || []).filter(([source])=>usesParts(source));
    if (!rows.length || (rows.length===1 && rows[0][0]===name)) return null;
    const title=block?'When broken':rows.length>4?'Common sources':'Found in';
    return {title,clip,rows:rows.slice(0,4).map(([item,min,max,low,high])=>{
      const amount=min===max?String(min):min+'–'+max;
      const chance=low===undefined?'':Math.round(low*100)+(high===undefined?'':'–'+Math.round(high*100))+'%';
      return {item,amount,chance};
    })};
  };
}

// Fail the catalogue check when a future block silently falls back to a whole cube
// or a missing item would be skipped by the gameplay draw.
export function auditHarvest(blocks, parts, known) {
  const wrong=[];
  for (const b of blocks.list) {
    if (!b || b.hidden || b.liquid || b.marker || b.name==='air' || b.pixels) continue;
    const row=parts[b.name];
    if (!row?.length) { wrong.push('no harvest rule for '+b.name); continue; }
    for (const [name,min,max,low,high] of row) {
      if (!known(name)) wrong.push(b.name+' missing '+name);
      if (!Number.isInteger(min) || min<1 || !Number.isInteger(max) || max<min ||
          [low,high].some(n=>n!==undefined && (!Number.isFinite(n) || n<0 || n>1))) wrong.push('invalid yield '+b.name+' / '+name);
    }
  }
  return wrong;
}
