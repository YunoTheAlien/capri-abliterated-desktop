// A body of plain boxes joined where two parts meet. A joint is any point between two parts with its own turning
// limits, so more joints (fingers, toes) are only more rows in a body's list, never new code.
import * as THREE from './shared/three.module.min.js';

// Her stock body in blocks: 1.8 tall, facing +z, our own proportions. Each joint names the part it hangs from, where
// on that part it sits, the part it carries (boxes placed from the joint) and its limits in degrees about x, y and z.
const LEFT = 1, RIGHT = -1;
// Wire colours by limb: left arm red, right arm orange, left leg green, right leg blue, spine and neck white.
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
// The root is the hip block, where the anchor sits: between the hip joints and below the spine joint, never a joint
// itself. Moving or turning the anchor carries the whole body as one.
export const STOCK_BODY = {
  root: { name: 'lowerTorso', at: [0, 0.97, 0], boxes: [{ size: [0.38, 0.32, 0.22], at: [0, 0, 0], colour: 'bottom' }] },
  joints: [
    { name: 'spine', from: 'lowerTorso', at: [0, 0.16, 0], limb: LIMB.spine, limits: [[-30, 45], [-35, 35], [-20, 20]],
      part: { name: 'upperTorso', boxes: [{ size: [0.44, 0.34, 0.24], at: [0, 0.17, 0], colour: 'top' }] } },
    { name: 'neck', from: 'upperTorso', at: [0, 0.34, 0], limb: LIMB.spine, limits: [[-50, 60], [-70, 70], [-30, 30]],
      part: { name: 'head', boxes: [{ size: [0.36, 0.33, 0.34], at: [0, 0.165, 0], colour: 'skin' },
        { size: [0.38, 0.1, 0.36], at: [0, 0.31, -0.01], colour: 'hair' }, { size: [0.38, 0.22, 0.08], at: [0, 0.18, -0.15], colour: 'hair' }] } },
    arm(LEFT), arm(RIGHT), elbow(LEFT), elbow(RIGHT), hip(LEFT), hip(RIGHT), knee(LEFT), knee(RIGHT),
  ],
};
export const STOCK_COLOURS = { skin: '#f2c4b0', hair: '#ff6fb5', top: '#ff4fa3', bottom: '#3b3552', shoes: '#22202c' };

// The body made from its list: each part a pivot at its joint, its boxes hung from it. A joint may carry a rest turn
// (base, degrees) its limits count from, and a limb colour for its wire. A box colour is a key or a hex colour.
export function makeBody(spec, colours) {
  const root = new THREE.Group(), parts = new Map(), joints = new Map(), mats = new Map(), solids = [];
  const paint = Object.assign({}, STOCK_COLOURS, spec.colours, colours);
  const matFor = key => { if (!mats.has(key)) mats.set(key, new THREE.MeshLambertMaterial({ color: paint[key] || (/^#/.test(key) ? key : '#888888') })); return mats.get(key); };
  const build = (part, pivot) => {
    for (const b of part.boxes) {
      const m = new THREE.Mesh(new THREE.BoxGeometry(...b.size), matFor(b.colour));
      m.position.set(...b.at); m.userData.colour = b.colour; pivot.add(m); solids.push(m);
    }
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
      bone: new THREE.Vector3(...(spec.joints.find(k => k.from === j.part.name) || { at: out || [0, -1, 0] }).at) });
  }
  const offset = j => (j.restQ ? new THREE.Euler().setFromQuaternion(j.restQ.clone().invert().multiply(j.pivot.quaternion), 'YXZ') : j.pivot.rotation);
  return {
    root, parts, joints, base, anchor: base, standY: spec.root.at[1], diamond, size, rootName: spec.root.name,
    baseHome: base.position.clone(), handles: wires.filter(w => w.userData.joint || w.userData.anchor), solids,
    // A joint turned in degrees from its rest turn, held inside its limits; what it was set to comes back.
    turn(name, x = 0, y = 0, z = 0) {
      const j = joints.get(name); if (!j) return null;
      const v = [clamp(x, j.limits[0]), clamp(y, j.limits[1]), clamp(z, j.limits[2])];
      j.pivot.rotation.set(v[0] * R, v[1] * R, v[2] * R, 'YXZ');
      if (j.restQ) j.pivot.quaternion.premultiply(j.restQ);
      return v;
    },
    angle(name) { const j = joints.get(name); if (!j) return null; const e = offset(j); return [e.x / R, e.y / R, e.z / R]; },
    pose(set) { for (const name of joints.keys()) { const v = set[name] || [0, 0, 0]; this.turn(name, v[0], v[1], v[2]); } },
    // The skeleton drawn over the blocks, or the blocks without it.
    wire(on) { for (const w of wires) w.visible = !!on; return !!on; },
    wireShown() { return wires.length > 0 && wires[0].visible; },
    // The blocks shown or hidden, the wire left as it is.
    solid(on) { for (const m of solids) m.visible = !!on; return !!on; },
    tint(colours) { for (const [key, m] of mats) if (colours && colours[key]) m.color.set(colours[key]); },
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

// The lists below are written side on as the 1813 and 1825 drawings were (forward, up, side); here z is forward and x
// the side, the left side +x.
const at3 = (f, u, sd) => [sd, u, f];
const bx = (size, at, colour) => ({ size: [size[2], size[1], size[0]], at: at3(...at), colour });
const hex = (r, g, b) => '#' + [r, g, b].map(v => v.toString(16).padStart(2, '0')).join('');
const FREE = [[-180, 180], [-180, 180], [-180, 180]], KNEE = [[0, 165], [0, 0], [0, 0]];
const LEGCOL = [hex(255, 90, 90), hex(255, 170, 60), hex(240, 230, 70), hex(110, 220, 90), hex(70, 200, 230), hex(90, 130, 255), hex(180, 110, 255), hex(255, 110, 200)];
// A bone's box hanging down its pivot from a distance along it.
const seg = (len, t, extra, colour, from = 0) => ({ size: [t, len + extra, t], at: [0, -(from + len / 2), 0], colour });
// A leg: a free hip, a hinged knee and, when given, a paw kept level; each bone hangs down its pivot.
function leg(name, from, at, l1, l2, upper, lower, limb, paw) {
  const list = [
    { name: name + 'Hip', from, at, limits: FREE, limb, part: { name: name + 'Thigh', boxes: upper } },
    { name: name + 'Knee', from: name + 'Thigh', at: [0, -l1, 0], limits: KNEE, limb, part: { name: name + 'Shin', boxes: lower, tip: [0, -l2, 0] } },
  ];
  if (paw) list.push({ name: name + 'Paw', from: name + 'Shin', at: [0, -l2, 0], limits: FREE, limb, part: { name: name + 'Foot', boxes: paw, tip: [0, -0.02, 0.06] } });
  return list;
}
const legGait = (name, rest, bend, phase, paw) => ({ hip: name + 'Hip', knee: name + 'Knee', paw: paw ? name + 'Paw' : null, rest, bend, phase });
function eyes(b, fwd, up, side, size) {
  for (const s of [-1, 1]) {
    b([size * 0.7, size, 0.04], [fwd, up, side * s], '#fafafa');
    b([size * 0.5, size * 0.7, 0.04], [fwd + size * 0.12, up - size * 0.1, side * s + 0.012 * s], '#161218');
    b([size * 0.2, size * 0.22, 0.03], [fwd + size * 0.2, up + size * 0.18, side * s + 0.024 * s], '#ffffff');
  }
}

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
  return { scale: 0.3, body: { root: { name: 'body', at: [0, 1.05, 0], anchor: at3(-0.55, 0.2, 0), boxes }, joints, wireSize: 0.1 },
    gait: { period: 1, duty: 0.5, stride: 0.9, lift: 0.55, bob: { amp: 0.06, cycles: 2 }, legs, moves: [] } };
}

// Four legs (the fox and the ferret of 1825): feet LH 0, LF .25, RH .5, RF .75, front knees forward, hind back.
const FOX = { kind: 'fox', bodyY: 0.62, spine: [0.32, -0.32], stride: 0.42, duty: 0.62, lift: 0.16, legZ: 0.22, l1: 0.24, l2: 0.24, period: 0.7, scale: 0.6,
  body: hex(232, 120, 44), cream: hex(250, 244, 234), sock: hex(48, 36, 40), headS: 0.66, bodyH: 0.6, bodyW: 0.64, tail: [[-0.3, 0.12], [-0.3, 0.2], [-0.18, 0.26]], tailW: [0.26, 0.34, 0.3] };
const FERRET = { kind: 'ferret', bodyY: 0.45, spine: [0.5, 0, -0.5], stride: 0.32, duty: 0.6, lift: 0.12, legZ: 0.18, l1: 0.18, l2: 0.18, period: 0.6, scale: 0.5,
  body: hex(150, 112, 80), cream: hex(244, 232, 206), sock: hex(70, 50, 38), headS: 0.5, bodyH: 0.46, bodyW: 0.5, tail: [[-0.3, 0], [-0.28, 0.04], [-0.22, 0.08]], tailW: [0.2, 0.22, 0.18] };
function fourLegs(A) {
  const bw = A.bodyW, bh = A.bodyH, hs = A.headS, sp = A.spine, wire = '#f0f0f0';
  const trunk = (from, to, list) => {
    const mid = (from + to) / 2, len = Math.abs(from - to) + bw * (sp.length > 2 ? 0.45 : 0.9);
    list.push(bx([len, bh, bw], [mid, 0, 0], A.body), bx([len * 0.9, bh * 0.3, bw * 0.86], [mid, -bh * 0.36, 0], A.cream));
    return list;
  };
  const front = trunk(sp[0], sp[1], [bx([bw * 0.5, bh * 0.85, bw * 0.9], [sp[0] + 0.14, 0.02, 0], A.cream)]);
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
  if (A.kind === 'fox') {
    b([hs * 0.3, hs * 0.3, hs * 0.42], [hs * 0.52, -hs * 0.16, 0], A.cream);
    for (const s of [-1, 1]) {
      b([hs * 0.5, hs * 0.36, hs * 0.14], [0, -hs * 0.22, s * hs * 0.52], A.cream);
      b([hs * 0.14, hs * 0.34, hs * 0.26], [0, hs * 0.55, s * hs * 0.3], A.body);
      b([hs * 0.15, hs * 0.1, hs * 0.2], [0, hs * 0.75, s * hs * 0.3], A.sock);
      b([hs * 0.04, hs * 0.22, hs * 0.14], [hs * 0.06, hs * 0.55, s * hs * 0.3], A.cream);
    }
    b([hs * 0.06, hs * 0.1, hs * 0.12], [hs * 0.68, -hs * 0.08, 0], hex(30, 24, 26));
  } else {
    b([hs * 0.3, hs * 0.4, hs * 0.6], [hs * 0.4, -hs * 0.12, 0], A.cream);
    for (const s of [-1, 1]) {
      b([hs * 0.4, hs * 0.22, hs * 0.2], [hs * 0.12, hs * 0.06, s * hs * 0.42], A.sock);
      b([hs * 0.12, hs * 0.16, hs * 0.18], [0, hs * 0.46, s * hs * 0.34], A.cream);
    }
    b([hs * 0.06, hs * 0.1, hs * 0.12], [hs * 0.57, -hs * 0.06, 0], hex(210, 120, 130));
  }
  eyes(b, hs * 0.3, hs * 0.08, hs * 0.5, hs * 0.26);
  joints.push({ name: 'neck', from: 'body', at: at3(sp[0] + 0.12, bh * 0.35, 0), limits: [[-30, 30], [-40, 40], [-20, 20]], limb: wire, part: { name: 'head', boxes: head } });
  moves.push({ joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  // The tail: a chain along each step, each piece turned from the last by its rest turn and wagging a little later.
  let from = hind, at = at3(sp[sp.length - 1] - hindAt, 0, 0), was = 0;
  A.tail.forEach(([sx, sy], i) => {
    const len = Math.hypot(sx, sy), tilt = Math.atan2(sy, -sx) * 180 / Math.PI, w = A.tailW[i], name = 'tail' + (i + 1);
    const colour = i < A.tail.length - 1 ? A.body : A.kind === 'fox' ? A.cream : A.sock;
    joints.push({ name, from, at, base: [tilt - was, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: wire,
      part: { name: name + 'Piece', boxes: [{ size: [w, w, len + w * 0.6], at: [0, 0, -len / 2], colour }], tip: [0, 0, -len] } });
    moves.push({ joint: name, axis: 1, amp: 12, cycles: 1, phase: -i * 0.9 });
    from = name + 'Piece'; at = [0, 0, -len]; was = tilt;
  });
  const PH = { LH: 0, LF: 0.25, RH: 0.5, RF: 0.75 };
  Object.keys(PH).forEach((k, i) => {
    const isFront = k[1] === 'F', side = k[0] === 'L' ? 1 : -1, x = (isFront ? sp[0] : sp[sp.length - 1]) * 0.8;
    joints.push(...leg(k, isFront ? 'body' : hind, at3(x - (isFront ? 0 : hindAt), -bh * 0.3, A.legZ * side), A.l1, A.l2,
      [seg(A.l1, 0.17, 0.08, A.body)], [seg(A.l2, 0.15, 0.06, A.sock)], LEGCOL[i], [bx([0.2, 0.08, 0.17], [0.03, -0.01, 0], A.sock)]));
    legs.push(legGait(k, at3(x, 0.05, A.legZ * side), at3(isFront ? 1 : -1, 0.1, 0), PH[k], true));
  });
  return { scale: A.scale, body: { root: { name: 'body', at: [0, A.bodyY, 0], anchor: at3(sp.length > 2 ? 0.25 : 0, 0, 0), boxes: front }, joints, wireSize: 0.03 / A.scale },
    gait: { period: A.period, duty: A.duty, stride: A.stride, lift: A.lift, bob: { amp: 0.025, cycles: 2 }, legs, moves } };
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
  return { scale: 0.5, body: { root: { name: 'body', at: [0, 0.72, 0], anchor: [0, 0, 0], boxes }, joints, wireSize: 0.06 },
    gait: { period: 0.8, duty, stride, lift: 0.14, bob: { amp: 0.015, cycles: 2 }, legs,
      moves: [{ joint: 'head', slide: at3(1, 0, 0), amp: stride / duty / 2, cycles: 2, wave: 'saw' }] } };
}

export const CREATURES = { spider: spider(), chicken: chicken(), fox: fourLegs(FOX), ferret: fourLegs(FERRET) };

// The chicken's head: still against the ground for three quarters of a step, then thrust forward.
const saw = q => (q < 0.75 ? 0.5 - q : -0.25 + (q - 0.75) / 0.25 * 0.75);
const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);

// A body walked from its list. Each foot goes round its loop: on the ground for the gait's share (held where it
// landed), then lifted and carried a stride ahead; hip and knee are then solved to reach it, the knee on its bend side.
export function makeWalker(body, gait, scale = 1) {
  const root = body.root, base = body.base, R = Math.PI / 180, T = gait.period, d = gait.duty, S = gait.stride, travel = S / d;
  root.scale.setScalar(scale);
  const legs = gait.legs.map(g => {
    const hip = body.joints.get(g.hip), knee = body.joints.get(g.knee);
    return { hip, knee, kneeName: g.knee, paw: g.paw ? body.joints.get(g.paw) : null, l1: knee.home.length(), l2: knee.tip.length(),
      rest: V(...g.rest), bend: V(...g.bend).normalize(), phase: g.phase, stance: false, foot: V(), planted: V(), lift: V(), wanted: 0, over: false };
  });
  const wade = gait.wade != null ? gait.wade : Math.max(...legs.map(l => l.l1 + l.l2)) * scale;
  const reach = Math.max(...legs.map(l => l.rest.z)) + S / 2, wide = Math.max(...legs.map(l => Math.hypot(l.rest.x, l.rest.z))) * scale + 0.05;
  const look = (travel * 0.75 + reach) * scale + 0.25;
  const st = { x: 0, y: 0, z: 0, heading: 0, target: 0, goal: 0, ph: 0, moving: true, wait: 0, speed: 1, halted: false };
  const baseY = base.position.y;
  const relQ = o => { const q = new THREE.Quaternion(); for (let p = o; p && p !== root; p = p.parent) q.premultiply(p.quaternion); return q; };
  const local = (x, y, z) => root.localToWorld(V(x, y, z));
  const qOf = l => (((st.ph + l.phase) % 1) + 1) % 1;
  const wave = (m, ph) => (m.wave === 'saw' ? saw(((m.cycles * ph + (m.phase || 0) / (2 * Math.PI)) % 1 + 1) % 1) : Math.sin(2 * Math.PI * m.cycles * ph + (m.phase || 0)));
  function pose() {
    root.position.set(st.x, st.y, st.z); root.rotation.set(0, st.heading, 0);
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
    const perp = l.bend.clone().addScaledVector(dir, -l.bend.dot(dir));
    if (perp.lengthSq() < 1e-8) perp.set(0, 0, 1).addScaledVector(dir, -dir.z);
    perp.normalize();
    const K = H.clone().addScaledVector(dir, a).addScaledVector(perp, h), u = K.clone().sub(H).normalize();
    const w = H.clone().addScaledVector(dir, dist).sub(K).normalize();
    const x = V().crossVectors(perp, dir).normalize(), y = u.clone().negate(), z = V().crossVectors(x, y);
    const want = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, y, z));
    l.hip.pivot.quaternion.copy(relQ(l.hip.pivot.parent).invert().multiply(want));
    l.wanted = Math.acos(Math.max(-1, Math.min(1, u.dot(w)))) / R;
    body.turn(l.kneeName, l.wanted, 0, 0);
    if (l.paw) l.paw.pivot.quaternion.copy(relQ(l.paw.pivot.parent).invert());
  }
  // Before each step: the way ahead read for water past its legs (or a wall or a drop, which read as deep); if it is
  // deep, the nearest turn either side that is not, back toward where it was going; none, it stands.
  function steer(depthAt) {
    if (!depthAt) return;
    const deep = hd => {
      for (let k = 1; k <= 6; k++) for (const sd of [-wide, -wide / 2, 0, wide / 2, wide]) {
        const along = look * k / 6, px = st.x + Math.sin(hd) * along + Math.cos(hd) * sd, pz = st.z + Math.cos(hd) * along - Math.sin(hd) * sd;
        if (depthAt(px, pz, st.y) > wade) return true;
      }
      return false;
    };
    for (const turn of [0, 45, -45, 90, -90, 135, -135, 180]) if (!deep(st.goal + turn * R)) { st.target = st.goal + turn * R; st.moving = true; return; }
    st.moving = false;
  }
  function feet() {
    for (const l of legs) {
      const q = qOf(l), stance = q < d;
      if (stance) {
        if (!l.stance) l.planted.copy(local(l.rest.x, l.rest.y, l.rest.z + S * (0.5 - q / d)));
        l.foot.copy(l.planted);
      } else {
        if (l.stance) l.lift.copy(l.foot);
        const t = (q - d) / (1 - d), e = 0.5 - 0.5 * Math.cos(Math.PI * t);
        l.foot.copy(l.lift).lerp(local(l.rest.x, l.rest.y, l.rest.z + S / 2 + (1 - q) * travel), e);
        l.foot.y += gait.lift * scale * Math.sin(Math.PI * t);
      }
      l.stance = stance; solve(l);
    }
    root.updateMatrixWorld(true);
  }
  return {
    body, gait, scale, legs, wade, kind: gait.kind,
    get x() { return st.x; }, get z() { return st.z; }, get heading() { return st.heading; }, get moving() { return st.moving; }, get phase() { return st.ph; },
    // Set down at a point and heading, each foot where its loop puts it.
    place(x, y, z, heading = 0) {
      Object.assign(st, { x, y, z, heading, target: heading, goal: heading, moving: true, wait: 0 });
      pose();
      for (const l of legs) {
        const q = qOf(l);
        l.stance = q < d;
        if (l.stance) l.planted.copy(local(l.rest.x, l.rest.y, l.rest.z + S * (0.5 - q / d)));
        else l.lift.copy(local(l.rest.x, l.rest.y, l.rest.z - S / 2 - (q - d) * travel));
      }
      feet();
    },
    step(dt, depthAt) {
      if (st.halted) st.moving = false;
      else if (st.moving) {
        const was = st.ph; st.ph += dt * st.speed / T;
        if (Math.floor(st.ph * 2) !== Math.floor(was * 2)) steer(depthAt);
      } else if ((st.wait += dt) >= T / 2) { st.wait = 0; steer(depthAt); }
      const turn = Math.atan2(Math.sin(st.target - st.heading), Math.cos(st.target - st.heading)), most = dt * 2 * Math.PI / T;
      st.heading += Math.max(-most, Math.min(most, turn));
      if (st.moving) { const v = travel * scale / T * dt * st.speed; st.x += Math.sin(st.heading) * v; st.z += Math.cos(st.heading) * v; }
      pose();
      if (st.moving) feet();
    },
    steer,
    // Told where to go by a graph: a heading and a speed (1 its own pace), stopped where it stands, or turned on the spot.
    go(heading, speed = 1) { st.goal = heading; st.speed = Math.max(0.1, Math.min(3, speed)); if (st.halted) { st.halted = false; st.target = heading; st.moving = true; } },
    halt() { st.halted = true; st.moving = false; },
    face(heading) { st.goal = st.target = heading; },
    get halted() { return st.halted; }, get y() { return st.y; },
    // Stopped and turned as far as it was told: a step changes nothing on it.
    get settled() { return st.halted && Math.abs(Math.atan2(Math.sin(st.target - st.heading), Math.cos(st.target - st.heading))) < 1e-4; },
    // Each foot: where it is meant to be, where its tip is, on the ground or not, the knee angle wanted.
    feetNow() {
      return legs.map(l => ({ at: l.foot.clone(), tip: l.knee.pivot.localToWorld(l.knee.tip.clone()), knee: l.knee.pivot.getWorldPosition(V()),
        hip: l.hip.pivot.getWorldPosition(V()), stance: l.stance, wanted: l.wanted, over: l.over, limits: l.knee.limits[0], phase: l.phase }));
    },
  };
}

export function makeCreature(kind) {
  const c = CREATURES[kind]; if (!c) return null;
  const w = makeWalker(makeBody(c.body), c.gait, c.scale); w.kind = kind; return w;
}

// The page's self-test checks: two loops each with stance feet held and knees inside their limits, the spider's two
// groups, the anchor carrying every part, knee sides, the chicken's head, and the water rule.
export function figureChecks() {
  const wrong = [];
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
        if (f.stance && held[k]) { drift = Math.max(drift, f.tip.distanceTo(f.at)); high = Math.max(high, Math.abs(f.at.y - w.legs[k].rest.y * s)); }
        held[k] = f.stance;
        if (f.wanted < f.limits[0] || f.wanted > f.limits[1]) outside = kind + ' knee ' + (k + 1) + ' wanted ' + f.wanted.toFixed(0);
        if (f.over) over++;
        // Knee side: spider knees above the hip-foot line, the rest forward (front) or back (hind and chicken).
        const mid = f.hip.clone().add(f.tip).multiplyScalar(0.5), off = f.knee.clone().sub(mid);
        const wantSide = kind === 'spider' ? off.y > 0 : w.legs[k].bend.z > 0 ? off.dot(fwd) > 0 : off.dot(fwd) < 0;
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
    const depthAt = (x, z) => (inPool(x, z) ? 3 : z > 0.6 * u && z < u ? w.wade * 0.5 : 0);
    w.place(0, 0, 0, 0);
    let wet = 0, waded = false, stood = 0;
    for (let i = 0; i < 2400 && w.z < 4.5 * u; i++) {
      w.step(T / 60, depthAt);
      if (!w.moving) stood++;
      if (w.z > 0.8 * u && w.z < 0.9 * u && Math.abs(w.x) < 0.3 * u) waded = true;
      for (const f of w.feetNow()) if (inPool(f.tip.x, f.tip.z)) wet++;
      if (inPool(w.x, w.z)) wet++;
    }
    if (!waded) wrong.push(kind + ': did not wade the shallow strip');
    if (wet) wrong.push(kind + ': stepped into the deep pool ' + wet + ' times');
    if (w.z < 4.5 * u) wrong.push(kind + ': did not get past the pool (' + w.x.toFixed(2) + ', ' + w.z.toFixed(2) + ')' + (stood ? ', stood ' + stood : ''));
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
// A track at a frame: held at a snap key until the next, eased between tween keys; a loop wraps to its first key.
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
  if (a.ease === 'snap' || bf - af < 1e-9) return a.v.slice();
  const t = (EASES[a.ease] || EASES['ease in-out'])((f - af) / (bf - af));
  return a.v.map((v, n) => v + ((b.v[n] != null ? b.v[n] : v) - v) * t);
}
// A clip's pose at a time in seconds: every driven joint, the anchor as [x, y, z, turn x, y, z].
export function samplePose(clip, seconds) {
  const out = {}, frames = clip.frames || 12, f = seconds * (clip.fps || 12), loop = clip.kind !== 'once';
  for (const name of drives(clip)) { const v = sampleTrack(clip.keys[name], f, frames, loop); if (v) out[name] = v; }
  return out;
}

// Layers are numbered levels: a clip plays on each, a higher level wins on a joint both drive, and the joints a level
// has off fall to the levels below. Look-at and the joint overrides (Limp, Held, Hidden) sit on a level too (the top
// one unless given), each with a weight 0 to 1 blended over what is under it, faded toward its target over a time.
export function makeAnimator(body) {
  const layers = new Map(), overrides = new Map();
  let look = null, dt = 1 / 60, stepped = false;
  const anchorHome = body.base.position.clone(), R = Math.PI / 180, D = 180 / Math.PI;
  const near = (a, b) => a && b && a.every((v, i) => Math.abs(v - b[i]) < 1e-6);
  const mix = (a, b, w) => a.map((v, i) => v + (b[i] - v) * w);
  // What a joint was under an override: what the levels below gave it this frame, or, if none wrote it since the
  // override did, what it was before the override.
  const under = (o, name) => { const now = body.angle(name); if (o.mine[name] && near(now, o.mine[name])) return o.base[name]; o.base[name] = now; return now; };
  const put = (o, name, v) => { o.mine[name] = body.turn(name, v[0], v[1], v[2]); };
  const fade = (o, s) => { o.rate = s > 0 ? 1 / s : Infinity; };
  const toward = o => { if (o.w !== o.to) o.w = o.w < o.to ? Math.min(o.to, o.w + o.rate * dt) : Math.max(o.to, o.w - o.rate * dt); };
  const blocks = (name, on) => { const j = body.joints.get(name); body.parts.get(j.part).traverse(m => { if (m.isMesh && body.solids.includes(m)) m.visible = on; }); };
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
    const vel = P.clone().sub(o.p).divideScalar(dt), acc = vel.clone().sub(o.pv).divideScalar(dt).clampLength(0, 40);
    o.p.copy(P); o.pv.copy(vel);
    const g = new THREE.Vector3(0, -9.8, 0).sub(acc), s = Math.max(0, Math.min(1, o.strength));
    const alpha = o.d.clone().cross(g).divideScalar(L).add(o.d.clone().cross(anim).multiplyScalar(400 * s * s));
    o.om.addScaledVector(alpha, dt).multiplyScalar(Math.exp(-(1.2 + 8 * s) * dt));
    o.om.addScaledVector(o.d, -o.om.dot(o.d));
    const a = o.om.length() * dt; if (a > 1e-9) o.d.applyAxisAngle(o.om.clone().normalize(), a).normalize();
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
    play(clip, layer = 0, opts = {}) { const n = Number.isInteger(layer) && layer >= 0 ? layer : 0; layers.set(n, { clip, t: 0, off: new Set(opts.off || []) }); return n; },
    stop(layer) { return layers.delete(layer); },
    // The head turned toward fn() at a level (the top unless given); null lets it go (faded out if it fades).
    look(fn, opts = {}) {
      if (!fn) { if (look && look.rate !== Infinity && look.w > 0) look.to = 0; else look = null; return false; }
      const level = Number.isInteger(opts.layer) && opts.layer >= 0 ? opts.layer : Infinity;
      look = { fn, level, w: look ? look.w : opts.fade > 0 ? 0 : 1, to: 1, mine: {}, base: {} }; fade(look, opts.fade);
      return true;
    },
    looking() { return !!look; },
    // A joint (or it and every joint below it) Animated, Limp, Held or Hidden; the joints set come back.
    setJoint(name, mode, opts = {}) {
      if (!body.joints.has(name) || !['animated', 'limp', 'held', 'hidden'].includes(mode)) return [];
      const names = opts.below ? below(body, name) : [name];
      for (const n of names) {
        const o = overrides.get(n);
        if (mode === 'animated') { if (!o) continue; if (o.mode === 'hidden') blocks(n, true); fade(o, opts.fade); if (o.rate === Infinity) overrides.delete(n); else o.to = 0; continue; }
        const level = Number.isInteger(opts.layer) && opts.layer >= 0 ? opts.layer : Infinity;
        const next = { mode, level, strength: opts.strength != null ? +opts.strength : 0.2, w: o && o.mode === mode ? o.w : opts.fade > 0 ? 0 : 1, to: 1, mine: {}, base: {} };
        fade(next, opts.fade);
        if (mode === 'held') next.held = body.angle(n);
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
    step(s) {
      dt = s > 0 ? s : dt; stepped = s > 0;
      for (const l of layers.values()) l.t += s;
      if (look) { toward(look); if (look.to === 0 && look.w === 0) look = null; }
      for (const [n, o] of overrides) { toward(o); if (o.to === 0 && o.w === 0) { if (o.mode === 'hidden') blocks(n, true); overrides.delete(n); } }
    },
    // The pose of the clips alone, every level from the lowest up.
    pose() {
      const out = {};
      for (const n of [...layers.keys()].sort((a, b) => a - b)) {
        const l = layers.get(n);
        for (const [j, v] of Object.entries(samplePose(l.clip, l.t))) if (!l.off.has(j)) out[j] = v;
      }
      return out;
    },
    // Every level from the lowest up: its clip, then its look-at, then its overrides; what nothing drives is left as
    // it is (a walker's legs).
    apply() {
      const levels = new Set(layers.keys());
      if (look) levels.add(look.level);
      for (const o of overrides.values()) levels.add(o.level);
      for (const n of [...levels].sort((a, b) => a - b)) {
        const l = layers.get(n);
        if (l) for (const [name, v] of Object.entries(samplePose(l.clip, l.t))) {
          if (l.off.has(name)) continue;
          if (name === 'anchor') { body.base.position.set(anchorHome.x + v[0], anchorHome.y + v[1], anchorHome.z + v[2]); body.base.rotation.set((v[3] || 0) * R, (v[4] || 0) * R, (v[5] || 0) * R, 'YXZ'); }
          else body.turn(name, v[0], v[1], v[2]);
        }
        if (look && look.level === n && look.w > 0) lookNow();
        for (const name of body.joints.keys()) {
          const o = overrides.get(name);
          if (!o || o.level !== n || o.w <= 0) continue;
          if (o.mode === 'held') put(o, name, mix(under(o, name), o.held, o.w));
          else if (o.mode === 'limp') limp(name, o);
        }
      }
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
    still('attack', 6, 'once', [[0, { spine: [5, 15, 0], rightShoulder: [-150, 0, -20], rightElbow: [-40, 0, 0] }], [3, { spine: [10, -20, 0], rightShoulder: [-40, 0, -10], rightElbow: [-10, 0, 0] }], [6, { spine: [5, 0, 0], rightShoulder: [-20, 0, -6], rightElbow: [-20, 0, 0] }]]),
  ];
}
export const STOCK_CLIPS = { body: bodyClips() };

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
    face(heading) { st.goal = st.heading = heading; put(); },
    steer() {}, feetNow() { return []; },
  };
}

// Clip checks for the self-test: walk on layer 0 and aim on 1 (legs walk, arms aim), aim with the left arm off (it
// follows walk), prepare sword swapped onto layer 1 (walk goes on), and look-at inside the neck's limits.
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
