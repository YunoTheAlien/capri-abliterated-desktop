// The demons (Medium 25): monsters as frightening as they should be, with horns, lit eyes, embers, bone, teeth and
// shadow. Sized against her 1.83 and built on the jointed bodies as the other creatures are.
import { at3, bx, hex, LEGCOL, lit, turned, seg, leg, legGait, wing as makeWing } from './bodykit.js';

const WIRE = '#f0f0f0', IVORY = hex(226, 214, 188), HORN_TIP = hex(138, 122, 106), EMBER = hex(255, 138, 42), EMBER_HOT = hex(255, 200, 90);
const RED_EYE = hex(255, 64, 24), PIT = hex(14, 8, 10);
// A pose's turns from both wings gathered under its name.
const addPoses = (all, one) => { for (const [k, v] of Object.entries(one)) Object.assign(all[k] = all[k] || {}, v); };
// A row of teeth across a mouth at (f, u), from side a to side b, pointing down (1) or up (-1).
const teeth = (list, f, u, a, b, n, size, dir = 1) => { for (let i = 0; i < n; i++) list.push(bx([size * 0.6, size, size * 0.5], [f, u - dir * size / 2, a + (b - a) * i / Math.max(1, n - 1)], IVORY)); };

// The imp: about 0.8 tall on goat legs with its knees back, small bat wings, a spade-tipped tail, horns curling back,
// slit yellow eyes, a wide grin of needle teeth, long claws, and an ember in its right hand to throw.
function imp() {
  const skin = hex(140, 47, 58), belly = hex(180, 90, 92), dark = hex(90, 28, 38), hoof = hex(30, 22, 24), wing = hex(74, 22, 34), eye = hex(255, 208, 64);
  const boxes = [bx([0.22, 0.28, 0.26], [0, 0, 0], skin), bx([0.04, 0.2, 0.18], [0.11, -0.02, 0], belly)];
  const head = [bx([0.24, 0.22, 0.24], [0.02, 0.11, 0], skin), bx([0.08, 0.1, 0.16], [0.15, 0.05, 0], skin), bx([0.02, 0.04, 0.15], [0.19, 0.03, 0], PIT)];
  teeth(head, 0.2, 0.05, -0.06, 0.06, 6, 0.025); teeth(head, 0.2, 0.01, -0.05, 0.05, 5, 0.02, -1);
  for (const s of [-1, 1]) {
    head.push(lit(bx([0.02, 0.05, 0.06], [0.145, 0.14, s * 0.065], eye)), bx([0.025, 0.05, 0.015], [0.15, 0.14, s * 0.065], hex(42, 12, 16)));
    head.push(bx([0.04, 0.07, 0.06], [0, 0.13, s * 0.15], skin), bx([0.03, 0.06, 0.04], [-0.02, 0.19, s * 0.18], skin));
    head.push(bx([0.05, 0.08, 0.05], [0, 0.25, s * 0.07], IVORY), turned(bx([0.04, 0.08, 0.04], [-0.04, 0.31, s * 0.08], IVORY), [-40, 0, 0]),
      turned(bx([0.03, 0.06, 0.03], [-0.1, 0.33, s * 0.08], HORN_TIP), [-80, 0, 0]));
  }
  const joints = [{ name: 'neck', from: 'body', at: at3(0.01, 0.14, 0), limits: [[-30, 30], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [], webs = [], poses = {};
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    joints.push({ name: side + 'Shoulder', from: 'body', at: at3(0.02, 0.1, s * 0.15), base: [-15, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb,
      part: { name: side + 'UpperArm', boxes: [seg(0.14, 0.06, 0.02, skin)] } });
    const hand = [seg(0.13, 0.055, 0.02, skin), { size: [0.07, 0.06, 0.07], at: [0, -0.16, 0], colour: dark }];
    for (const x of [-0.025, 0, 0.025]) hand.push({ size: [0.014, 0.07, 0.014], at: [x, -0.22, 0.02], colour: IVORY });
    if (s < 0) hand.push(lit({ size: [0.08, 0.08, 0.08], at: [0, -0.22, 0.07], colour: EMBER }), lit({ size: [0.05, 0.05, 0.05], at: [0, -0.2, 0.1], colour: EMBER_HOT }));
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.14, 0], base: [-35, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb,
      part: { name: side + 'LowerArm', boxes: hand, tip: [0, -0.24, 0] } });
    // A bat wing on curved bones, folded at rest; stand and spread are its poses.
    const w = makeWing({ side, s, from: 'body', at: at3(-0.05, 0.1, s * 0.1), hip: at3(-0.1, -0.1, s * 0.1), k: 0.12, bone: dark, skin: wing, claw: IVORY, limb });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(-0.02, -0.1, s * 0.08), 0.16, 0.17, [seg(0.16, 0.08, 0.03, skin)], [seg(0.17, 0.06, 0.02, dark)], LEGCOL[i + 2],
      [bx([0.1, 0.04, 0.08], [0.02, -0.01, 0], hoof)]));
    legs.push(legGait(k, at3(-0.02, 0.03, s * 0.08), at3(-1, 0.1, 0), i * 0.5, true));
  });
  joints.push({ name: 'tail1', from: 'body', at: at3(-0.11, -0.08, 0), base: [-35, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'tail1Piece', boxes: [{ size: [0.04, 0.04, 0.2], at: [0, 0, -0.1], colour: skin }], tip: [0, 0, -0.2] } });
  joints.push({ name: 'tail2', from: 'tail1Piece', at: [0, 0, -0.2], base: [50, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'tail2Piece', boxes: [{ size: [0.035, 0.035, 0.18], at: [0, 0, -0.09], colour: skin }, turned({ size: [0.02, 0.08, 0.08], at: [0, 0, -0.2], colour: dark }, [45, 0, 0])], tip: [0, 0, -0.22] } });
  moves.push({ joint: 'tail2', axis: 1, amp: 15, cycles: 1, phase: 0 }, { joint: 'neck', axis: 0, amp: 4, cycles: 2, phase: 1 });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.4, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.02 }, poses,
    gait: { period: 0.45, duty: 0.55, stride: 0.16, lift: 0.08, bob: { amp: 0.015, cycles: 2 }, legs, moves } };
}

// The hellhound: about 1.0 at the shoulder, lean and dark, its ribs showing as bone down its flanks, a mane of embers
// down its neck and shoulders, a bone ridge along its back, horns swept back, red eyes burning white at the core,
// teeth bared in both jaws, a jaw that opens and an ember at its tail's tip. Built on the fox's and cerbear's four legs.
export const HOUND = { kind: 'hellhound', bodyY: 0.74, spine: [0.42, -0.42], stride: 0.52, duty: 0.58, lift: 0.18, legZ: 0.2, l1: 0.34, l2: 0.32, period: 0.62, scale: 1,
  legT: 0.15, pawS: 1.2, body: hex(40, 34, 42), cream: hex(66, 44, 50), sock: hex(22, 16, 20), legLow: hex(32, 26, 32), headS: 0.5, bodyH: 0.5, bodyW: 0.48,
  anchor: [-0.2, -0.15, 0], tail: [[-0.3, 0.14], [-0.28, 0.1], [-0.2, 0.06]], tailW: [0.14, 0.16, 0.18], tailTip: EMBER,
  head(b, head, H) {
    const hs = this.headS;
    b([hs * 0.55, hs * 0.36, hs * 0.5], [hs * 0.62, -hs * 0.14, 0], this.cream); b([hs * 0.16, hs * 0.16, hs * 0.28], [hs * 0.9, -hs * 0.02, 0], PIT);
    b([hs * 0.5, hs * 0.04, hs * 0.48], [hs * 0.64, -hs * 0.33, 0], PIT);
    teeth(head, H[0] + hs * 0.86, H[1] - hs * 0.31, -hs * 0.2, hs * 0.2, 5, hs * 0.1);
    for (const s of [-1, 1]) {
      teeth(head, H[0] + hs * 0.6, H[1] - hs * 0.31, s * hs * 0.24, s * hs * 0.24, 1, hs * 0.1);
      head.push(lit(bx([hs * 0.06, hs * 0.12, hs * 0.18], [H[0] + hs * 0.46, H[1] + hs * 0.12, s * hs * 0.3], RED_EYE)));
      head.push(lit(bx([hs * 0.06, hs * 0.05, hs * 0.07], [H[0] + hs * 0.48, H[1] + hs * 0.12, s * hs * 0.31], EMBER_HOT)));
      b([hs * 0.16, hs * 0.36, hs * 0.12], [-hs * 0.1, hs * 0.58, s * hs * 0.3], this.body);
      b([hs * 0.14, hs * 0.16, hs * 0.14], [-hs * 0.05, hs * 0.5, s * hs * 0.16], IVORY); b([hs * 0.36, hs * 0.1, hs * 0.1], [-hs * 0.32, hs * 0.6, s * hs * 0.18], IVORY);
      b([hs * 0.16, hs * 0.08, hs * 0.08], [-hs * 0.56, hs * 0.66, s * hs * 0.18], HORN_TIP);
      b([hs * 0.07, hs * 0.18, hs * 0.07], [hs * 0.8, -hs * 0.4, s * hs * 0.16], IVORY);
    }
  },
  dress(front, joints, moves, H) {
    const hs = this.headS, bh = this.bodyH, bw = this.bodyW, f0 = this.spine[0];
    const jaw = [bx([hs * 0.55, hs * 0.1, hs * 0.42], [hs * 0.26, 0, 0], this.cream)];
    teeth(jaw, hs * 0.5, hs * 0.05, -hs * 0.17, hs * 0.17, 4, hs * 0.08, -1);
    joints.push({ name: 'jaw', from: 'head', at: at3(H[0] + hs * 0.4, H[1] - hs * 0.36, 0), base: [12, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE,
      part: { name: 'jawPiece', boxes: jaw, tip: at3(hs * 0.54, 0, 0) } });
    for (let i = 0; i < 6; i++) front.push(lit(bx([0.13, 0.16 + 0.08 * (i % 2), 0.32 - i * 0.03], [f0 + 0.14 - i * 0.12, bh * 0.52 + 0.06, 0], i % 2 ? EMBER : EMBER_HOT)));
    for (const s of [-1, 1]) {
      front.push(lit(bx([0.2, 0.24, 0.06], [f0 + 0.04, bh * 0.22, s * bw * 0.53], hex(255, 106, 30))));
      for (let i = 0; i < 4; i++) front.push(bx([0.05, bh * 0.62, 0.03], [0.1 - i * 0.13, -bh * 0.04, s * (bw * 0.5 + 0.01)], IVORY));
    }
    for (let i = 0; i < 5; i++) front.push(bx([0.07, 0.18 - i * 0.02, 0.05], [-0.06 - i * 0.12, bh * 0.6, 0], IVORY));
  },
};

// The horned brute: about 2.5 tall on two legs, hunched over a deep chest, long heavy arms with spiked fists, two
// horns sweeping forward to charge with, bone spikes over its shoulders, a fanged maw, red eyes, ember seams glowing
// on its chest and forearms, hooves.
function hornedBrute() {
  const hide = hex(96, 30, 40), back = hex(64, 20, 28), belly = hex(140, 72, 66), hoof = hex(28, 22, 26), seam = hex(255, 122, 42), fist = hex(52, 16, 24);
  const boxes = [bx([0.6, 0.5, 0.8], [0, 0, 0], hide), bx([0.1, 0.4, 0.6], [0.3, 0, 0], belly), bx([0.66, 0.22, 0.86], [0, -0.16, 0], back)];
  const chest = [bx([0.75, 0.8, 1.2], [0, 0.4, 0], hide), bx([0.12, 0.6, 0.9], [0.36, 0.38, 0], belly), bx([0.6, 0.35, 1.35], [-0.05, 0.78, 0], back)];
  for (const s of [-1, 1]) {
    chest.push(lit(bx([0.02, 0.4, 0.04], [0.43, 0.4, s * 0.2], seam)), lit(bx([0.02, 0.04, 0.26], [0.43, 0.58, s * 0.22], seam)), lit(bx([0.02, 0.2, 0.03], [0.43, 0.2, s * 0.32], seam)));
    for (const [f, sd, t] of [[0.05, 0.6, -30], [-0.15, 0.55, -50], [0.2, 0.5, -10]]) chest.push(turned(bx([0.1, 0.32, 0.1], [f, 1.02, s * sd], IVORY), [t, 0, -s * 25]));
  }
  for (let i = 0; i < 4; i++) chest.push(bx([0.1, 0.22, 0.08], [-0.2 - i * 0.12, 1.0 - i * 0.07, 0], IVORY));
  const head = [bx([0.5, 0.45, 0.5], [0.18, 0.05, 0], hide), bx([0.24, 0.26, 0.38], [0.46, -0.06, 0], belly), bx([0.14, 0.12, 0.54], [0.36, 0.22, 0], back),
    bx([0.3, 0.1, 0.34], [0.42, -0.24, 0], back), bx([0.04, 0.08, 0.3], [0.58, -0.17, 0], PIT)];
  teeth(head, 0.59, -0.13, -0.13, 0.13, 6, 0.05);
  for (const s of [-1, 1]) {
    head.push(bx([0.02, 0.05, 0.05], [0.585, -0.02, s * 0.1], PIT), lit(bx([0.02, 0.06, 0.1], [0.43, 0.12, s * 0.14], RED_EYE)));
    head.push(bx([0.18, 0.18, 0.24], [0.12, 0.22, s * 0.32], IVORY), bx([0.36, 0.15, 0.15], [0.3, 0.3, s * 0.46], IVORY),
      bx([0.2, 0.11, 0.11], [0.54, 0.36, s * 0.42], HORN_TIP), bx([0.1, 0.08, 0.08], [0.68, 0.4, s * 0.38], HORN_TIP));
    head.push(turned(bx([0.06, 0.18, 0.06], [0.56, -0.12, s * 0.17], IVORY), [20, 0, 0]));
  }
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.22, 0), base: [25, 0, 0], limits: [[-30, 45], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'chest', boxes: chest } },
    { name: 'neck', from: 'chest', at: at3(0.3, 0.85, 0), base: [-25, 0, 0], limits: [[-40, 40], [-50, 50], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    joints.push({ name: side + 'Shoulder', from: 'chest', at: at3(0.05, 0.62, s * 0.68), base: [-25, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb,
      part: { name: side + 'UpperArm', boxes: [{ size: [0.36, 0.36, 0.36], at: [0, 0, 0], colour: back }, seg(0.6, 0.3, 0.1, hide)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.6, 0], base: [-20, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb,
      part: { name: side + 'LowerArm', tip: [0, -0.85, 0], boxes: [seg(0.55, 0.28, 0.08, hide), lit({ size: [0.31, 0.06, 0.31], at: [0, -0.42, 0], colour: seam }),
        { size: [0.36, 0.34, 0.36], at: [0, -0.68, 0], colour: fist }, ...[-0.1, 0, 0.1].map(x => ({ size: [0.06, 0.12, 0.06], at: [x, -0.7, 0.22], colour: IVORY }))] } });
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(-0.02, -0.22, s * 0.27), 0.56, 0.55, [seg(0.56, 0.34, 0.12, hide)], [seg(0.55, 0.28, 0.1, back)], LEGCOL[i + 2],
      [bx([0.34, 0.16, 0.32], [0.04, -0.02, 0], hoof)]));
    legs.push(legGait(k, at3(-0.02, 0.08, s * 0.27), at3(1, 0.1, 0), i * 0.5, true));
  });
  joints.push({ name: 'tail1', from: 'body', at: at3(-0.3, 0, 0), base: [-40, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'tail1Piece', boxes: [{ size: [0.14, 0.14, 0.45], at: [0, 0, -0.22], colour: hide }, { size: [0.2, 0.2, 0.16], at: [0, 0, -0.48], colour: back }], tip: [0, 0, -0.56] } });
  moves.push({ joint: 'tail1', axis: 1, amp: 10, cycles: 1, phase: 0 }, { joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  return { scale: 1, body: { root: { name: 'body', at: [0, 1.3, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.04 },
    gait: { period: 1.0, duty: 0.6, stride: 0.7, lift: 0.25, bob: { amp: 0.04, cycles: 2 }, legs, moves } };
}

// The shadow stalker: about 2.2 tall, starved thin and hunched, near black with its ribs showing, four pale lit eyes
// over a jaw hanging open on needle teeth, long arms reaching past its knees to long clawed fingers, strips of shadow
// hanging from its shoulders; its fading in the dark is its graph's.
function shadowStalker() {
  const shade = hex(24, 22, 36), shade2 = hex(38, 36, 58), deep = hex(14, 12, 22), eye = hex(214, 190, 255), rib = hex(70, 66, 92);
  const boxes = [bx([0.2, 0.24, 0.34], [0, 0, 0], shade2)];
  const torso = [bx([0.24, 0.62, 0.4], [0, 0.31, 0], shade), bx([0.26, 0.12, 0.56], [0, 0.6, 0], shade2)];
  for (let i = 0; i < 4; i++) torso.push(bx([0.02, 0.03, 0.34 - i * 0.03], [0.125, 0.18 + 0.09 * i, 0], rib));
  for (let i = 0; i < 5; i++) torso.push(bx([0.02, 0.5 + 0.12 * (i % 2), 0.08], [-0.14, 0.32 - 0.06 * (i % 2), -0.24 + 0.12 * i], deep));
  for (let i = 0; i < 4; i++) torso.push(bx([0.06, 0.06, 0.04], [-0.13, 0.12 + 0.13 * i, 0], rib));
  const head = [bx([0.24, 0.3, 0.22], [0.04, 0.2, 0], shade), bx([0.26, 0.08, 0.24], [0.03, 0.36, 0], deep), bx([0.02, 0.16, 0.14], [0.165, 0.04, 0], PIT)];
  teeth(head, 0.17, 0.12, -0.06, 0.06, 5, 0.04);
  for (const s of [-1, 1]) {
    head.push(lit(bx([0.02, 0.035, 0.05], [0.165, 0.25, s * 0.055], eye)), lit(bx([0.02, 0.025, 0.035], [0.165, 0.3, s * 0.085], eye)));
    head.push(turned(bx([0.04, 0.22, 0.04], [-0.05, 0.46, s * 0.08], deep), [-35, 0, 0]));
  }
  const jaw = [bx([0.16, 0.05, 0.18], [0.08, 0, 0], shade)];
  teeth(jaw, 0.15, 0.025, -0.05, 0.05, 4, 0.04, -1);
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.12, 0), base: [22, 0, 0], limits: [[-30, 45], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.04, 0.64, 0), base: [-8, 0, 0], limits: [[-50, 60], [-70, 70], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } },
    { name: 'jaw', from: 'head', at: at3(0.02, -0.04, 0), base: [14, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.16, 0, 0) } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    joints.push({ name: side + 'Shoulder', from: 'torso', at: at3(0, 0.56, s * 0.3), base: [-22, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb,
      part: { name: side + 'UpperArm', boxes: [seg(0.6, 0.09, 0.03, shade2)] } });
    const fore = [seg(0.58, 0.08, 0.03, shade), { size: [0.1, 0.1, 0.06], at: [0, -0.62, 0], colour: deep }];
    for (const x of [-0.035, 0, 0.035]) fore.push({ size: [0.022, 0.24, 0.022], at: [x, -0.78, 0.01], colour: deep }, { size: [0.018, 0.1, 0.018], at: [x, -0.94, 0.03], colour: IVORY });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.6, 0], base: [-15, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -1.0, 0] } });
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(0, -0.1, s * 0.11), 0.54, 0.54, [seg(0.54, 0.1, 0.04, shade2)], [seg(0.54, 0.085, 0.03, shade)], LEGCOL[i + 2],
      [bx([0.2, 0.05, 0.08], [0.05, -0.01, 0], deep)]));
    legs.push(legGait(k, at3(0, 0.03, s * 0.11), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 6, cycles: 1, phase: 0 }, { joint: 'jaw', axis: 0, amp: 8, cycles: 1, phase: 0.5 });
  return { scale: 1, body: { root: { name: 'body', at: [0, 1.08, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.03 },
    gait: { period: 1.1, duty: 0.6, stride: 0.6, lift: 0.2, bob: { amp: 0.02, cycles: 2 }, legs, moves } };
}

// The ember wisp: a burning skull about 0.6 across, held half a block off the ground; dark sockets with lit pupils,
// bared teeth, three tongues of flame flickering over it and sparks falling under it. No legs: it flies.
function emberWisp() {
  const red = hex(255, 90, 30), orange = hex(255, 138, 42), gold = hex(255, 176, 58), pale = hex(255, 224, 128), white = hex(255, 248, 220);
  const boxes = [lit(bx([0.46, 0.32, 0.46], [0, 0, 0], red)), lit(bx([0.36, 0.22, 0.36], [0, 0.24, 0], orange)), bx([0.04, 0.3, 0.32], [0.23, 0.04, 0], IVORY),
    bx([0.03, 0.06, 0.05], [0.25, 0.0, 0], PIT), bx([0.02, 0.05, 0.24], [0.255, -0.08, 0], PIT)];
  teeth(boxes, 0.26, -0.055, -0.09, 0.09, 5, 0.045);
  for (const s of [-1, 1]) boxes.push(bx([0.02, 0.09, 0.09], [0.255, 0.09, s * 0.08], PIT), lit(bx([0.02, 0.03, 0.03], [0.265, 0.09, s * 0.08], white)));
  for (const [f, u, sd] of [[0.05, -0.26, 0.08], [-0.08, -0.34, -0.05], [0.1, -0.42, -0.1]]) boxes.push(lit(bx([0.05, 0.05, 0.05], [f, u, sd], orange)));
  const joints = [], moves = [];
  [['flame1', at3(0, 0.33, 0), [0, 0, 0], 0.22, 0.24], ['flame2', at3(-0.08, 0.26, 0.12), [-15, 0, -20], 0.14, 0.18], ['flame3', at3(-0.06, 0.26, -0.12), [-15, 0, 20], 0.14, 0.18]]
    .forEach(([name, at, base, w, h], i) => {
      joints.push({ name, from: 'body', at, base, limits: [[-30, 30], [-30, 30], [-30, 30]], limb: WIRE,
        part: { name: name + 'Tongue', boxes: [lit({ size: [w, h, w], at: [0, h / 2, 0], colour: gold }), lit({ size: [w * 0.45, h * 0.6, w * 0.45], at: [0, h + h * 0.25, 0], colour: pale })], tip: [0, h * 1.5, 0] } });
      moves.push({ joint: name, axis: i ? 0 : 2, amp: 14, cycles: 2 + i, phase: i * 1.3 });
    });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.6, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.02 },
    gait: { flies: true, period: 1.2, duty: 0.5, stride: 0.5, lift: 0, bob: { amp: 0.06, cycles: 1 }, legs: [], moves } };
}

// The bone crawler: a ribcage on six long bone legs, knees high, a skull at its front with red eyes deep in its
// sockets, a row of vertebrae for a tail; it walks walls and ceilings (its graph's). Its legs go in two threes.
// The brood mother (a world boss) is the same build grown to about 8 blocks long: eight legs, a crown of bone spikes
// on its skull and a swollen egg sac in place of the tail, eggs glowing through it.
function crawler(queen) {
  const bone = IVORY, shade = hex(186, 176, 152), dark = hex(46, 34, 38), sac = hex(196, 178, 160), vein = hex(120, 60, 70), egg = hex(214, 255, 120);
  const boxes = [bx([1.6, 0.8, 1.1], [-0.3, 0.25, 0], dark), bx([1.8, 0.18, 0.22], [-0.3, 0.82, 0], shade)];
  for (let i = 0; i < 5; i++) boxes.push(bx([0.16, 1.0, 1.3], [0.3 - i * 0.32, 0.3, 0], bone), bx([0.14, 0.16, 0.3], [0.3 - i * 0.32, 0.95, 0], bone));
  boxes.push(bx([0.8, 0.7, 0.8], [0.95, 0.3, 0], bone), bx([0.5, 0.2, 0.66], [1.1, -0.12, 0], shade), bx([0.06, 0.14, 0.12], [1.36, 0.18, 0], PIT));
  for (const s of [-1, 1]) boxes.push(bx([0.06, 0.26, 0.24], [1.36, 0.42, s * 0.2], PIT), lit(bx([0.08, 0.08, 0.08], [1.37, 0.4, s * 0.2], RED_EYE)));
  teeth(boxes, 1.37, 0.06, -0.26, 0.26, 7, 0.14);
  if (queen) {
    for (const [f, sd, t, h] of [[0.9, 0, 0, 0.6], [0.8, 0.28, -20, 0.45], [0.8, -0.28, 20, 0.45], [0.65, 0.4, -40, 0.35], [0.65, -0.4, 40, 0.35]]) boxes.push(turned(bx([0.1, h, 0.1], [f, 0.65 + h / 2, sd], bone), [-15, 0, t]));
    boxes.push(bx([2.6, 1.8, 2.2], [-2.4, 0.55, 0], sac), bx([2.2, 0.5, 1.8], [-2.5, 1.5, 0], sac), bx([0.5, 1.2, 1.4], [-3.8, 0.5, 0], sac));
    for (let i = 0; i < 4; i++) boxes.push(bx([0.08, 1.9, 2.3], [-1.6 - i * 0.55, 0.6, 0], i % 2 ? bone : vein));
    for (const [f, u, sd] of [[-1.9, 0.9, 1.11], [-2.6, 0.4, 1.11], [-3.2, 1.0, 1.11], [-2.2, 0.1, -1.11], [-2.9, 0.8, -1.11], [-3.4, 0.2, -1.11], [-2.4, 1.76, 0.4], [-3.0, 1.76, -0.3]])
      boxes.push(lit(bx(Math.abs(sd) > 1 ? [0.22, 0.2, 0.04] : [0.22, 0.04, 0.2], [f, u, sd], egg)));
  } else for (let i = 0; i < 5; i++) boxes.push(bx([0.3, 0.3 - 0.04 * i, 0.3 - 0.04 * i], [-1.3 - 0.3 * i, 0.35 + 0.08 * i, 0], i % 2 ? bone : shade));
  const n = queen ? 4 : 3, joints = [], legs = [], L1 = 1.5, L2 = 1.9, TH = queen ? [62, 22, -18, -55] : [55, 0, -50];
  for (let i = 0; i < n * 2; i++) {
    const side = i < n ? 1 : -1, k = i % n, th = TH[k] * Math.PI / 180, name = 'leg' + (i + 1);
    const hf = 0.55 * Math.sin(th) - 0.2, hs = 0.5 * Math.cos(th) * side;
    joints.push(...leg(name, 'body', at3(hf, 0, hs), L1, L2, [seg(L1, 0.22, 0.12, bone)],
      [seg(L2 * 0.8, 0.18, 0.1, bone), seg(L2 * 0.2, 0.12, 0.05, dark, L2 * 0.8), { size: [0.24, 0.24, 0.24], at: [0, 0, 0], colour: shade }], LEGCOL[i]));
    legs.push(legGait(name, at3(hf + 2.0 * Math.sin(th), 0, hs + 2.0 * Math.cos(th) * side), [0, 1, 0], 0.5 * ((k + (side === 1 ? 0 : 1)) % 2)));
  }
  return { scale: queen ? 1.7 : 0.45, body: { root: { name: 'body', at: [0, 1.1, 0], anchor: at3(-0.3, 0.2, 0), boxes }, joints, wireSize: 0.08 },
    gait: { period: queen ? 1.4 : 0.9, duty: 0.5, stride: 0.9, lift: 0.5, bob: { amp: 0.05, cycles: 2 }, legs, moves: [] } };
}

// The gargoyle: a stone demon about 1.6 tall standing, crouched on bird-kneed legs with taloned feet, its long arms
// down to the ground, stone wings raised behind it, horns curling back, a fanged mouth and eyes lit only faintly;
// moss on its stone. Still as a statue until you come near (its graph's).
function gargoyle() {
  const stone = hex(122, 122, 118), dark = hex(84, 84, 82), light = hex(156, 154, 146), moss = hex(86, 106, 66), eye = hex(255, 92, 40);
  const boxes = [bx([0.36, 0.26, 0.44], [0, 0, 0], stone)];
  const chest = [bx([0.5, 0.6, 0.7], [0, 0.3, 0], stone), bx([0.1, 0.42, 0.5], [0.25, 0.28, 0], light), bx([0.4, 0.2, 0.8], [-0.05, 0.58, 0], dark),
    bx([0.2, 0.1, 0.02], [0, 0.2, 0.355], moss), bx([0.14, 0.12, 0.02], [-0.1, 0.42, -0.355], moss)];
  for (let i = 0; i < 3; i++) chest.push(bx([0.02, 0.04, 0.44], [0.305, 0.16 + 0.1 * i, 0], dark));
  const head = [bx([0.36, 0.34, 0.36], [0.1, 0.12, 0], stone), bx([0.18, 0.18, 0.26], [0.32, 0.04, 0], stone), bx([0.1, 0.08, 0.4], [0.26, 0.24, 0], dark),
    bx([0.02, 0.06, 0.2], [0.415, -0.02, 0], PIT), bx([0.12, 0.06, 0.2], [0.1, 0.3, 0], moss)];
  teeth(head, 0.42, 0.01, -0.08, 0.08, 4, 0.04); teeth(head, 0.42, -0.05, -0.07, 0.07, 3, 0.04, -1);
  for (const s of [-1, 1]) {
    head.push(lit(bx([0.02, 0.04, 0.07], [0.285, 0.16, s * 0.1], eye)), bx([0.04, 0.14, 0.08], [0.04, 0.2, s * 0.21], stone));
    head.push(bx([0.08, 0.16, 0.08], [0.02, 0.33, s * 0.12], dark), turned(bx([0.07, 0.16, 0.07], [-0.07, 0.43, s * 0.14], dark), [-45, 0, 0]),
      turned(bx([0.05, 0.12, 0.05], [-0.17, 0.46, s * 0.14], light), [-95, 0, 0]));
  }
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.12, 0), base: [30, 0, 0], limits: [[-30, 45], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'chest', boxes: chest } },
    { name: 'neck', from: 'chest', at: at3(0.2, 0.6, 0), base: [-30, 0, 0], limits: [[-40, 40], [-60, 60], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [], webs = [], poses = {};
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    joints.push({ name: side + 'Shoulder', from: 'chest', at: at3(0.05, 0.5, s * 0.42), base: [-30, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb,
      part: { name: side + 'UpperArm', boxes: [{ size: [0.2, 0.2, 0.2], at: [0, 0, 0], colour: dark }, seg(0.42, 0.14, 0.04, stone)] } });
    const fore = [seg(0.4, 0.12, 0.04, stone), { size: [0.16, 0.12, 0.16], at: [0, -0.46, 0], colour: dark }];
    for (const x of [-0.05, 0, 0.05]) fore.push({ size: [0.03, 0.12, 0.03], at: [x, -0.56, 0.05], colour: light });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.42, 0], base: [-30, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -0.6, 0] } });
    // A bat wing on curved bones, folded at rest; stand and spread are its poses.
    const w = makeWing({ side, s, from: 'chest', at: at3(-0.18, 0.5, s * 0.2), hip: at3(-0.2, 0, s * 0.2), k: 0.27, frame: [30, 0, 0], bone: stone, skin: dark, claw: light, limb });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(-0.05, -0.12, s * 0.2), 0.42, 0.44, [seg(0.42, 0.18, 0.06, stone)], [seg(0.44, 0.13, 0.04, dark)], LEGCOL[i + 2],
      [bx([0.24, 0.06, 0.16], [0.06, -0.01, 0], dark), bx([0.06, 0.05, 0.04], [0.2, -0.01, 0.05], light), bx([0.06, 0.05, 0.04], [0.2, -0.01, -0.05], light)]));
    legs.push(legGait(k, at3(-0.05, 0.03, s * 0.2), at3(-1, 0.1, 0), i * 0.5, true));
  });
  joints.push({ name: 'tail1', from: 'body', at: at3(-0.2, -0.05, 0), base: [-50, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'tail1Piece', boxes: [{ size: [0.1, 0.1, 0.4], at: [0, 0, -0.2], colour: stone }], tip: [0, 0, -0.4] } });
  joints.push({ name: 'tail2', from: 'tail1Piece', at: [0, 0, -0.4], base: [60, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'tail2Piece', boxes: [{ size: [0.08, 0.08, 0.32], at: [0, 0, -0.16], colour: stone }, turned({ size: [0.03, 0.14, 0.14], at: [0, 0, -0.36], colour: dark }, [45, 0, 0])], tip: [0, 0, -0.4] } });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.9, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.03 }, poses,
    gait: { period: 0.8, duty: 0.6, stride: 0.4, lift: 0.15, bob: { amp: 0.02, cycles: 2 }, legs, moves } };
}

// The demon boar: about 1.4 at the shoulder, heavy and dark, long tusks curving up and forward, a tall ridge of bone
// spikes down its back, ember cracks along its flanks, small red eyes under a heavy brow. Built on the four legs.
export const BOAR = { kind: 'demonBoar', bodyY: 0.96, spine: [0.55, -0.5], stride: 0.6, duty: 0.6, lift: 0.2, legZ: 0.3, l1: 0.42, l2: 0.38, period: 0.75, scale: 1,
  legT: 0.22, pawS: 1.4, body: hex(54, 32, 34), cream: hex(84, 50, 46), sock: hex(26, 16, 18), legLow: hex(40, 24, 26), headS: 0.62, bodyH: 0.82, bodyW: 0.82,
  anchor: [-0.2, -0.2, 0], tail: [[-0.2, -0.05], [-0.14, -0.08]], tailW: [0.1, 0.08], tailTip: EMBER,
  head(b, head, H) {
    const hs = this.headS;
    b([hs * 0.5, hs * 0.5, hs * 0.6], [hs * 0.62, -hs * 0.18, 0], this.cream); b([hs * 0.08, hs * 0.36, hs * 0.5], [hs * 0.9, -hs * 0.18, 0], hex(40, 22, 24));
    b([hs * 0.26, hs * 0.14, hs * 0.98], [hs * 0.34, hs * 0.3, 0], this.sock); b([hs * 0.04, hs * 0.06, hs * 0.5], [hs * 0.88, -hs * 0.42, 0], PIT);
    for (const s of [-1, 1]) {
      b([hs * 0.04, hs * 0.1, hs * 0.1], [hs * 0.95, -hs * 0.14, s * hs * 0.12], PIT);
      head.push(lit(bx([hs * 0.05, hs * 0.08, hs * 0.1], [H[0] + hs * 0.46, H[1] + hs * 0.18, s * hs * 0.36], RED_EYE)));
      b([hs * 0.12, hs * 0.36, hs * 0.12], [hs * 0.78, -hs * 0.18, s * hs * 0.36], IVORY); b([hs * 0.24, hs * 0.1, hs * 0.1], [hs * 0.86, hs * 0.04, s * hs * 0.4], IVORY);
      b([hs * 0.1, hs * 0.08, hs * 0.08], [hs * 1.0, hs * 0.1, s * hs * 0.38], HORN_TIP); b([hs * 0.06, hs * 0.16, hs * 0.06], [hs * 0.72, -hs * 0.38, s * hs * 0.22], IVORY);
      b([hs * 0.2, hs * 0.26, hs * 0.1], [-hs * 0.2, hs * 0.42, s * hs * 0.4], this.body);
    }
  },
  dress(front) {
    const bh = this.bodyH, bw = this.bodyW, f0 = this.spine[0];
    for (let i = 0; i < 7; i++) front.push(turned(bx([0.08, 0.26 + 0.1 * (i % 2), 0.07], [f0 + 0.05 - i * 0.16, bh * 0.5 + 0.14, 0], IVORY), [-25, 0, 0]));
    for (const s of [-1, 1]) {
      front.push(lit(bx([0.5, 0.03, 0.02], [0.1, 0.05, s * (bw * 0.5 + 0.01)], EMBER)), lit(bx([0.03, 0.22, 0.02], [-0.12, -0.04, s * (bw * 0.5 + 0.01)], EMBER)),
        lit(bx([0.3, 0.03, 0.02], [-0.3, -0.14, s * (bw * 0.5 + 0.01)], EMBER)));
    }
  },
};

// The winged fiend: a lean horned flyer about 1.8 across its bat wings, a long skull of a head with a fanged jaw, red
// eyes, its ribs showing, bird-kneed legs with talons and a long barbed tail; it flies and dives (its graph's).
function wingedFiend() {
  const skin = hex(62, 30, 44), dark = hex(36, 16, 26), wing = hex(54, 20, 34), talon = hex(30, 20, 24);
  const boxes = [bx([0.2, 0.2, 0.26], [0, 0, 0], skin)];
  const torso = [bx([0.22, 0.5, 0.3], [0, 0.25, 0], skin), bx([0.2, 0.12, 0.4], [0, 0.48, 0], dark)];
  for (let i = 0; i < 4; i++) torso.push(bx([0.02, 0.03, 0.26 - i * 0.02], [0.115, 0.14 + 0.08 * i, 0], IVORY));
  const head = [bx([0.26, 0.2, 0.2], [0.08, 0.08, 0], skin), bx([0.24, 0.12, 0.14], [0.3, 0.05, 0], skin), bx([0.24, 0.03, 0.12], [0.3, -0.02, 0], PIT)];
  teeth(head, 0.4, -0.005, -0.05, 0.05, 4, 0.04);
  for (const s of [-1, 1]) {
    head.push(lit(bx([0.02, 0.04, 0.05], [0.19, 0.12, s * 0.08], RED_EYE)), bx([0.06, 0.12, 0.06], [0, 0.2, s * 0.07], IVORY));
    head.push(turned(bx([0.05, 0.16, 0.05], [-0.08, 0.27, s * 0.08], IVORY), [-60, 0, 0]), turned(bx([0.04, 0.12, 0.04], [-0.2, 0.3, s * 0.08], HORN_TIP), [-85, 0, 0]));
    for (const f of [0.26, 0.34]) head.push(bx([0.025, 0.04, 0.02], [f, -0.04, s * 0.055], IVORY));
  }
  const jaw = [bx([0.22, 0.04, 0.12], [0.11, 0, 0], skin)];
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.1, 0), base: [25, 0, 0], limits: [[-30, 45], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.06, 0.52, 0), base: [-15, 0, 0], limits: [[-40, 40], [-60, 60], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } },
    { name: 'jaw', from: 'head', at: at3(0.2, -0.04, 0), base: [12, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.22, 0, 0) } }];
  const legs = [], moves = [], webs = [], poses = {};
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    // A bat wing on curved bones, folded at rest; stand and spread are its poses.
    const w = makeWing({ side, s, from: 'torso', at: at3(-0.04, 0.45, s * 0.12), hip: at3(-0.06, 0.05, s * 0.1), k: 0.26, frame: [25, 0, 0], bone: dark, skin: wing, claw: IVORY, limb });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(0, -0.1, s * 0.1), 0.3, 0.32, [seg(0.3, 0.1, 0.04, skin)], [seg(0.32, 0.07, 0.03, dark)], LEGCOL[i + 2],
      [bx([0.16, 0.04, 0.1], [0.04, -0.01, 0], talon), bx([0.05, 0.04, 0.02], [0.14, -0.01, 0.04], IVORY), bx([0.05, 0.04, 0.02], [0.14, -0.01, -0.04], IVORY)]));
    legs.push(legGait(k, at3(0, 0.03, s * 0.1), at3(-1, 0.1, 0), i * 0.5, true));
  });
  let from = 'body', at = at3(-0.1, -0.02, 0);
  [0.3, 0.28, 0.26].forEach((len, i) => {
    const name = 'tail' + (i + 1), list = [{ size: [0.06 - i * 0.012, 0.06 - i * 0.012, len], at: [0, 0, -len / 2], colour: skin }];
    if (i === 2) list.push(turned({ size: [0.02, 0.1, 0.1], at: [0, 0, -len - 0.03], colour: IVORY }, [45, 0, 0]));
    joints.push({ name, from, at, base: [i ? 12 : -30, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE, part: { name: name + 'Piece', boxes: list, tip: [0, 0, -len] } });
    moves.push({ joint: name, axis: 1, amp: 10, cycles: 1, phase: -i * 0.9 });
    from = name + 'Piece'; at = [0, 0, -len];
  });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.66, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.02 }, poses,
    gait: { period: 0.6, duty: 0.58, stride: 0.26, lift: 0.1, bob: { amp: 0.015, cycles: 2 }, legs, moves } };
}

// The split slime: a heap of dark crimson ooze about 0.8 across, a skull half sunk in its front, burning eyes opening
// all over it, a mouth of teeth; no legs, it heaves along. It splits in two when hit (its graph's).
function splitSlime() {
  const ooze = hex(92, 20, 36), ooze2 = hex(122, 32, 50), drip = hex(66, 12, 26);
  const boxes = [bx([0.8, 0.66, 0.8], [0, 0, 0], ooze), bx([0.9, 0.2, 0.9], [0, -0.24, 0], drip), bx([0.02, 0.22, 0.24], [0.405, 0.04, 0.12], IVORY),
    bx([0.02, 0.07, 0.07], [0.41, 0.08, 0.18], PIT), bx([0.02, 0.07, 0.07], [0.41, 0.08, 0.06], PIT), bx([0.02, 0.06, 0.3], [0.41, -0.14, -0.04], PIT)];
  teeth(boxes, 0.415, -0.11, -0.16, 0.08, 6, 0.04); teeth(boxes, 0.415, -0.17, -0.15, 0.07, 5, 0.035, -1);
  for (const [f, u, sd, n] of [[0.41, 0.2, -0.22, 1], [0.41, 0.06, -0.26, 0.7], [0.2, 0.2, 0.41, 0.8], [-0.1, 0.06, 0.41, 0.6], [0.1, 0.1, -0.41, 0.9], [-0.2, 0.22, -0.41, 0.6]]) {
    const side = Math.abs(sd) > 0.4;
    boxes.push(lit(bx(side ? [0.07 * n, 0.07 * n, 0.02] : [0.02, 0.07 * n, 0.07 * n], [f, u, sd], RED_EYE)));
  }
  for (const [f, sd] of [[0.3, 0.3], [-0.3, 0.2], [0.1, -0.35], [-0.32, -0.28]]) boxes.push(bx([0.1, 0.12, 0.1], [f, -0.3, sd], ooze2));
  const joints = [{ name: 'crown', from: 'body', at: at3(0, 0.33, 0), limits: [[-20, 20], [-20, 20], [-20, 20]], limb: WIRE,
    part: { name: 'crownPiece', boxes: [bx([0.6, 0.24, 0.6], [0, 0.1, 0], ooze2), bx([0.3, 0.14, 0.3], [-0.05, 0.28, 0.05], ooze)], tip: at3(0, 0.36, 0) } }];
  const moves = [{ joint: 'crown', axis: 2, amp: 8, cycles: 2, phase: 0 }];
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.4, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.02 },
    gait: { period: 0.9, duty: 0.5, stride: 0.35, lift: 0, bob: { amp: 0.06, cycles: 1 }, legs: [], moves } };
}

// ---- World bosses: each built at about a fifth of its size and grown by its scale ----

// The horned colossus: about 12 tall, an upright giant of black hide split by glowing lava cracks, a bone mask for a
// face with burning eyes and a mouth glowing like a furnace, a crown of four horns, bone plates over its shoulders,
// long arms ending in huge fists, slow and heavy.
function hornedColossus() {
  const hide = hex(34, 28, 32), plate = hex(52, 42, 46), lava = hex(255, 110, 30), hot = hex(255, 196, 80), mouth = hex(255, 90, 20);
  const crack = (list, f, u, sd, len, along) => list.push(lit(bx(along === 'u' ? [0.03, len, 0.04] : [0.03, 0.04, len], [f, u, sd], lava)));
  const boxes = [bx([0.7, 0.55, 0.9], [0, 0, 0], hide), bx([0.74, 0.18, 0.94], [0, -0.2, 0], plate)];
  for (const s of [-1, 1]) crack(boxes, 0.36, 0.05, s * 0.2, 0.3, 'u');
  const chest = [bx([0.8, 0.95, 1.3], [0, 0.48, 0], hide), bx([0.1, 0.5, 1.0], [0.4, 0.6, 0], plate)];
  for (const s of [-1, 1]) {
    crack(chest, 0.41, 0.3, s * 0.25, 0.5, 'u'); crack(chest, 0.41, 0.55, s * 0.35, 0.3, 's'); crack(chest, 0.41, 0.8, s * 0.12, 0.25, 'u');
    chest.push(bx([0.6, 0.24, 0.5], [0, 1.0, s * 0.62], IVORY), bx([0.5, 0.12, 0.44], [0, 1.16, s * 0.62], shadeOf(IVORY)));
    for (const [f, t] of [[0.15, -10], [-0.15, -35]]) chest.push(turned(bx([0.1, 0.36, 0.1], [f, 1.3, s * 0.7], IVORY), [t, 0, -s * 20]));
    chest.push(lit(bx([0.2, 0.3, 0.02], [0, 0.4, s * 0.66], lava)));
  }
  for (let i = 0; i < 5; i++) chest.push(bx([0.12, 0.26, 0.1], [-0.42, 0.85 - i * 0.16, 0], IVORY));
  const head = [bx([0.5, 0.5, 0.5], [0.12, 0.22, 0], hide), bx([0.06, 0.38, 0.44], [0.38, 0.18, 0], IVORY), bx([0.07, 0.1, 0.46], [0.4, 0.32, 0], shadeOf(IVORY)),
    lit(bx([0.04, 0.09, 0.28], [0.42, 0.04, 0], mouth))];
  teeth(head, 0.43, 0.09, -0.12, 0.12, 6, 0.05); teeth(head, 0.43, -0.01, -0.11, 0.11, 5, 0.05, -1);
  for (const s of [-1, 1]) {
    head.push(bx([0.04, 0.1, 0.12], [0.42, 0.22, s * 0.11], PIT), lit(bx([0.04, 0.05, 0.06], [0.44, 0.22, s * 0.11], hot)));
    head.push(bx([0.2, 0.16, 0.16], [0.08, 0.36, s * 0.3], IVORY), turned(bx([0.16, 0.3, 0.14], [-0.02, 0.5, s * 0.4], IVORY), [-30, 0, -s * 20]),
      turned(bx([0.12, 0.26, 0.12], [-0.12, 0.7, s * 0.44], HORN_TIP), [-60, 0, -s * 10]));
    head.push(turned(bx([0.1, 0.42, 0.1], [0.12, 0.62, s * 0.12], IVORY), [10, 0, -s * 12]), turned(bx([0.07, 0.2, 0.07], [0.15, 0.9, s * 0.16], HORN_TIP), [15, 0, -s * 12]));
  }
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.25, 0), base: [10, 0, 0], limits: [[-30, 45], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'chest', boxes: chest } },
    { name: 'neck', from: 'chest', at: at3(0.1, 0.98, 0), base: [-10, 0, 0], limits: [[-40, 40], [-50, 50], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], upper = [seg(0.62, 0.34, 0.1, hide)], fore = [seg(0.6, 0.3, 0.08, hide), { size: [0.4, 0.38, 0.4], at: [0, -0.74, 0], colour: plate }];
    upper.push(lit({ size: [0.35, 0.04, 0.35], at: [0, -0.35, 0], colour: lava }));
    for (const x of [-0.12, 0, 0.12]) fore.push({ size: [0.07, 0.14, 0.07], at: [x, -0.76, 0.24], colour: IVORY });
    fore.push(lit({ size: [0.31, 0.2, 0.02], at: [0, -0.3, 0.16], colour: lava }));
    joints.push({ name: side + 'Shoulder', from: 'chest', at: at3(0.02, 0.78, s * 0.72), base: [-10, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: upper } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.62, 0], base: [-25, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -0.94, 0] } });
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(0, -0.2, s * 0.28), 0.55, 0.55, [seg(0.55, 0.36, 0.12, hide), { size: [0.3, 0.2, 0.08], at: [0, -0.5, 0.18], colour: IVORY }],
      [seg(0.55, 0.3, 0.1, hide), lit({ size: [0.02, 0.3, 0.04], at: [0.16 * s, -0.3, 0.06], colour: lava })], LEGCOL[i + 2], [bx([0.42, 0.16, 0.36], [0.05, -0.02, 0], plate)]));
    legs.push(legGait(k, at3(0, 0.08, s * 0.28), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 4, cycles: 1, phase: 0 });
  return { scale: 3.75, body: { root: { name: 'body', at: [0, 1.25, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.04 },
    gait: { period: 1.6, duty: 0.6, stride: 0.6, lift: 0.2, bob: { amp: 0.03, cycles: 2 }, legs, moves } };
}
function shadeOf(c) { const n = parseInt(c.slice(1), 16); return hex(Math.round((n >> 16) * 0.82), Math.round(((n >> 8) & 255) * 0.82), Math.round((n & 255) * 0.82)); }

// The abyss serpent: about 30 long, rising from deep water or lava with its neck reared up and its head high, a long
// tail curving behind; dark scales, a pale belly, rows of glowing spots, red fins down its back, three pale lit eyes
// a side and a jaw hanging open on long fangs. It swims, so water never stops it.
function abyssSerpent() {
  const hide = hex(24, 40, 48), back = hex(14, 24, 30), belly = hex(132, 140, 120), fin = hex(110, 26, 40), glow = hex(90, 255, 210), eye = hex(170, 240, 255);
  const piece = (list, len, h, w, mid) => {
    list.push(bx([len, h, w], [mid, 0, 0], hide), bx([len * 0.98, h * 0.3, w + 0.06], [mid, h * 0.36, 0], back), bx([len * 0.9, h * 0.22, w * 0.86], [mid, -h * 0.4, 0], belly));
    list.push(turned(bx([len * 0.55, h * 0.45, 0.1], [mid, h * 0.66, 0], fin), [0, 0, 0]));
    for (const s of [-1, 1]) for (const d of [-0.25, 0.25]) list.push(lit(bx([0.16, 0.16, 0.04], [mid + d * len, h * 0.08, s * (w / 2 + 0.03)], glow)));
  };
  const boxes = []; piece(boxes, 2.4, 1.9, 2.0, 0);
  const joints = [], moves = [];
  let from = 'body', at = at3(1.2, 0.2, 0);
  [[3.0, 1.8, 1.9, -55], [3.0, 1.6, 1.7, 35], [2.5, 1.4, 1.5, 25]].forEach(([len, h, w, tilt], i) => {
    const name = 'neck' + (i + 1), list = []; piece(list, len, h, w, len / 2);
    joints.push({ name, from, at, base: [tilt, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE, part: { name: name + 'Piece', boxes: list, tip: at3(len, 0, 0) } });
    moves.push({ joint: name, axis: 1, amp: 3, cycles: 1, phase: i * 0.8 });
    from = name + 'Piece'; at = at3(len, 0, 0);
  });
  const head = [bx([2.6, 1.5, 1.9], [1.2, 0.25, 0], hide), bx([1.4, 0.9, 1.4], [2.9, 0.05, 0], hide), bx([1.6, 0.35, 2.1], [1.4, 1.0, 0], back), bx([3.4, 0.1, 1.3], [2.0, -0.45, 0], PIT)];
  for (const s of [-1, 1]) {
    for (let j = 0; j < 3; j++) head.push(bx([0.32, 0.32, 0.06], [1.9 - 0.5 * j, 0.6 - 0.14 * j, s * 0.95], PIT), lit(bx([0.2, 0.2, 0.06], [1.9 - 0.5 * j, 0.6 - 0.14 * j, s * 0.97], eye)));
    for (let f = 0.9; f <= 3.4; f += 0.35) head.push(bx([0.14, 0.42, 0.12], [f, -0.66, s * (f > 2.4 ? 0.5 : 0.62)], IVORY));
    head.push(turned(bx([1.0, 1.2, 0.1], [0.1, 0.7, s * 1.0], fin), [0, 0, s * 25]), turned(bx([0.8, 0.9, 0.1], [-0.3, 0.2, s * 0.98], fin), [0, 0, s * 15]));
  }
  joints.push({ name: 'head', from, at, base: [12, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'headPiece', boxes: head, tip: at3(3.6, 0, 0) } });
  const jaw = [bx([3.2, 0.55, 1.5], [1.6, -0.25, 0], belly), bx([3.0, 0.1, 1.1], [1.6, 0.04, 0], PIT)];
  for (const s of [-1, 1]) for (let f = 0.8; f <= 3.0; f += 0.4) jaw.push(bx([0.12, 0.36, 0.1], [f, 0.2, s * 0.5], IVORY));
  joints.push({ name: 'jaw', from: 'headPiece', at: at3(0.4, -0.5, 0), base: [28, 0, 0], limits: [[0, 50], [0, 0], [-5, 5]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(3.2, 0, 0) } });
  from = 'body'; at = at3(-1.2, 0, 0);
  for (let i = 0; i < 9; i++) {
    const len = 2.5, w = 1.9 - i * 0.17, h = 1.8 - i * 0.16, name = 'tail' + (i + 1), list = []; piece(list, len, h, w, -len / 2);
    joints.push({ name, from, at, base: [i ? 0 : -4, i % 2 ? -18 : 18, 0], limits: [[-30, 30], [-45, 45], [-15, 15]], limb: WIRE, part: { name: name + 'Piece', boxes: list, tip: at3(-len, 0, 0) } });
    moves.push({ joint: name, axis: 1, amp: 10, cycles: 1, phase: -i * 0.8 });
    from = name + 'Piece'; at = at3(-len, 0, 0);
  }
  return { scale: 1, body: { root: { name: 'body', at: [0, 1.0, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.1 },
    gait: { flies: true, period: 2.0, duty: 0.5, stride: 2.0, lift: 0, bob: { amp: 0.1, cycles: 1 }, legs: [], moves } };
}

// The ash drake: about 20 across its wings, two clawed legs and wings for arms, ash grey scales cracked with ember
// light down its belly, horns swept back, a spined back and a tail ending in a bone club; the fire glows in its
// throat and open jaws. It flies and breathes fire (its graph's).
function ashDrake() {
  const ash = hex(70, 66, 66), dark = hex(44, 40, 42), belly = hex(110, 92, 84), horn = hex(60, 50, 48), wing = hex(54, 46, 48), ember = hex(255, 120, 40), fire = hex(255, 160, 50);
  const boxes = [bx([1.4, 0.8, 0.9], [0, 0, 0], ash), bx([1.36, 0.22, 0.94], [0, 0.32, 0], dark), bx([1.2, 0.2, 0.7], [0.05, -0.36, 0], belly)];
  for (let i = 0; i < 4; i++) boxes.push(lit(bx([0.04, 0.03, 0.5], [0.45 - i * 0.3, -0.47, 0], ember)), bx([0.1, 0.24, 0.08], [0.5 - i * 0.32, 0.5, 0], horn));
  const joints = [], legs = [], moves = [], webs = [], poses = {};
  let from = 'body', at = at3(0.7, 0.2, 0);
  [[0.8, 0.45, -35], [0.7, 0.4, 20]].forEach(([len, w, tilt], i) => {
    const name = 'neck' + (i + 1);
    joints.push({ name, from, at, base: [tilt, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE, part: { name: name + 'Piece', tip: at3(len, 0, 0),
      boxes: [bx([len + 0.1, w, w], [len / 2, 0, 0], ash), bx([len, 0.08, w * 0.7], [len / 2, -w / 2, 0], belly), lit(bx([len * 0.8, 0.03, w * 0.4], [len / 2, -w / 2 - 0.03, 0], fire)),
        bx([0.08, 0.2, 0.06], [len / 2, w / 2 + 0.08, 0], horn)] } });
    from = name + 'Piece'; at = at3(len, 0, 0);
  });
  const head = [bx([0.7, 0.4, 0.45], [0.3, 0.05, 0], ash), bx([0.5, 0.24, 0.32], [0.8, 0.0, 0], ash), bx([0.5, 0.1, 0.5], [0.3, 0.26, 0], dark),
    lit(bx([0.7, 0.05, 0.26], [0.7, -0.13, 0], fire))];
  for (const s of [-1, 1]) {
    head.push(lit(bx([0.04, 0.06, 0.06], [0.52, 0.12, s * 0.22], hex(255, 200, 60))), bx([0.06, 0.04, 0.08], [0.56, 0.17, s * 0.2], dark));
    head.push(turned(bx([0.4, 0.1, 0.1], [0.0, 0.3, s * 0.18], horn), [-15, 0, 0]), turned(bx([0.3, 0.08, 0.08], [-0.32, 0.36, s * 0.2], IVORY), [-25, 0, 0]));
    for (let f = 0.5; f <= 0.95; f += 0.15) head.push(bx([0.04, 0.08, 0.04], [f, -0.14, s * 0.13], IVORY));
  }
  joints.push({ name: 'head', from, at, base: [15, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'headPiece', boxes: head, tip: at3(1.05, 0, 0) } });
  const jaw = [bx([0.65, 0.1, 0.3], [0.33, 0, 0], belly), lit(bx([0.55, 0.03, 0.2], [0.33, 0.06, 0], fire))];
  for (const s of [-1, 1]) for (let f = 0.15; f <= 0.6; f += 0.15) jaw.push(bx([0.04, 0.07, 0.04], [f, 0.08, s * 0.11], IVORY));
  joints.push({ name: 'jaw', from: 'headPiece', at: at3(0.25, -0.15, 0), base: [22, 0, 0], limits: [[0, 45], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.65, 0, 0) } });
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    // A bat wing on curved bones, folded at rest; stand and spread are its poses.
    const w = makeWing({ side, s, from: 'body', at: at3(0.4, 0.35, s * 0.42), hip: at3(-0.65, 0.05, s * 0.45), k: 0.7, bone: dark, skin: wing, claw: ember, glowTips: true, limb });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(-0.15, -0.25, s * 0.38), 0.7, 0.7, [seg(0.7, 0.3, 0.1, ash)], [seg(0.7, 0.22, 0.06, dark)], LEGCOL[i + 2],
      [bx([0.36, 0.12, 0.26], [0.08, -0.02, 0], dark), ...[-0.08, 0.08].map(d => bx([0.1, 0.08, 0.06], [0.3, -0.02, d], IVORY))]));
    legs.push(legGait(k, at3(-0.15, 0.08, s * 0.38), at3(1, 0.1, 0), i * 0.5, true));
  });
  from = 'body'; at = at3(-0.7, 0.05, 0);
  [0.7, 0.7, 0.65, 0.6, 0.55].forEach((len, i) => {
    const w = 0.45 - i * 0.07, name = 'tail' + (i + 1), list = [bx([len + 0.08, w, w], [-len / 2, 0, 0], ash), bx([0.08, 0.16, 0.05], [-len / 2, w / 2 + 0.06, 0], horn)];
    // A bone club at the tip, spiked up and to both sides.
    if (i === 4) list.push(bx([0.34, 0.3, 0.3], [-len - 0.12, 0, 0], horn), bx([0.1, 0.18, 0.1], [-len - 0.12, 0.22, 0], IVORY),
      bx([0.1, 0.1, 0.18], [-len - 0.12, 0, 0.22], IVORY), bx([0.1, 0.1, 0.18], [-len - 0.12, 0, -0.22], IVORY), bx([0.16, 0.08, 0.08], [-len - 0.35, 0, 0], HORN_TIP));
    joints.push({ name, from, at, base: [i ? 4 : -8, 0, 0], limits: [[-30, 30], [-45, 45], [-15, 15]], limb: WIRE, part: { name: name + 'Piece', boxes: list, tip: at3(-len, 0, 0) } });
    moves.push({ joint: name, axis: 1, amp: 6, cycles: 1, phase: -i * 0.9 });
    from = name + 'Piece'; at = at3(-len, 0, 0);
  });
  return { scale: 3, body: { root: { name: 'body', at: [0, 1.45, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.04 }, poses,
    gait: { period: 1.4, duty: 0.6, stride: 0.6, lift: 0.25, bob: { amp: 0.03, cycles: 2 }, legs, moves } };
}

export const DEMONS = { imp: imp(), hornedBrute: hornedBrute(), shadowStalker: shadowStalker(), emberWisp: emberWisp(),
  boneCrawler: crawler(false), gargoyle: gargoyle(), wingedFiend: wingedFiend(), splitSlime: splitSlime(),
  hornedColossus: hornedColossus(), abyssSerpent: abyssSerpent(), ashDrake: ashDrake(), broodMother: crawler(true) };
// The kinds walked on legs, for the feet-on-the-ground checks.
export const DEMON_WALKERS = ['imp', 'hellhound', 'hornedBrute', 'shadowStalker', 'boneCrawler', 'gargoyle', 'demonBoar', 'wingedFiend', 'hornedColossus', 'ashDrake', 'broodMother'];
