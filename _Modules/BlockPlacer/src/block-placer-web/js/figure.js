// A body of plain boxes joined where two parts meet. A joint is any point between two parts with its own turning
// limits, so more joints (fingers, toes) are only more rows in a body's list, never new code.
import * as THREE from './shared/three.module.min.js';
import { at3, bx, hex, FREE, KNEE, LEGCOL, seg, leg, legGait, eyes } from './bodykit.js';
import { Grown, GROW } from './grow.js';
import { DEMONS, HOUND, BOAR, DEMON_WALKERS } from './demons.js';
import { DINOS, DINO_FOURS, DINO_WALKERS } from './dinos.js';
import { ELDRITCH, ELDRITCH_FOURS, ELDRITCH_WALKERS } from './eldritch.js';

// Her stock body in blocks: 1.8 tall, facing +z, our own proportions. Each joint names the part it hangs from, where
// on that part it sits, the part it carries (boxes placed from the joint) and its limits in degrees about x, y and z.
const LEFT = 1, RIGHT = -1;
// Wire colours by limb: left arm red, right arm orange, left leg green, right leg blue, spine and neck white.
// An attachment point: its name, the bone it hangs from (a joint, or anchor for the root part), its place and turn there.
const pt = (name, bone, at, turn) => ({ name, bone, at, turn: turn || [0, 0, 0] });
const LIMB = { leftArm: '#ff5a5a', rightArm: '#ffaa3c', leftLeg: '#6edc5a', rightLeg: '#46c8e6', spine: '#f0f0f0' };
const arm = side => ({
  name: (side > 0 ? 'left' : 'right') + 'Shoulder', from: 'upperTorso', at: [0.29 * side, 0.29, 0], limb: side > 0 ? LIMB.leftArm : LIMB.rightArm,
  limits: [[-170, 60], [-60, 60], side > 0 ? [-15, 160] : [-160, 15]],
  part: { name: (side > 0 ? 'left' : 'right') + 'UpperArm', boxes: [{ size: [0.13, 0.3, 0.13], at: [0, -0.15, 0], colour: 'top' }] },
});
const elbow = side => ({
  name: (side > 0 ? 'left' : 'right') + 'Elbow', from: (side > 0 ? 'left' : 'right') + 'UpperArm', at: [0, -0.3, 0], limb: side > 0 ? LIMB.leftArm : LIMB.rightArm,
  limits: [[-150, 0], [-80, 80], [0, 0]],
  part: { name: (side > 0 ? 'left' : 'right') + 'LowerArm', boxes: [
    { size: [0.12, 0.26, 0.12], at: [0, -0.13, 0], colour: 'skin' }, { size: [0.13, 0.12, 0.13], at: [0, -0.32, 0], colour: 'skin' }] },
});
const hip = side => ({
  name: (side > 0 ? 'left' : 'right') + 'Hip', from: 'lowerTorso', at: [0.1 * side, -0.16, 0], limb: side > 0 ? LIMB.leftLeg : LIMB.rightLeg,
  limits: [[-120, 45], [-40, 40], side > 0 ? [-15, 45] : [-45, 15]],
  part: { name: (side > 0 ? 'left' : 'right') + 'UpperLeg', boxes: [{ size: [0.16, 0.4, 0.16], at: [0, -0.2, 0], colour: 'bottom' }] },
});
const knee = side => ({
  name: (side > 0 ? 'left' : 'right') + 'Knee', from: (side > 0 ? 'left' : 'right') + 'UpperLeg', at: [0, -0.4, 0], limb: side > 0 ? LIMB.leftLeg : LIMB.rightLeg,
  limits: [[0, 150], [0, 0], [0, 0]],
  part: { name: (side > 0 ? 'left' : 'right') + 'LowerLeg', boxes: [
    { size: [0.15, 0.33, 0.15], at: [0, -0.165, 0], colour: 'bottom' }, { size: [0.16, 0.08, 0.26], at: [0, -0.37, 0.05], colour: 'shoes' }] },
});
// The player keeps the stock skeleton contract but uses smaller layered blocks.  Equipment may replace the visible
// region named on a box without replacing its bone, so a glove can replace a hand and still follow the same elbow.
const adventurerArm = side => {
  const hand = side > 0 ? 'left' : 'right', limb = side > 0 ? LIMB.leftArm : LIMB.rightArm;
  return {
    name: hand + 'Shoulder', from: 'upperTorso', at: [0.255 * side, 0.285, 0], limb,
    limits: [[-170, 60], [-60, 60], side > 0 ? [-15, 160] : [-160, 15]],
    part: { name: hand + 'UpperArm', boxes: [
      { size: [0.185, 0.105, 0.205], at: [0, -0.0525, 0], colour: 'top', zone: hand + 'UpperSleeve' },
      { size: [0.16, 0.175, 0.17], at: [0, -0.19, 0], colour: 'top', zone: hand + 'UpperSleeve' },
      { size: [0.17, 0.045, 0.18], at: [0, -0.265, 0], colour: '#b9a98d', zone: hand + 'UpperSleeve' },
    ] },
  };
};
const adventurerElbow = side => {
  const hand = side > 0 ? 'left' : 'right', limb = side > 0 ? LIMB.leftArm : LIMB.rightArm;
  return {
    name: hand + 'Elbow', from: hand + 'UpperArm', at: [0, -0.285, 0], limb,
    limits: [[-150, 0], [-80, 80], [0, 0]],
    part: { name: hand + 'LowerArm', boxes: [
      { size: [0.125, 0.19, 0.13], at: [0, -0.095, 0], colour: 'skin', zone: hand + 'Forearm' },
      { size: [0.135, 0.055, 0.145], at: [0, -0.2125, 0.004], colour: 'skin', zone: hand + 'Wrist' },
      { size: [0.15, 0.125, 0.165], at: [0, -0.3, 0.018], colour: 'skin', zone: hand + 'Hand' },
      { size: [0.13, 0.035, 0.105], at: [0, -0.38, 0.052], colour: 'skin', zone: hand + 'Hand' },
    ] },
  };
};
const adventurerHip = side => {
  const legName = side > 0 ? 'left' : 'right', limb = side > 0 ? LIMB.leftLeg : LIMB.rightLeg;
  return {
    name: legName + 'Hip', from: 'lowerTorso', at: [0.105 * side, -0.15, 0], limb,
    limits: [[-120, 45], [-40, 40], side > 0 ? [-15, 45] : [-45, 15]],
    part: { name: legName + 'UpperLeg', boxes: [
      { size: [0.185, 0.34, 0.195], at: [0, -0.17, 0], colour: 'bottom', zone: legName + 'Thigh' },
      { size: [0.195, 0.065, 0.205], at: [0, -0.3275, 0.004], colour: '#343746', zone: legName + 'Thigh' },
    ] },
  };
};
const adventurerKnee = side => {
  const legName = side > 0 ? 'left' : 'right', limb = side > 0 ? LIMB.leftLeg : LIMB.rightLeg;
  return {
    name: legName + 'Knee', from: legName + 'UpperLeg', at: [0, -0.36, 0], limb,
    limits: [[0, 150], [0, 0], [0, 0]],
    part: { name: legName + 'LowerLeg', boxes: [
      { size: [0.17, 0.27, 0.18], at: [0, -0.135, 0], colour: 'bottom', zone: legName + 'Shin' },
      { size: [0.19, 0.09, 0.205], at: [0, -0.3, 0.008], colour: '#b58c5c', zone: legName + 'BootCuff' },
      { size: [0.195, 0.13, 0.29], at: [0, -0.38, 0.06], colour: 'shoes', zone: legName + 'Foot' },
      { size: [0.205, 0.04, 0.31], at: [0, -0.465, 0.065], colour: '#241913', zone: legName + 'Foot' },
    ] },
  };
};
// The root is the hip block, where the anchor sits: between the hip joints and below the spine joint, never a joint
// itself. Moving or turning the anchor carries the whole body as one.
export const STOCK_BODY = {
  root: { name: 'lowerTorso', at: [0, 0.97, 0], boxes: [{ size: [0.38, 0.32, 0.22], at: [0, 0, 0], colour: 'bottom' }] },
  joints: [
    { name: 'spine', from: 'lowerTorso', at: [0, 0.16, 0], limb: LIMB.spine, limits: [[-30, 45], [-35, 35], [-20, 20]],
      part: { name: 'upperTorso', boxes: [{ size: [0.44, 0.34, 0.24], at: [0, 0.17, 0], colour: 'top' }] } },
    { name: 'neck', from: 'upperTorso', at: [0, 0.34, 0], limb: LIMB.spine, limits: [[-50, 60], [-70, 70], [-30, 30]],
      part: { name: 'head', boxes: [{ size: [0.36, 0.33, 0.34], at: [0, 0.165, 0], colour: 'skin' }] } },
    arm(LEFT), arm(RIGHT), elbow(LEFT), elbow(RIGHT), hip(LEFT), hip(RIGHT), knee(LEFT), knee(RIGHT),
  ],
  // Her attachment points: on her upper back, the top of her head, the small of her back, each shoe.
  points: [pt('back_', 'spine', [0, 0.12, -0.14]), pt('head_', 'neck', [0, 0.36, 0]), pt('tail_', 'anchor', [0, -0.06, -0.11]),
    pt('foot_left_', 'leftKnee', [0, -0.37, 0.05]), pt('foot_right_', 'rightKnee', [0, -0.37, 0.05])],
};
// The player preview has a finer, expressive stock model while creatures, old saves and editor fixtures retain the
// deliberately plain STOCK_BODY.  It keeps the same joint and part names so poses, grown parts and armour code need
// no character-specific branches.  Face details are separate small boxes on the head rather than painted flat tiles.
export const ADVENTURER_BODY = {
  // Grown at four times the stock lattice, so the head's eyes and brows stay their own bits when edited.
  growRes: 64,
  root: { name: 'lowerTorso', at: [0, 0.99, 0], boxes: [
    { size: [0.36, 0.25, 0.22], at: [0, -0.01, 0], colour: 'bottom', zone: 'hips' },
    { size: [0.365, 0.075, 0.225], at: [0, 0.11, 0], colour: 'top', zone: 'waist' },
  ] },
  joints: [
    { name: 'spine', from: 'lowerTorso', at: [0, 0.15, 0], limb: LIMB.spine, limits: [[-30, 45], [-35, 35], [-20, 20]],
      part: { name: 'upperTorso', boxes: [
        { size: [0.38, 0.3, 0.21], at: [0, 0.15, 0], colour: 'top', zone: 'torso' },
        { size: [0.42, 0.08, 0.225], at: [0, 0.26, 0], colour: '#d8c9ad', zone: 'torso' },
        { size: [0.16, 0.035, 0.025], at: [0, 0.305, 0.118], colour: '#b9a98d', zone: 'torso' },
      ] } },
    { name: 'neck', from: 'upperTorso', at: [0, 0.33, 0], limb: LIMB.spine, limits: [[-50, 60], [-70, 70], [-30, 30]],
      part: { name: 'head', boxes: [
        { size: [0.41, 0.32, 0.33], at: [0, 0.18, 0], colour: 'skin', zone: 'head' },
        { size: [0.09, 0.105, 0.018], at: [0.098, 0.20, 0.174], colour: '#fffaf0', zone: 'face' },
        { size: [0.09, 0.105, 0.018], at: [-0.098, 0.20, 0.174], colour: '#fffaf0', zone: 'face' },
        { size: [0.027, 0.066, 0.014], at: [0.098, 0.195, 0.191], colour: '#422719', zone: 'face' },
        { size: [0.027, 0.066, 0.014], at: [-0.098, 0.195, 0.191], colour: '#422719', zone: 'face' },
        { size: [0.095, 0.023, 0.016], at: [0.098, 0.275, 0.178], colour: '#5d321e', zone: 'face' },
        { size: [0.095, 0.023, 0.016], at: [-0.098, 0.275, 0.178], colour: '#5d321e', zone: 'face' },
        { size: [0.035, 0.09, 0.15], at: [0.22, 0.18, 0], colour: 'skin', zone: 'head' },
        { size: [0.035, 0.09, 0.15], at: [-0.22, 0.18, 0], colour: 'skin', zone: 'head' },
      ] } },
    adventurerArm(LEFT), adventurerArm(RIGHT), adventurerElbow(LEFT), adventurerElbow(RIGHT),
    adventurerHip(LEFT), adventurerHip(RIGHT), adventurerKnee(LEFT), adventurerKnee(RIGHT),
  ],
  points: [
    pt('back_', 'spine', [0, 0.15, -0.145]), pt('chest_', 'spine', [0, 0.165, 0.02]), pt('head_', 'neck', [0, 0.37, 0]), pt('neckwear_', 'neck', [0, 0.02, 0]),
    pt('belt_', 'anchor', [0, 0.08, 0]), pt('tail_', 'anchor', [0, -0.06, -0.11]),
    pt('wrist_left_', 'leftElbow', [0, -0.20, 0]), pt('wrist_right_', 'rightElbow', [0, -0.20, 0]),
    pt('hand_left_', 'leftElbow', [0, -0.33, 0]), pt('hand_right_', 'rightElbow', [0, -0.33, 0]),
    pt('leg_left_', 'leftHip', [0, -0.20, 0]), pt('leg_right_', 'rightHip', [0, -0.20, 0]),
    pt('foot_left_', 'leftKnee', [0, -0.40, 0.06]), pt('foot_right_', 'rightKnee', [0, -0.40, 0.06]),
  ],
};
export const STOCK_COLOURS = { skin: '#f2c4b0', hair: '#ff6fb5', top: '#ff4fa3', bottom: '#3b3552', shoes: '#22202c' };

// A joint's kind: a ball turns on its three axes inside its limits, a hinge on its one axis, a slide only slides along
// its axis. Any of them may also stretch along its length, out and back inside a range, as a piston does.
export const JOINT_KINDS = ['ball', 'hinge', 'slide'];
const rangeOf = r => (Array.isArray(r) && r.length === 2 && r.every(Number.isFinite) ? [Math.min(r[0], r[1]), Math.max(r[0], r[1])] : [0, 0]);
// A top speed per axis in blocks a second (0 or none on an axis, free); none at all, null.
const speedOf = s => (Array.isArray(s) && s.length === 3 && s.some(v => +v > 0) ? s.map(v => Math.max(0, +v || 0)) : null);
// The axis a joint turns on most inside its limits (a door's hinge); y when it turns freely.
export function widestAxis(lim) { let a = -1, best = -1; (lim || []).forEach((r, i) => { const s = r[1] - r[0]; if (s < 360 && s > best) { best = s; a = i; } }); return a < 0 ? 1 : a; }

// The body made from its list: each part a pivot at its joint, its boxes hung from it. A joint may carry a rest turn
// (base, degrees) its limits count from, and a limb colour for its wire. A box colour is a key or a hex colour; a
// box marked glow is lit by itself, one marked see is seen through (its opacity); a box may be turned (turn, degrees).
export function makeBody(spec, colours) {
  const root = new THREE.Group(), parts = new Map(), joints = new Map(), mats = new Map(), solids = [];
  const paint = Object.assign({}, STOCK_COLOURS, spec.colours, colours);
  const matFor = (key, glow, see) => {
    const k = (glow ? 'glow:' : '') + (see ? 'see' + see + ':' : '') + key;
    if (!mats.has(k)) {
      const color = paint[key] || (/^#/.test(key) ? key : '#888888'), o = see ? { color, transparent: true, opacity: see, depthWrite: false } : { color };
      mats.set(k, glow ? new THREE.MeshBasicMaterial(o) : new THREE.MeshLambertMaterial(o));
    }
    return mats.get(k);
  };
  const build = (part, pivot) => {
    for (const b of part.boxes) {
      const m = new THREE.Mesh(new THREE.BoxGeometry(...b.size), matFor(b.colour, b.glow, b.see));
      m.position.set(...b.at); if (b.turn) m.rotation.set(...b.turn.map(v => v * Math.PI / 180));
      m.userData.colour = b.colour; m.userData.zone = b.zone || ''; pivot.add(m); solids.push(m);
    }
    // A piece's own blocks, made ready (jointed pieces, pieces.js).
    for (const m of part.meshes || []) { pivot.add(m); m.traverse(o => { if (o.isMesh) solids.push(o); }); }
    parts.set(part.name, pivot);
  };
  // The wire skeleton: a line for each bone in its limb's colour, each joint O * (O the pivot, the ball on its outer
  // side, which it turns), and the anchor a yellow diamond in its part.
  const size = spec.wireSize || 0.03;
  const lineMats = new Map(), ballMats = new Map();
  const lineMat = c => { if (!lineMats.has(c)) lineMats.set(c, new THREE.LineBasicMaterial({ color: c, depthTest: false, transparent: true })); return lineMats.get(c); };
  const ballMat = c => { if (!ballMats.has(c)) ballMats.set(c, new THREE.MeshBasicMaterial({ color: c, depthTest: false, transparent: true })); return ballMats.get(c); };
  const wires = [];
  const shown = (o, order) => { o.renderOrder = order; o.visible = false; wires.push(o); return o; };
  const bone = (on, to, colour) => on.add(shown(new THREE.Line(new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(), new THREE.Vector3(...to)]), lineMat(colour || '#7ff6ff')), 10));
  const ball = (on, at, r, colour) => { const b = shown(new THREE.Mesh(new THREE.SphereGeometry(r, 10, 8), ballMat(colour)), 11); b.position.copy(at); on.add(b); return b; };
  const base = new THREE.Group(); base.position.set(...spec.root.at); root.add(base); build(spec.root, base);
  const diamond = shown(new THREE.Mesh(new THREE.OctahedronGeometry(size * 2.2), ballMat('#ffdc3c')), 12);
  diamond.position.set(...(spec.root.anchor || [0, 0, 0])); base.add(diamond); diamond.userData.anchor = true;
  const carries = new Set(spec.joints.map(j => j.from));
  const R = Math.PI / 180, clamp = (v, [lo, hi]) => Math.max(lo, Math.min(hi, v));
  for (const j of spec.joints) {
    const from = parts.get(j.from);
    if (!from) throw new Error('joint ' + j.name + ' hangs from ' + j.from + ', which comes later or not at all');
    const pivot = new THREE.Group(); pivot.position.set(...j.at); from.add(pivot);
    const restQ = j.base ? new THREE.Quaternion().setFromEuler(new THREE.Euler(j.base[0] * R, j.base[1] * R, j.base[2] * R, 'YXZ')) : null;
    if (restQ) pivot.quaternion.copy(restQ);
    build(j.part, pivot);
    bone(from, j.at, j.limb);
    // A last bone (a forearm, a shin, the head) runs to the far end of its boxes, or to the tip it names.
    let out = j.part.tip;
    if (!out && !carries.has(j.part.name)) {
      const ends = j.part.boxes.map(b => b.at[1] + Math.sign(b.at[1]) * b.size[1] / 2);
      out = [0, ends.reduce((a, e) => (Math.abs(e) > Math.abs(a) ? e : a), 0), 0];
    }
    if (out) bone(pivot, out, j.limb);
    // O *: the pivot, and a ball along its first bone on the outer side.
    const at = new THREE.Vector3(...j.at);
    const child = new THREE.Vector3(...(spec.joints.find(k => k.from === j.part.name) || { at: out || [0, -1, 0] }).at);
    if (restQ) child.applyQuaternion(restQ);
    ball(from, at, size, '#ffffff').userData = { joint: j.name };
    if (child.lengthSq() > 1e-9) ball(pivot, child.normalize().multiplyScalar(size * 2.4).applyQuaternion(restQ ? restQ.clone().invert() : new THREE.Quaternion()), size * 0.7, j.limb || '#7ff6ff').userData = { joint: j.name };
    joints.set(j.name, { pivot, limits: j.limits, restQ, home: pivot.position.clone(), tip: j.part.tip ? new THREE.Vector3(...j.part.tip) : null, from: j.from, part: j.part.name, limb: j.limb,
      kind: JOINT_KINDS.includes(j.kind) ? j.kind : 'ball', axis: [0, 1, 2].includes(j.axis) ? j.axis : widestAxis(j.limits), stretch: rangeOf(j.stretch), speed: speedOf(j.speed), out: 0, clamp: null,
      bone: new THREE.Vector3(...(spec.joints.find(k => k.from === j.part.name) || { at: out || [0, -1, 0] }).at) });
  }
  // Attachment points (back_, head_, tail_ and the rest): each a holder on its bone, a joint's part or the anchor's, at
  // its place and turn there; a worn thing hangs in it, so it moves with the bone through every clip.
  const points = new Map(), worn = new Map(), markMat = ballMat('#3cdcff');
  const boneOf = n => (n === 'anchor' ? base : joints.has(n) ? joints.get(n).pivot : null);
  const three = v => (Array.isArray(v) && v.length === 3 ? v.map(x => +x || 0) : [0, 0, 0]);
  const placed = (o, at, turn) => { o.position.set(...at); o.rotation.set(turn[0] * R, turn[1] * R, turn[2] * R, 'YXZ'); return o; };
  // A connected detail's own size is independent on each axis. Old saves have no size and therefore remain at 1,1,1.
  const sized = v => (Array.isArray(v) && v.length === 3 ? v.map(x => Number.isFinite(+x) ? Math.max(0.01, +x) : 1) : [1, 1, 1]);
  const pointRec = (name, p) => ({ name, bone: p.bone, at: p.at.slice(), turn: p.turn.slice() });
  function setPoint(name, p) {
    const on = p && boneOf(p.bone); if (!name || !on) return null;
    let pt = points.get(name);
    if (!pt) {
      const g = new THREE.Group(), mark = shown(new THREE.Mesh(new THREE.BoxGeometry(size * 2.4, size * 2.4, size * 2.4), markMat), 12);
      mark.userData = { point: name }; mark.visible = diamond.visible; g.add(mark); pt = { g, mark }; points.set(name, pt);
    }
    Object.assign(pt, { bone: p.bone, at: three(p.at), turn: three(p.turn) });
    on.add(placed(pt.g, pt.at, pt.turn));
    return pointRec(name, pt);
  }
  function unwear(key) { const w = worn.get(key); if (!w) return false; w.holder.parent.remove(w.holder); worn.delete(key); return true; }
  for (const p of spec.points || []) setPoint(p.name, p);
  // A wearer's own lean on a joint, in degrees over whatever pose or clip turns it; angles read back without it.
  const leans = new Map(), leanOf = name => leans.get(name) || [0, 0, 0];
  const keeps = (j, i) => (j.kind === 'slide' ? false : j.kind === 'hinge' ? i === j.axis : true);
  // Skin stretched between bones (a wing's): one mesh made once, each panel a grid between two rays of points on the
  // pieces, bowed off its plane and drawn in toward its pull point along the far edge; its points moved every frame.
  const webs = (spec.webs || []).map(w => {
    const N = 6, K = 6, per = (N + 1) * (K + 1), pos = new Float32Array(w.panels.length * per * 3), idx = [];
    w.panels.forEach((pn, i) => { for (let r = 0; r < N; r++) for (let c = 0; c < K; c++) { const a = i * per + r * (K + 1) + c, b = a + K + 1; idx.push(a, b, a + 1, a + 1, b, b + 1); } });
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setIndex(idx);
    const mesh = new THREE.Mesh(g, new THREE.MeshLambertMaterial({ color: paint[w.colour] || w.colour, side: THREE.DoubleSide, flatShading: true }));
    mesh.frustumCulled = false; base.add(mesh);
    const inv = new THREE.Matrix4(), V3 = () => new THREE.Vector3();
    const at = ([name, p]) => parts.get(name).localToWorld(new THREE.Vector3(...p)).applyMatrix4(inv);
    // Points along a ray at even steps of its length.
    const even = pts => {
      const d = [0]; for (let i = 1; i < pts.length; i++) d.push(d[i - 1] + pts[i].distanceTo(pts[i - 1]));
      return Array.from({ length: N + 1 }, (_, r) => { const want = d[d.length - 1] * r / N; let i = 1; while (i < d.length - 1 && d[i] < want) i++; const f = (want - d[i - 1]) / Math.max(1e-9, d[i] - d[i - 1]); return pts[i - 1].clone().lerp(pts[i], Math.min(1, f)); });
    };
    const update = () => {
      inv.copy(base.matrixWorld).invert(); let o = 0;
      for (const pn of w.panels) {
        const A = even(pn.a.map(at)), B = even(pn.b.map(at)), pull = at(pn.pull);
        for (let r = 0; r <= N; r++) {
          const across = B[r].clone().sub(A[r]), width = across.length(), along = A[Math.min(N, r + 1)].clone().sub(A[Math.max(0, r - 1)]);
          const nrm = V3().crossVectors(along, across).normalize();
          if (Math.abs(nrm.y) > 0.35 ? nrm.y > 0 : nrm.x * w.side < 0) nrm.negate();
          const edge = Math.pow(r / N, 3) * w.scallop * width;
          for (let c = 0; c <= K; c++) {
            const t = c / K, bow = Math.sin(Math.PI * t), P = A[r].clone().lerp(B[r], t).addScaledVector(nrm, w.bow * width * bow);
            if (edge > 0) P.addScaledVector(pull.clone().sub(P).normalize(), edge * bow);
            pos[o++] = P.x; pos[o++] = P.y; pos[o++] = P.z;
          }
        }
      }
      g.attributes.position.needsUpdate = true; g.computeVertexNormals();
    };
    mesh.onBeforeRender = update;
    return { mesh, update };
  });
  if (webs.length) { root.updateMatrixWorld(true); for (const w of webs) w.update(); }
  const offset = j => (j.restQ ? new THREE.Euler().setFromQuaternion(j.restQ.clone().invert().multiply(j.pivot.quaternion), 'YXZ') : j.pivot.rotation);
  // What holds a joint now: this one's own clamp if set, else its kind's limits and speed.
  const limitsNow = j => (j.clamp && j.clamp.limits) || j.limits, speedNow = j => (j.clamp && j.clamp.speed !== undefined ? j.clamp.speed : j.speed);
  // The way a joint slides: a slide along its axis as it rests; any other along its bone as it is turned now.
  const slideWay = j => (j.kind === 'slide' ? new THREE.Vector3(...[0, 1, 2].map(i => (i === j.axis ? 1 : 0))).applyQuaternion(j.restQ || new THREE.Quaternion())
    : j.bone.clone().applyQuaternion(j.pivot.quaternion)).normalize();
  // Parts grown in bits: each in place of its own boxes, kept aside to come back; one reach and limit for the figure.
  const grown = new Map(), boxesOf = new Map(), growLimits = { get reach() { return GROW.reach; }, get cap() { return GROW.cap; }, count: 0 };
  const ownBoxes = pivot => pivot.children.filter(m => m.isMesh && m.userData.colour !== undefined && solids.includes(m));
  return {
    root, parts, joints, base, anchor: base, standY: spec.root.at[1], diamond, size, rootName: spec.root.name, webs,
    baseHome: base.position.clone(), handles: wires.filter(w => w.userData.joint || w.userData.anchor), solids,
    // A joint turned in degrees from its rest turn, held inside its limits; what it was set to comes back.
    turn(name, x = 0, y = 0, z = 0) {
      const j = joints.get(name); if (!j) return null;
      const lim = limitsNow(j), l = leanOf(name);
      const v = [x, y, z].map((a, i) => (keeps(j, i) ? clamp(a + l[i], lim[i]) : 0));
      j.pivot.rotation.set(v[0] * R, v[1] * R, v[2] * R, 'YXZ');
      if (j.restQ) j.pivot.quaternion.premultiply(j.restQ);
      return v.map((a, i) => a - l[i]);
    },
    angle(name) { const j = joints.get(name); if (!j) return null; const e = offset(j), l = leanOf(name); return [e.x / R - l[0], e.y / R - l[1], e.z / R - l[2]]; },
    // Set (or read, with no v) a joint's lean; the joint keeps its pose and takes the new lean at once.
    lean(name, v) {
      const j = joints.get(name); if (!j) return null;
      if (v === undefined) return leanOf(name).slice();
      const now = this.angle(name), l = three(v).map((a, i) => (keeps(j, i) ? a : 0));
      if (l.every(a => !a)) leans.delete(name); else leans.set(name, l);
      this.turn(name, ...now); return leanOf(name).slice();
    },
    leans() { return [...leans].map(([n, l]) => [n, l.slice()]); },
    // A joint pushed out (or drawn back) along its slide way by d blocks inside its stretch range, as a piston does.
    stretch(name, d = 0) {
      const j = joints.get(name); if (!j) return null;
      j.out = clamp(+d || 0, (j.clamp && j.clamp.stretch) || j.stretch);
      j.pivot.position.copy(j.home).addScaledVector(slideWay(j), j.out);
      return j.out;
    },
    reach(name) { const j = joints.get(name); return j ? j.out : null; },
    kindOf(name) { const j = joints.get(name); return j ? { kind: j.kind, axis: j.axis, stretch: j.stretch.slice() } : null; },
    // One body's own clamp on a joint (limits, a stretch range, a top speed per axis), over its kind's; null lets it go.
    clamp(name, c) {
      const j = joints.get(name); if (!j) return null;
      j.clamp = c ? { limits: c.limits ? c.limits.map(r => rangeOf(r)) : null, stretch: c.stretch ? rangeOf(c.stretch) : null, speed: c.speed !== undefined ? speedOf(c.speed) : undefined } : null;
      return { limits: limitsNow(j).map(r => r.slice()), speed: speedNow(j) ? speedNow(j).slice() : null };
    },
    limitsOf(name) { const j = joints.get(name); return j ? limitsNow(j).map(r => r.slice()) : null; },
    speedOf(name) { const j = joints.get(name); const s = j && speedNow(j); return s ? s.slice() : null; },
    // The bone's length, from the pivot to the next joint or its tip, for speeds in blocks a second.
    boneLength(name) { const j = joints.get(name); return j ? Math.max(0.05, j.bone.length()) : null; },
    pose(set) { for (const name of joints.keys()) { const v = set[name] || [0, 0, 0]; this.turn(name, v[0], v[1], v[2]); } },
    // The skeleton drawn over the blocks, or the blocks without it.
    wire(on) { for (const w of wires) w.visible = !!on; return !!on; },
    wireShown() { return wires.length > 0 && wires[0].visible; },
    // The blocks shown or hidden, the wire left as it is.
    solid(on) { for (const m of solids) m.visible = !!on && !m.userData.replaced; return !!on; },
    // Visible body regions replaced by equipped geometry. Bones and attachment points remain, so animation and saves
    // are unchanged while armour can substitute the stock torso, hands, trousers or feet instead of clipping through.
    replace(zones) {
      const hidden = new Set(zones || []);
      for (const m of solids) if (m.userData.zone) { m.userData.replaced = hidden.has(m.userData.zone); m.visible = !m.userData.replaced; }
      return [...hidden];
    },
    // Attachment points: set (made or moved onto a bone, place and turn), dropped with what is worn on them, listed.
    setPoint, points() { return [...points].map(([n, p]) => pointRec(n, p)); },
    dropPoint(name) {
      const pt = points.get(name); if (!pt) return false;
      for (const [key, w] of [...worn]) if (w.point === name) unwear(key);
      pt.g.parent.remove(pt.g); wires.splice(wires.indexOf(pt.mark), 1); points.delete(name); return true;
    },
    pointMarks() { return [...points.values()].map(p => p.mark); },
    pointWorld(name) { const p = points.get(name); if (!p) return null; root.updateMatrixWorld(true); return p.g.getWorldPosition(new THREE.Vector3()); },
    // A thing worn on a point by its key: held at its fit (the maker's), the wearer's own offset over it.
    wear(key, point, obj, fit) {
      const pt = points.get(point); if (!pt || !obj) return false;
      unwear(key);
      const w = { point, obj, fit: { at: three(fit && fit.at), turn: three(fit && fit.turn) }, own: { at: [0, 0, 0], turn: [0, 0, 0], scale: [1, 1, 1] }, holder: new THREE.Group(), off: new THREE.Group() };
      placed(w.holder, w.fit.at, w.fit.turn).add(w.off); w.off.add(obj); pt.g.add(w.holder); worn.set(key, w);
      return true;
    },
    unwear,
    // A worn blueprint registers every separately selectable detail on its mesh with userData.wearPart. The object
    // hierarchy is the parts tree: moving a parent carries its branch, while a child's local transform remains its own.
    wearParts(key) {
      const w = worn.get(key); if (!w) return [];
      const modelOf = object => object && object.userData && object.userData.modelComponent || {};
      const rootModel = modelOf(w.obj);
      const out = [{ id: 'root', name: w.obj.userData.wearName || key, parent: null, object: w.obj, root: true,
        resolution: rootModel.resolution || 16, shape: rootModel.shape || 'bits' }], byObject = new Map([[w.obj, 'root']]), ids = new Set(['root']);
      w.obj.traverse(o => {
        if (o === w.obj || !o.userData.wearPart) return;
        const meta = typeof o.userData.wearPart === 'string' ? { id: o.userData.wearPart } : o.userData.wearPart;
        if (!o.userData.wearHome) o.userData.wearHome = { at: o.position.toArray(), turn: [o.rotation.x / R, o.rotation.y / R, o.rotation.z / R], scale: o.scale.toArray() };
        let id = String(meta.id || o.name || 'detail').replace(/[^A-Za-z0-9 _-]/g, '').trim() || 'detail', baseId = id, n = 2;
        while (ids.has(id)) id = baseId + ' ' + n++;
        let p = o.parent; while (p && !byObject.has(p)) p = p.parent;
        const parent = byObject.get(p) || 'root'; ids.add(id); byObject.set(o, id);
        const model = modelOf(o);
        out.push({ id, name: String(meta.name || o.name || id), parent, object: o, root: false, home: o.userData.wearHome,
          resolution: model.resolution || 16, shape: model.shape || 'box' });
      });
      return out;
    },
    wearPart(key, id, o) {
      const list = this.wearParts(key), part = list.find(p => p.id === id && !p.root); if (!part) return null;
      if (o !== undefined) {
        const use = o === null ? part.home : o;
        placed(part.object, three(use && use.at), three(use && use.turn)); part.object.scale.set(...sized(use && use.scale));
      }
      return { at: part.object.position.toArray(), turn: [part.object.rotation.x / R, part.object.rotation.y / R, part.object.rotation.z / R], scale: part.object.scale.toArray() };
    },
    // The wearer's offset on a worn thing (null back to the fit alone); what it is now comes back.
    wearOffset(key, o) {
      const w = worn.get(key); if (!w) return null;
      if (o !== undefined) {
        w.own = { at: three(o && o.at), turn: three(o && o.turn), scale: sized(o && o.scale) };
        placed(w.off, w.own.at, w.own.turn); w.off.scale.set(...w.own.scale);
        for (const one of Array.isArray(o && o.parts) ? o.parts : []) if (Array.isArray(one) && typeof one[0] === 'string') this.wearPart(key, one[0], one[1]);
      }
      return { at: w.own.at.slice(), turn: w.own.turn.slice(), scale: w.own.scale.slice(), parts: this.wearParts(key).filter(p => !p.root).map(p => [p.id, this.wearPart(key, p.id)]) };
    },
    wornList() { return [...worn].map(([key, w]) => ({ key, point: w.point, fit: { at: w.fit.at.slice(), turn: w.fit.turn.slice() }, own: this.wearOffset(key) })); },
    wornObject(key) { const w = worn.get(key); return w ? w.obj : null; },
    // A key's new colour; a grown part's bits still in its old colour take the new one.
    tint(colours) {
      for (const [key, m] of mats) {
        if (!colours || !colours[key]) continue;
        const was = m.color.getHex(); m.color.set(colours[key]);
        if (was !== m.color.getHex()) for (const g of grown.values()) g.recolour(was, m.color.getHex());
      }
      for (const g of grown.values()) g.remesh();
    },
    // A part grown in bits (true), made from its boxes the first time; back to its boxes (false). The part's bits come back.
    grow(name, on) {
      const pivot = parts.get(name); if (!pivot) return null;
      let g = grown.get(name);
      if (on && !g) {
        const boxes = ownBoxes(pivot);
        g = Grown.fromBoxes(boxes.map(m => ({ size: [m.geometry.parameters.width, m.geometry.parameters.height, m.geometry.parameters.depth], at: m.position, turn: m.quaternion, colour: m.material.color.getHex() })), growLimits, spec.growRes || 16);
        for (const m of boxes) { pivot.remove(m); solids.splice(solids.indexOf(m), 1); }
        boxesOf.set(name, boxes); grown.set(name, g); g.attach(pivot, solids);
      } else if (!on && g) {
        g.dispose(); grown.delete(name);
        for (const m of boxesOf.get(name) || []) { pivot.add(m); solids.push(m); m.visible = !m.userData.replaced; }
        boxesOf.delete(name); g = null;
      }
      return g || null;
    },
    grown(name) { return name == null ? [...grown.keys()] : grown.get(name) || null; },
    growLimits,
    colour(key) { const m = mats.get(key); return m ? '#' + m.color.getHexString() : null; },
  };
}

// Her pose for a moment: a walk cycle by phase and how fast (0 to 1), crouched, or in the air; the head follows her look.
export function bodyPose(phase, amount, crouch, air, look) {
  const s = Math.sin(phase), up = v => Math.max(0, v);
  const p = {
    spine: [crouch ? 22 : 3 * amount, 7 * amount * s, 0], neck: [-look - (crouch ? 15 : 0), 0, 0],
    leftHip: [-34 * amount * s, 0, 2], rightHip: [34 * amount * s, 0, -2],
    // A knee bends as its leg leaves the ground behind and swings through, and is straight as it lands in front.
    leftKnee: [8 * amount + 55 * amount * up(-Math.sin(phase - Math.PI / 4)), 0, 0], rightKnee: [8 * amount + 55 * amount * up(Math.sin(phase - Math.PI / 4)), 0, 0],
    leftShoulder: [30 * amount * s, 0, 6], rightShoulder: [-30 * amount * s, 0, -6],
    leftElbow: [-12 - 22 * amount * up(s), 0, 0], rightElbow: [-12 - 22 * amount * up(-s), 0, 0],
  };
  if (crouch) for (const side of ['left', 'right']) {
    p[side + 'Hip'][0] += -55; p[side + 'Knee'][0] += 85; p[side + 'Shoulder'][0] += -25; p[side + 'Elbow'][0] += -30;
  }
  if (air) for (const side of ['left', 'right']) {
    p[side + 'Hip'][0] = -25; p[side + 'Knee'][0] = 45; p[side + 'Shoulder'] = [-35, 0, side === 'left' ? 25 : -25];
  }
  return p;
}

// How far the hips come down so the feet stay on the ground with the legs bent: thigh, shin and foot heights.
export function legDrop(body) {
  let most = 0;
  for (const side of ['left', 'right']) {
    const h = body.angle(side + 'Hip')[0] * Math.PI / 180, k = body.angle(side + 'Knee')[0] * Math.PI / 180;
    most = Math.max(most, 0.81 - (0.4 * Math.cos(h) + 0.33 * Math.cos(h + k) + 0.08));
  }
  return most;
}

// ---- Creatures: any body list walked from its line skeleton ----

// The spider of 1813: 8 legs, 8 hips and 8 knees, its legs in two groups half a loop apart, knees bent up.
function spider() {
  const L1 = 1.55, L2 = 1.75, TH = [62, 26, -12, -48], cream = hex(236, 230, 216), dark = hex(70, 44, 56), eye = hex(20, 20, 24);
  const boxes = [bx([1.7, 1.15, 1.45], [-1.25, 0.3, 0], cream), bx([1.2, 0.12, 0.9], [-1.25, 0.9, 0], hex(214, 205, 190)),
    bx([1.1, 0.75, 1.05], [0.1, 0.05, 0], cream), bx([0.55, 0.6, 0.75], [0.85, 0, 0], cream)];
  for (const ez of [-0.2, 0.2]) boxes.push(bx([0.06, 0.16, 0.14], [1.14, 0.12, ez], eye));
  for (const ez of [-0.12, 0.12]) boxes.push(bx([0.06, 0.1, 0.1], [1.14, -0.18, ez], eye));
  const joints = [], legs = [];
  for (let i = 0; i < 8; i++) {
    const side = i < 4 ? 1 : -1, k = i % 4, th = TH[k] * Math.PI / 180, name = 'leg' + (i + 1);
    const hf = 0.55 * Math.sin(th) + 0.25, hs = 0.42 * Math.cos(th) * side;
    joints.push(...leg(name, 'body', at3(hf, 0, hs), L1, L2, [seg(L1, 0.34, 0.2, cream)],
      [seg(L2 * 0.72, 0.28, 0.17, cream), seg(L2 * 0.28, 0.2, 0.1, dark, L2 * 0.72), { size: [0.2, 0.2, 0.2], at: [0, 0, 0], colour: LEGCOL[i] }], LEGCOL[i]));
    legs.push(legGait(name, at3(hf + 2.15 * Math.sin(th), 0, hs + 2.15 * Math.cos(th) * side), [0, 1, 0], 0.5 * ((k + (side === 1 ? 0 : 1)) % 2)));
  }
  return { scale: 0.3, body: { root: { name: 'body', at: [0, 1.05, 0], anchor: at3(-0.55, 0.2, 0), boxes }, joints, points: [pt('back_', 'anchor', at3(-1.25, 0.96, 0))], wireSize: 0.1 },
    gait: { period: 1, duty: 0.5, stride: 0.9, lift: 0.55, bob: { amp: 0.06, cycles: 2 }, legs, moves: [], climb: true, resist: 0.5 } };
}

// Four legs (the fox and the ferret of 1825): feet LH 0, LF .25, RH .5, RF .75, front knees forward, hind back.
const FOX = { kind: 'fox', bodyY: 0.62, spine: [0.32, -0.32], stride: 0.42, duty: 0.62, lift: 0.16, legZ: 0.22, l1: 0.24, l2: 0.24, period: 0.7, scale: 0.6,
  body: hex(232, 120, 44), cream: hex(250, 244, 234), sock: hex(48, 36, 40), headS: 0.66, bodyH: 0.6, bodyW: 0.64, tail: [[-0.3, 0.12], [-0.3, 0.2], [-0.18, 0.26]], tailW: [0.26, 0.34, 0.3] };
const FERRET = { kind: 'ferret', bodyY: 0.45, spine: [0.5, 0, -0.5], stride: 0.32, duty: 0.6, lift: 0.12, legZ: 0.18, l1: 0.18, l2: 0.18, period: 0.6, scale: 0.5,
  body: hex(150, 112, 80), cream: hex(244, 232, 206), sock: hex(70, 50, 38), headS: 0.5, bodyH: 0.46, bodyW: 0.5, tail: [[-0.3, 0], [-0.28, 0.04], [-0.22, 0.08]], tailW: [0.2, 0.22, 0.18] };
// The Cerbear, a feral bear: about two blocks tall on all fours, dark fur, horns and lit eyes; it rears up on its hind legs from a
// pivot at its hips.
const CERBEAR = { kind: 'cerbear', bodyY: 1.16, spine: [0.55, -0.55], stride: 0.75, duty: 0.62, lift: 0.22, legZ: 0.34, l1: 0.5, l2: 0.46, period: 1.0, scale: 1.0, legT: 0.34, pawS: 1.9,
  body: hex(58, 44, 54), cream: hex(92, 70, 78), dark: hex(36, 28, 36), sock: hex(28, 22, 28), legLow: hex(46, 36, 44), horn: hex(214, 200, 172), hornTip: hex(120, 104, 92),
  eye: hex(255, 128, 32), eyeCore: hex(255, 232, 120), headS: 0.72, bodyH: 0.95, bodyW: 0.95, anchor: [-0.45, -0.3, 0], tail: [[-0.16, 0.06], [-0.12, 0.02]], tailW: [0.24, 0.2] };
function fourLegs(A) {
  const bw = A.bodyW, bh = A.bodyH, hs = A.headS, sp = A.spine, wire = '#f0f0f0';
  const trunk = (from, to, list) => {
    const mid = (from + to) / 2, len = Math.abs(from - to) + bw * (sp.length > 2 ? 0.45 : 0.9);
    list.push(bx([len, bh, bw], [mid, 0, 0], A.body), bx([len * 0.9, bh * 0.3, bw * 0.86], [mid, -bh * 0.36, 0], A.cream));
    return list;
  };
  // A kind that shapes its own body (the long neck's sloping back) leaves the plain trunk out.
  const front = A.ownTrunk ? [] : trunk(sp[0], sp[1], [bx([bw * 0.5, bh * 0.85, bw * 0.9], [sp[0] + 0.14, 0.02, 0], A.cream)]);
  const joints = [], legs = [], moves = [];
  let hind = 'body', hindAt = 0;
  if (sp.length > 2) {
    hind = 'hind'; hindAt = sp[1];
    joints.push({ name: 'waist', from: 'body', at: at3(sp[1], 0, 0), limits: [[-20, 20], [-25, 25], [-10, 10]], limb: wire, part: { name: 'hind', boxes: trunk(0, sp[2] - sp[1], []) } });
    moves.push({ joint: 'waist', axis: 1, amp: 6, cycles: 1, phase: 0 });
  }
  // The head: its boxes placed from the neck.
  const head = [], H = [hs * 0.42, hs * 0.32, 0];
  const b = (size, off, colour) => head.push(bx(size, [H[0] + off[0], H[1] + off[1], H[2] + off[2]], colour));
  b([hs * 0.9, hs * 0.85, hs], [0, 0, 0], A.body);
  if (A.head) A.head(b, head, H);
  else if (A.kind === 'fox') {
    b([hs * 0.3, hs * 0.3, hs * 0.42], [hs * 0.52, -hs * 0.16, 0], A.cream);
    for (const s of [-1, 1]) {
      b([hs * 0.5, hs * 0.36, hs * 0.14], [0, -hs * 0.22, s * hs * 0.52], A.cream);
      b([hs * 0.14, hs * 0.34, hs * 0.26], [0, hs * 0.55, s * hs * 0.3], A.body);
      b([hs * 0.15, hs * 0.1, hs * 0.2], [0, hs * 0.75, s * hs * 0.3], A.sock);
      b([hs * 0.04, hs * 0.22, hs * 0.14], [hs * 0.06, hs * 0.55, s * hs * 0.3], A.cream);
    }
    b([hs * 0.06, hs * 0.1, hs * 0.12], [hs * 0.68, -hs * 0.08, 0], hex(30, 24, 26));
  } else if (A.kind === 'cerbear') {
    // A muzzle with a dark nose and small fangs, short ears, two horns curling back, eyes lit orange.
    b([hs * 0.42, hs * 0.4, hs * 0.62], [hs * 0.56, -hs * 0.16, 0], A.cream); b([hs * 0.14, hs * 0.14, hs * 0.26], [hs * 0.8, -hs * 0.02, 0], hex(20, 16, 20));
    for (const s of [-1, 1]) {
      b([hs * 0.08, hs * 0.14, hs * 0.08], [hs * 0.68, -hs * 0.42, s * hs * 0.18], hex(236, 230, 214));
      b([hs * 0.2, hs * 0.2, hs * 0.16], [-hs * 0.12, hs * 0.5, s * hs * 0.34], A.body);
      b([hs * 0.16, hs * 0.34, hs * 0.16], [0, hs * 0.62, s * hs * 0.5], A.horn); b([hs * 0.34, hs * 0.14, hs * 0.14], [-hs * 0.2, hs * 0.82, s * hs * 0.56], A.horn);
      b([hs * 0.14, hs * 0.12, hs * 0.12], [-hs * 0.42, hs * 0.74, s * hs * 0.58], A.hornTip);
      head.push(Object.assign(bx([hs * 0.06, hs * 0.12, hs * 0.2], [H[0] + hs * 0.46, H[1] + hs * 0.14, s * hs * 0.28], A.eye), { glow: true }));
      head.push(Object.assign(bx([hs * 0.05, hs * 0.06, hs * 0.08], [H[0] + hs * 0.48, H[1] + hs * 0.14, s * hs * 0.28], A.eyeCore), { glow: true }));
    }
  } else {
    b([hs * 0.3, hs * 0.4, hs * 0.6], [hs * 0.4, -hs * 0.12, 0], A.cream);
    for (const s of [-1, 1]) {
      b([hs * 0.4, hs * 0.22, hs * 0.2], [hs * 0.12, hs * 0.06, s * hs * 0.42], A.sock);
      b([hs * 0.12, hs * 0.16, hs * 0.18], [0, hs * 0.46, s * hs * 0.34], A.cream);
    }
    b([hs * 0.06, hs * 0.1, hs * 0.12], [hs * 0.57, -hs * 0.06, 0], hex(210, 120, 130));
  }
  if (A.kind !== 'cerbear' && !A.head) eyes(b, hs * 0.3, hs * 0.08, hs * 0.5, hs * 0.26);
  // A long neck of its own (the long neck's), the head on its last piece.
  const nk = A.neck ? A.neck(joints, moves) : null;
  joints.push({ name: 'neck', from: nk ? nk.from : 'body', at: nk ? nk.at : A.neckAt ? at3(...A.neckAt, 0) : at3(sp[0] + 0.12, bh * 0.35, 0), limits: [[-30, 30], [-40, 40], [-20, 20]], limb: wire, part: { name: 'head', boxes: head } });
  // A jaw that opens (the cerbear's roar), and a hump of darker fur with a ridge of tufts down its back.
  if (A.kind === 'cerbear') {
    joints.push({ name: 'jaw', from: 'head', at: at3(H[0] + hs * 0.36, H[1] - hs * 0.34, 0), limits: [[0, 40], [0, 0], [0, 0]], limb: wire,
      part: { name: 'jawPiece', boxes: [bx([hs * 0.42, hs * 0.12, hs * 0.5], [hs * 0.22, -hs * 0.02, 0], A.cream), bx([hs * 0.08, hs * 0.1, hs * 0.08], [hs * 0.38, hs * 0.08, hs * 0.14], hex(236, 230, 214)),
        bx([hs * 0.08, hs * 0.1, hs * 0.08], [hs * 0.38, hs * 0.08, -hs * 0.14], hex(236, 230, 214))], tip: at3(hs * 0.44, 0, 0) } });
    front.push(bx([bw * 0.8, bh * 0.36, bw * 0.84], [sp[0] - 0.05, bh * 0.6, 0], A.dark));
    for (let i = 0; i < 5; i++) front.push(bx([0.16, 0.16 + (i % 2) * 0.06, 0.12], [sp[0] + 0.1 - i * 0.28, bh * 0.82 - i * 0.07, 0], A.dark));
    for (const s of [-1, 1]) front.push(bx([0.5, 0.5, 0.06], [sp[0] - 0.1, 0.05, s * bw * 0.5], A.dark), bx([0.4, 0.42, 0.06], [sp[1] + 0.2, 0, s * bw * 0.5], A.dark));
  }
  // A kind's own pieces added to the body, its joints and moves (the hellhound's jaw and ember mane).
  if (A.dress) A.dress(front, joints, moves, H);
  moves.push({ joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  // The tail: a chain along each step, each piece turned from the last by its rest turn and wagging a little later.
  let from = hind, at = at3(sp[sp.length - 1] - hindAt, 0, 0), was = 0;
  A.tail.forEach(([sx, sy], i) => {
    const len = Math.hypot(sx, sy), tilt = Math.atan2(sy, -sx) * 180 / Math.PI, w = A.tailW[i], name = 'tail' + (i + 1);
    const last = i === A.tail.length - 1, colour = !last ? A.body : A.tailTip || (A.kind === 'fox' ? A.cream : A.sock);
    joints.push({ name, from, at, base: [tilt - was, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: wire,
      part: { name: name + 'Piece', boxes: [{ size: [w, w, len + w * 0.6], at: [0, 0, -len / 2], colour, glow: last && !!A.tailTip },
        ...(last && A.tailEnd ? A.tailEnd(len, w) : [])], tip: [0, 0, -len] } });
    moves.push({ joint: name, axis: 1, amp: 12, cycles: 1, phase: -i * 0.9 });
    from = name + 'Piece'; at = [0, 0, -len]; was = tilt;
  });
  const PH = { LH: 0, LF: 0.25, RH: 0.5, RF: 0.75 };
  Object.keys(PH).forEach((k, i) => {
    const isFront = k[1] === 'F', side = k[0] === 'L' ? 1 : -1, x = (isFront ? sp[0] : sp[sp.length - 1]) * 0.8;
    const t = A.legT || 0.17, p = A.pawS || 1;
    // Front legs set lower and shorter by frontDrop (the plated back's short arms), reaching the same ground.
    const drop = isFront ? A.frontDrop || 0 : 0, hipY = A.bodyY - bh * 0.3, r = drop ? (hipY - drop - 0.05) / (hipY - 0.05) : 1;
    let l1 = A.l1 * r, l2 = A.l2 * r;
    // Pillar legs (the long neck's): just long enough to reach the ground at each end of a stride, so they stay near straight.
    if (A.pillar) { const L = Math.hypot(hipY - drop + 0.03 - (0.01 + 0.04 * p), A.stride / 2) + 0.045; l1 = L * A.pillar; l2 = L - l1; }
    joints.push(...leg(k, isFront ? 'body' : hind, at3(x - (isFront ? 0 : hindAt), -bh * 0.3 - drop, A.legZ * side), l1, l2,
      [seg(l1, t, 0.08, A.body)], [seg(l2, t * 0.88, 0.06, A.legLow || A.sock)], LEGCOL[i], isFront && A.frontPaw ? A.frontPaw(p) : [bx([0.2 * p, 0.08 * p, 0.17 * p], [0.03 * p, -0.01, 0], A.sock)]));
    legs.push(legGait(k, at3(x, 0.05, A.legZ * side), at3(isFront ? 1 : -1, 0.1, 0), PH[k], true));
  });
  // Points: the middle of its back, the top of its head, along its tail's first piece (none with no tail).
  const points = [pt('back_', 'anchor', at3((sp[0] + sp[1]) / 2, bh / 2, 0)), pt('head_', 'neck', at3(H[0], H[1] + hs * 0.425, 0)),
    ...(A.tail.length ? [pt('tail_', 'tail1', [0, 0, -Math.hypot(...A.tail[0]) / 2])] : [])];
  return { scale: A.scale, body: { root: { name: 'body', at: [0, A.bodyY, 0], anchor: A.anchor ? at3(...A.anchor) : at3(sp.length > 2 ? 0.25 : 0, 0, 0), boxes: front }, joints, points, wireSize: 0.03 / A.scale },
    gait: { period: A.period, duty: A.duty, stride: A.stride, lift: A.lift, bob: { amp: 0.025, cycles: 2 }, legs, moves } };
}

// The giant crab: a wide shell on 8 legs, 4 at each end, so it walks along its sides; its face, eye stalks and 2 big
// claws on its +x side, each claw a shoulder, a wrist and a jaw that snaps.
function crab() {
  const shell = hex(196, 70, 42), dark = hex(146, 46, 32), under = hex(236, 212, 168), tip = hex(46, 32, 36), spike = hex(120, 34, 28), wire = '#f0f0f0';
  const boxes = [bx([2.4, 0.8, 1.9], [0, 0, 0], shell), bx([1.9, 0.3, 1.5], [0, 0.5, 0], shell), bx([1.2, 0.18, 1.0], [0, 0.72, -0.05], dark), bx([2.2, 0.25, 1.7], [0, -0.48, 0], under),
    bx([2.0, 0.35, 0.2], [0, 0.05, 0.98], dark), bx([0.6, 0.25, 0.12], [0, -0.16, 1.02], under)];
  for (const f of [-0.9, -0.3, 0.3, 0.9]) boxes.push(bx([0.18, 0.3, 0.18], [f, 0.66, -0.5], spike));
  for (const f of [-1.25, 1.25]) boxes.push(bx([0.25, 0.22, 0.25], [f, 0.32, 0.4], spike), bx([0.25, 0.22, 0.25], [f, 0.32, -0.4], spike));
  for (const f of [-0.35, 0.35]) boxes.push(bx([0.14, 0.45, 0.14], [f, 0.72, 0.75], dark), bx([0.26, 0.26, 0.26], [f, 1.02, 0.78], hex(22, 18, 24)), bx([0.08, 0.08, 0.06], [f + 0.05, 1.09, 0.92], '#ffffff'));
  const joints = [], legs = [], L1 = 1.1, L2 = 1.3;
  for (let i = 0; i < 8; i++) {
    const end = i < 4 ? 1 : -1, k = i % 4, s = [0.6, 0.2, -0.2, -0.6][k], name = 'leg' + (i + 1);
    joints.push(...leg(name, 'body', at3(1.1 * end, -0.1, s), L1, L2, [seg(L1, 0.28, 0.16, shell)],
      [seg(L2 * 0.75, 0.22, 0.12, shell), seg(L2 * 0.25, 0.16, 0.08, tip, L2 * 0.75)], LEGCOL[i]));
    legs.push(legGait(name, at3(2.6 * end, 0, s * 1.4), [0, 1, 0], 0.5 * ((k + (end === 1 ? 0 : 1)) % 2)));
  }
  for (const [side, f] of [['left', -0.75], ['right', 0.75]]) {
    joints.push({ name: side + 'Shoulder', from: 'body', at: at3(f, 0, 0.95), limits: FREE, limb: wire, part: { name: side + 'Arm', boxes: [bx([0.36, 0.36, 0.8], [0, 0, 0.4], shell)], tip: at3(0, 0, 0.8) } });
    joints.push({ name: side + 'Wrist', from: side + 'Arm', at: at3(0, 0, 0.8), limits: FREE, limb: wire, part: { name: side + 'Claw', tip: at3(0, 0.15, 1.5),
      boxes: [bx([0.75, 0.62, 0.95], [0, 0, 0.45], shell), bx([0.6, 0.2, 0.7], [0, 0.18, 1.25], dark), bx([0.5, 0.1, 0.5], [0, 0.04, 1.2], under), bx([0.4, 0.16, 0.16], [0, 0.18, 1.66], tip)] } });
    joints.push({ name: side + 'Jaw', from: side + 'Claw', at: at3(0, -0.16, 0.85), limits: [[0, 0], [0, 0], [-45, 0]], limb: wire, part: { name: side + 'JawPiece', tip: at3(0, -0.05, 0.75),
      boxes: [bx([0.5, 0.2, 0.7], [0, -0.06, 0.35], shell), bx([0.4, 0.08, 0.5], [0, 0.05, 0.32], under), bx([0.3, 0.14, 0.14], [0, -0.06, 0.76], tip)] } });
  }
  return { scale: 0.55, body: { root: { name: 'body', at: [0, 1.1, 0], anchor: at3(0, -0.3, 0), boxes }, joints, wireSize: 0.08 },
    gait: { period: 0.9, duty: 0.6, stride: 0.8, lift: 0.4, bob: { amp: 0.05, cycles: 2 }, legs, moves: [] } };
}

// The crystal rex: four blocks to the hip, fourteen long, lower than the tyrannosaur; folded clawed arms, heavy hind
// legs, sickle claws, a level tail, a dark back fading to a pale belly. Cyan crystal clusters run along it; each
// tallest has a core that slides out as it roars.
const REX_CRESTS = [];
function crystalRex() {
  const back = hex(72, 96, 80), upper = hex(96, 120, 98), hide = hex(124, 148, 118), lower = hex(160, 172, 136), belly = hex(208, 206, 168);
  const plate = hex(76, 90, 100), plateTop = hex(98, 116, 126), claw = hex(40, 36, 40), tooth = hex(238, 232, 214), mouth = hex(96, 50, 58);
  const shine = [hex(96, 212, 250), hex(130, 230, 255)], tipc = hex(206, 248, 255), core = hex(244, 255, 255), eye = hex(255, 186, 60), wire = '#f0f0f0';
  const lit = b => Object.assign(b, { glow: true });
  const R = Math.PI / 180, turned = (b, turn) => Object.assign(b, { turn: [turn[0], 0, turn[2]] });
  // A body mass of length len, height h and width w at (f, u): hide in the middle, the back darkest over its top, an
  // upper and a lower band down its sides, a pale belly under it; dark stripes down from the back where it says.
  const mass = (list, f, u, len, h, w, stripes = [], under = true) => {
    list.push(bx([len, h, w], [f, u, 0], hide), bx([len * 0.98, h * 0.26, w + 0.08], [f, u + h * 0.37 + 0.02, 0], back),
      bx([len * 0.97, h * 0.2, w + 0.05], [f, u + h * 0.15, 0], upper), bx([len * 0.96, h * 0.18, w + 0.05], [f, u - h * 0.29, 0], lower));
    if (under) list.push(bx([len * 0.88, 0.3, w * 0.86], [f, u - h * 0.5 - 0.06, 0], belly));
    for (const [sf, sh] of stripes) list.push(bx([0.28, h * sh, w + 0.12], [f + sf, u + h * 0.5 - h * sh / 2, 0], back));
  };
  // A cluster of crystals on a rock plate at (f, u, sd): each [height, width, lean forward, lean to the side, df, dsd],
  // the first the tallest; a shaft, a narrower tip and a point, all turned along its lean. The first's core sits hidden
  // in it on a slide joint along the same lean.
  const crests = [];
  const cluster = (list, from, f, u, sd, crystals, plateLen = 1.1) => {
    list.push(bx([plateLen * 1.15, 0.4, 1.2], [f, u, sd], plate), bx([plateLen * 0.72, 0.24, 0.8], [f, u + 0.26, sd], plateTop));
    crystals.forEach(([h0, w0, p, r, df = 0, dsd = 0], n) => {
      const h = h0 * 1.3, w = w0 * 1.35;
      const d = [Math.cos(r * R) * Math.sin(p * R), Math.cos(r * R) * Math.cos(p * R), -Math.sin(r * R)], o = [f + df, u + 0.1, sd + dsd];
      const along = k => [o[0] + d[0] * k, o[1] + d[1] * k, o[2] + d[2] * k], c = shine[n % 2];
      list.push(lit(turned(bx([w, h * 0.78, w], along(h * 0.39), c), [p, 0, r])), lit(turned(bx([w * 0.62, h * 0.3, w * 0.62], along(h * 0.84), c), [p, 0, r])),
        lit(turned(bx([w * 0.3, h * 0.14, w * 0.3], along(h * 1.0), tipc), [p, 0, r])));
      if (n === 0) {
        const name = 'crest' + (crests.length + 1);
        crests.push({ name, from, at: at3(...o), base: [p, 0, r], kind: 'slide', axis: 1, stretch: [0, h * 0.6], limits: [[0, 0], [0, 0], [0, 0]], limb: c,
          part: { name: name + 'Core', boxes: [lit({ size: [w * 0.5, h * 0.7, w * 0.5], at: [0, h * 0.35, 0], colour: core })], tip: [0, h * 0.7, 0] } });
        REX_CRESTS.push([name, h * 0.55]);
      }
    });
  };
  REX_CRESTS.length = 0;
  // The body: rump, hips, waist, a deep chest and the shoulders, overlapping; each hip a drum the thigh turns inside.
  const boxes = [];
  mass(boxes, -2.0, 0.3, 1.2, 1.6, 1.4);
  mass(boxes, -0.5, 0.2, 2.6, 2.0, 1.75, [[-0.6, 0.6], [0.5, 0.5]]);
  mass(boxes, 1.3, 0.15, 2.0, 2.0, 1.7, [[-0.4, 0.55], [0.5, 0.45]]);
  mass(boxes, 2.9, 0.05, 2.0, 2.3, 1.85, [[-0.3, 0.5], [0.6, 0.4]]);
  mass(boxes, 3.9, 0.35, 1.2, 2.0, 1.6, [], false);
  for (const s of [-1, 1]) {
    boxes.push(bx([2.1, 1.8, 1.0], [-0.3, -0.35, 0.98 * s], hide), bx([2.0, 0.5, 1.06], [-0.3, 0.4, 0.98 * s], back), bx([2.0, 0.4, 1.06], [-0.3, -1.05, 0.98 * s], lower));
    // Raised plates on the flanks, so the long sides are not one flat colour.
    boxes.push(bx([0.8, 0.45, 0.06], [1.0, 0.45, 0.94 * s], upper), bx([0.55, 0.36, 0.06], [1.7, -0.15, 0.94 * s], upper),
      bx([0.7, 0.45, 0.06], [2.7, 0.35, 1.02 * s], upper), bx([0.5, 0.36, 0.06], [3.3, -0.45, 1.02 * s], upper));
  }
  cluster(boxes, 'body', 3.7, 1.4, 0, [[1.5, 0.5, 8, 0], [1.0, 0.4, 0, 26, 0.1, 0.3], [0.8, 0.36, -10, -30, -0.15, -0.3]]);
  cluster(boxes, 'body', 2.5, 1.25, 0, [[1.9, 0.56, -4, 0], [1.25, 0.44, 0, -22, 0.2, -0.32], [0.95, 0.4, 24, 14, 0.35, 0.26], [0.6, 0.34, -20, 34, -0.3, 0.38]], 1.3);
  cluster(boxes, 'body', 1.1, 1.2, 0, [[1.55, 0.5, -12, 0], [1.0, 0.4, -4, 28, 0, 0.3], [0.7, 0.36, 14, -20, 0.3, -0.3]]);
  cluster(boxes, 'body', -0.4, 1.25, 0, [[1.25, 0.46, -18, 0], [0.8, 0.38, -8, -26, 0.1, -0.28]]);
  const joints = [], legs = [], moves = [];
  // The neck in two pieces, the head on the second: the skull, the snout in two steps, a heavy brow over the eyes, two
  // small crystals behind it, teeth along the top jaw.
  const neck1 = [], neck2 = [];
  mass(neck1, 0.5, 0.3, 1.8, 1.7, 1.4, [[0.2, 0.5]]);
  cluster(neck1, 'neckPiece', 0.4, 1.2, 0, [[1.1, 0.42, -20, 0], [0.7, 0.34, -6, 26, 0.15, 0.26]], 0.9);
  mass(neck2, 0.45, 0.2, 1.5, 1.5, 1.25, [[0.1, 0.5]]);
  cluster(neck2, 'neck2Piece', 0.3, 1.0, 0, [[0.8, 0.36, -26, 0], [0.5, 0.3, -10, -26, 0.1, -0.22]], 0.8);
  joints.push({ name: 'neck', from: 'body', at: at3(3.9, 0.8, 0), base: [-24, 0, 0], limits: [[-40, 30], [-35, 35], [-15, 15]], limb: wire, part: { name: 'neckPiece', boxes: neck1 } });
  joints.push({ name: 'neck2', from: 'neckPiece', at: at3(1.25, 0.6, 0), base: [10, 0, 0], limits: [[-30, 25], [-30, 30], [-15, 15]], limb: wire, part: { name: 'neck2Piece', boxes: neck2 } });
  const head = [bx([1.5, 1.5, 1.5], [0.5, 0.25, 0], hide), bx([1.4, 0.3, 1.45], [0.5, 0.98, 0], back), bx([1.0, 1.05, 1.18], [1.55, 0.05, 0], hide),
    bx([0.95, 0.26, 1.12], [1.55, 0.5, 0], upper), bx([0.65, 0.8, 0.88], [2.3, -0.05, 0], hide), bx([0.6, 0.22, 0.84], [2.3, 0.3, 0], upper),
    bx([0.75, 0.32, 1.7], [1.1, 0.92, 0], back), bx([1.9, 0.06, 1.0], [1.4, -0.47, 0], mouth)];
  for (const s of [-1, 1]) {
    head.push(bx([1.0, 0.85, 0.16], [0.45, -0.1, 0.8 * s], upper), bx([0.12, 0.12, 0.12], [2.63, 0.18, 0.24 * s], claw));
    head.push(lit(bx([0.24, 0.2, 0.06], [1.05, 0.62, 0.77 * s], eye)), bx([0.08, 0.18, 0.04], [1.1, 0.62, 0.81 * s], claw));
    head.push(lit(turned(bx([0.22, 0.55, 0.22], [0.05, 1.2, 0.42 * s], shine[1]), [-30, 0, -24 * s])));
    for (const f of [0.95, 1.2, 1.45, 1.7, 1.95, 2.2]) head.push(bx([0.11, 0.22, 0.08], [f, -0.58, (f < 1.9 ? 0.48 : 0.36) * s], tooth));
    head.push(bx([0.11, 0.22, 0.08], [2.48, -0.56, 0.18 * s], tooth));
  }
  joints.push({ name: 'head', from: 'neck2Piece', at: at3(1.15, 0.35, 0), base: [16, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: wire, part: { name: 'headPiece', boxes: head } });
  // The lower jaw: a deep piece with a stepped chin, narrower than the top so the top teeth close outside it.
  const jaw = [bx([1.9, 0.6, 0.98], [0.95, -0.3, 0], hide), bx([0.55, 0.5, 0.78], [2.05, -0.25, 0], hide), bx([1.8, 0.22, 0.9], [0.95, -0.62, 0], belly),
    bx([2.1, 0.06, 0.76], [1.2, 0.0, 0], mouth)];
  for (const s of [-1, 1]) {
    jaw.push(bx([1.4, 0.2, 0.06], [0.8, -0.2, 0.5 * s], upper));
    for (const f of [0.75, 1.0, 1.25, 1.5, 1.75]) jaw.push(bx([0.1, 0.2, 0.08], [f, 0.1, 0.36 * s], tooth));
    jaw.push(bx([0.1, 0.2, 0.08], [2.1, 0.1, 0.16 * s], tooth));
  }
  joints.push({ name: 'jaw', from: 'headPiece', at: at3(0.35, -0.45, 0), limits: [[0, 50], [0, 0], [-5, 5]], limb: wire, part: { name: 'jawPiece', boxes: jaw, tip: at3(2.3, 0, 0) } });
  // Long arms held folded along its sides like wings: the upper arm back, the forearm folded forward along it, the
  // hand folded back along that; three long fingers, each with a curved claw. Opened out they reach past its jaw.
  const ivory = hex(226, 218, 196);
  for (const [side, s] of [['left', 1], ['right', -1]]) {
    const limb = s > 0 ? LEGCOL[0] : LEGCOL[1];
    joints.push({ name: side + 'Shoulder', from: 'body', at: at3(3.4, -0.1, 1.02 * s), base: [72, 0, 0], limits: [[-160, 40], [-30, 30], [-40, 40]], limb,
      part: { name: side + 'UpperArm', boxes: [{ size: [0.56, 0.7, 0.75], at: [0, -0.1, 0], colour: upper }, seg(2.0, 0.5, 0.15, hide), { size: [0.06, 1.2, 0.4], at: [0.27 * s, -1.0, 0], colour: upper }] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -2.0, 0], base: [-150, 0, 0], limits: [[-20, 150], [0, 0], [0, 0]], limb,
      part: { name: side + 'Forearm', boxes: [seg(1.9, 0.42, 0.12, hide), { size: [0.44, 0.5, 0.3], at: [0, -1.0, -0.2], colour: upper }] } });
    joints.push({ name: side + 'Wrist', from: side + 'Forearm', at: [0, -1.9, 0], base: [135, 0, 0], limits: [[-150, 30], [-20, 20], [-20, 20]], limb,
      part: { name: side + 'Hand', tip: [0, -1.45, 0], boxes: [{ size: [0.46, 0.5, 0.36], at: [0, -0.2, 0], colour: upper },
        ...[-0.15, 0, 0.15].flatMap((x, n) => [{ size: [0.13, 0.85 - Math.abs(n - 1) * 0.12, 0.15], at: [x, -0.82, 0], colour: hide },
          turned({ size: [0.11, 0.42, 0.13], at: [x, -1.36 + Math.abs(n - 1) * 0.1, 0.08], colour: ivory }, [28, 0, 0])])] } });
  }
  // Two legs: a thick thigh turning inside its hip drum, a shin, a raised long foot leaning forward down to three
  // clawed toes, the middle one longest, and a small claw at the heel; knees forward.
  const L1 = 2.7, L2 = 2.7;
  [['L', 1, 0], ['R', -1, 0.5]].forEach(([k, s, phase], i) => {
    const thigh = [{ size: [0.92, 2.4, 1.75], at: [0, -0.75, 0.1], colour: hide }, { size: [0.96, 0.66, 1.7], at: [0, 0.1, 0.1], colour: back },
      { size: [0.8, 1.3, 1.25], at: [0, -1.85, 0.05], colour: hide }, { size: [0.8, 0.8, 0.95], at: [0, -L1 + 0.2, 0.15], colour: upper },
      { size: [0.06, 1.4, 1.0], at: [0.48 * s, -0.9, -0.05], colour: upper }];
    const shin = [{ size: [0.92, 1.9, 1.02], at: [0, -0.9, 0], colour: hide }, { size: [0.74, 1.45, 0.8], at: [0, -2.2, -0.05], colour: upper }];
    const foot = [{ size: [0.82, 0.66, 0.86], at: [0, -0.05, 0], colour: upper }, turned({ size: [0.68, 1.45, 0.72], at: [0, -0.72, 0.18], colour: hide }, [-14, 0, 0]),
      { size: [0.8, 0.42, 0.86], at: [0, -1.3, 0.35], colour: upper }, { size: [0.36, 0.32, 1.4], at: [0, -1.38, 1.0], colour: hide },
      Object.assign({ size: [0.32, 0.3, 1.0], at: [0.34 * s, -1.39, 0.85], colour: hide }, { turn: [0, 14 * s, 0] }),
      { size: [0.2, 0.3, 0.32], at: [0, -1.42, 1.8], colour: claw }, { size: [0.2, 0.28, 0.3], at: [0.47 * s, -1.42, 1.4], colour: claw },
      // The inner toe held up, its sickle claw curling up and over, clear of the ground.
      turned({ size: [0.3, 0.3, 0.7], at: [-0.32 * s, -1.12, 0.62], colour: hide }, [-30, 0, 0]), turned({ size: [0.22, 0.5, 0.26], at: [-0.32 * s, -0.78, 0.92], colour: ivory }, [18, 0, 0]),
      turned({ size: [0.2, 0.42, 0.22], at: [-0.32 * s, -0.5, 1.18], colour: ivory }, [62, 0, 0]), turned({ size: [0.16, 0.36, 0.18], at: [-0.32 * s, -0.56, 1.5], colour: ivory }, [118, 0, 0]),
      { size: [0.18, 0.2, 0.34], at: [0, -0.95, -0.3], colour: claw }];
    joints.push(...leg(k, 'body', at3(-0.3, -0.4, 0.98 * s), L1, L2, thigh, shin, LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0.4, 1.5, 0.98 * s), at3(1, 0.1, 0), phase, true));
  });
  // The tail: six pieces getting thinner, held stiff and level, each reaching into the last; dark bands across it and
  // crystals on the first five, smaller toward the tip.
  let from = 'body', at = at3(-2.4, 0.4, 0), was = 0;
  [[1.25, 1.35, 1.45, 0, [[1.1, 0.42, -28, 0], [0.7, 0.34, -16, 26, 0.2, 0.24], [0.5, 0.3, -36, -28, -0.2, -0.22]]],
    [1.15, 1.12, 1.18, 1, [[0.85, 0.38, -30, 0], [0.55, 0.3, -18, -26, 0.15, -0.2]]],
    [1.05, 0.92, 0.96, 1, [[0.65, 0.34, -32, 0], [0.4, 0.26, -20, 26, 0.12, 0.18]]],
    [0.95, 0.74, 0.76, 1, [[0.5, 0.3, -34, 0], [0.32, 0.22, -22, -26, 0.1, -0.14]]],
    [0.85, 0.56, 0.58, 0, [[0.36, 0.24, -36, 0]]], [0.8, 0.4, 0.4, 0, []]].forEach(([len, w, h, tilt, cs], i) => {
    const name = 'tail' + (i + 1), part = name + 'Piece', top = h / 2, reach = len + w * 0.45, mid = -len / 2 + w * 0.22;
    const list = [{ size: [w, h, reach], at: [0, 0, mid], colour: hide }, { size: [w + 0.08, h * 0.28, reach * 0.98], at: [0, top - h * 0.12, mid], colour: back },
      { size: [w + 0.05, h * 0.2, reach * 0.97], at: [0, h * 0.12, mid], colour: upper }, { size: [w + 0.05, h * 0.2, reach * 0.96], at: [0, -h * 0.28, mid], colour: lower },
      { size: [w * 0.82, h * 0.16, len], at: [0, -top - 0.02, -len / 2], colour: belly }];
    if (i % 2 === 1) list.push({ size: [w + 0.12, h * 0.55, 0.3], at: [0, top - h * 0.26, -len * 0.55], colour: back });
    if (cs.length) cluster(list, part, -len * 0.5, top + 0.05, 0, cs, Math.min(1.0, len * 0.8));
    joints.push({ name, from, at, base: [tilt - was, 0, 0], limits: [[-30, 30], [-45, 45], [-15, 15]], limb: wire, part: { name: part, boxes: list, tip: [0, 0, -len] } });
    moves.push({ joint: name, axis: 1, amp: 4, cycles: 1, phase: -i * 0.9 });
    from = part; at = [0, 0, -len]; was = tilt;
  });
  moves.push({ joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  joints.push(...crests);
  return { scale: 0.84, body: { root: { name: 'body', at: [0, 5.4, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.06 },
    gait: { period: 1.0, duty: 0.5, stride: 3.4, lift: 1.0, wade: 2.4, bob: { amp: 0.12, cycles: 2 }, legs, moves } };
}

// The chicken of 1825: legs half a loop apart, knees back, the head held still against the ground then thrust forward.
function chicken() {
  const white = hex(250, 248, 242), shade = hex(226, 222, 214), red = hex(226, 52, 60), beak = hex(250, 170, 40), legc = hex(244, 160, 50), wire = '#f0f0f0';
  const boxes = [bx([0.66, 0.54, 0.52], [0, 0, 0], white), bx([0.3, 0.42, 0.46], [0.2, -0.05, 0], white),
    bx([0.24, 0.22, 0.3], [-0.3, 0.14, 0], white), bx([0.14, 0.2, 0.26], [-0.4, 0.3, 0], shade)];
  for (const s of [-1, 1]) boxes.push(bx([0.42, 0.3, 0.06], [-0.04, 0.04, 0.27 * s], shade));
  const head = [];
  const b = (size, off, colour) => head.push(bx(size, off, colour));
  b([0.3, 0.3, 0.28], [0, 0, 0], white); b([0.2, 0.1, 0.06], [0.02, 0.19, 0], red); b([0.1, 0.07, 0.06], [-0.04, 0.21, 0], red);
  b([0.1, 0.07, 0.1], [0.19, 0, 0], beak); b([0.06, 0.1, 0.06], [0.15, -0.11, 0], red);
  eyes(b, 0.05, 0.04, 0.15, 0.11);
  const joints = [
    { name: 'neck', from: 'body', at: at3(0.22, 0.2, 0), limits: [[-30, 30], [-40, 40], [-20, 20]], limb: wire, part: { name: 'neckPiece', boxes: [bx([0.2, 0.3, 0.22], [0.06, 0.11, 0], white)] } },
    { name: 'head', from: 'neckPiece', at: at3(0.12, 0.22, 0), limits: [[-30, 30], [-60, 60], [-20, 20]], limb: wire, part: { name: 'headPiece', boxes: head, tip: at3(0.2, 0, 0) } },
  ];
  const legs = [], stride = 0.3, duty = 0.6;
  [['L', 1, 0], ['R', -1, 0.5]].forEach(([k, side, phase], i) => {
    joints.push(...leg(k, 'body', at3(-0.02, -0.26, 0.13 * side), 0.22, 0.26, [seg(0.22, 0.12, 0.06, white)], [seg(0.26, 0.05, 0.02, legc)], LEGCOL[i],
      [bx([0.2, 0.03, 0.14], [0.05, -0.02, 0], legc)]));
    legs.push(legGait(k, at3(-0.02, 0.05, 0.13 * side), at3(-1, 0.1, 0), phase, true));
  });
  const points = [pt('back_', 'anchor', at3(-0.05, 0.27, 0)), pt('head_', 'head', at3(0, 0.2, 0)), pt('tail_', 'anchor', at3(-0.42, 0.3, 0))];
  return { scale: 0.5, body: { root: { name: 'body', at: [0, 0.72, 0], anchor: [0, 0, 0], boxes }, joints, points, wireSize: 0.06 },
    gait: { period: 0.8, duty, stride, lift: 0.14, bob: { amp: 0.015, cycles: 2 }, legs,
      moves: [{ joint: 'head', slide: at3(1, 0, 0), amp: stride / duty / 2, cycles: 2, wave: 'saw' }] } };
}

// The tyrannosaur: the crystal rex's heavy build with its own natural hide and no crystals, about four blocks to the hip. A
// big deep head on a two-piece neck, tiny two-fingered arms, a deep heavy body, thick legs on three-toed feet and a
// six-piece tail held a little up. Brown on the back fading to a pale belly, dark stripes and raised plates on its
// sides. Its crystal kind waits on its own ask.
function trex() {
  const back = hex(78, 58, 44), upper = hex(108, 82, 60), hide = hex(140, 110, 78), lower = hex(176, 150, 112), belly = hex(216, 198, 160);
  const claw = hex(40, 36, 40), tooth = hex(238, 232, 214), mouth = hex(96, 50, 58), bone = hex(196, 178, 150);
  const eye = hex(255, 186, 60), wire = '#f0f0f0';
  const lit = b => Object.assign(b, { glow: true });
  const turned = (b, turn) => Object.assign(b, { turn: [turn[0], 0, turn[2]] });
  // A body mass of length len, height h and width w at (f, u): hide in the middle, the back darkest over its top, an
  // upper and a lower band down its sides, a pale belly under it; dark stripes down from the back where it says.
  const mass = (list, f, u, len, h, w, stripes = [], under = true) => {
    list.push(bx([len, h, w], [f, u, 0], hide), bx([len * 0.98, h * 0.26, w + 0.08], [f, u + h * 0.37 + 0.02, 0], back),
      bx([len * 0.97, h * 0.2, w + 0.05], [f, u + h * 0.15, 0], upper), bx([len * 0.96, h * 0.18, w + 0.05], [f, u - h * 0.29, 0], lower));
    if (under) list.push(bx([len * 0.88, 0.3, w * 0.86], [f, u - h * 0.5 - 0.06, 0], belly));
    for (const [sf, sh] of stripes) list.push(bx([0.28, h * sh, w + 0.12], [f + sf, u + h * 0.5 - h * sh / 2, 0], back));
  };
  // The body: rump, hips, waist, a deep chest and the shoulders, overlapping; each hip a drum the thigh turns inside.
  const boxes = [];
  mass(boxes, -2.0, 0.5, 1.2, 2.0, 1.7);
  mass(boxes, -0.5, 0.3, 2.6, 2.5, 2.1, [[-0.6, 0.6], [0.5, 0.5]]);
  mass(boxes, 1.3, 0.1, 2.0, 2.8, 2.2, [[-0.4, 0.55], [0.5, 0.45]]);
  mass(boxes, 2.9, -0.1, 2.0, 3.3, 2.4, [[-0.3, 0.5], [0.6, 0.4]]);
  mass(boxes, 3.9, 0.45, 1.2, 2.5, 2.0, [], false);
  for (const s of [-1, 1]) {
    boxes.push(bx([2.3, 2.1, 1.1], [-0.3, -0.35, 1.15 * s], hide), bx([2.2, 0.55, 1.16], [-0.3, 0.55, 1.15 * s], back), bx([2.2, 0.45, 1.16], [-0.3, -1.2, 1.15 * s], lower));
    // Raised plates on the flanks, so the big sides are not one flat colour.
    boxes.push(bx([0.8, 0.5, 0.06], [1.0, 0.55, (1.16 + 0.03) * s], upper), bx([0.55, 0.4, 0.06], [1.7, -0.2, (1.16 + 0.03) * s], upper),
      bx([0.7, 0.55, 0.06], [2.7, 0.35, (1.26 + 0.03) * s], upper), bx([0.5, 0.4, 0.06], [3.3, -0.6, (1.26 + 0.03) * s], upper));
  }
  const joints = [], legs = [], moves = [];
  // The neck in two pieces, the head on the second: the skull, the snout in two steps, a heavy brow over the eyes with
  // a bony knob over each, teeth along the top jaw.
  const neck1 = [], neck2 = [];
  mass(neck1, 0.5, 0.35, 1.9, 2.1, 1.75, [[0.2, 0.5]]);
  mass(neck2, 0.45, 0.25, 1.6, 1.75, 1.5, [[0.1, 0.5]]);
  joints.push({ name: 'neck', from: 'body', at: at3(3.9, 0.95, 0), base: [-24, 0, 0], limits: [[-40, 30], [-35, 35], [-15, 15]], limb: wire, part: { name: 'neckPiece', boxes: neck1 } });
  joints.push({ name: 'neck2', from: 'neckPiece', at: at3(1.25, 0.6, 0), base: [10, 0, 0], limits: [[-30, 25], [-30, 30], [-15, 15]], limb: wire, part: { name: 'neck2Piece', boxes: neck2 } });
  const head = [bx([1.5, 1.5, 1.5], [0.5, 0.25, 0], hide), bx([1.4, 0.3, 1.45], [0.5, 0.98, 0], back), bx([1.0, 1.05, 1.18], [1.55, 0.05, 0], hide),
    bx([0.95, 0.26, 1.12], [1.55, 0.5, 0], upper), bx([0.65, 0.8, 0.88], [2.3, -0.05, 0], hide), bx([0.6, 0.22, 0.84], [2.3, 0.3, 0], upper),
    bx([0.75, 0.32, 1.7], [1.1, 0.92, 0], back), bx([1.9, 0.06, 1.0], [1.4, -0.47, 0], mouth)];
  for (const s of [-1, 1]) {
    head.push(bx([1.0, 0.85, 0.16], [0.45, -0.1, 0.8 * s], upper), bx([0.12, 0.12, 0.12], [2.63, 0.18, 0.24 * s], claw));
    head.push(lit(bx([0.24, 0.2, 0.06], [1.05, 0.62, 0.77 * s], eye)), bx([0.08, 0.18, 0.04], [1.1, 0.62, 0.81 * s], claw));
    head.push(bx([0.42, 0.26, 0.3], [1.0, 1.12, 0.62 * s], bone), bx([0.22, 0.16, 0.2], [0.95, 1.3, 0.62 * s], bone));
    for (const f of [0.95, 1.2, 1.45, 1.7, 1.95, 2.2]) head.push(bx([0.11, 0.22, 0.08], [f, -0.58, (f < 1.9 ? 0.48 : 0.36) * s], tooth));
    head.push(bx([0.11, 0.22, 0.08], [2.48, -0.56, 0.18 * s], tooth));
  }
  joints.push({ name: 'head', from: 'neck2Piece', at: at3(1.15, 0.35, 0), base: [16, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: wire, part: { name: 'headPiece', boxes: head } });
  // The lower jaw: a deep piece with a stepped chin, narrower than the top so the top teeth close outside it.
  const jaw = [bx([1.9, 0.6, 0.98], [0.95, -0.3, 0], hide), bx([0.55, 0.5, 0.78], [2.05, -0.25, 0], hide), bx([1.8, 0.22, 0.9], [0.95, -0.62, 0], belly),
    bx([2.1, 0.06, 0.76], [1.2, 0.0, 0], mouth)];
  for (const s of [-1, 1]) {
    jaw.push(bx([1.4, 0.2, 0.06], [0.8, -0.2, 0.5 * s], upper));
    for (const f of [0.75, 1.0, 1.25, 1.5, 1.75]) jaw.push(bx([0.1, 0.2, 0.08], [f, 0.1, 0.36 * s], tooth));
    jaw.push(bx([0.1, 0.2, 0.08], [2.1, 0.1, 0.16 * s], tooth));
  }
  joints.push({ name: 'jaw', from: 'headPiece', at: at3(0.35, -0.45, 0), limits: [[0, 50], [0, 0], [-5, 5]], limb: wire, part: { name: 'jawPiece', boxes: jaw, tip: at3(2.3, 0, 0) } });
  // Tiny arms held to the chest: a short upper arm, the forearm turned up, two clawed fingers.
  for (const [side, s] of [['left', 1], ['right', -1]]) {
    joints.push({ name: side + 'Shoulder', from: 'body', at: at3(3.6, -1.0, 1.3 * s), base: [-45, 0, 0], limits: [[-60, 60], [-30, 30], [-30, 30]], limb: s > 0 ? LEGCOL[0] : LEGCOL[1],
      part: { name: side + 'UpperArm', boxes: [{ size: [0.5, 0.55, 0.6], at: [0, -0.05, 0], colour: upper }, seg(0.6, 0.42, 0.12, hide)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.6, 0], base: [-75, 0, 0], limits: [[-40, 40], [0, 0], [0, 0]], limb: s > 0 ? LEGCOL[0] : LEGCOL[1],
      part: { name: side + 'Forearm', tip: [0, -0.8, 0], boxes: [seg(0.45, 0.34, 0.08, hide), { size: [0.36, 0.26, 0.38], at: [0, -0.52, 0], colour: upper },
        ...[-0.08, 0.08].map(x => ({ size: [0.1, 0.32, 0.12], at: [x, -0.76, 0.06], colour: claw }))] } });
  }
  // Two legs: a thick thigh turning inside its hip drum, a shin, a raised long foot leaning forward down to three
  // clawed toes, the middle one longest, and a small claw at the heel; knees forward.
  const L1 = 2.9, L2 = 2.9;
  [['L', 1, 0], ['R', -1, 0.5]].forEach(([k, s, phase], i) => {
    const thigh = [{ size: [1.0, 2.5, 1.95], at: [0, -0.8, 0.1], colour: hide }, { size: [1.04, 0.7, 1.9], at: [0, 0.1, 0.1], colour: back },
      { size: [0.86, 1.4, 1.35], at: [0, -1.95, 0.05], colour: hide }, { size: [0.8, 0.8, 0.95], at: [0, -L1 + 0.2, 0.15], colour: upper },
      { size: [0.06, 1.5, 1.1], at: [0.52 * s, -0.95, -0.05], colour: upper }];
    const shin = [{ size: [0.92, 1.9, 1.02], at: [0, -0.9, 0], colour: hide }, { size: [0.74, 1.45, 0.8], at: [0, -2.2, -0.05], colour: upper }];
    const foot = [{ size: [0.82, 0.66, 0.86], at: [0, -0.05, 0], colour: upper }, turned({ size: [0.68, 1.45, 0.72], at: [0, -0.72, 0.18], colour: hide }, [-14, 0, 0]),
      { size: [0.8, 0.42, 0.86], at: [0, -1.3, 0.35], colour: upper }, { size: [0.36, 0.32, 1.4], at: [0, -1.38, 1.0], colour: hide },
      Object.assign({ size: [0.32, 0.3, 1.0], at: [0.34, -1.39, 0.85], colour: hide }, { turn: [0, 14, 0] }), Object.assign({ size: [0.32, 0.3, 1.0], at: [-0.34, -1.39, 0.85], colour: hide }, { turn: [0, -14, 0] }),
      { size: [0.2, 0.3, 0.32], at: [0, -1.42, 1.8], colour: claw }, { size: [0.2, 0.28, 0.3], at: [0.47, -1.42, 1.4], colour: claw }, { size: [0.2, 0.28, 0.3], at: [-0.47, -1.42, 1.4], colour: claw },
      { size: [0.18, 0.2, 0.34], at: [0, -0.95, -0.3], colour: claw }];
    joints.push(...leg(k, 'body', at3(-0.3, -0.4, 1.15 * s), L1, L2, thigh, shin, LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0.4, 1.5, 1.15 * s), at3(1, 0.1, 0), phase, true));
  });
  // The tail: six pieces getting thinner, held a little up, each reaching into the last; dark bands across it.
  let from = 'body', at = at3(-2.4, 0.55, 0), was = 0;
  [[1.25, 1.6, 1.75, 2], [1.15, 1.32, 1.42, 5], [1.05, 1.06, 1.12, 6], [0.95, 0.82, 0.86, 6], [0.85, 0.6, 0.62, 5], [0.8, 0.42, 0.42, 4]].forEach(([len, w, h, tilt], i) => {
    const name = 'tail' + (i + 1), part = name + 'Piece', top = h / 2, reach = len + w * 0.45, mid = -len / 2 + w * 0.22;
    const list = [{ size: [w, h, reach], at: [0, 0, mid], colour: hide }, { size: [w + 0.08, h * 0.28, reach * 0.98], at: [0, top - h * 0.12, mid], colour: back },
      { size: [w + 0.05, h * 0.2, reach * 0.97], at: [0, h * 0.12, mid], colour: upper }, { size: [w + 0.05, h * 0.2, reach * 0.96], at: [0, -h * 0.28, mid], colour: lower },
      { size: [w * 0.82, h * 0.16, len], at: [0, -top - 0.02, -len / 2], colour: belly }];
    if (i % 2 === 1) list.push({ size: [w + 0.12, h * 0.55, 0.3], at: [0, top - h * 0.26, -len * 0.55], colour: back });
    joints.push({ name, from, at, base: [tilt - was, 0, 0], limits: [[-30, 30], [-45, 45], [-15, 15]], limb: wire, part: { name: part, boxes: list, tip: [0, 0, -len] } });
    moves.push({ joint: name, axis: 1, amp: 4, cycles: 1, phase: -i * 0.9 });
    from = part; at = [0, 0, -len]; was = tilt;
  });
  moves.push({ joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  return { scale: 0.72, body: { root: { name: 'body', at: [0, 6.0, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.06 },
    gait: { period: 1.0, duty: 0.5, stride: 3.4, lift: 1.0, wade: 2.4, bob: { amp: 0.12, cycles: 2 }, legs, moves } };
}


export const CREATURES = { spider: spider(), chicken: chicken(), fox: fourLegs(FOX), ferret: fourLegs(FERRET), crab: crab(), cerbear: fourLegs(CERBEAR), crystalRex: crystalRex(), trex: trex(),
  ...DEMONS, hellhound: fourLegs(HOUND), demonBoar: fourLegs(BOAR),
  ...DINOS, ...Object.fromEntries(Object.entries(DINO_FOURS).map(([k, A]) => [k, fourLegs(A)])), ...ELDRITCH,
  ...Object.fromEntries(Object.entries(ELDRITCH_FOURS).map(([k, A]) => [k, fourLegs(A)])) };

// The chicken's head: still against the ground for three quarters of a step, then thrust forward.
const saw = q => (q < 0.75 ? 0.5 - q : -0.25 + (q - 0.75) / 0.25 * 0.75);
const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);

// The turns tried when the way ahead is shut, one side first or the other.
const TURNS_RIGHT = [0, 45, -45, 90, -90, 135, -135, 180], TURNS_LEFT = [0, -45, 45, -90, 90, -135, 135, 180], SIDE_KEEP = 1.5;
// A body walked from its list. Each foot goes round its loop: on the ground for the gait's share (held where it
// landed), then lifted and carried a stride ahead; hip and knee are then solved to reach it, the knee on its bend side.
export function makeWalker(body, gait, scale = 1) {
  const root = body.root, base = body.base, R = Math.PI / 180, T = gait.period, d = gait.duty, S = gait.stride, travel = S / d;
  root.scale.setScalar(scale);
  const legs = gait.legs.map(g => {
    const hip = body.joints.get(g.hip), knee = body.joints.get(g.knee);
    return { hip, knee, hipName: g.hip, kneeName: g.knee, paw: g.paw ? body.joints.get(g.paw) : null, l1: knee.home.length(), l2: knee.tip.length(),
      rest: V(...g.rest), bend: V(...g.bend).normalize(), phase: g.phase, stance: false, foot: V(), planted: V(), lift: V(), wanted: 0, over: false,
      solids: body.solids.filter(m => { for (let o = m; o; o = o.parent) if (o === knee.pivot) return true; return false; }) };
  });
  // A flyer (the ember wisp) has no legs and water never stops it; a body with no legs (the slime) wades its own
  // depth; with no legs, reach and width are its own size.
  const wade = gait.flies ? Infinity : gait.wade != null ? gait.wade : legs.length ? Math.max(...legs.map(l => l.l1 + l.l2)) * scale : 0.3;
  const reach = (legs.length ? Math.max(...legs.map(l => l.rest.z)) : 0.3) + S / 2, wide = (legs.length ? Math.max(...legs.map(l => Math.hypot(l.rest.x, l.rest.z))) : 0.3) * scale + 0.05;
  const look = (travel * 0.75 + reach) * scale + 0.25;
  const st = { x: 0, y: 0, z: 0, heading: 0, target: 0, goal: 0, ph: 0, moving: true, wait: 0, speed: 1, halted: false, off: 0, side: 0, sideFor: 0, blocked: 0, room: 0,
    tilt: new THREE.Quaternion(), up: V(0, 1, 0), fall: null, corner: null, climb: !!gait.climb, resist: gait.resist != null ? gait.resist : 0.3, ground: null };
  // Falling: legs drawn in to half their reach, a push off a face let go of, and once down a step clear of a wall.
  const TUCK = 0.5, PUSH_OFF = 1.5, CLEAR_RATE = 2;
  const UP = V(0, 1, 0), TURN_RATE = 2.2, STEP_RATE = 4, GRAVITY = 20, yawQ = new THREE.Quaternion();
  const flat = () => st.up.y > 0.95, tilted = () => Math.abs(st.tilt.w) < 1 - 1e-12;
  // The way it faces in the world: its heading turned by the surface it is on.
  const fwdNow = () => V(Math.sin(st.heading), 0, Math.cos(st.heading)).applyQuaternion(st.tilt);
  const baseY = base.position.y;
  // Each knee's hinge as it stands: across its bend and the way from its hip to its foot at rest. The solver keeps the
  // hinge turned this way, so a knee never flips to the other side.
  root.updateMatrixWorld(true);
  for (const l of legs) l.axis0 = V().crossVectors(l.bend, l.rest.clone().sub(root.worldToLocal(l.hip.pivot.getWorldPosition(V())))).normalize();
  const relQ = o => { const q = new THREE.Quaternion(); for (let p = o; p && p !== root; p = p.parent) q.premultiply(p.quaternion); return q; };
  const local = (x, y, z) => root.localToWorld(V(x, y, z));
  const qOf = l => (((st.ph + l.phase) % 1) + 1) % 1;
  const wave = (m, ph) => (m.wave === 'saw' ? saw(((m.cycles * ph + (m.phase || 0) / (2 * Math.PI)) % 1 + 1) % 1) : Math.sin(2 * Math.PI * m.cycles * ph + (m.phase || 0)));
  function pose() {
    root.position.set(st.x, st.y, st.z); root.quaternion.copy(st.tilt).multiply(yawQ.setFromAxisAngle(UP, st.heading));
    base.position.y = baseY + (gait.bob ? gait.bob.amp * Math.sin(2 * Math.PI * gait.bob.cycles * st.ph) : 0);
    for (const m of gait.moves || []) {
      const j = body.joints.get(m.joint); if (!j) continue;
      if (m.slide) j.pivot.position.copy(j.home).addScaledVector(V(...m.slide), m.amp * wave(m, st.ph));
      else { const v = [0, 0, 0]; v[m.axis] = m.amp * wave(m, st.ph); body.turn(m.joint, ...v); }
    }
    root.updateMatrixWorld(true);
  }
  // Hip and knee to reach a foot: the knee point from the two bones, the hip turned so its bone points at it with the
  // knee's hinge across the bend, the knee turned by the angle between the bones.
  function solve(l) {
    const F = root.worldToLocal(l.foot.clone()), H = root.worldToLocal(l.hip.pivot.getWorldPosition(V()));
    const dir = F.clone().sub(H); let dist = dir.length(); dir.normalize();
    l.over = dist > l.l1 + l.l2 - 1e-4;
    dist = Math.max(Math.abs(l.l1 - l.l2) + 1e-4, Math.min(l.l1 + l.l2 - 1e-4, dist));
    const a = (l.l1 * l.l1 - l.l2 * l.l2 + dist * dist) / (2 * dist), h = Math.sqrt(Math.max(0, l.l1 * l.l1 - a * a));
    // The hinge across the bend and the leg, turned the way it stood; the knee goes out on that hinge's bend side.
    const hinge = V().crossVectors(l.bend, dir);
    if (hinge.lengthSq() < 1e-6) hinge.copy(l.axis0).addScaledVector(dir, -l.axis0.dot(dir));
    if (hinge.dot(l.axis0) < 0) hinge.negate();
    hinge.normalize();
    const perp = V().crossVectors(dir, hinge).normalize();
    const K = H.clone().addScaledVector(dir, a).addScaledVector(perp, h), u = K.clone().sub(H).normalize();
    l.kneeAt = root.localToWorld(K.clone());
    const w = H.clone().addScaledVector(dir, dist).sub(K).normalize();
    const x = V().crossVectors(perp, dir).normalize(), y = u.clone().negate(), z = V().crossVectors(x, y);
    const want = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, y, z));
    l.hip.pivot.quaternion.copy(relQ(l.hip.pivot.parent).invert().multiply(want));
    l.wanted = Math.acos(Math.max(-1, Math.min(1, u.dot(w)))) / R;
    body.turn(l.kneeName, l.wanted, 0, 0);
    if (l.paw) l.paw.pivot.quaternion.copy(relQ(l.paw.pivot.parent).invert());
  }
  // The leg's lowest box on the ground while it stands, never under it while it swings: the foot moved by the gap and
  // the leg solved again (three times at most), so the knee bends for it and the body keeps its height.
  function ground(l, stance) {
    if (!l.solids.length) return;
    for (let k = 0; k < 3; k++) {
      l.hip.pivot.updateMatrixWorld(true); const gap = st.y - lowOf(l.solids);
      if (stance ? Math.abs(gap) < 1e-4 : gap <= 0) return;
      l.foot.y += gap; solve(l);
    }
  }
  // Before each step: the way ahead read for water past its legs (or a wall or a drop, which read as deep); if it is
  // deep, the nearest turn either side that is not, back toward where it was going; none, it stands.
  function steer(depthAt) {
    if (!depthAt) return;
    const half = Math.max(wide, st.room), sides = [-half, -half / 2, 0, half / 2, half], deep = hd => {
      for (let k = 1; k <= 6; k++) for (const sd of sides) {
        const along = look * k / 6, px = st.x + Math.sin(hd) * along + Math.cos(hd) * sd, pz = st.z + Math.cos(hd) * along - Math.sin(hd) * sd;
        if (depthAt(px, pz, st.y, st.climb) > wade) return true;
      }
      return false;
    };
    // The side it last went round is tried first for a while, so it does not swing from side to side at a gap.
    for (const turn of st.sideFor > 0 && st.side < 0 ? TURNS_LEFT : TURNS_RIGHT) if (!deep(st.goal + turn * R)) {
      st.target = st.goal + turn * R; st.moving = true; st.off = turn;
      if (turn) { st.side = Math.sign(turn); st.sideFor = SIDE_KEEP; }
      return;
    }
    st.moving = false; st.off = 180;
  }
  // A foot's spot laid on the world: down onto what is under it from a block above, or, where that starts inside a
  // block (a wall ahead), along the leg from its hip to the first face it meets. Without a world it stays as given.
  function onSurface(p, l) {
    l.normal = null;
    const g = st.ground; if (!g) return p;
    const down = g.ray(p.clone().addScaledVector(st.up, 1.05), st.up.clone().negate(), 2.1);
    if (down && !down.inside) { l.normal = down.normal; return down.point; }
    const hip = l.hip.pivot.getWorldPosition(V()), way = p.clone().sub(hip), len = way.length();
    const along = len > 1e-6 ? g.ray(hip, way.normalize(), len + 0.3) : null;
    if (along && !along.inside) { l.normal = along.normal; return along.point; }
    return p;
  }
  function feet() {
    for (const l of legs) {
      // Falling and until it is set down, its legs are drawn in, none left on the face it let go of; a foot stops at
      // the first face between its hip and where it is drawn to.
      if (st.fall) {
        const want = local(l.rest.x * TUCK, l.rest.y, l.rest.z * TUCK), hip = l.hip.pivot.getWorldPosition(V()), way = want.clone().sub(hip), len = way.length();
        const hit = st.ground && len > 1e-6 ? st.ground.ray(hip, way.normalize(), len) : null;
        l.foot.copy(hit && !hit.inside ? hit.point : want); l.lift.copy(l.foot); l.stance = false; solve(l);
        // A knee bent into a block: that leg held straight instead, as far as the first face it meets.
        const k = l.kneeAt, g = st.ground;
        if (g && k && g.solid(Math.floor(k.x), Math.floor(k.y), Math.floor(k.z)) && len > 1e-6) {
          const reach = (l.l1 + l.l2) * scale - 2e-4, straight = g.ray(hip, way, reach);
          l.foot.copy(straight && !straight.inside ? straight.point : hip.clone().addScaledVector(way, reach)); l.lift.copy(l.foot); solve(l);
        }
        continue;
      }
      const q = qOf(l), stance = q < d;
      if (stance) {
        if (!l.stance) l.planted.copy(onSurface(local(l.rest.x, l.rest.y, l.rest.z + S * (0.5 - q / d)), l));
        l.foot.copy(l.planted);
      } else {
        if (l.stance) l.lift.copy(l.foot);
        const t = (q - d) / (1 - d), e = 0.5 - 0.5 * Math.cos(Math.PI * t);
        l.foot.copy(l.lift).lerp(onSurface(local(l.rest.x, l.rest.y, l.rest.z + S / 2 + (1 - q) * travel), l), e);
        l.foot.addScaledVector(st.up, gait.lift * scale * Math.sin(Math.PI * t));
      }
      l.stance = stance; solve(l); ground(l, stance);
    }
    root.updateMatrixWorld(true);
  }
  // The body's up turned toward a surface's at most TURN_RATE a second, never at once; back on flat ground its tilt
  // is folded into its heading.
  function turnTo(want, dt) {
    const angle = st.up.angleTo(want);
    if (angle >= 1e-5) {
      const q = new THREE.Quaternion().setFromUnitVectors(st.up, want);
      if (angle > TURN_RATE * dt) q.slerpQuaternions(new THREE.Quaternion(), q.clone(), TURN_RATE * dt / angle);
      st.tilt.premultiply(q).normalize(); st.up.copy(UP).applyQuaternion(st.tilt);
    }
    if (st.up.y > 1 - 1e-6 && tilted()) { const f = fwdNow(); st.tilt.identity(); st.up.copy(UP); st.heading = Math.atan2(f.x, f.z); }
  }
  // How tall a wall is from the surface it stands on: the cell met, then the one above it.
  function wallHigh(hit) {
    const g = st.ground, c = hit.point.clone().addScaledVector(hit.normal, -0.5), y0 = Math.floor(st.y + 0.01);
    return g.solid(Math.floor(c.x), y0 + 1, Math.floor(c.z)) ? 2 : 1;
  }
  // Along the surface by v: a wall of two blocks or more stops it, or turns a climber onto it; a step of one is walked
  // up level; on a wall or a ceiling it keeps to the face under it and round an edge onto the next. Nothing under, it falls.
  function surfaceMove(v, dt) {
    const g = st.ground, F = fwdNow(), P = V(st.x, st.y, st.z), r = wide * 0.6, onFlat = flat();
    let want = null;
    const ahead = g.ray(P.clone().addScaledVector(st.up, 0.3), F, v + r);
    if (ahead && !ahead.inside && (!onFlat || wallHigh(ahead) >= 2)) {
      if (st.climb) { if (!st.corner) st.corner = ahead.normal.clone(); v = Math.max(0, Math.min(v, ahead.t - r * 0.5)); }
      else v = Math.max(0, Math.min(v, ahead.t - r));
    }
    P.addScaledVector(F, v);
    const under = g.ray(P.clone().addScaledVector(st.up, onFlat ? 1.05 : 0.5), st.up.clone().negate(), onFlat ? 2.1 : 1);
    if (under && !under.inside) {
      st.x = P.x; st.z = P.z;
      if (onFlat && !want && !st.corner) { const rise = under.point.y - st.y; st.y += Math.max(-STEP_RATE * dt, Math.min(STEP_RATE * dt, rise)); }
      else { st.y = under.point.y; st.x = under.point.x; st.z = under.point.z; want = want || under.normal.clone(); }
    } else if (!onFlat) {
      const edge = g.ray(P.clone().addScaledVector(st.up, -0.3), F.clone().negate(), 1);
      if (edge && !edge.inside) { const to = edge.point.clone().sub(V(st.x, st.y, st.z)), n = to.length(); if (n > 1e-6) { to.multiplyScalar(Math.min(1, v / n)); st.x += to.x; st.y += to.y; st.z += to.z; } want = edge.normal.clone(); }
      else { letGo(null, false); return; }
    } else if (!under) { st.x = P.x; st.z = P.z; letGo(null, false); return; }
    // Into a face it climbs, it turns to that face until it is on it, the face it left met on the way not counted;
    // otherwise the feet's own surfaces, the planted ones, turn it with the body's.
    if (st.corner) { turnTo(st.corner, dt); if (st.up.angleTo(st.corner) < 0.02) st.corner = null; }
    else if (want || !onFlat) {
      const sum = (want || V()).clone();
      for (const l of legs) if (l.stance && l.normal) sum.add(l.normal);
      if (sum.lengthSq() > 1e-8) turnTo(sum.normalize(), dt);
    } else turnTo(UP, dt);
  }
  // Every fall starts here, with what it was sent off at (nothing, it drops); letting go of a face it drops from just
  // off it, so its fall starts in the air and not on the face.
  function letGo(vel, offFace) {
    const push = vel || V();
    if (offFace) { st.x += st.up.x * 0.05; st.y += st.up.y * 0.05; st.z += st.up.z * 0.05; push.addScaledVector(st.up, PUSH_OFF); }
    st.corner = null; st.fall = { vel: push };
  }
  // Out of any block: round its middle at its feet and a reach up its own up, pushed back to the open side of a block
  // it is in, at most so far; how far it still wanted to go comes back.
  function keepOut(r, most = Infinity) {
    const g = st.ground; if (!g) return 0;
    const was = V(st.x, st.y, st.z), want = was.clone(), solid = v => g.solid(Math.floor(v.x), Math.floor(v.y), Math.floor(v.z));
    for (const h of [0.05, r]) {
      const c = was.clone().addScaledVector(st.up, h);
      for (const a of ['x', 'z', 'y']) {
        if (a === 'y' && h < r) continue;
        const lo = c.clone(), hi = c.clone(); lo[a] -= r; hi[a] += r;
        // Up the world only a ceiling pushes it, down; the floor it stands on never lifts it.
        if (a === 'y') { if (solid(hi) && !solid(lo)) want.y = Math.min(want.y, was.y - (hi.y - Math.floor(hi.y)) - 1e-3); continue; }
        if (solid(hi) && !solid(lo)) want[a] = Math.min(want[a], was[a] - (hi[a] - Math.floor(hi[a])) - 1e-3);
        else if (solid(lo) && !solid(hi)) want[a] = Math.max(want[a], was[a] + (Math.floor(lo[a]) + 1 - lo[a]) + 1e-3);
      }
    }
    const move = want.sub(was), left = move.length();
    if (left > most) move.multiplyScalar(most / left);
    st.x += move.x; st.y += move.y; st.z += move.z;
    return left;
  }
  // Landed on its side, it rests on its lowest knee: raised at once by what that knee is short of the face below,
  // and let down again by what it clears it by, so it sinks back as it rights itself.
  function settle() {
    const f = st.fall; if (!f || !f.landed) return;
    let low = Infinity; for (const l of legs) if (l.kneeAt) low = Math.min(low, l.kneeAt.y);
    if (low === Infinity) return;
    const short = f.floor + 0.005 - low;
    if (short > 0) { f.rest = (f.rest || 0) + short; st.y += short; pose(); feet(); }
    else f.rest = Math.max(0, (f.rest || 0) + short);
  }
  // Falling: down the world whatever it was on, legs drawn in, turning upright as it goes, until it lands on a face
  // below. Landed, it rights itself, steps clear of any wall its legs would reach into, then sets every foot down afresh.
  function fallStep(dt) {
    const g = st.ground, f = st.fall, tuck = wide * TUCK;
    // On its side, its drawn-in body reaches below where its feet would stand: held up by that over the face below.
    const lift = () => tuck * Math.sqrt(Math.max(0, 1 - st.up.y * st.up.y));
    if (f.landed) {
      turnTo(UP, dt); st.y = f.floor + lift() + (f.rest || 0); keepOut(tuck);
      if (!tilted() && !(f.rest > 1e-3) && keepOut(wide, CLEAR_RATE * dt) < 1e-3) { st.fall = null; for (const l of legs) { l.stance = false; l.lift.copy(local(l.rest.x, l.rest.y, l.rest.z)); } }
      return;
    }
    f.vel.y -= GRAVITY * dt;
    const P = V(st.x, st.y + 0.02, st.z), move = f.vel.clone().multiplyScalar(dt), len = move.length();
    turnTo(UP, dt);
    if (len < 1e-9) return;
    const low = lift(), hit = g ? g.ray(P, move.clone().normalize(), len + low) : null;
    if (hit && !hit.inside && hit.normal.y > 0.5) { st.x = hit.point.x; st.y = hit.point.y + low; st.z = hit.point.z; f.floor = hit.point.y; f.landed = true; f.vel.set(0, 0, 0); keepOut(tuck); return; }
    if (hit && !hit.inside && hit.t <= len) { f.vel.x = 0; f.vel.z = 0; st.y += move.y; keepOut(tuck); return; }
    st.x += move.x; st.y += move.y; st.z += move.z; keepOut(tuck);
    if (st.y < -400) st.fall = null;
  }
  return {
    body, gait, scale, legs, wade, kind: gait.kind, flies: !!gait.flies,
    get x() { return st.x; }, get z() { return st.z; }, get heading() { return st.heading; }, get moving() { return st.moving; }, get phase() { return st.ph; },
    // Set down at a point and heading, each foot where its loop puts it.
    place(x, y, z, heading = 0) {
      Object.assign(st, { x, y, z, heading, target: heading, goal: heading, moving: true, wait: 0, corner: null });
      pose();
      for (const l of legs) {
        const q = qOf(l);
        l.stance = q < d;
        if (l.stance) l.planted.copy(local(l.rest.x, l.rest.y, l.rest.z + S * (0.5 - q / d)));
        else l.lift.copy(local(l.rest.x, l.rest.y, l.rest.z - S / 2 - (q - d) * travel));
      }
      feet();
    },
    // ground, when given, is the world: ray(from, way, length) to the first face met, solid(x, y, z).
    step(dt, depthAt, ground) {
      st.ground = ground || null;
      if (st.fall && st.ground) { st.corner = null; fallStep(dt); pose(); feet(); settle(); return; }
      st.fall = null; st.sideFor -= dt;
      // How long the way it was told has been shut: turned off it or stood still for want of a way.
      st.blocked = st.halted || !st.off ? 0 : st.blocked + dt;
      if (st.halted) st.moving = false;
      else if (st.moving) {
        const was = st.ph; st.ph += dt * st.speed / T;
        if (Math.floor(st.ph * 2) !== Math.floor(was * 2) && flat()) steer(depthAt);
      } else if ((st.wait += dt) >= T / 2) { st.wait = 0; if (flat()) steer(depthAt); }
      // Off flat ground the heading wanted is the world's one laid on its surface, or up it when that points into it.
      let target = st.target;
      if (tilted()) {
        const inv = st.tilt.clone().invert(), w = V(Math.sin(st.target), 0, Math.cos(st.target)).applyQuaternion(inv);
        if (Math.hypot(w.x, w.z) < 0.35) w.copy(UP).applyQuaternion(inv);
        target = Math.hypot(w.x, w.z) < 0.35 ? st.heading : Math.atan2(w.x, w.z);
      }
      const turn = Math.atan2(Math.sin(target - st.heading), Math.cos(target - st.heading)), most = dt * 2 * Math.PI / T;
      st.heading += Math.max(-most, Math.min(most, turn));
      if (st.moving) {
        const v = travel * scale / T * dt * st.speed;
        if (st.ground) surfaceMove(v, dt);
        else { st.x += Math.sin(st.heading) * v; st.z += Math.cos(st.heading) * v; }
      }
      pose();
      if (st.moving || st.fall) feet();
    },
    // A hit: a stagger past its resistance loses its grip on a wall or a ceiling and it falls, or a knock sends it
    // flying; resisted, it holds on. What happened comes back.
    hit(stagger, knock) {
      if (!((Number(stagger) || 0) > st.resist)) return 'held';
      const gripping = !flat();
      if (!gripping && !knock) return 'staggered';
      letGo(knock ? V(knock[0] || 0, knock[1] || 0, knock[2] || 0) : null, gripping);
      return gripping ? 'fell' : 'knocked';
    },
    // Sent falling as a hit or an edge sends it: off a face it was holding, or with a push in blocks a second.
    letGo(vel, offFace) { letGo(Array.isArray(vel) ? V(vel[0] || 0, vel[1] || 0, vel[2] || 0) : vel || null, !!offFace); },
    // Where its body and legs are, for a look at what they are in: its middle, its body's reach, each knee and foot.
    parts() { return { at: V(st.x, st.y, st.z), r: wide * TUCK, knees: legs.map(l => l.kneeAt && l.kneeAt.clone()).filter(Boolean), feet: legs.map(l => l.foot.clone()) }; },
    get climb() { return st.climb; }, set climb(on) { st.climb = !!on; },
    get resist() { return st.resist; }, set resist(n) { if (Number.isFinite(n)) st.resist = n; },
    get up() { return st.up.clone(); }, get falling() { return !!st.fall; },
    get quat() { return root.quaternion.clone(); },
    steer,
    // After a clip has turned the body: each leg the clip leaves alone reaches its foot again, held on the ground.
    settle(driven) {
      for (const l of legs) if (!driven || (!driven.has(l.hipName) && !driven.has(l.kneeName))) { solve(l); ground(l, l.stance); }
      root.updateMatrixWorld(true);
    },
    // Each knee's hinge against the way it stood, in the body's own frame (1 the same, below 0 turned over).
    kneeSides() {
      const q = new THREE.Quaternion(), b = base.getWorldQuaternion(new THREE.Quaternion()).invert();
      return legs.map(l => V(1, 0, 0).applyQuaternion(l.knee.pivot.getWorldQuaternion(q)).applyQuaternion(b).dot(l.axis0));
    },
    // Told where to go by a graph: a heading and a speed (1 its own pace), stopped where it stands, or turned on the spot.
    go(heading, speed = 1) { st.goal = heading; st.speed = Math.max(0.1, Math.min(3, speed)); if (st.halted) { st.halted = false; st.target = heading; st.moving = true; } },
    halt() { st.halted = true; st.moving = false; },
    // Moved by a push (a stagger, a flinch) without turning or stepping.
    shove(dx, dz) { st.x += dx; st.z += dz; pose(); },
    face(heading) { st.goal = st.target = heading; },
    get halted() { return st.halted; }, get y() { return st.y; }, get blocked() { return st.blocked; },
    // Half its body's width, when wider than its legs, for the way ahead read across.
    get room() { return st.room; }, set room(h) { st.room = Number(h) || 0; },
    // Stopped and turned as far as it was told: a step changes nothing on it.
    get settled() { return st.halted && Math.abs(Math.atan2(Math.sin(st.target - st.heading), Math.cos(st.target - st.heading))) < 1e-4; },
    // Each foot: where it is meant to be, where its tip is, on the ground or not, the knee angle wanted.
    feetNow() {
      return legs.map(l => ({ at: l.foot.clone(), tip: l.knee.pivot.localToWorld(l.knee.tip.clone()), knee: l.knee.pivot.getWorldPosition(V()),
        hip: l.hip.pivot.getWorldPosition(V()), low: lowOf(l.solids), stance: l.stance, wanted: l.wanted, over: l.over, limits: l.knee.limits[0], phase: l.phase }));
    },
  };
}

// Kinds renamed since: an old name in a save, a blueprint, a clamp or a file read as the new one.
export const KIND_RENAMED = { bear: 'cerbear' };
export const kindNow = k => KIND_RENAMED[k] || k;
export function makeCreature(kind) {
  kind = kindNow(kind); const c = CREATURES[kind]; if (!c) return null;
  const w = makeWalker(makeBody(c.body), c.gait, c.scale); w.kind = kind; w.poses = c.poses || {}; return w;
}

// Joint kinds: a hinge turns on its axis alone, a slide only slides, a ball stretches along its bone inside its range;
// one body's clamp holds a joint tighter and lets go again; a Set override turns and stretches over the clips; a top
// speed holds how far a joint moves in a step.
export function jointKindChecks() {
  const wrong = [], box = c => ({ at: [0, -0.5, 0], size: [0.2, 1, 0.2], colour: c });
  const body = makeBody({ root: { name: 'base', at: [0, 2, 0], boxes: [box('#888888')] }, joints: [
    { name: 'hinge', from: 'base', at: [0, -1, 0], kind: 'hinge', limits: [[0, 90], [-30, 30], [0, 0]], part: { name: 'flap', boxes: [box('#aa5533')], tip: [0, -1, 0] } },
    { name: 'piston', from: 'base', at: [0.5, 0, 0], kind: 'slide', axis: 1, stretch: [0, 0.5], limits: [[-90, 90], [-90, 90], [-90, 90]], part: { name: 'rod', boxes: [box('#5577aa')], tip: [0, -1, 0] } },
    { name: 'ball', from: 'base', at: [-0.5, 0, 0], stretch: [-0.1, 0.3], limits: [[-90, 90], [-90, 90], [-90, 90]], part: { name: 'arm', boxes: [box('#55aa77')], tip: [0, -1, 0] } },
  ] });
  const near = (a, b, e = 1e-4) => a.every((v, i) => Math.abs(v - b[i]) < e);
  if (!near(body.turn('hinge', 40, 20, 10), [40, 0, 0]) || body.kindOf('hinge').axis !== 0) wrong.push('a hinge turning on its one axis');
  if (!near(body.turn('piston', 30, 30, 30), [0, 0, 0])) wrong.push('a slide turning');
  const home = body.joints.get('piston').pivot.position.clone();
  if (body.stretch('piston', 0.8) !== 0.5 || Math.abs(body.joints.get('piston').pivot.position.y - home.y - 0.5) > 1e-6) wrong.push('a slide pushed out past its range');
  body.turn('ball', 0, 0, 90); const bh = body.joints.get('ball').pivot.position.clone();
  if (body.stretch('ball', -0.5) !== -0.1 || Math.abs(body.joints.get('ball').pivot.position.x - bh.x + 0.1) > 1e-6) wrong.push('a ball drawn back along its turned bone inside its range');
  body.clamp('hinge', { limits: [[0, 45], [0, 0], [0, 0]] });
  const held = body.turn('hinge', 80, 0, 0)[0]; body.clamp('hinge', null);
  if (held !== 45 || body.turn('hinge', 80, 0, 0)[0] !== 80) wrong.push('one body clamping a hinge and letting it go');
  const anim = makeAnimator(body);
  anim.setJoint('hinge', 'set', { angles: [20, 0, 0] }); anim.setJoint('ball', 'set', { angles: [0, 0, 0], out: 0.2 }); anim.step(0.1); anim.apply();
  if (!near(body.angle('hinge'), [20, 0, 0], 1e-3) || Math.abs(body.reach('ball') - 0.2) > 1e-6) wrong.push('a Set override turning and stretching');
  anim.setJoint('hinge', 'animated'); anim.setJoint('ball', 'animated'); body.turn('hinge', 0, 0, 0);
  body.clamp('hinge', { speed: [1, 1, 1] }); anim.step(0.1); anim.apply();
  anim.play({ name: 'snap', kind: 'loop', frames: 12, fps: 12, keys: { hinge: [{ f: 0, v: [90, 0, 0], ease: 'snap' }] } }, 0);
  anim.step(0.1); anim.apply();
  const most = 0.1 / body.boneLength('hinge') * 180 / Math.PI, moved = body.angle('hinge')[0];
  if (!(moved > 0 && moved <= most + 1e-3)) wrong.push('a top speed of 1 block a second holding a snap to ' + moved.toFixed(2) + ' (at most ' + most.toFixed(2) + ')');
  // A hit on the free ball joint swings its end the way it was pushed, then it fades back to its clips.
  anim.stop(0); body.clamp('hinge', null); body.turn('ball', 0, 0, 0); anim.step(0.05); anim.apply();
  const tip = () => { const j = body.joints.get('ball'); body.root.updateMatrixWorld(true); return j.pivot.localToWorld(j.bone.clone()); }, x0 = tip().x;
  anim.hit('ball', [4, 0, 0]); for (let i = 0; i < 4; i++) { anim.step(0.05); anim.apply(); }
  const swung = tip().x - x0; for (let i = 0; i < 40; i++) { anim.step(0.05); anim.apply(); }
  if (!(swung > 0.05) || anim.busy()) wrong.push('a hit swinging a free joint and letting it go: ' + swung.toFixed(3) + ', ' + anim.busy());
  return wrong;
}

// The page's self-test checks: two loops each with stance feet held and knees inside their limits, the spider's two
// groups, the anchor carrying every part, knee sides, the chicken's head, and the water rule.
export function figureChecks() {
  const wrong = [];
  const old = makeCreature('bear'); if (!old || old.kind !== 'cerbear' || kindNow('fox') !== 'fox') wrong.push('the old bear name not read as the cerbear');
  for (const kind of Object.keys(CREATURES)) {
    const w = makeCreature(kind), T = w.gait.period, dt = T / 60, s = w.scale;
    w.place(0, 0, 0, 0);
    let drift = 0, high = 0, outside = null, over = 0, sides = 0;
    const fwd = V(0, 0, 1), held = w.feetNow().map(f => f.stance);
    let headStill = 0, headThrust = 0, lastHead = null, lastZ = w.z;
    for (let i = 0; i < 120; i++) {
      w.step(dt, null);
      const now = w.feetNow();
      now.forEach((f, k) => {
        if (f.stance && held[k]) { drift = Math.max(drift, f.tip.distanceTo(f.at)); high = Math.max(high, Math.abs(f.low)); }
        held[k] = f.stance;
        if (f.wanted < f.limits[0] || f.wanted > f.limits[1]) outside = kind + ' knee ' + (k + 1) + ' wanted ' + f.wanted.toFixed(0);
        if (f.over) over++;
        // Knee side: knees bent up (the spider's, crab's, bone crawler's) above the hip-foot line, the rest forward (front)
        // or back (hind and chicken).
        const mid = f.hip.clone().add(f.tip).multiplyScalar(0.5), off = f.knee.clone().sub(mid);
        const wantSide = w.legs[k].bend.y > 0.9 ? off.y > 0 : w.legs[k].bend.z > 0 ? off.dot(fwd) > 0 : off.dot(fwd) < 0;
        if (!wantSide) sides++;
      });
      if (kind === 'chicken') {
        const head = w.body.parts.get('headPiece').getWorldPosition(V()), q = (w.phase * 2) % 1;
        if (lastHead) {
          const moved = head.z - lastHead.z, body = w.z - lastZ;
          if (q > 0.05 && q < 0.7) headStill = Math.max(headStill, Math.abs(moved) / body);
          if (q > 0.8 && q < 0.95) headThrust = Math.max(headThrust, moved / body);
        }
        lastHead = head; lastZ = w.z;
      }
    }
    if (drift > 0.01 * s + 0.002) wrong.push(kind + ': a stance foot slid ' + drift.toFixed(3));
    if (high > 0.002) wrong.push(kind + ': a stance foot left the ground by ' + high.toFixed(3));
    if (outside) wrong.push(outside);
    if (over) wrong.push(kind + ': a leg was stretched past its length ' + over + ' times');
    if (sides) wrong.push(kind + ': a knee bent the wrong way ' + sides + ' times');
    if (w.z < 1.9 * w.gait.stride / w.gait.duty * s) wrong.push(kind + ': it walked ' + w.z.toFixed(2) + ' in two loops');
    if (kind === 'chicken' && (headStill > 0.1 || headThrust < 1.5)) wrong.push('chicken: head not held then thrust (' + headStill.toFixed(2) + ', ' + headThrust.toFixed(2) + ')');
    if (kind === 'spider') {
      const ph = w.legs.map(l => l.phase), a = ph.filter(p => p === 0).length, b = ph.filter(p => p === 0.5).length;
      const alt = [0, 1, 2].every(k => ph[k] !== ph[k + 1] && ph[k + 4] !== ph[k + 5]) && [0, 1, 2, 3].every(k => ph[k] !== ph[k + 4]);
      if (w.legs.length !== 8 || a !== 4 || b !== 4 || !alt) wrong.push('spider: legs not 8 in two alternating groups: ' + ph.join(','));
    }
    // The anchor: moved, every part moves with it by as much.
    const before = [...w.body.parts.values()].map(p => p.getWorldPosition(V()));
    w.body.anchor.position.add(V(1, 0.5, -2)); w.body.root.updateMatrixWorld(true);
    const off = [...w.body.parts.values()].map((p, i) => p.getWorldPosition(V()).sub(before[i]));
    if (off.some(o => o.distanceTo(V(s, 0.5 * s, -2 * s)) > 1e-4)) wrong.push(kind + ': moving its anchor left a part behind');
  }
  // Water: a strip shallow enough to wade, then a pool past its legs, wider than its path; it crosses the strip, goes
  // round the pool, never sets a foot in it, and gets past it.
  for (const kind of Object.keys(CREATURES)) {
    const w = makeCreature(kind), T = w.gait.period, u = w.gait.stride / w.gait.duty * w.scale * 2 + 0.5;
    const inPool = (x, z) => Math.abs(x) < 1.2 * u && z > 2 * u && z < 3.5 * u;
    const deep = w.flies ? 3 : Math.max(3, w.wade + 1);
    const depthAt = (x, z) => (inPool(x, z) ? deep : z > 0.6 * u && z < u ? w.wade * 0.5 : 0);
    w.place(0, 0, 0, 0);
    let wet = 0, waded = false, stood = 0;
    for (let i = 0; i < 2400 && w.z < 4.5 * u; i++) {
      w.step(T / 60, depthAt);
      if (!w.moving) stood++;
      if (w.z > 0.8 * u && w.z < 0.9 * u && Math.abs(w.x) < 0.3 * u) waded = true;
      for (const f of w.feetNow()) if (inPool(f.tip.x, f.tip.z)) wet++;
      if (inPool(w.x, w.z)) wet++;
    }
    if (!waded) wrong.push(kind + ': did not ' + (w.flies ? 'fly over' : 'wade') + ' the shallow strip');
    if (wet && !w.flies) wrong.push(kind + ': stepped into the deep pool ' + wet + ' times');
    if (w.flies && !wet) wrong.push(kind + ': went round the deep pool it flies over');
    if (w.z < 4.5 * u) wrong.push(kind + ': did not get past the pool (' + w.x.toFixed(2) + ', ' + w.z.toFixed(2) + ')' + (stood ? ', stood ' + stood : ''));
  }
  // Skin between bones: made once, its points moved in place over 100 frames of walking and each pose, never a new
  // mesh or a point lost.
  for (const kind of Object.keys(CREATURES)) {
    const w = makeCreature(kind), webs = w.body.webs; if (!webs.length) continue;
    const count = webs.map(x => x.mesh.geometry.attributes.position.count), geo = webs.map(x => x.mesh.geometry);
    let bad = 0;
    const look = () => { w.body.root.updateMatrixWorld(true); webs.forEach((x, i) => { x.update(); const a = x.mesh.geometry.attributes.position; if (x.mesh.geometry !== geo[i] || a.count !== count[i] || !a.array.every(Number.isFinite)) bad++; }); };
    w.place(0, 0, 0, 0);
    for (let i = 0; i < 100; i++) { w.step(w.gait.period / 60, null); look(); }
    for (const [name, set] of Object.entries(w.poses)) { for (const [j, v] of Object.entries(set)) w.body.turn(j, ...v); look(); for (const j of Object.keys(set)) w.body.turn(j); }
    if (bad) wrong.push(kind + ': its skin was remade or lost points ' + bad + ' times');
    if (!w.poses.spread || !w.poses.stand) wrong.push(kind + ': skin with no stand and spread poses');
  }
  return wrong;
}

// ---- Clips: named animations of keys, played in a stack ----

// The joints a clip drives: the ones it has keys on, less any left out by hand.
export function drives(clip) {
  const off = new Set(clip.off || []);
  return Object.keys(clip.keys || {}).filter(n => (clip.keys[n] || []).length && !off.has(n));
}
export const EASES = { 'linear': t => t, 'ease in-out': t => t * t * (3 - 2 * t), 'ease in': t => t * t, 'ease out': t => 1 - (1 - t) * (1 - t) };
// A cubic curve through (0, 0) and (1, 1) on its two handles [x1, y1, x2, y2]: how far along at a time 0 to 1.
export function bezierEase(h) {
  const at = (a, b, s) => 3 * a * s * (1 - s) * (1 - s) + 3 * b * s * s * (1 - s) + s * s * s;
  return t => { let lo = 0, hi = 1; for (let i = 0; i < 30; i++) { const m = (lo + hi) / 2; if (at(h[0], h[2], m) < t) lo = m; else hi = m; } return at(h[1], h[3], (lo + hi) / 2); };
}
// A key's ease as Flash MX gives it: -100 (ease in) through 0 (even) to 100 (ease out), a named one, or its own curve.
const easeNumber = k => (typeof k.ease === 'number' ? Math.max(-100, Math.min(100, k.ease)) / 100 : null);
export function easeOf(k) {
  if (Array.isArray(k.curve) && k.curve.length === 4) return bezierEase(k.curve);
  const e = easeNumber(k); if (e != null) return t => t + e * t * (1 - t);
  return EASES[k.ease] || EASES['ease in-out'];
}
// The handles drawing a key's ease as a curve, for Edit ease to start from.
export function easeHandles(k) {
  if (Array.isArray(k.curve) && k.curve.length === 4) return k.curve.slice();
  const e = easeNumber(k); if (e != null) return [1 / 3, (1 + e) / 3, 2 / 3, (2 + e) / 3];
  return { 'linear': [1 / 3, 1 / 3, 2 / 3, 2 / 3], 'ease in': [1 / 3, 0, 2 / 3, 1 / 3], 'ease out': [1 / 3, 2 / 3, 2 / 3, 1] }[k.ease] || [1 / 3, 0, 2 / 3, 1];
}
// A once clip set to let go when it ends: past its last frame it drives nothing and the levels below show through.
export const goneBy = (clip, seconds) => clip.kind === 'once' && clip.then === 'go' && seconds * (clip.fps || 12) > (clip.frames || 12) + 1e-6;
// Held until the next key: tween off (an old clip's snap key the same).
export const heldKey = k => k.tween === false || k.ease === 'snap';
// Rotate CW or CCW: the axis turning most goes that way round, and the extra turns on top; as keyed, as the numbers say.
function rotated(a, to) {
  if (a.rotate !== 'cw' && a.rotate !== 'ccw') return to;
  const lo = a.v.length > 4 ? 3 : 0, d = i => to[i] - a.v[i];
  const ax = [lo, lo + 1, lo + 2].reduce((b, i) => (Math.abs(d(i)) > Math.abs(d(b)) + 1e-9 ? i : b), lo + 1);
  let t = d(ax); const n = Math.max(0, Math.round(a.turns || 0));
  if (a.rotate === 'cw') { while (t > 0) t -= 360; t -= 360 * n; } else { while (t < 0) t += 360; t += 360 * n; }
  to[ax] = a.v[ax] + t; return to;
}
// A track at a frame: held at a held key until the next, eased between tweened keys; a loop wraps to its first key.
export function sampleTrack(keys, f, frames, loop) {
  if (!keys || !keys.length) return null;
  if (keys.length === 1) return keys[0].v.slice();
  f = loop ? ((f % frames) + frames) % frames : Math.max(0, Math.min(frames, f));
  let i = -1;
  for (let k = 0; k < keys.length; k++) if (keys[k].f <= f + 1e-9) i = k;
  let a, b, af, bf;
  if (i < 0) { if (!loop) return keys[0].v.slice(); a = keys[keys.length - 1]; af = a.f - frames; b = keys[0]; bf = b.f; }
  else if (i === keys.length - 1) { a = keys[i]; af = a.f; if (!loop) return a.v.slice(); b = keys[0]; bf = b.f + frames; }
  else { a = keys[i]; af = a.f; b = keys[i + 1]; bf = b.f; }
  if (heldKey(a) || bf - af < 1e-9) return a.v.slice();
  const t = easeOf(a)((f - af) / (bf - af)), to = rotated(a, a.v.map((v, n) => (b.v[n] != null ? b.v[n] : v)));
  return a.v.map((v, n) => v + (to[n] - v) * t);
}
// A clip's pose at a time in seconds: every driven joint, the anchor as [x, y, z, turn x, y, z]; a fourth number on a joint
// pushes it out along its slide by that much.
export function samplePose(clip, seconds) {
  const out = {}, frames = clip.frames || 12, f = seconds * (clip.fps || 12), loop = clip.kind !== 'once';
  for (const name of drives(clip)) { const v = sampleTrack(clip.keys[name], f, frames, loop); if (v) out[name] = v; }
  return out;
}

// Layers are numbered levels: a clip plays on each, a higher level wins on a joint both drive, and the joints a level
// has off fall to the levels below. Look-at and the joint overrides (Limp, Held, Hidden) sit on a level too (the top
// one unless given), each with a weight 0 to 1 blended over what is under it, faded toward its target over a time.
export function makeAnimator(body) {
  const layers = new Map(), overrides = new Map(), was = new Map();
  let look = null, dt = 1 / 60, stepped = false;
  const anchorHome = body.base.position.clone(), R = Math.PI / 180, D = 180 / Math.PI;
  const near = (a, b) => a && b && a.every((v, i) => Math.abs(v - b[i]) < 1e-6);
  const mix = (a, b, w) => a.map((v, i) => v + (b[i] - v) * w);
  // The anchor as last put, and its way back when a clip that moved it is swapped out: from where it was to the new
  // clip's own anchor, or to rest, eased over ANCHOR_BACK seconds, so the body is never left tilted.
  let anchorNow = null, anchorBack = null;
  const putAnchor = v => { body.base.position.set(anchorHome.x + v[0], anchorHome.y + v[1], anchorHome.z + v[2]); body.base.rotation.set((v[3] || 0) * R, (v[4] || 0) * R, (v[5] || 0) * R, 'YXZ'); anchorNow = v.slice(); };
  const backed = v => (anchorBack ? mix(anchorBack.from, v, EASES['ease in-out'](Math.min(1, anchorBack.t / ANCHOR_BACK))) : v);
  const swapped = () => { if (anchorNow && anchorNow.some(x => Math.abs(x) > 1e-6)) anchorBack = { from: anchorNow.slice(), t: 0 }; };
  // What a joint was under an override: what the levels below gave it this frame, or, if none wrote it since the
  // override did, what it was before the override.
  const under = (o, name) => { const now = body.angle(name); if (o.mine[name] && near(now, o.mine[name])) return o.base[name]; o.base[name] = now; return now; };
  const put = (o, name, v) => { o.mine[name] = body.turn(name, v[0], v[1], v[2]); };
  const fade = (o, s) => { o.rate = s > 0 ? 1 / s : Infinity; };
  const toward = o => { if (o.w !== o.to) o.w = o.w < o.to ? Math.min(o.to, o.w + o.rate * dt) : Math.max(o.to, o.w - o.rate * dt); };
  const blocks = (name, on) => { const j = body.joints.get(name); body.parts.get(j.part).traverse(m => { if (m.isMesh && body.solids.includes(m)) m.visible = on && !m.userData.replaced; }); };
  // Limp: the bone keeps its own way in the world, swung by gravity less the pivot's pull (the body's moves), drawn
  // back to the animated way by the strength, slowed by damping, then held inside the joint's limits.
  const q1 = new THREE.Quaternion(), q2 = new THREE.Quaternion();
  function limp(name, o) {
    // Between steps (a frame drawn twice) the swing stays where the last step left it.
    if (!stepped && o.mine[name]) { body.turn(name, ...o.mine[name]); return; }
    const j = body.joints.get(name), was = under(o, name);
    body.turn(name, was[0], was[1], was[2]); body.root.updateMatrixWorld(true);
    const P = j.pivot.getWorldPosition(new THREE.Vector3()), end = j.pivot.localToWorld(j.bone.clone());
    const L = Math.max(0.05, P.distanceTo(end)), anim = end.sub(P).normalize();
    if (!o.d) Object.assign(o, { d: anim.clone(), om: new THREE.Vector3(), p: P.clone(), pv: new THREE.Vector3() });
    // A hit's push at the bone's end (blocks a second) turned into a swing about the joint.
    if (o.kick) { o.om.add(o.d.clone().cross(o.kick).divideScalar(L)); o.kick = null; }
    const vel = P.clone().sub(o.p).divideScalar(dt), acc = vel.clone().sub(o.pv).divideScalar(dt).clampLength(0, 40);
    o.p.copy(P); o.pv.copy(vel);
    const g = new THREE.Vector3(0, -9.8, 0).sub(acc), s = Math.max(0, Math.min(1, o.strength));
    const alpha = o.d.clone().cross(g).divideScalar(L).add(o.d.clone().cross(anim).multiplyScalar(400 * s * s));
    o.om.addScaledVector(alpha, dt).multiplyScalar(Math.exp(-(1.2 + 8 * s) * dt));
    o.om.addScaledVector(o.d, -o.om.dot(o.d));
    const a = o.om.length() * dt, kept = o.d.clone(); if (a > 1e-9) o.d.applyAxisAngle(o.om.clone().normalize(), a).normalize();
    // A ragdoll's bone end kept out of solid cells: it stops where it would go in and bounces back a little.
    if (body.blockedAt && body.blockedAt(P.clone().addScaledVector(o.d, L))) { o.d.copy(kept); o.om.multiplyScalar(-0.3); }
    // The turn from the animated way to the swung one, as the joint's own turn from rest.
    const world = new THREE.Quaternion().setFromUnitVectors(anim, o.d).multiply(j.pivot.getWorldQuaternion(q1));
    const local = j.pivot.parent.getWorldQuaternion(q2).invert().multiply(world);
    const e = new THREE.Euler().setFromQuaternion(j.restQ ? j.restQ.clone().invert().multiply(local) : local, 'YXZ');
    put(o, name, mix(was, [e.x * D, e.y * D, e.z * D], o.w));
    // Held at a limit: the bone is where the joint let it go, and the swing that pushed past is mostly spent.
    body.root.updateMatrixWorld(true);
    const real = j.pivot.localToWorld(j.bone.clone()).sub(j.pivot.getWorldPosition(new THREE.Vector3())).normalize();
    if (o.w >= 1 && real.angleTo(o.d) > 0.01) { o.d.copy(real); o.om.multiplyScalar(0.3); }
  }
  function lookNow() {
    const at = look.fn(); if (!at) return;
    const was = { spine: body.joints.has('spine') ? under(look, 'spine') : null, neck: under(look, 'neck') };
    lookAt(body, at, 0.25, was.spine || [0, 0, 0]);
    for (const n of ['spine', 'neck']) if (was[n]) put(look, n, mix(was[n], body.angle(n), look.w));
  }
  return {
    layers, overrides,
    play(clip, layer = 0, opts = {}) { const n = Number.isInteger(layer) && layer >= 0 ? layer : 0; if (layers.has(n)) swapped(); layers.set(n, { clip, t: 0, off: new Set(opts.off || []) }); return n; },
    stop(layer) { if (layers.has(layer)) swapped(); return layers.delete(layer); },
    // What each layer plays: [layer, clip name].
    playing() { return [...layers].map(([n, l]) => [n, l.clip.name]); },
    // The head turned toward fn() at a level (the top unless given); null lets it go (faded out if it fades).
    look(fn, opts = {}) {
      if (!fn) { if (look && look.rate !== Infinity && look.w > 0) look.to = 0; else look = null; return false; }
      const level = Number.isInteger(opts.layer) && opts.layer >= 0 ? opts.layer : Infinity;
      look = { fn, level, w: look ? look.w : opts.fade > 0 ? 0 : 1, to: 1, mine: {}, base: {} }; fade(look, opts.fade);
      return true;
    },
    looking() { return !!look; },
    // A hit: the joint's end pushed (a world vector in blocks a second), its top speed holding the swing. A joint not
    // limp goes limp at a strength for back seconds, then fades back to its clips; one limp already swings on.
    hit(name, push, opts = {}) {
      if (!body.joints.has(name) || !Array.isArray(push)) return false;
      let o = overrides.get(name);
      if (!o || o.mode !== 'limp') {
        o = { mode: 'limp', level: Infinity, strength: opts.strength != null ? +opts.strength : 0.3, w: 1, to: 1, rate: Infinity, mine: {}, base: {}, back: opts.back != null ? +opts.back : 1.2 };
        overrides.set(name, o);
      }
      o.kick = (o.kick || new THREE.Vector3()).add(new THREE.Vector3(+push[0] || 0, +push[1] || 0, +push[2] || 0));
      return true;
    },
    // A joint (or it and every joint below it) Animated, Limp, Held or Hidden; the joints set come back.
    setJoint(name, mode, opts = {}) {
      if (!body.joints.has(name) || !['animated', 'limp', 'held', 'hidden', 'set'].includes(mode)) return [];
      const names = opts.below ? below(body, name) : [name];
      for (const n of names) {
        const o = overrides.get(n);
        if (mode === 'animated') { if (!o) continue; if (o.mode === 'hidden') blocks(n, true); fade(o, opts.fade); if (o.rate === Infinity) overrides.delete(n); else o.to = 0; continue; }
        const level = Number.isInteger(opts.layer) && opts.layer >= 0 ? opts.layer : Infinity;
        const next = { mode, level, strength: opts.strength != null ? +opts.strength : 0.2, w: o && o.mode === mode ? o.w : opts.fade > 0 ? 0 : 1, to: 1, mine: {}, base: {} };
        fade(next, opts.fade);
        if (mode === 'held') next.held = body.angle(n);
        if (mode === 'set') { next.angles = (opts.angles || body.angle(n)).map(v => +v || 0); next.out = opts.out != null ? +opts.out || 0 : null; }
        if (o && o.mode === 'hidden' && mode !== 'hidden') blocks(n, true);
        if (mode === 'hidden') blocks(n, false);
        overrides.set(n, next);
      }
      return names;
    },
    // The weight (0 to 1) an override of a kind ('limp', 'held', 'look') fades to on the joints given.
    override(joints, kind, weight) {
      const w = Math.max(0, Math.min(1, +weight || 0));
      if (kind === 'look') { if (!look) return 0; look.to = w; if (look.rate === Infinity) look.w = w; return 1; }
      let n = 0;
      for (const name of [].concat(joints || [])) { const o = overrides.get(name); if (o && o.mode === kind) { o.to = w; if (o.rate === Infinity) o.w = w; n++; } }
      return n;
    },
    busy() { return layers.size > 0 || !!look || overrides.size > 0; },
    // The joints the clips playing now drive, and those an override holds.
    driven() {
      const out = new Set(); for (const l of layers.values()) if (!goneBy(l.clip, l.t)) for (const j of drives(l.clip)) if (!l.off.has(j)) out.add(j);
      for (const [n, o] of overrides) if (o.w > 0) out.add(n);
      return out;
    },
    step(s) {
      dt = s > 0 ? s : dt; stepped = s > 0;
      for (const l of layers.values()) l.t += s;
      if (anchorBack && (anchorBack.t += s) >= ANCHOR_BACK + 1e-9) anchorBack.done = true;
      if (look) { toward(look); if (look.to === 0 && look.w === 0) look = null; }
      for (const [n, o] of overrides) {
        if (o.back != null && (o.back -= s) <= 0) { o.back = null; o.to = 0; fade(o, 0.4); }
        toward(o); if (o.to === 0 && o.w === 0) { if (o.mode === 'hidden') blocks(n, true); overrides.delete(n); }
      }
    },
    // The pose of the clips alone, every level from the lowest up.
    pose() {
      const out = {};
      for (const n of [...layers.keys()].sort((a, b) => a - b)) {
        const l = layers.get(n); if (goneBy(l.clip, l.t)) continue;
        for (const [j, v] of Object.entries(samplePose(l.clip, l.t))) if (!l.off.has(j)) out[j] = v;
      }
      return out;
    },
    // Every level from the lowest up: its clip, then its look-at, then its overrides; what nothing drives is left as
    // it is (a walker's legs).
    apply() {
      const levels = new Set(layers.keys());
      const moved = [...layers.values()].some(l => !goneBy(l.clip, l.t) && !l.off.has('anchor') && (l.clip.keys || {}).anchor && l.clip.keys.anchor.length);
      if (anchorBack && !moved) putAnchor(backed([0, 0, 0, 0, 0, 0]));
      if (look) levels.add(look.level);
      for (const o of overrides.values()) levels.add(o.level);
      for (const n of [...levels].sort((a, b) => a - b)) {
        const l = layers.get(n);
        if (l && !goneBy(l.clip, l.t)) for (const [name, v] of Object.entries(samplePose(l.clip, l.t))) {
          if (l.off.has(name)) continue;
          if (name === 'anchor') putAnchor(backed(v.slice(0, 6).concat([0, 0, 0, 0, 0, 0].slice(v.length))));
          else { body.turn(name, v[0], v[1], v[2]); if (v.length === 4) body.stretch(name, v[3]); }
        }
        if (look && look.level === n && look.w > 0) lookNow();
        for (const name of body.joints.keys()) {
          const o = overrides.get(name);
          if (!o || o.level !== n || o.w <= 0) continue;
          if (o.mode === 'held') put(o, name, mix(under(o, name), o.held, o.w));
          else if (o.mode === 'set') { put(o, name, mix(under(o, name), o.angles, o.w)); if (o.out != null) body.stretch(name, o.out * o.w); }
          else if (o.mode === 'limp') limp(name, o);
        }
      }
      // A joint with a top speed: its bone's end moves no faster than that on each axis since the last step.
      for (const name of body.joints.keys()) {
        const sp = body.speedOf(name), now = body.angle(name);
        if (sp && stepped && was.has(name)) {
          const last = was.get(name), most = sp.map(v => (v > 0 ? (v * dt / body.boneLength(name)) * D : Infinity));
          const v = now.map((a, i) => last[i] + Math.max(-most[i], Math.min(most[i], a - last[i])));
          if (v.some((a, i) => a !== now[i])) body.turn(name, v[0], v[1], v[2]);
        }
        if (sp) was.set(name, body.angle(name)); else was.delete(name);
      }
      if (anchorBack && anchorBack.done) anchorBack = null;
      body.root.updateMatrixWorld(true); stepped = false;
      return look ? body.angle('neck') : null;
    },
  };
}
// A joint and every joint that hangs below it (a whole arm from its shoulder).
export function below(body, name) {
  const j = body.joints.get(name); if (!j) return [];
  return [name, ...[...body.joints].filter(([, k]) => k.from === j.part).flatMap(([n]) => below(body, n))];
}
// The head turned toward a point: the spine takes a little of the turn over its own pose, the neck the rest, each
// inside its limits.
export function lookAt(body, at, share = 0.25, spineBase = [0, 0, 0]) {
  const neck = body.joints.get('neck'); if (!neck) return null;
  const spine = body.joints.get('spine'), D = 180 / Math.PI;
  const aim = j => { body.root.updateMatrixWorld(true); const p = j.pivot.parent.worldToLocal(at.clone()).sub(j.pivot.position); return [Math.atan2(p.x, p.z) * D, Math.atan2(p.y, Math.hypot(p.x, p.z)) * D]; };
  if (spine) { const [yaw, pitch] = aim(spine); body.turn('spine', spineBase[0] - pitch * share * 0.5, spineBase[1] + yaw * share, spineBase[2]); }
  const was = body.angle('neck'), [yaw, pitch] = aim(neck);
  return body.turn('neck', -pitch, yaw, was[2]);
}

// Stock clips for her stock body, to copy and change: walk from her walk, idle, aim (arms and head) and three
// upper-body clips.
function bodyClips() {
  const walk = { name: 'walk', kind: 'loop', frames: 12, fps: 12, keys: {} };
  for (let f = 0; f <= 12; f += 3) {
    const p = bodyPose(f / 12 * Math.PI * 2, 1, false, false, 0);
    for (const [name, v] of Object.entries(p)) { (walk.keys[name] = walk.keys[name] || []).push({ f, v: v.slice(), ease: 'ease in-out' }); }
  }
  const still = (name, frames, kind, poses) => {
    const c = { name, kind, frames, fps: 12, keys: {} };
    for (const [f, pose] of poses) for (const [j, v] of Object.entries(pose)) (c.keys[j] = c.keys[j] || []).push({ f, v, ease: 'ease in-out' });
    return c;
  };
  const rest = { leftShoulder: [0, 0, 6], leftElbow: [-12, 0, 0], rightShoulder: [0, 0, -6], rightElbow: [-12, 0, 0] };
  return [
    walk,
    still('idle', 24, 'loop', [[0, { spine: [2, 0, 0], neck: [0, 0, 0], leftShoulder: [0, 0, 6], rightShoulder: [0, 0, -6] }], [12, { spine: [5, 0, 0], neck: [-4, 0, 0], leftShoulder: [4, 0, 8], rightShoulder: [4, 0, -8] }]]),
    still('aim', 6, 'once', [[0, { neck: [0, 0, 0], ...rest }], [6, { neck: [8, -20, 0], leftShoulder: [-80, 0, 10], leftElbow: [-20, 0, 0], rightShoulder: [-80, 0, -10], rightElbow: [-20, 0, 0] }]]),
    still('prepare bow', 6, 'once', [[0, { spine: [0, 0, 0], ...rest }],
      [6, { spine: [0, -25, 0], leftShoulder: [-90, 0, 25], leftElbow: [0, 0, 0], rightShoulder: [-85, 0, -10], rightElbow: [-120, 0, 0] }]]),
    still('prepare sword', 6, 'once', [[0, { spine: [0, 0, 0], ...rest }],
      [6, { spine: [5, 15, 0], leftShoulder: [-20, 0, 15], leftElbow: [-60, 0, 0], rightShoulder: [-60, 0, -25], rightElbow: [-70, 0, 0] }]]),
    // Sit and Lie end at the seat and bed poses; a sit or lie zone sets where (pieces.js, placer.sitOn).
    still('sit', 6, 'once', [[0, { spine: [0, 0, 0], leftHip: [0, 0, 2], rightHip: [0, 0, -2], leftKnee: [0, 0, 0], rightKnee: [0, 0, 0] }],
      [6, { spine: [0, 0, 0], leftHip: [-90, 0, 4], rightHip: [-90, 0, -4], leftKnee: [90, 0, 0], rightKnee: [90, 0, 0] }]]),
    still('lie', 6, 'once', [[0, { anchor: [0, 0, 0, 0, 0, 0], ...rest }], [6, { anchor: [0, 0, 0, -90, 0, 0], leftShoulder: [0, 0, 10], rightShoulder: [0, 0, -10], leftElbow: [-8, 0, 0], rightElbow: [-8, 0, 0] }]]),
    still('attack', 6, 'once', [[0, { spine: [5, 15, 0], rightShoulder: [-150, 0, -20], rightElbow: [-40, 0, 0] }], [3, { spine: [10, -20, 0], rightShoulder: [-40, 0, -10], rightElbow: [-10, 0, 0] }], [6, { spine: [5, 0, 0], rightShoulder: [-20, 0, -6], rightElbow: [-20, 0, 0] }]]),
  ];
}
// A clip from poses at frames, each eased in and out.
function posed(name, frames, kind, poses) {
  const c = { name, kind, frames, fps: 12, keys: {} };
  for (const [f, pose] of poses) for (const [j, v] of Object.entries(pose)) (c.keys[j] = c.keys[j] || []).push({ f, v, ease: 'ease in-out' });
  return c;
}
// The crab's: its claws raised and snapped shut twice; a lunge, claws high then thrust level and forward, toward its
// target, as the shell dips toward its face side; its dance.
function crabClips() {
  const up = { leftShoulder: [0, 0, 40], rightShoulder: [0, 0, 40], leftWrist: [0, 0, 20], rightWrist: [0, 0, 20] }, open = { leftJaw: [0, 0, -40], rightJaw: [0, 0, -40] }, shut = { leftJaw: [0, 0, 0], rightJaw: [0, 0, 0] };
  return [
    posed('snap', 12, 'once', [[0, { leftShoulder: [0, 0, 0], rightShoulder: [0, 0, 0], ...shut }], [3, { ...up, ...open }], [5, shut], [8, open], [10, shut], [12, { leftShoulder: [0, 0, 0], rightShoulder: [0, 0, 0] }]]),
    posed('lunge', 12, 'once', [[0, { anchor: [0, 0, 0, 0, 0, 0], leftShoulder: [0, 0, 0], rightShoulder: [0, 0, 0], ...shut }], [4, { anchor: [-0.15, 0.1, 0, 0, 0, 6], ...up, ...open }],
      [7, { anchor: [0.5, -0.12, 0, 0, 0, -10], leftShoulder: [0, 0, 12], rightShoulder: [0, 0, 12], leftWrist: [0, 0, 0], rightWrist: [0, 0, 0], ...shut }],
      [12, { anchor: [0, 0, 0, 0, 0, 0], leftShoulder: [0, 0, 0], rightShoulder: [0, 0, 0], leftWrist: [0, 0, 0], rightWrist: [0, 0, 0] }]]),
    rave(),
  ];
}
// The crab's dance: claws held high and pinching, the shell shuffled side to side and bobbing up on its legs, two
// shuffles a loop.
function rave() {
  const claws = (s, w, j) => ({ leftShoulder: [0, 0, s], rightShoulder: [0, 0, s], leftWrist: [0, 0, w], rightWrist: [0, 0, w], leftJaw: [0, 0, j], rightJaw: [0, 0, j] });
  const low = { anchor: [0, 0.3, 0, 0, 0, 0], ...claws(70, 35, 0) };
  return posed('rave', 24, 'loop', [[0, low], [6, { anchor: [0.35, 0.45, 0, 0, 0, -8], ...claws(88, 48, -40) }], [12, low],
    [18, { anchor: [-0.35, 0.45, 0, 0, 0, 8], ...claws(88, 48, -40) }], [24, low]]);
}
// The cerbear's: reared upright, forepaws raised; a forepaw swipe; a roar, jaw open. Rearing turns the body nose up about
// its hind hips (the anchor moved to keep them put); the walker keeps the hind feet planted, knees bent as on all fours.
export const CERBEAR_UP = 78;
function cerbearClips() {
  const a = -CERBEAR_UP * Math.PI / 180, hy = -CERBEAR.bodyH * 0.3, hz = CERBEAR.spine[1] * 0.8;
  const hip = [hy * Math.cos(a) - hz * Math.sin(a), hy * Math.sin(a) + hz * Math.cos(a)];
  const down = { anchor: [0, 0, 0, 0, 0, 0], LFHip: [0, 0, 0], RFHip: [0, 0, 0], neck: [0, 0, 0] };
  const reared = { anchor: [0, hy - hip[0], hz - hip[1], -CERBEAR_UP, 0, 0], LFHip: [-30, 0, 10], RFHip: [-30, 0, -10], LFKnee: [40, 0, 0], RFKnee: [40, 0, 0], neck: [25, 0, 0] };
  return [
    posed('rear', 24, 'once', [[0, down], [8, reared], [16, reared], [24, down]]),
    posed('swipe', 10, 'once', [[0, { RFHip: [0, 0, 0], RFKnee: [0, 0, 0], neck: [0, 0, 0] }], [4, { RFHip: [-110, 0, -20], RFKnee: [30, 0, 0], neck: [-10, 15, 0] }],
      [6, { RFHip: [-10, 0, 25], RFKnee: [0, 0, 0], neck: [10, -15, 0] }], [10, { RFHip: [0, 0, 0], RFKnee: [0, 0, 0], neck: [0, 0, 0] }]]),
    posed('roar', 18, 'once', [[0, { neck: [0, 0, 0], jaw: [0, 0, 0] }], [5, { neck: [-25, 0, 0], jaw: [38, 0, 0] }], [13, { neck: [-20, 0, 0], jaw: [35, 0, 0] }], [18, { neck: [0, 0, 0], jaw: [0, 0, 0] }]]),
  ];
}
// The crystal rex's: a lunge bite, reared back then thrown forward and low with the jaws wide, snapped shut; a tail sweep,
// the body turned one way as the tail swings the other; a roar, head up and jaws wide, each crystal cluster's core
// pushed out of it.
function crystalRexClips() {
  const still = { anchor: [0, 0, 0, 0, 0, 0], neck: [0, 0, 0], neck2: [0, 0, 0], head: [0, 0, 0], jaw: [0, 0, 0], tail1: [0, 0, 0] };
  const tails = (a, b, c, d, e, f) => ({ tail1: [0, a, 0], tail2: [0, b, 0], tail3: [0, c, 0], tail4: [0, d, 0], tail5: [0, e, 0], tail6: [0, f, 0] });
  const flare = s => Object.fromEntries(REX_CRESTS.map(([name, out]) => [name, [0, 0, 0, s * out]]));
  const arms = (x, z) => ({ leftShoulder: [x, 0, z], rightShoulder: [x, 0, -z] });
  // The arms folded, and opened out forward with the fingers spread to grab.
  const folded = { ...arms(0, 0), leftElbow: [0, 0, 0], rightElbow: [0, 0, 0], leftWrist: [0, 0, 0], rightWrist: [0, 0, 0] };
  const reach = { ...arms(-140, 8), leftElbow: [140, 0, 0], rightElbow: [140, 0, 0], leftWrist: [-130, 0, 0], rightWrist: [-130, 0, 0] };
  return [
    posed('bite', 16, 'once', [[0, { ...still, ...folded }], [5, { anchor: [0, -0.1, -0.6, -1.5, 0, 0], neck: [-20, 0, 0], neck2: [-12, 0, 0], head: [-8, 0, 0], jaw: [20, 0, 0], tail1: [-6, 0, 0], ...arms(-60, 10), leftElbow: [60, 0, 0], rightElbow: [60, 0, 0] }],
      [9, { anchor: [0, -0.3, 1.4, 1.5, 0, 0], neck: [26, 0, 0], neck2: [18, 0, 0], head: [8, 0, 0], jaw: [48, 0, 0], tail1: [10, 0, 0], ...reach }], [11, { jaw: [0, 0, 0] }], [16, { ...still, ...folded }]]),
    posed('sweep', 18, 'once', [[0, { anchor: [0, 0, 0, 0, 0, 0], neck: [0, 0, 0], ...tails(0, 0, 0, 0, 0, 0) }], [6, { anchor: [0, 0, 0, 0, -20, 0], neck: [0, 15, 0], ...tails(24, 22, 20, 18, 14, 10) }],
      [11, { anchor: [0, 0, 0, 0, 30, 0], neck: [0, -15, 0], ...tails(-36, -34, -32, -28, -24, -18) }], [18, { anchor: [0, 0, 0, 0, 0, 0], neck: [0, 0, 0], ...tails(0, 0, 0, 0, 0, 0) }]]),
    posed('roar', 22, 'once', [[0, { ...still, ...flare(0), ...folded }], [6, { anchor: [0, -0.2, -0.3, -1.5, 0, 0], neck: [-34, 0, 0], neck2: [-24, 0, 0], head: [-16, 0, 0], jaw: [50, 0, 0], ...flare(1.0), ...arms(-80, 25), leftElbow: [80, 0, 0], rightElbow: [80, 0, 0], leftWrist: [-70, 0, 0], rightWrist: [-70, 0, 0] }],
      [12, { neck: [-32, 10, 0], ...flare(1.1) }], [16, { anchor: [0, -0.2, -0.3, -1.5, 0, 0], neck: [-34, -6, 0], jaw: [48, 0, 0], ...flare(1.0) }], [22, { ...still, ...flare(0), ...folded }]]),
  ];
}
export const STOCK_CLIPS = { body: bodyClips(), crab: crabClips(), cerbear: cerbearClips(), crystalRex: crystalRexClips(), trex: trexClips() };

// The tyrannosaur's: a lunge bite, reared back then thrown forward with the jaws wide, snapped shut; a tail sweep; a
// roar, head up and jaws wide, its tiny arms raised.
function trexClips() {
  const still = { anchor: [0, 0, 0, 0, 0, 0], neck: [0, 0, 0], neck2: [0, 0, 0], head: [0, 0, 0], jaw: [0, 0, 0], tail1: [0, 0, 0] };
  const tails = (a, b, c, d, e, f) => ({ tail1: [0, a, 0], tail2: [0, b, 0], tail3: [0, c, 0], tail4: [0, d, 0], tail5: [0, e, 0], tail6: [0, f, 0] });
  const arms = (x, z) => ({ leftShoulder: [x, 0, z], rightShoulder: [x, 0, -z] });
  return [
    posed('bite', 16, 'once', [[0, still], [5, { anchor: [0, -0.1, -0.6, -1.5, 0, 0], neck: [-20, 0, 0], neck2: [-12, 0, 0], head: [-8, 0, 0], jaw: [20, 0, 0], tail1: [-6, 0, 0] }],
      [9, { anchor: [0, -0.3, 1.4, 1.5, 0, 0], neck: [26, 0, 0], neck2: [18, 0, 0], head: [8, 0, 0], jaw: [48, 0, 0], tail1: [10, 0, 0] }], [11, { jaw: [0, 0, 0] }], [16, still]]),
    posed('sweep', 18, 'once', [[0, { anchor: [0, 0, 0, 0, 0, 0], neck: [0, 0, 0], ...tails(0, 0, 0, 0, 0, 0) }], [6, { anchor: [0, 0, 0, 0, -20, 0], neck: [0, 15, 0], ...tails(24, 22, 20, 18, 14, 10) }],
      [11, { anchor: [0, 0, 0, 0, 30, 0], neck: [0, -15, 0], ...tails(-36, -34, -32, -28, -24, -18) }], [18, { anchor: [0, 0, 0, 0, 0, 0], neck: [0, 0, 0], ...tails(0, 0, 0, 0, 0, 0) }]]),
    posed('roar', 22, 'once', [[0, { ...still, ...arms(0, 0) }], [6, { anchor: [0, -0.2, -0.3, -1.5, 0, 0], neck: [-34, 0, 0], neck2: [-24, 0, 0], head: [-16, 0, 0], jaw: [50, 0, 0], ...arms(-30, 15) }],
      [12, { neck: [-32, 10, 0] }], [16, { anchor: [0, -0.2, -0.3, -1.5, 0, 0], neck: [-34, -6, 0], jaw: [48, 0, 0] }], [22, { ...still, ...arms(0, 0) }]]),
  ];
}

// A figure that stands where it is put (her stock body): the walker's calls without a walk.
export function makeStill(body, kind) {
  const st = { x: 0, y: 0, z: 0, heading: 0, goal: 0, speed: 1, halted: true };
  const put = () => { body.root.position.set(st.x, st.y, st.z); body.root.rotation.set(0, st.heading, 0); body.root.updateMatrixWorld(true); };
  return {
    body, kind, scale: 1, legs: [], wade: 0, gait: null,
    get x() { return st.x; }, get y() { return st.y; }, get z() { return st.z; }, get heading() { return st.heading; }, get moving() { return !st.halted; }, get phase() { return 0; },
    get halted() { return st.halted; }, get settled() { return st.halted; },
    place(x, y, z, heading = 0) { Object.assign(st, { x, y, z, heading, goal: heading }); put(); },
    // Told to go by a graph it turns toward its heading and glides on at 1.4 blocks a second times the speed.
    step(dt) {
      if (st.halted) return;
      const turn = Math.atan2(Math.sin(st.goal - st.heading), Math.cos(st.goal - st.heading));
      st.heading += Math.max(-dt * 4, Math.min(dt * 4, turn));
      const v = 1.4 * st.speed * dt; st.x += Math.sin(st.heading) * v; st.z += Math.cos(st.heading) * v; put();
    },
    go(heading, speed = 1) { st.goal = heading; st.speed = Math.max(0.1, Math.min(3, speed)); st.halted = false; },
    halt() { st.halted = true; },
    shove(dx, dz) { st.x += dx; st.z += dz; put(); },
    face(heading) { st.goal = st.heading = heading; put(); },
    steer() {}, feetNow() { return []; },
    get quat() { return body.root.quaternion.clone(); }, get up() { return new THREE.Vector3(0, 1, 0); }, get falling() { return false; },
  };
}

// Clip checks for the self-test: walk on layer 0 and aim on 1 (legs walk, arms aim), aim with the left arm off (it
// follows walk), prepare sword swapped onto layer 1 (walk goes on), and look-at inside the neck's limits.
// The lowest point of a body's blocks in the world, from each box's corners.
export function lowestY(body) { body.root.updateMatrixWorld(true); return lowOf(body.solids); }
function lowOf(list) {
  let low = Infinity; const v = new THREE.Vector3();
  for (const m of list) {
    const g = m.geometry; if (!g.boundingBox) g.computeBoundingBox(); const b = g.boundingBox;
    for (let i = 0; i < 8; i++) { v.set(i & 1 ? b.max.x : b.min.x, i & 2 ? b.max.y : b.min.y, i & 4 ? b.max.z : b.min.z).applyMatrix4(m.matrixWorld); if (v.y < low) low = v.y; }
  }
  return low;
}
// A pose kept on top of the ground: the hips lifted by as much as the lowest point went under it, so a rearing beast's
// hind feet stand on the ground and no leg bends through it. The last lift is taken back first while nothing reset it.
export const GROUND_SLACK = 0.02, ANCHOR_BACK = 0.4;
export function keepAbove(body, groundY) {
  const b = body.base.position, s = body.root.scale.y || 1;
  if (body.lifted && Math.abs(b.y - body.lifted.at) < 1e-9) b.y -= body.lifted.by;
  body.lifted = null;
  const sink = groundY - lowestY(body);
  if (sink > GROUND_SLACK) { b.y += sink / s; body.root.updateMatrixWorld(true); body.lifted = { at: b.y, by: sink / s }; }
  return sink > GROUND_SLACK ? sink : 0;
}
// Every creature walking and through every clip frame, kept above the ground as the game keeps it: nothing much under
// the ground; walking, planted feet on it; in a clip, its lowest foot on it; every knee on its own side; the cerbear
// reared upright.
export function groundChecks(out) {
  const wrong = [], margin = 0.03;
  const sides = (w, kind, when) => { const s = w.kneeSides(), k = s.findIndex(v => v < 0.5); return k < 0 ? 1 : (wrong.push(kind + ' ' + when + ': knee ' + (k + 1) + ' turned over (' + s[k].toFixed(2) + ')'), 0); };
  for (const kind of ['fox', 'ferret', 'chicken', 'spider', 'crab', 'cerbear', 'crystalRex', 'trex', ...DEMON_WALKERS, ...DINO_WALKERS, ...ELDRITCH_WALKERS]) {
    const w = makeCreature(kind); if (!w) { wrong.push(kind + ' not made'); continue; }
    w.place(0, 0, 0, 0);
    let low = Infinity, up = 0;
    let flips = 0;
    for (let i = 0; i < 60; i++) { w.step(1 / 30, null); keepAbove(w.body, 0); low = Math.min(low, lowestY(w.body)); for (const f of w.feetNow()) if (f.stance) up = Math.max(up, Math.abs(f.low)); if (!flips && !sides(w, kind, 'walking')) flips++; }
    if (out) out.push(kind + ' walk: lowest ' + low.toFixed(3) + ', planted foot off ' + up.toFixed(3));
    if (low < -margin || up > margin) wrong.push(kind + ' walking: lowest ' + low.toFixed(3) + ', a planted foot ' + up.toFixed(3) + ' off the ground');
    for (const clip of STOCK_CLIPS[kind] || []) {
      w.place(0, 0, 0, 0); w.halt();
      const anim = makeAnimator(w.body); anim.play(clip, 1);
      let worst = Infinity, raw = Infinity, float = 0, bad = 0, tall = 0, over = Infinity;
      for (let f = 0; f <= clip.frames; f++) {
        w.step(0, null); anim.step(f ? 1 / (clip.fps || 12) : 0); anim.apply(); w.settle(anim.driven());
        raw = Math.min(raw, lowestY(w.body)); keepAbove(w.body, 0); worst = Math.min(worst, lowestY(w.body));
        float = Math.max(float, Math.min(...w.feetNow().map(ft => ft.low)));
        if (!bad && !sides(w, kind, clip.name + ' frame ' + f)) bad++;
        // Reared: how far the spine stands from level, and the body's middle from over its hind feet, along the way it faces.
        if (kind === 'cerbear' && clip.name === 'rear' && f === 12) {
          const e = new THREE.Euler().setFromQuaternion(w.body.base.quaternion, 'YXZ'), feet = w.feetNow().filter((ft, k) => k === 0 || k === 2);
          const mid = new THREE.Box3().setFromObject(w.body.base).getCenter(V()), foot = feet.reduce((s, ft) => s + ft.tip.z, 0) / feet.length;
          tall = -e.x * 180 / Math.PI; over = mid.z - foot;
        }
      }
      // Swipe started partway through Rear up: the body eased back level by the swipe's end.
      if (kind === 'cerbear' && clip.name === 'swipe') {
        w.place(0, 0, 0, 0); w.halt(); const two = makeAnimator(w.body), rear = (STOCK_CLIPS.cerbear || []).find(c => c.name === 'rear');
        two.play(rear, 1); for (let f = 0; f <= 10; f++) { w.step(0, null); two.step(f ? 1 / 12 : 0); two.apply(); w.settle(two.driven()); }
        const tilt = () => Math.abs(new THREE.Euler().setFromQuaternion(w.body.base.quaternion, 'YXZ').x * 180 / Math.PI), mid = tilt();
        two.play(clip, 1); let jump = 0, was = mid;
        for (let f = 0; f <= clip.frames; f++) { w.step(0, null); two.step(f ? 1 / 12 : 0); two.apply(); w.settle(two.driven()); keepAbove(w.body, 0); jump = Math.max(jump, Math.abs(tilt() - was)); was = tilt(); }
        if (out) out.push('cerbear swipe from mid rear: ' + mid.toFixed(0) + ' degrees up, ' + tilt().toFixed(1) + ' at its end, at most ' + jump.toFixed(0) + ' a frame');
        if (mid < 30 || tilt() > 1 || jump > 30) wrong.push('cerbear swipe from mid rear: ' + mid.toFixed(0) + ' up, ' + tilt().toFixed(1) + ' at the end, ' + jump.toFixed(0) + ' a frame');
      }
      if (kind === 'cerbear' && clip.name === 'rear') {
        if (out) out.push('cerbear reared: spine ' + tall.toFixed(0) + ' degrees from level, its middle ' + over.toFixed(2) + ' ahead of its hind feet');
        if (tall < 70 || Math.abs(over) > 0.45) wrong.push('cerbear reared ' + tall.toFixed(0) + ' degrees, middle ' + over.toFixed(2) + ' from its hind feet');
      }
      if (out) out.push(kind + ' ' + clip.name + ': lowest ' + worst.toFixed(3) + ' (as keyed ' + raw.toFixed(3) + '), lowest foot ' + float.toFixed(3) + ', knees ' + (bad ? 'turned over' : 'each on its own side'));
      if (worst < -margin || float > margin) wrong.push(kind + ' ' + clip.name + ' ' + worst.toFixed(3) + ' (as keyed ' + raw.toFixed(3) + '), lowest foot ' + float.toFixed(3) + ' up');
    }
  }
  return wrong;
}
export function clipChecks() {
  const wrong = [], body = makeBody(STOCK_BODY), anim = makeAnimator(body), clips = STOCK_CLIPS.body;
  const clip = n => clips.find(c => c.name === n), near = (a, b) => a && b && a.every((v, i) => Math.abs(v - b[i]) < 0.6);
  const walk = clip('walk'), aim = clip('aim'), bow = clip('prepare bow'), sword = clip('prepare sword');
  const run = () => { for (let i = 0; i < 9; i++) { anim.step(1 / 12); anim.apply(); } };
  const on = (c, j, n) => near(body.angle(j), samplePose(c, anim.layers.get(n).t)[j]);
  const onWalk = () => on(walk, 'leftHip', 0) && on(walk, 'rightKnee', 0);
  anim.play(walk, 0); anim.play(aim, 1);
  if (drives(aim).some(n => /hip|knee|anchor/i.test(n))) wrong.push('aim drives more than its keyed joints');
  run();
  if (!onWalk()) wrong.push('legs left walk under aim');
  if (!on(aim, 'rightShoulder', 1) || !on(aim, 'leftElbow', 1)) wrong.push('arms not on aim');
  anim.play(aim, 1, { off: below(body, 'leftShoulder') });
  run();
  if (!on(walk, 'leftShoulder', 0) || !on(walk, 'leftElbow', 0)) wrong.push('the left arm off on aim not on walk');
  if (!on(aim, 'rightShoulder', 1)) wrong.push('the right arm left aim with the left one off');
  anim.play(bow, 1); run();
  if (!onWalk() || !on(bow, 'rightElbow', 1)) wrong.push('prepare bow on layer 1 over walk');
  anim.play(sword, 1); run();
  if (anim.layers.size !== 2 || anim.layers.get(1).clip !== sword) wrong.push('prepare sword did not swap onto layer 1');
  if (!onWalk()) wrong.push('legs left walk after the swap');
  if (!on(sword, 'leftShoulder', 1)) wrong.push('arms not on prepare sword');
  // Look-at: a point up and to her left, then one far behind her (past the neck's limits).
  body.root.updateMatrixWorld(true);
  const head = body.parts.get('head').getWorldPosition(new THREE.Vector3());
  anim.look(() => head.clone().add(new THREE.Vector3(2, 1, 2)));
  anim.step(1 / 12); anim.apply();
  const n1 = body.angle('neck');
  if (!(n1[1] > 10 && n1[0] < -5)) wrong.push('look-at did not turn the neck up and left: ' + n1.map(Math.round));
  if (!onWalk()) wrong.push('look-at moved the legs');
  anim.look(() => head.clone().add(new THREE.Vector3(-0.3, 0, -3)));
  anim.step(1 / 12); anim.apply();
  const n2 = body.angle('neck'), lim = body.joints.get('neck').limits;
  if (n2.some((v, i) => v < lim[i][0] - 1e-6 || v > lim[i][1] + 1e-6) || Math.abs(Math.abs(n2[1]) - 70) > 1e-6) wrong.push('look-at behind her not held at the neck limit: ' + n2.map(Math.round));
  // Snap holds, tween eases, a once clip stays at its end, a joint left out is not driven.
  const keys = [{ f: 0, v: [0, 0, 0], ease: 'snap' }, { f: 6, v: [60, 0, 0], ease: 'linear' }];
  if (sampleTrack(keys, 3, 12, true)[0] !== 0 || Math.abs(sampleTrack(keys, 9, 12, true)[0] - 30) > 1e-9) wrong.push('snap or tween between keys');
  if (samplePose(bow, 5).rightElbow[0] !== -120) wrong.push('a once clip not held at its end');
  if ('spine' in samplePose({ ...bow, off: ['spine'] }, 0)) wrong.push('a joint left out still driven');
  anim.stop(1);
  if (anim.layers.size !== 1 || anim.layers.get(0).clip !== walk) wrong.push('stopLayer');
  return wrong.concat(overrideChecks());
}

// Override checks: a limp left arm swings more once walking starts and settles once it stops, never past its limits;
// look-at on level 2 beats an aim on 1 that keys the head, sits halfway at weight 0.5, and loses on level 0; a fade
// and Hidden.
function overrideChecks() {
  const wrong = [], V = THREE.Vector3, walk = STOCK_CLIPS.body.find(c => c.name === 'walk');
  const body = makeBody(STOCK_BODY), anim = makeAnimator(body), arm = ['leftShoulder', 'leftElbow'];
  if (anim.setJoint('leftShoulder', 'limp', { strength: 0.15, below: true }).join() !== arm.join()) wrong.push('limp below the shoulder not the whole arm');
  let speed = 0, past = false;
  // Its travel in degrees a second over a stretch, the body moved at a speed easing toward the one given.
  const travel = (secs, to) => {
    let sum = 0, last = body.angle('leftShoulder');
    for (let i = 0; i < secs * 60; i++) {
      speed += (to - speed) * 0.08; body.root.position.z += speed / 60;
      anim.step(1 / 60); anim.apply();
      const now = body.angle('leftShoulder'); sum += now.reduce((a, v, k) => a + Math.abs(v - last[k]), 0); last = now;
      for (const n of arm) { const lim = body.joints.get(n).limits; if (body.angle(n).some((v, k) => v < lim[k][0] - 1e-6 || v > lim[k][1] + 1e-6)) past = true; }
    }
    return sum / secs;
  };
  const still = travel(2, 0);
  anim.play(walk, 0);
  const walking = travel(2, 1.4);
  anim.stop(0);
  travel(2, 0);
  const after = travel(1, 0);
  if (!(walking > 20 && walking > still * 4)) wrong.push('a limp arm did not swing more walking (' + still.toFixed(1) + ' standing, ' + walking.toFixed(1) + ' walking)');
  if (!(after < walking * 0.2)) wrong.push('a limp arm did not settle after walking (' + after.toFixed(1) + ')');
  if (past) wrong.push('a limp arm past its limits');
  // Look-at against a clip on level 1 that keys the head.
  const hb = makeBody(STOCK_BODY), ha = makeAnimator(hb), held = [10, -30, 0];
  ha.play({ name: 'aim head', kind: 'loop', frames: 12, fps: 12, keys: { neck: [{ f: 0, v: held, ease: 'snap' }] } }, 1);
  hb.root.updateMatrixWorld(true);
  const at = hb.parts.get('head').getWorldPosition(new V()).add(new V(2, 0.6, 2)), go = () => { ha.step(1 / 60); ha.apply(); return hb.angle('neck'); };
  ha.look(() => at, { layer: 2 });
  const full = go(), close = (a, b) => a.every((v, k) => Math.abs(v - b[k]) < 0.5);
  if (close(full, held) || !(full[1] > 10)) wrong.push('look-at on 2 did not beat the head keys on 1: ' + full.map(Math.round));
  ha.override(['neck'], 'look', 0.5);
  const half = go();
  if (Math.abs(half[1] - (held[1] + full[1]) / 2) > 1 || Math.abs(half[0] - (held[0] + full[0]) / 2) > 1) wrong.push('look-at at weight 0.5 not halfway: ' + half.map(Math.round));
  ha.override(['neck'], 'look', 1); ha.look(() => at, { layer: 0 });
  if (!close(go(), held)) wrong.push('look-at on 0 not under the head keys on 1');
  // A Held fade halfway in a quarter of its half second; Hidden takes the arm's blocks and Animated gives them back.
  anim.setJoint('rightElbow', 'held', { fade: 0.5 }); anim.step(0.25);
  if (Math.abs(anim.overrides.get('rightElbow').w - 0.5) > 1e-6) wrong.push('a held fade not halfway in half its time');
  const blocks = () => { const out = []; body.parts.get('rightUpperArm').traverse(m => { if (m.isMesh && body.solids.includes(m)) out.push(m.visible); }); return out; };
  anim.setJoint('rightShoulder', 'hidden', { below: true });
  const gone = blocks();
  anim.setJoint('rightShoulder', 'animated', { below: true });
  if (!gone.length || gone.some(v => v) || blocks().some(v => !v)) wrong.push('hidden did not take the arm or animated did not give it back');
  return wrong;
}
