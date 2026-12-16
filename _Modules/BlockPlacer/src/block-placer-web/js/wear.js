// Worn things: each a block of bits (16 a side, as kitchen items) worn on a body's
// attachment points. A thing names the points it goes on, the first the body has; a pair goes on both of its points.
// Its fit per body kind, the maker's, places it there; the wearer's offset goes over that.
import { itemGrid } from './pieces.js';
import { STOCK_CLIPS } from './figure.js';

const N = 16, idx = (x, y, z) => (y * N + z) * N + x, argb = c => (0xff000000 | c) >>> 0;
// One place for model-detail policy. Components opt into these authoring grids; Video settings can later replace the
// near range without changing a blueprint or its saved parts tree.
export const MODEL_COMPONENT = { resolutions: [4, 8, 16, 32], detailRange: 8 };
// A grid drawn from boxes of bits, from x, to x, y, y, z, z, each a colour.
function boxes(list) {
  const g = new Uint32Array(N * N * N);
  for (const box of list) {
    if (box.length !== 7 || !box.slice(0, 6).every(Number.isInteger) || box.slice(0, 6).some(v => v < 0 || v >= N)
      || box[0] > box[1] || box[2] > box[3] || box[4] > box[5] || !Number.isFinite(box[6])) throw new Error('Invalid wearable bit box');
    const [x0, x1, y0, y1, z0, z1, c] = box;
    for (let x = x0; x <= x1; x++) for (let y = y0; y <= y1; y++) for (let z = z0; z <= z1; z++) g[idx(x, y, z)] = argb(c);
  }
  return g;
}
// The explorer uses the whole 16-cell item volume at half world scale. Expanding a design round the volume's centre
// first keeps its finished size while making each visible cell one thirty-second of a world block.
function detailed(list, factor) {
  const edge = (v, upper) => Math.max(0, Math.min(N, upper ? Math.ceil(N / 2 + (v - N / 2) * factor) : Math.floor(N / 2 + (v - N / 2) * factor)));
  return boxes(list.map(b => {
    const out = b.slice();
    for (const i of [0, 2, 4]) { out[i] = edge(b[i], false); out[i + 1] = edge(b[i + 1] + 1, true) - 1; }
    return out;
  }));
}
const GRIDS = {
  // Short hair is a wearable outside the skin head: one bit-deep cap and rear fall meet at the edge without sharing
  // head volume. The player and Neon's active model start with separate colour variants which can be replaced like
  // any other item; no selectable model name is hard-coded as the app identity.
  short_hair: () => boxes([[5, 10, 8, 8, 5, 10, 0x6a4426], [5, 10, 2, 7, 4, 4, 0x6a4426]]),
  neon_hair: () => boxes([[5, 10, 8, 8, 5, 10, 0xff6fb5], [5, 10, 2, 7, 4, 4, 0xff6fb5]]),
  // A cap: its crown, a darker band, a flat top and a peak to the front (+z).
  hat: () => boxes([[4, 11, 0, 3, 4, 11, 0x2f8f8a], [4, 11, 0, 0, 4, 11, 0x1f6662], [5, 10, 4, 4, 5, 10, 0x3aa39d], [5, 10, 0, 0, 12, 14, 0x1f6662]]),
  // One boot, worn on each foot: a shaft round the ankle, the foot to the front, a dark sole.
  boots: () => boxes([[6, 9, 2, 5, 5, 8, 0x6b4a2e], [6, 9, 0, 1, 5, 10, 0x6b4a2e], [6, 9, 0, 0, 5, 10, 0x2e241c], [6, 9, 5, 5, 5, 8, 0x8a6240]]),
  // A bow: a knot between two loops, two short tails below.
  ribbon: () => boxes([[3, 12, 2, 2, 7, 8, 0xe0325a], [3, 12, 4, 4, 7, 8, 0xe0325a], [3, 3, 3, 3, 7, 8, 0xe0325a], [12, 12, 3, 3, 7, 8, 0xe0325a],
    [7, 8, 2, 4, 7, 8, 0xb0204a], [6, 6, 0, 1, 7, 8, 0xe0325a], [9, 9, 0, 1, 7, 8, 0xe0325a]]),
  // The fox's pack: a strap over its back, a pouch with a flap and buckle on each side, a rolled blanket on top.
  foxpack: () => boxes([[0, 15, 10, 10, 7, 8, 0x4a3626], [0, 1, 4, 9, 5, 10, 0xb07a3c], [14, 15, 4, 9, 5, 10, 0xb07a3c],
    [0, 1, 8, 9, 5, 10, 0x8a5a2a], [14, 15, 8, 9, 5, 10, 0x8a5a2a], [0, 0, 7, 7, 7, 8, 0xd8b040], [15, 15, 7, 7, 7, 8, 0xd8b040],
    [3, 12, 11, 12, 6, 9, 0x4a7ca8], [5, 5, 11, 12, 6, 9, 0x6c6c70], [10, 10, 11, 12, 6, 9, 0x6c6c70]]),
};
// Human gear uses the same 1/16 item volume as every other worn thing.  Keeping the material palette outside the
// window means copper, gold, studded and pack-provided families can add skins without teaching the UI new cases.
const shade = (colour, by) => [16, 8, 0].reduce((out, shift) => out | Math.max(0, Math.min(255, (colour >> shift & 255) + by)) << shift, 0);
const tunic = (cloth, edge, buckle = 0xc79a42, under = shade(cloth, 24), strap = true) => {
  const light = under, dark = shade(edge, -18);
  const body = [
    [3, 12, 3, 13, 5, 10, light], [1, 14, 12, 14, 5, 10, edge],
    [2, 4, 4, 12, 8, 12, cloth], [11, 13, 4, 12, 8, 12, cloth], [5, 10, 4, 11, 9, 11, light],
    [3, 12, 2, 4, 9, 12, dark], [2, 3, 11, 13, 12, 14, dark], [3, 4, 9, 11, 12, 14, dark],
  ], across = [
    [4, 5, 7, 9, 12, 14, dark], [5, 6, 5, 7, 12, 14, dark], [6, 7, 3, 5, 12, 14, dark],
    [5, 6, 7, 8, 14, 14, shade(edge, 8)], [6, 7, 4, 5, 14, 14, shade(edge, 8)], [7, 9, 2, 4, 12, 14, buckle],
    [8, 8, 3, 3, 14, 15, dark],
  ];
  return boxes(body.concat(strap ? across : []));
};
const MATERIALS = {
  padded: [0x754526, 0x442719, 0xd0a13d, 0xd8c8aa], leather: [0x7c4425, 0x3e2518, 0xb87535],
  iron: [0xaeb5b5, 0x626b6d, 0xd8dddd], forest: [0x657343, 0x354326, 0x9b7a38],
};
Object.assign(GRIDS, {
  // Tousled hair made entirely outside the head volume: stepped crown, back layer, side locks and separate fringe.
  adventurer_hair: () => detailed([
    [4, 11, 9, 10, 4, 10, 0x5a2e19], [5, 10, 11, 11, 5, 9, 0x6d381d], [6, 8, 12, 12, 6, 8, 0x8a4b27],
    [3, 5, 8, 10, 5, 9, 0x6b351c], [10, 12, 8, 10, 5, 9, 0x733b1f], [4, 11, 6, 8, 3, 5, 0x4a2515],
    [3, 4, 5, 8, 4, 8, 0x5c2d18], [11, 12, 5, 8, 4, 8, 0x5c2d18], [4, 5, 8, 10, 10, 12, 0x7d4323],
    [6, 7, 10, 11, 10, 12, 0x67341b], [8, 9, 10, 11, 10, 12, 0x844826], [10, 11, 8, 10, 10, 12, 0x6f391e],
    [3, 4, 5, 7, 9, 10, 0x4d2615], [11, 12, 5, 7, 8, 10, 0x4d2615], [5, 5, 10, 11, 11, 12, 0x99572f],
    [7, 7, 11, 12, 10, 11, 0x7d4323], [9, 9, 10, 11, 11, 12, 0x96512b], [4, 10, 5, 6, 3, 4, 0x3f2114],
  ], 1.5),
  // The approved padded outfit keeps its diagonal strap as selectable component geometry, so it is not baked into
  // the cloth grid as a second copy. Other material previews keep their stock painted strap.
  padded_tunic: () => tunic(...MATERIALS.padded, false),
  leather_tunic: () => tunic(...MATERIALS.leather),
  iron_breastplate: () => tunic(...MATERIALS.iron),
  forest_tunic: () => tunic(...MATERIALS.forest),
  trail_scarf: () => boxes([
    [3, 12, 10, 13, 3, 6, 0xb87916], [2, 13, 10, 13, 9, 12, 0xd9971c],
    [1, 3, 10, 13, 6, 10, 0xc78618], [12, 14, 10, 13, 6, 10, 0xc78618],
    [3, 12, 9, 10, 10, 13, 0xe3a526], [4, 5, 11, 12, 13, 14, 0xf0bd3e],
  ]),
  trail_bracers: () => detailed([
    [6, 9, 7, 10, 6, 9, 0x57311d], [6, 9, 7, 8, 6, 9, 0x392218], [6, 9, 10, 10, 6, 9, 0x3f2719],
    [6, 9, 8, 9, 9, 10, 0x764524], [6, 6, 8, 9, 10, 10, 0xa56e32], [9, 9, 8, 9, 10, 10, 0xa56e32],
    [7, 8, 9, 9, 10, 11, 0xc39144], [7, 7, 7, 7, 10, 10, 0xd3a251],
  ], 1.5),
  trail_gloves: () => detailed([
    [6, 9, 6, 9, 6, 9, 0x48291a], [6, 9, 8, 9, 6, 9, 0x56321e], [6, 9, 5, 6, 7, 10, 0x352018],
    [6, 6, 5, 7, 10, 10, 0x7b4725], [9, 9, 5, 7, 10, 10, 0x7b4725], [7, 8, 5, 5, 10, 11, 0xd29772],
    [7, 7, 8, 8, 10, 10, 0xb77d42],
  ], 1.5),
  // Pouches and buckle are separate tree nodes below; the bit skin is only the belt band underneath them.
  trail_belt: () => detailed([
    [3, 12, 7, 8, 6, 9, 0x482a1b], [4, 11, 8, 9, 7, 10, 0x5e351f], [5, 10, 9, 9, 8, 10, 0x7a4a2a],
  ], 1.7),
  trail_trousers: () => detailed([
    [7, 9, 5, 11, 6, 9, 0x343746], [7, 9, 9, 11, 6, 9, 0x404455], [7, 9, 5, 8, 9, 10, 0x3c4050],
    [7, 8, 6, 7, 10, 10, 0x50566a], [9, 9, 8, 10, 10, 10, 0x292c39], [7, 9, 5, 5, 7, 10, 0x272a36],
  ], 2),
  trail_boots: () => detailed([
    [6, 9, 5, 10, 5, 9, 0x754222], [6, 9, 9, 10, 5, 10, 0xb48651], [6, 9, 8, 9, 9, 10, 0xc59a62],
    [6, 9, 4, 6, 6, 11, 0x61361f], [6, 9, 3, 5, 7, 12, 0x4a2a1c], [6, 9, 3, 3, 6, 13, 0x251a14],
    [6, 9, 4, 5, 11, 13, 0x6f3d22], [6, 8, 5, 6, 12, 13, 0x8d4e27], [6, 6, 8, 9, 10, 10, 0xd3a66e],
    [9, 9, 8, 9, 10, 10, 0x9f7445],
  ], 1.5),
  trail_pack: () => detailed([
    [4, 11, 3, 11, 5, 9, 0x6c3d22], [5, 10, 4, 10, 9, 10, 0x7f4926], [3, 12, 9, 11, 5, 10, 0x4a2b1c],
    [4, 11, 8, 10, 9, 11, 0x8b5029], [5, 10, 7, 8, 10, 11, 0x5a321f], [7, 8, 6, 8, 11, 12, 0xd09b38],
    [3, 4, 4, 8, 6, 10, 0x56321f], [11, 12, 4, 8, 6, 10, 0x56321f], [3, 4, 7, 8, 9, 10, 0x86502a],
    [11, 12, 7, 8, 9, 10, 0x86502a], [4, 5, 3, 10, 4, 5, 0x392319], [10, 11, 3, 10, 4, 5, 0x392319],
    [6, 9, 10, 11, 4, 5, 0xb47b3b], [7, 8, 9, 10, 3, 4, 0xd6a247],
  ], 1.5),
});
// Meaningful blueprint parts stay separate and selectable. Size may use any fraction supported by the component's
// own resolution; chamfers and wedges change that component instead of adding a pile of attachment items.
const COMPONENTS = {
  backpack: [{ id: 'flap', name: 'Flap', shape: 'chamfer', at: [0, 0.12, 0.43], size: [0.62, 0.26, 0.08], colour: 0x86502a,
    children: [{ id: 'buckle', name: 'Buckle', shape: 'frame', at: [0, -0.38, 0.72], size: [0.22, 0.44, 1.25], colour: 0xd6a247, resolution: 32 }] }],
  adventurer_hair: [
    { id: 'fringe', name: 'Fringe', shape: 'wedge', at: [0.12, 0.25, 0.49], turn: [0, 0, -8], size: [0.30, 0.20, 0.12], colour: 0x8a4b27, resolution: 32 },
    { id: 'side-lock', name: 'Side lock', shape: 'chamfer', at: [-0.43, 0.02, 0.18], turn: [0, 0, -7], size: [0.12, 0.34, 0.14], colour: 0x5c2d18, resolution: 32 },
  ],
  // The lower hem deliberately reaches below the hip line while remaining one chest-owned component. Animated legs
  // may pass through this authored overhang; it must not be shortened automatically or reparented to either leg.
  padded_tunic: [
    { id: 'lower-hem', name: 'Lower tunic hem', shape: 'chamfer', at: [0, -0.48, 0.02], size: [0.76, 0.32, 0.46], colour: 0x56311f },
    { id: 'cross-strap', name: 'Cross strap', shape: 'box', at: [0, 0.02, 0.51], turn: [0, 0, -34], size: [0.11, 0.80, 0.04], colour: 0x4a2b1c,
      children: [{ id: 'strap-clasp', name: 'Strap clasp', shape: 'frame', at: [0, -0.22, 0.75], size: [1.15, 0.14, 1.30], colour: 0xc99532, resolution: 32 }] },
  ],
  trail_scarf: [
    { id: 'knot', name: 'Scarf knot', shape: 'chamfer', at: [0.04, 0.02, 0.49], size: [0.20, 0.14, 0.075], colour: 0xf0bd3e },
    { id: 'long-end', name: 'Long scarf end', shape: 'box', at: [0.13, -0.28, 0.49], size: [0.12, 0.55, 0.035], colour: 0xd9971c, resolution: 32 },
  ],
  trail_belt: [
    { id: 'belt-buckle', name: 'Belt buckle', shape: 'frame', at: [0, 0, 0.51], size: [0.20, 0.22, 0.07], colour: 0xd5a044, resolution: 32 },
    { id: 'left-pouch', name: 'Left pouch', shape: 'chamfer', at: [-0.30, -0.18, 0.43], size: [0.18, 0.30, 0.12], colour: 0x6b3e22 },
    { id: 'right-pouch', name: 'Right pouch', shape: 'chamfer', at: [0.30, -0.18, 0.43], size: [0.18, 0.30, 0.12], colour: 0x6b3e22 },
  ],
  trail_boots: [{ id: 'toe-cap', name: 'Toe cap', shape: 'wedge', at: [0, -0.27, 0.43], size: [0.44, 0.18, 0.22], colour: 0x8d4e27 }],
  trail_pack: [{ id: 'pack-flap', name: 'Pack flap', shape: 'chamfer', at: [0, 0.18, 0.48], size: [0.64, 0.30, 0.10], colour: 0x8b5029,
    children: [{ id: 'pack-buckle', name: 'Pack buckle', shape: 'frame', at: [0, -0.40, 0.70], size: [0.22, 0.42, 1.20], colour: 0xd6a247, resolution: 32 }] }],
};
// fit: by body kind (any for the rest), the grid's middle placed from the point (blocks) and turned (degrees);
// slot: the kind of WEARING slot it goes in; carries: the cells a pack adds to Packs while worn.
export const WEARABLES = {
  short_hair: { label: 'Short hair', slot: 'Hair', skinFamily: 'short-hair-16', on: ['head_'], fit: { any: { at: [0, 0, 0] } } },
  neon_hair: { label: 'Neon hair', slot: 'Hair', skinFamily: 'short-hair-16', on: ['head_'], fit: { any: { at: [0, 0, 0] } } },
  // This close cap demonstrates armour compatibility: Hair stays equipped in its own slot but is not drawn until the
  // hat comes off. Other helmets can opt into the same data rule without special-case code.
  hat: { label: 'Hat', atlas: ['leather', 'head'], slot: 'Head', skinFamily: 'cap-hat-16', hides: ['Hair'], stats: { armour: 1, health: 1 }, on: ['head_'], fit: { any: { at: [0, 0.38, 0] } } },
  boots: { label: 'Boots', atlas: ['leather', 'feet'], slot: 'Feet', skinFamily: 'paired-boots-16', stats: { armour: 2 }, on: [['foot_left_', 'foot_right_']], fit: { any: { at: [0, 0.46, 0] } } },
  backpack: { label: 'Backpack', atlas: ['leather', 'back'], slot: 'Back', skinFamily: 'backpack-16', components: COMPONENTS.backpack, carries: 18, stats: { health: 1 }, on: ['back_'], fit: { any: { at: [0.03, 0.19, -0.105], turn: [0, 180, 0] } } },
  ribbon: { label: 'Ribbon', slot: 'Head', skinFamily: 'ribbon-16', on: ['head_', 'tail_'], fit: { any: { at: [0, 0.47, -0.1] }, fox: { at: [0, 0.47, 0] } } },
  foxpack: { label: 'Fox pack', slot: 'Back', skinFamily: 'fox-pack-16', on: ['back_'], fit: { any: { at: [0, -0.125, 0] } } },
  // Hair exposes the smaller 1/32 cells; broad cloth keeps a calmer 1/16 silhouette while its buckles and straps can
  // independently opt back into 1/32. This is per blueprint part, not a global character resolution switch.
  adventurer_hair: { label: 'Trail hair', slot: 'Hair', skinFamily: 'adventurer-hair-16', resolution: 32, components: COMPONENTS.adventurer_hair, scale: [0.49, 0.52, 0.52], cellLines: 1, on: ['head_'], fit: { any: { at: [0, -0.13, 0] } } },
  padded_tunic: { label: 'Padded tunic', atlas: ['padded-cloth', 'chest'], slot: 'Body', skinFamily: 'body-armour-adventurer-16', resolution: 16, components: COMPONENTS.padded_tunic, scale: 0.5, cellLines: 2, replaces: ['torso'], stats: { health: 2, armour: 2, warmth: 4 }, on: ['chest_'], fit: { any: { at: [0, 0, 0.015] } } },
  leather_tunic: { label: 'Leather tunic', atlas: ['leather', 'chest'], slot: 'Body', skinFamily: 'body-armour-adventurer-16', scale: 0.5, cellLines: 2, replaces: ['torso'], stats: { health: 3, armour: 4, warmth: 3 }, on: ['chest_'], fit: { any: { at: [0, 0, 0.015] } } },
  iron_breastplate: { label: 'Iron breastplate', atlas: ['iron', 'chest'], slot: 'Body', skinFamily: 'body-armour-adventurer-16', scale: 0.5, cellLines: 2, replaces: ['torso'], stats: { health: 8, armour: 9, warmth: 6, speed: -6 }, on: ['chest_'], fit: { any: { at: [0, 0, 0.015] } } },
  forest_tunic: { label: 'Forest tunic', slot: 'Body', skinFamily: 'body-armour-adventurer-16', scale: 0.5, cellLines: 2, replaces: ['torso'], stats: { health: 3, armour: 3, warmth: 5 }, on: ['chest_'], fit: { any: { at: [0, 0, 0.015] } } },
  trail_scarf: { label: 'Trail scarf', slot: 'Neck', skinFamily: 'trail-scarf-16', components: COMPONENTS.trail_scarf, scale: 0.5, cellLines: 2, stats: { warmth: 2 }, on: ['neckwear_'], fit: { any: { at: [0, -0.17, 0.005] } } },
  trail_bracers: { label: 'Leather bracers', atlas: ['leather', 'arms'], slot: 'Bracelet', skinFamily: 'trail-bracers-16', scale: 0.5, cellLines: 2, replaces: ['leftForearm', 'rightForearm', 'leftWrist', 'rightWrist'], stats: { armour: 1 }, on: [['wrist_left_', 'wrist_right_']], fit: { any: { at: [0, 0.035, 0] } } },
  trail_gloves: { label: 'Trail gloves', atlas: ['leather', 'hands'], slot: 'Hands', skinFamily: 'trail-gloves-16', scale: 0.5, cellLines: 2, replaces: ['leftHand', 'rightHand'], stats: { armour: 1, warmth: 1 }, on: [['hand_left_', 'hand_right_']], fit: { any: { at: [0, 0.05, 0] } } },
  trail_belt: { label: 'Trail belt', atlas: ['leather', 'waist'], slot: 'Belt', skinFamily: 'trail-belt-16', components: COMPONENTS.trail_belt, scale: 0.5, cellLines: 2, replaces: ['waist'], stats: { carry: 2 }, on: ['belt_'], fit: { any: { at: [0, 0, 0] } } },
  trail_trousers: { label: 'Trail trousers', atlas: ['padded-cloth', 'legs'], slot: 'Legs', skinFamily: 'trail-trousers-16', scale: 0.5, cellLines: 2, replaces: ['leftThigh', 'rightThigh'], stats: { armour: 2, warmth: 2 }, on: [['leg_left_', 'leg_right_']], fit: { any: { at: [0, 0, 0] } } },
  trail_boots: { label: 'Trail boots', atlas: ['leather', 'feet'], slot: 'Feet', skinFamily: 'trail-boots-16', components: COMPONENTS.trail_boots, scale: 0.5, cellLines: 2, replaces: ['leftShin', 'rightShin', 'leftBootCuff', 'rightBootCuff', 'leftFoot', 'rightFoot'], stats: { armour: 2, warmth: 1 }, on: [['foot_left_', 'foot_right_']], fit: { any: { at: [0, 0.16, 0] } } },
  trail_pack: { label: 'Trail pack', atlas: ['leather', 'back'], slot: 'Back', skinFamily: 'trail-pack-16', components: COMPONENTS.trail_pack, scale: [0.42, 0.48, 0.28], cellLines: 2, carries: 18, stats: { health: 1 }, on: ['back_'], fit: { any: { at: [0, 0, -0.12], turn: [0, 180, 0] } } },
};

// The approved 2274 stand-in stays ordinary editable equipment, one independently removable item per visible area.
export const ADVENTURER_OUTFIT = [
  ['left:Hair:0', 'adventurer_hair'], ['left:Body:0', 'padded_tunic'], ['right:Neck:0', 'trail_scarf'],
  ['extras:Bracelet:0', 'trail_bracers'], ['left:Hands:0', 'trail_gloves'], ['extras:Belt:0', 'trail_belt'],
  ['left:Legs:0', 'trail_trousers'], ['left:Feet:0', 'trail_boots'], ['right:Back:0', 'trail_pack'],
];
// A stand-in borrows the shape of the stock item it names.
export const wearGrid = name => (name === 'backpack' ? itemGrid('backpack') : GRIDS[name] ? GRIDS[name]() : WEARABLES[name] && WEARABLES[name].shape ? tinted(wearGrid(WEARABLES[name].shape), WEARABLES[name].tint) : null);
// Each bit of a grid in one colour, kept as light or dark as it was.
function tinted(g, c) {
  if (!g || c == null) return g;
  const out = Uint32Array.from(g);
  for (let i = 0; i < out.length; i++) {
    const v = out[i]; if (!v) continue;
    const k = 0.35 + 1.2 * (((v >> 16 & 255) + (v >> 8 & 255) + (v & 255)) / 765);
    out[i] = (v & 0xff000000 | [16, 8, 0].reduce((n, s) => n | Math.min(255, Math.round((c >> s & 255) * k)) << s, 0)) >>> 0;
  }
  return out;
}
// Stock skins are data, not special buttons. The library can grow with material packs while every compatible body
// armour item continues to share the same skin shelf.
const BODY_SKINS = [['Natural leather', MATERIALS.leather], ['Iron grey', MATERIALS.iron], ['Forest dye', MATERIALS.forest]];
export function wearSkins(name) {
  const w = WEARABLES[name];
  if (!w || w.skinFamily !== 'body-armour-adventurer-16') return [];
  return BODY_SKINS.map(([skinName, colours]) => ({ name: skinName, bits: tunic(...colours) }));
}
// The points a thing goes on for a body with these point names: the first it fits whole, else none.
export function wearPoints(name, has) {
  const w = WEARABLES[name]; if (!w) return null;
  for (const o of w.on) { const all = [].concat(o); if (all.every(p => has.includes(p))) return all; }
  return null;
}
export function wearFit(name, kind) { const f = (WEARABLES[name] || {}).fit || {}; const v = f[kind] || f.any || {}; return { at: (v.at || [0, 0, 0]).slice(), turn: (v.turn || [0, 0, 0]).slice() }; }

// The poses a fit holds her in, still: a T pose, or where the stock sit, lie and aim end.
export const FIT_POSES = ['T pose', 'sit', 'lie', 'aim'];
export function fitPose(name) {
  if (name === 'T pose') return { leftShoulder: [0, 0, 90], rightShoulder: [0, 0, -90] };
  const c = (STOCK_CLIPS.body || []).find(k => k.name === name); if (!c) return null;
  const out = {};
  for (const [j, keys] of Object.entries(c.keys)) out[j] = keys[keys.length - 1].v.slice();
  return out;
}

// A worn thing's picture: its bits seen from the front, nearer ones lighter, as the kitchen items are drawn.
export function wearIcon(name) { return gridPicture(wearGrid(name)); }
// A 16-cell grid seen from the front, nearer bits lighter, cut to the item's own bounds and squared, so every icon
// fills its box whatever corner of the grid the item sits in. Skins and saved bits use the same picture.
export function gridPicture(g) {
  if (!g || g.length !== N * N * N || typeof document === 'undefined') return '';
  const front = [];
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) for (let z = N - 1; z >= 0; z--) { const v = Number(g[idx(x, y, z)]) >>> 0; if (v) { front.push([x, N - 1 - y, v, z]); break; } }
  if (!front.length) return '';
  const xs = front.map(f => f[0]), ys = front.map(f => f[1]), x0 = Math.min(...xs), y0 = Math.min(...ys), w = Math.max(...xs) - x0 + 1, h = Math.max(...ys) - y0 + 1;
  const side = Math.max(w, h) + 2, ox = ((side - w) >> 1) - x0, oy = ((side - h) >> 1) - y0;
  const c = document.createElement('canvas'); c.width = c.height = side; const x2 = c.getContext('2d');
  for (const [x, y, v, z] of front) { const k = 0.6 + 0.4 * z / N; x2.fillStyle = 'rgb(' + ((v >> 16 & 255) * k | 0) + ',' + ((v >> 8 & 255) * k | 0) + ',' + ((v & 255) * k | 0) + ')'; x2.fillRect(x + ox, y + oy, 1, 1); }
  return c.toDataURL();
}
// The slots of the WEARING window as data (1915): where each sits, how many, its outline and the kind it takes.
export const SLOTS = [
  { name: 'Hair', side: 'left', count: 1, icon: 'hair', takes: 'Hair' }, { name: 'Head form', side: 'left', count: 1, icon: 'headForm', takes: 'Head form' },
  { name: 'Body form', side: 'left', count: 1, icon: 'bodyForm', takes: 'Body form' },
  { name: 'Head', side: 'left', count: 1, icon: 'head', takes: 'Head' },
  { name: 'Body', side: 'left', count: 1, icon: 'body', takes: 'Body' },
  { name: 'Hands', side: 'left', count: 1, icon: 'hands', takes: 'Hands' }, { name: 'Legs', side: 'left', count: 1, icon: 'legs', takes: 'Legs' },
  { name: 'Feet', side: 'left', count: 1, icon: 'feet', takes: 'Feet' }, { name: 'Main hand', side: 'left', count: 1, icon: 'main', takes: 'Main hand' },
  { name: 'Neck', side: 'right', count: 1, icon: 'neck', takes: 'Neck' }, { name: 'Ring', side: 'right', count: 2, icon: 'ring', takes: 'Ring' },
  { name: 'Back', side: 'right', count: 1, icon: 'back', takes: 'Back' }, { name: 'Off hand', side: 'right', count: 1, icon: 'off', takes: 'Off hand' },
  // Separate accessory slots let content packs target them independently of armour and held gear.
  { name: 'Head accessory', side: 'extras', count: 1, icon: 'headAccessory', takes: 'Head accessory' },
  { name: 'Necklace', side: 'extras', count: 1, icon: 'necklace', takes: 'Necklace' },
  { name: 'Back accessory', side: 'extras', count: 1, icon: 'backAccessory', takes: 'Back accessory' },
  { name: 'Body accessory', side: 'extras', count: 1, icon: 'bodyAccessory', takes: 'Body accessory' },
  { name: 'Belt', side: 'extras', count: 1, icon: 'belt', takes: 'Belt' },
  { name: 'Hand accessory', side: 'extras', count: 2, icon: 'handAccessory', takes: 'Hand accessory' },
  { name: 'Bracelet', side: 'extras', count: 2, icon: 'bracelet', takes: 'Bracelet' },
  { name: 'Ring', side: 'extras', count: 2, icon: 'ring', takes: 'Ring' },
  { name: 'Charm', side: 'extras', count: 3, icon: 'charm', takes: 'Charm' },
  { name: 'Spellbook', side: 'extras', count: 1, icon: 'spellbook', takes: 'Spellbook' },
];
// Each slot one by one, keyed by its side, name and place among its kind there.
export const slotList = () => SLOTS.flatMap(s => Array.from({ length: s.count }, (_, i) => ({ key: s.side + ':' + s.name + ':' + i, name: s.name, side: s.side, icon: s.icon, takes: s.takes })));
// Faint outlines for empty slots, 24 px, drawn in the slot's own colour.
export const SLOT_ICONS = {
  hair: 'M5 14V9c0-4 3-6 7-6s7 2 7 6v5M6 9h12M6 9v8M18 9v8', head: 'M5 16h14M7 16c0-4 2-7 5-7s5 3 5 7', body: 'M8 5l-4 3 2 3 2-1v9h8v-9l2 1 2-3-4-3c-1 2-2 2-4 2s-3 0-4-2z',
  headForm: 'M7 7c0-3 2-5 5-5s5 2 5 5v5c0 4-2 7-5 7s-5-3-5-7zM9 10h.01M15 10h.01M10 15h4',
  bodyForm: 'M8 4l-4 3 3 4 2-2v11h6V9l2 2 3-4-4-3c-1 2-2 2-4 2S9 6 8 4zM6 20l-2 3M18 20l2 3',
  hands: 'M8 20v-7l-2-3 1-1 3 2V6h2v5h1V5h2v6h1V7h2v8c0 3-2 5-5 5z', legs: 'M7 4h10l1 16h-4l-2-10-2 10H6z',
  feet: 'M8 4h4v9h5c2 0 3 2 3 4v2H8z', main: 'M6 19l8-8M11 6c3-1 6 0 7 2-2-1-4-1-6 0z',
  neck: 'M6 4c0 6 3 9 6 9s6-3 6-9M12 13v2', ring: 'M12 9a5 5 0 1 0 0.01 0M10 7l2-2 2 2', back: 'M8 8h8v11H8zM10 8V6h4v2M8 12h8',
  off: 'M6 5h12v6c0 4-3 7-6 8-3-1-6-4-6-8z', belt: 'M3 10h18v4H3zM10 9h4v6h-4z', charm: 'M12 4l5 8-5 8-5-8zM12 9l2 3-2 3-2-3z',
  headAccessory: 'M5 15h14M7 15c0-4 2-7 5-7s5 3 5 7M9 5l3-2 3 2', necklace: 'M5 4c0 7 3 11 7 11s7-4 7-11M9 15l3 5 3-5',
  backAccessory: 'M7 7h10v13H7zM9 7V5h6v2M10 11h4', bodyAccessory: 'M8 5l-4 3 3 4 2-2v10h6V10l2 2 3-4-4-3c-1 2-2 2-4 2s-3 0-4-2zM9 13h6',
  handAccessory: 'M7 20v-7l-2-3 2-2 3 3V5h2v7h1V6h2v7h1V8h2v7c0 3-2 5-5 5z', bracelet: 'M7 12a5 5 0 1 0 10 0M6 12h12',
  spellbook: 'M4 5c3-1 6 0 8 2v13c-2-2-5-3-8-2zM20 5c-3-1-6 0-8 2v13c2-2 5-3 8-2zM12 7v13',
};
