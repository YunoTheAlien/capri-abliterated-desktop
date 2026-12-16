// Stand-in gear for seeing Storage filled: each painted armour material in each piece, trinkets and tame gear, with
// their painted pictures and a stock item's shape. Made only when asked for; never found in the world.

// Each material: its sheet, its word, its strength and the colour its borrowed shape is tinted on the figure.
const MATERIALS = [['padded-cloth', 'Padded', 1, 0xb59a6e], ['light-leather-fur', 'Fur', 2, 0x8d6a48], ['leather', 'Leather', 2, 0x8a5631],
  ['reinforced-studded-leather', 'Studded', 3, 0x6a4529], ['heavy-hardened-leather', 'Hardened', 4, 0x4f3322], ['copper', 'Copper', 4, 0xb86a36],
  ['iron', 'Iron', 5, 0x9aa1a8], ['gold', 'Gold', 5, 0xd9a82c], ['diamond', 'Diamond', 7, 0x5fc8d8]];
// Each piece: its cell on the sheets, the slot kind it takes, the stock item it borrows a shape from, its word, and
// its stats for a material of strength t.
const PIECES = [
  ['head', 'Head', 'hat', 'helm', t => ({ armour: t, health: Math.ceil(t / 2) })],
  ['chest', 'Body', 'leather_tunic', 'coat', t => ({ armour: 2 * t, health: t, warmth: Math.max(1, 6 - t), speed: t > 4 ? -t : 0 })],
  ['back', 'Back', 'trail_pack', 'pack', t => ({ health: 1, carry: 6 + 2 * t })],
  ['waist', 'Belt', 'trail_belt', 'belt', t => ({ carry: t, armour: Math.floor(t / 2) })],
  ['arms', 'Bracelet', 'trail_bracers', 'bracers', t => ({ armour: t })],
  ['hands', 'Hands', 'trail_gloves', 'gloves', t => ({ armour: Math.ceil(t / 2), warmth: 1 })],
  ['legs', 'Legs', 'trail_trousers', 'leggings', t => ({ armour: t + 1, warmth: 2 })],
  ['feet', 'Feet', 'trail_boots', 'boots', t => ({ armour: Math.ceil(t / 2), speed: t > 4 ? -2 : 2 })],
];
// Trinkets and tame gear: a slot kind, a label and a painted picture; no shape, so only Storage shows them.
const EXTRAS = [
  ['ph_tooth_necklace', 'Neck', 'Tooth necklace', 'gui/trinkets-wearables', 'neck', { ward: 1 }],
  ['ph_ruby_ring', 'Ring', 'Ruby ring', 'gui/trinkets-wearables', 'ring_1', { magic: 2 }],
  ['ph_band_ring', 'Ring', 'Silver band', 'gui/trinkets-wearables', 'ring_2', { ward: 1 }],
  ['ph_belt_charm', 'Charm', 'Belt charm', 'gui/trinkets-wearables', 'belt_charm', { poison_resist: 2 }],
  ['ph_spellbook', 'Spellbook', 'Field spellbook', 'gui/trinkets-wearables', 'spellbook', { magic: 4 }],
  ['ph_ears', 'Head accessory', 'Fox ears', 'gui/trinkets-wearables', 'ears', {}],
  ['ph_tail', 'Back accessory', 'Fox tail', 'gui/extra-zones-tame-gear', 'tail', {}],
  ['ph_body_feature', 'Body accessory', 'Glow marks', 'gui/extra-zones-tame-gear', 'body_feature', {}],
  ['ph_collar', 'Necklace', 'Tame collar', 'gui/extra-zones-tame-gear', 'collar', { ward: 1 }],
  ['ph_tame_charm', 'Charm', 'Tame charm', 'gui/extra-zones-tame-gear', 'charm', { health: 1 }],
  ['ph_harness', 'Body accessory', 'Harness', 'gui/extra-zones-tame-gear', 'harness', { carry: 4 }],
  ['ph_tame_pack', 'Back', 'Saddle bags', 'gui/extra-zones-tame-gear', 'pack', { carry: 12 }],
  ['ph_saddle', 'Belt', 'Saddle', 'gui/extra-zones-tame-gear', 'saddle', { speed: 4 }],
];
const tidy = stats => Object.fromEntries(Object.entries(stats).filter(([, v]) => v));
const armourName = (mat, piece) => 'ph_' + mat.replace(/-/g, '_') + '_' + piece;

// Every stand-in by name, in the same form as the stock worn things: shaped ones fit where their stock item fits.
export function placeholderWear(stock) {
  const out = {};
  for (const [mat, word, t, tint] of MATERIALS) for (const [cell, slot, shape, noun, stats] of PIECES) {
    const s = stock[shape]; if (!s) continue;
    out[armourName(mat, cell)] = { label: word + ' ' + noun, slot, shape, tint, atlas: [mat, cell], placeholder: true,
      skinFamily: s.skinFamily, replaces: s.replaces, hides: s.hides, carries: cell === 'back' ? 12 + 2 * t : undefined, stats: tidy(stats(t)), on: s.on, fit: s.fit };
  }
  for (const [name, slot, label, sheet, cell, stats] of EXTRAS)
    out[name] = { label, slot, sheet: [sheet, cell], placeholder: true, stats: tidy(stats), on: ['head_'], fit: { any: { at: [0, 0, 0] } } };
  return out;
}
// What the player wears: one full set of a material, by slot kind and which of that kind.
export const PLAYER_GEAR = material => [
  ...PIECES.map(([cell, slot]) => [slot, 0, armourName(material, cell)]),
  ['Neck', 0, 'ph_tooth_necklace'], ['Ring', 0, 'ph_ruby_ring'], ['Ring', 1, 'ph_band_ring'], ['Charm', 0, 'ph_belt_charm'],
  ['Spellbook', 0, 'ph_spellbook'], ['Head accessory', 0, 'ph_ears'], ['Back accessory', 0, 'ph_tail'], ['Body accessory', 0, 'ph_body_feature'],
];
// Each stand-in tame: its kind, name, mode, hunger, armour, and what it wears (material armour and tame gear).
export const TAME_GEAR = [
  ['fox', 'Rusty', 'follow', 8, 2, 'leather', ['Body'], ['ph_collar', 'ph_tame_pack']],
  ['ferret', 'Bean', 'wander', 3, 2, 'padded-cloth', ['Body'], ['ph_collar']],
  ['chicken', 'Hen 1', 'sit', 9, 0, null, [], []],
  ['crab', 'Pebble', 'wander', 6, 4, 'copper', ['Head', 'Body'], ['ph_tame_charm']],
  ['raptor', 'Ash', 'follow', 6, 9, 'iron', ['Head', 'Body', 'Bracelet', 'Legs', 'Feet'], ['ph_collar', 'ph_saddle', 'ph_tame_pack', 'ph_tame_charm']],
  ['fox', 'Ember', 'sit', 10, 4, 'gold', ['Head', 'Body'], ['ph_harness']],
];
export const tameArmour = (material, slot) => { const p = PIECES.find(x => x[1] === slot); return p && material ? armourName(material, p[0]) : null; };
// A spread for the bag that fits its cells: every piece of two materials, then the trinkets, so each slot has choices.
export const BAG_GEAR = ['gold', 'diamond'].flatMap(m => PIECES.map(([cell]) => armourName(m, cell)))
  .concat(EXTRAS.map(e => e[0]));
// Full and part stacks of everyday things for the bag, so counts and full cells show: item name and how many.
export const BAG_STACKS = [['planks', 64], ['cobble', 64], ['log', 64], ['glass', 40], ['fish', 12]];
// The test kit's chest: its name and room, and what it holds: every material in every piece, the trinkets and tame
// gear, and full stacks of everyday things.
export const KIT_CHEST = { name: 'Test chest', size: 108 };
const KIT_STACKS = [['planks', 64], ['cobble', 64], ['log', 64], ['stone', 64], ['brick', 64], ['glass', 64], ['berries', 20], ['fish', 12]];
export const KIT_ITEMS = () => MATERIALS.flatMap(([mat]) => PIECES.map(([cell]) => armourName(mat, cell)))
  .concat(EXTRAS.map(e => e[0]), KIT_STACKS.flatMap(([item, n]) => Array(n).fill(item)));
// A stand-in chest beside the player: its name, its room, and what it holds by item and count, shown as nearby.
export const NEARBY_CHEST = { name: 'Oak chest', size: 27, holds: [['planks', 64], ['planks', 64], ['stone', 64], ['brick', 32], ['fish', 8], ['berries', 20]] };
// The chest itself: one cell of bits, plank body, darker lid, iron bands and a latch; its lid makes it a piece.
export function standInChest() {
  const N = 16, g = new Array(N * N * N).fill(0), argb = c => (0xff000000 | c) >>> 0;
  const box = (x0, x1, y0, y1, z0, z1, c) => { for (let y = y0; y <= y1; y++) for (let z = z0; z <= z1; z++) for (let x = x0; x <= x1; x++) g[(y * N + z) * N + x] = argb(c); };
  box(1, 14, 0, 9, 2, 13, 0x9a6a3c); box(2, 13, 1, 8, 3, 12, 0x6e4a2a);
  box(1, 14, 10, 13, 2, 13, 0x7d5430); box(1, 14, 13, 13, 3, 12, 0x8e6238);
  for (const x of [3, 12]) box(x, x, 0, 13, 1, 14, 0x55585c);
  box(1, 14, 9, 9, 1, 14, 0x55585c); box(7, 8, 7, 11, 14, 14, 0xc9a23a);
  return { name: 'Oak chest', kind: 'Build', size: [1, 1, 1], icon: 'box', version: 1, cells: [], bits: [[0, 0, 0, 0, g]], joints: [], zones: [{ kind: 'use', name: 'Lid', cells: [[0, 0, 0]], face: 4, facing: 0 }] };
}
