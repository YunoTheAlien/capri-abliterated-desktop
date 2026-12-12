// Pieces the creature lists are written with, shared by figure.js and demons.js. The lists are written side on as the
// 1813 and 1825 drawings were (forward, up, side); here z is forward and x the side, the left side +x.
import * as THREE from './shared/three.module.min.js';

export const at3 = (f, u, sd) => [sd, u, f];
export const bx = (size, at, colour) => ({ size: [size[2], size[1], size[0]], at: at3(...at), colour });
export const hex = (r, g, b) => '#' + [r, g, b].map(v => v.toString(16).padStart(2, '0')).join('');
export const FREE = [[-180, 180], [-180, 180], [-180, 180]], KNEE = [[0, 165], [0, 0], [0, 0]];
export const LEGCOL = [hex(255, 90, 90), hex(255, 170, 60), hex(240, 230, 70), hex(110, 220, 90), hex(70, 200, 230), hex(90, 130, 255), hex(180, 110, 255), hex(255, 110, 200)];
// A box lit by itself, and a box turned about its own middle (degrees about x and z).
export const lit = b => Object.assign(b, { glow: true });
export const turned = (b, turn) => Object.assign(b, { turn: [turn[0], 0, turn[2]] });
// A bone's box hanging down its pivot from a distance along it.
export const seg = (len, t, extra, colour, from = 0) => ({ size: [t, len + extra, t], at: [0, -(from + len / 2), 0], colour });
// A leg: a free hip, a hinged knee and, when given, a paw kept level; each bone hangs down its pivot.
export function leg(name, from, at, l1, l2, upper, lower, limb, paw) {
  const list = [
    { name: name + 'Hip', from, at, limits: FREE, limb, part: { name: name + 'Thigh', boxes: upper } },
    { name: name + 'Knee', from: name + 'Thigh', at: [0, -l1, 0], limits: KNEE, limb, part: { name: name + 'Shin', boxes: lower, tip: [0, -l2, 0] } },
  ];
  if (paw) list.push({ name: name + 'Paw', from: name + 'Shin', at: [0, -l2, 0], limits: FREE, limb, part: { name: name + 'Foot', boxes: paw, tip: [0, -0.02, 0.06] } });
  return list;
}
export const legGait = (name, rest, bend, phase, paw) => ({ hip: name + 'Hip', knee: name + 'Knee', paw: paw ? name + 'Paw' : null, rest, bend, phase });
export function eyes(b, fwd, up, side, size) {
  for (const s of [-1, 1]) {
    b([size * 0.7, size, 0.04], [fwd, up, side * s], '#fafafa');
    b([size * 0.5, size * 0.7, 0.04], [fwd + size * 0.12, up - size * 0.1, side * s + 0.012 * s], '#161218');
    b([size * 0.2, size * 0.22, 0.03], [fwd + size * 0.2, up + size * 0.18, side * s + 0.024 * s], '#ffffff');
  }
}

// A wing on curved bones: a muscled upper arm, a bent forearm with a thumb claw, four fingers fanning back from the
// wrist, skin between them and back to the flank. Folded at rest; stand and spread are poses.
const WR = Math.PI / 180, WX = s => new THREE.Vector3(s, 0, 0);
// A bone's way from its sweep (back from straight out to its side) and raise (up from level), in degrees.
const aim = (s, [sw, rs]) => new THREE.Vector3(s * Math.cos(rs * WR) * Math.cos(sw * WR), Math.sin(rs * WR), -Math.cos(rs * WR) * Math.sin(sw * WR)).normalize();
export const WING_POSES = {
  folded: { arm: [70, -30], fore: [[-80, 45], [-88, 35]], fingers: [[88, -16], [85, -24], [82, -32], [79, -40]], curl: [4, -4] },
  stand: { arm: [35, 30], fore: [[-30, 62], [-42, 52]], fingers: [[38, -58], [52, -66], [66, -72], [80, -76]], curl: [7, -3] },
  spread: { arm: [-25, 22], fore: [[-12, 12], [0, 4]], fingers: [[14, -2], [42, -6], [70, -10], [98, -12]], curl: [10, -5] },
};
const FINGERS = [[0.95, 0.75, 0.5], [0.8, 0.65, 0.45], [0.7, 0.55, 0.38], [0.55, 0.45, 0.32]];
export function wing(o) {
  const { side, s, from, at, k, bone, skin, claw } = o, n = side, abs = {}, chain = [];
  const frame = o.frame ? new THREE.Quaternion().setFromEuler(new THREE.Euler(...o.frame.map(v => v * WR), 'YXZ')) : new THREE.Quaternion();
  // Every bone: its joint, the piece it hangs from, its length, and its way in a pose.
  const add = (name, parent, len, way) => chain.push({ name, parent, len, way });
  add(n + 'Wing', null, k, P => P.arm);
  add(n + 'WingElbow', n + 'Wing', 0.65 * k, P => P.fore[0]);
  add(n + 'WingForearm', n + 'WingElbow', 0.65 * k, P => P.fore[1]);
  const FING = o.fingers || FINGERS, POSES = o.poses || WING_POSES;
  FING.forEach((ls, f) => ls.forEach((l, g) => add(n + 'WingFinger' + (f + 1) + 'abc'[g], g ? n + 'WingFinger' + (f + 1) + 'abc'[g - 1] : n + 'WingForearm', l * k,
    P => [P.fingers[f][0] + P.curl[0] * g, P.fingers[f][1] + P.curl[1] * g])));
  // Each bone's turn from its piece in a pose: the way it points against the way its piece points.
  const local = P => {
    const q = {};
    for (const b of chain) {
      abs[b.name] = new THREE.Quaternion().setFromUnitVectors(WX(s), aim(s, b.way(P)));
      q[b.name] = (b.parent ? abs[b.parent].clone().invert() : frame.clone().invert()).multiply(abs[b.name]);
    }
    return q;
  };
  const rest = local(POSES.folded), deg = q => { const e = new THREE.Euler().setFromQuaternion(q, 'YXZ'); return [e.x / WR, e.y / WR, e.z / WR]; };
  const poses = {};
  for (const name of ['stand', 'spread']) {
    const q = local(POSES[name]);
    poses[name] = Object.fromEntries(chain.map(b => [b.name, deg(rest[b.name].clone().invert().multiply(q[b.name]))]));
  }
  const part = name => name.replace(/(Wing|Elbow|Forearm)$/, m => ({ Wing: 'Humerus', Elbow: 'Forearm1', Forearm: 'Forearm2' })[m]).replace(/Finger(\d)([abc])$/, 'Finger$1$2Bone');
  const tipOf = b => [s * b.len, 0, 0];
  const joints = chain.map((b, i) => {
    const t = i === 0 ? 0.16 * k : i < 3 ? 0.11 * k : (0.065 - 0.012 * ((i - 3) % 3)) * k;
    const boxes = [{ size: [b.len + t * 0.6, t, t], at: [s * b.len / 2, 0, 0], colour: bone }];
    if (i === 0) boxes.push({ size: [0.55 * k, 0.3 * k, 0.32 * k], at: [s * 0.28 * k, 0.02 * k, 0], colour: skin }, { size: [0.4 * k, 0.2 * k, 0.24 * k], at: [s * 0.55 * k, 0.04 * k, 0.02 * k], colour: bone });
    if (i === 1) boxes.push({ size: [0.3 * k, 0.17 * k, 0.17 * k], at: [s * 0.18 * k, 0, 0], colour: skin });
    if (i === 2) boxes.push({ size: [0.06 * k, 0.2 * k, 0.06 * k], at: [s * (b.len - 0.02 * k), 0.1 * k, 0.03 * k], colour: bone },
      turned({ size: [0.05 * k, 0.12 * k, 0.05 * k], at: [s * (b.len + 0.02 * k), 0.23 * k, 0.06 * k], colour: claw }, [40, 0, 0]));
    if (i > 2 && (i - 3) % 3 === 2) boxes.push({ size: [0.09 * k, 0.05 * k, 0.05 * k], at: [s * (b.len + 0.04 * k), 0, 0], colour: claw, glow: !!o.glowTips });
    return { name: b.name, from: b.parent ? part(b.parent) : from, at: b.parent ? tipOf(chain.find(c => c.name === b.parent)) : at, base: deg(rest[b.name]),
      limits: FREE, limb: o.limb, part: { name: part(b.name), boxes, tip: tipOf(b) } };
  });
  // The skin: a panel between each two fingers and one from the last finger back along the flank to the hip, each
  // drawn in toward the wrist between the tips.
  const wrist = [part(chain[2].name), tipOf(chain[2])];
  const ray = f => [wrist, ...'abc'.split('').map(g => { const b = chain.find(c => c.name === n + 'WingFinger' + f + g); return [part(b.name), tipOf(b)]; })];
  const panels = FING.slice(1).map((_, f) => ({ a: ray(f + 1), b: ray(f + 2), pull: wrist }));
  panels.push({ a: ray(FING.length), b: [[from, at], [from, o.hip]], pull: wrist });
  return { joints, poses, web: { colour: skin, side: s, bow: o.bow ?? 0.14, scallop: o.scallop ?? 0.32, panels } };
}
