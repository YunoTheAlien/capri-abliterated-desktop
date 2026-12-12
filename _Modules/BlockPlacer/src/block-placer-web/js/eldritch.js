// The eldritch creatures (Medium 25), each built from the words of the story it comes from, our own shapes and
// colours where the text says nothing. Sized against her 1.83.
import { at3, bx, hex, LEGCOL, lit, turned, seg, leg, legGait, wing as makeWing } from './bodykit.js';

const WIRE = '#f0f0f0', PIT = hex(14, 10, 12);
const addPoses = (all, one) => { for (const [k, v] of Object.entries(one)) Object.assign(all[k] = all[k] || {}, v); };
// A chain of pieces hanging from a joint, each turned from the last, waving a little later down the chain.
function chain(joints, moves, name, from, at, pieces, base, amp, phase) {
  pieces.forEach(([len, w, colour, extra], i) => {
    const j = name + 'abc'[i], list = [{ size: [w, len + w * 0.4, w], at: [0, -len / 2, 0], colour }, ...(extra || [])];
    joints.push({ name: j, from, at, base: i ? [base[0] * 0.7, 0, 0] : base, limits: [[-60, 60], [-60, 60], [-40, 40]], limb: WIRE, part: { name: j + 'Piece', boxes: list, tip: [0, -len, 0] } });
    moves.push({ joint: j, axis: 0, amp, cycles: 1, phase: phase - i * 0.8 });
    from = j + 'Piece'; at = [0, -len, 0];
  });
}

// Cthulhu: about 15 tall, of vaguely human outline, a pulpy octopus head whose face is a mass of feelers, a scaly
// rubbery body, great claws on hands and feet, long narrow wings behind, green from the sea. The star-spawn: the
// same shape about 3 tall.
const THING_FINGERS = [[1.0, 0.8, 0.55], [0.75, 0.6, 0.4]];
const THING_POSES = {
  folded: { arm: [70, -30], fore: [[-80, 45], [-88, 35]], fingers: [[88, -16], [82, -32]], curl: [4, -4] },
  stand: { arm: [35, 30], fore: [[-30, 62], [-42, 52]], fingers: [[38, -58], [66, -72]], curl: [7, -3] },
  spread: { arm: [-25, 22], fore: [[-12, 12], [0, 4]], fingers: [[20, -2], [70, -10]], curl: [10, -5] },
};
function cthulhu(scale) {
  const hide = hex(74, 104, 78), scaleC = hex(58, 84, 62), scaleM = hex(66, 94, 70), belly = hex(118, 138, 98), feel = hex(92, 124, 90), claw = hex(200, 204, 172), wingC = hex(44, 62, 50);
  const eye = hex(226, 196, 84);
  const boxes = [bx([0.7, 0.55, 0.9], [0, 0, 0], hide), bx([0.74, 0.16, 0.94], [0, -0.2, 0], scaleC)];
  const chest = [bx([0.8, 1.0, 1.2], [0, 0.5, 0], hide), bx([0.1, 0.7, 0.9], [0.4, 0.45, 0], belly), bx([0.6, 0.3, 1.3], [-0.05, 0.92, 0], scaleC)];
  // Scales: overlapping plates in rows down its front and back.
  for (let r = 0; r < 5; r++) for (let c = 0; c < 5; c++) {
    const sd = -0.36 + c * 0.18 + (r % 2) * 0.09, u = 0.16 + r * 0.16, sc = (r + c) % 2 ? scaleC : scaleM;
    if (Math.abs(sd) < 0.42) chest.push(bx([0.03, 0.16, 0.2], [0.455, u, sd], sc));
    if (Math.abs(sd) < 0.5) chest.push(bx([0.03, 0.16, 0.22], [-0.41, u + 0.05, sd * 1.2], sc));
  }
  // The head: a soft swollen mantle rising up and back from small deep eyes.
  const head = [bx([0.62, 0.5, 0.62], [0.12, 0.25, 0], hide), turned(bx([0.7, 0.6, 0.62], [-0.14, 0.58, 0], feel), [-38, 0, 0]),
    turned(bx([0.56, 0.46, 0.52], [-0.42, 0.8, 0], hide), [-55, 0, 0]), turned(bx([0.34, 0.3, 0.36], [-0.66, 0.92, 0], feel), [-65, 0, 0]),
    bx([0.2, 0.16, 0.5], [0.36, 0.38, 0], scaleC)];
  for (const s of [-1, 1]) head.push(bx([0.04, 0.1, 0.12], [0.43, 0.3, s * 0.17], PIT), bx([0.03, 0.06, 0.07], [0.45, 0.3, s * 0.17], eye));
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.25, 0), base: [18, 0, 0], limits: [[-30, 45], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'chest', boxes: chest } },
    { name: 'neck', from: 'chest', at: at3(0.12, 1.0, 0), base: [-14, 0, 0], limits: [[-40, 40], [-50, 50], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [], webs = [], poses = {};
  // The face: eight feelers hanging in two rows from under the eyes, curling forward and waving.
  [[-0.21, 0.3], [-0.07, 0.3], [0.07, 0.3], [0.21, 0.3], [-0.14, 0.16], [0, 0.16], [0.14, 0.16], [0, 0.04]].forEach(([sd, f], n) => {
    const l = n < 4 ? 1 : 0.85;
    chain(joints, moves, 'feeler' + (n + 1), 'head', at3(f + 0.1, 0.1, sd), [[0.32 * l, 0.09, feel], [0.28 * l, 0.07, feel], [0.24 * l, 0.05, hide, [{ size: [0.06, 0.05, 0.06], at: [0, -0.24 * l, 0.02], colour: belly }]]],
      [-18, 0, sd * 60], 12, n * 0.9);
  });
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], fore = [seg(0.56, 0.26, 0.08, hide), { size: [0.3, 0.2, 0.3], at: [0, -0.66, 0], colour: scaleC }];
    // Prodigious claws: four long hooked claws on each hand.
    for (const x of [-0.11, -0.04, 0.04, 0.11]) fore.push({ size: [0.05, 0.22, 0.05], at: [x, -0.84, 0.06], colour: claw }, turned({ size: [0.04, 0.14, 0.04], at: [x, -0.98, 0.12], colour: claw }, [40, 0, 0]));
    joints.push({ name: side + 'Shoulder', from: 'chest', at: at3(0.02, 0.8, s * 0.7), base: [-20, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: [{ size: [0.34, 0.34, 0.34], at: [0, 0, 0], colour: scaleC }, seg(0.6, 0.3, 0.1, hide)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.6, 0], base: [-30, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -1.05, 0] } });
    const w = makeWing({ side, s, from: 'chest', at: at3(-0.38, 0.85, s * 0.32), hip: at3(-0.42, 0.25, s * 0.34), k: 0.62, frame: [15, 0, 0], bone: scaleC, skin: wingC, claw, limb,
      fingers: THING_FINGERS, poses: THING_POSES, bow: 0.12, scallop: 0.3 });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.46, 0.16, 0.38], [0.06, -0.02, 0], scaleC)];
    for (const x of [-0.12, 0, 0.12]) foot.push(turned({ size: [0.07, 0.07, 0.24], at: [x, -0.04, 0.36], colour: claw }, [-15, 0, 0]));
    joints.push(...leg(k, 'body', at3(0, -0.2, s * 0.28), 0.55, 0.55, [seg(0.55, 0.36, 0.12, hide)], [seg(0.55, 0.3, 0.1, hide)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.08, s * 0.28), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 4, cycles: 1, phase: 0 });
  return { scale, body: { root: { name: 'body', at: [0, 1.25, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.04 }, poses,
    gait: { period: 1.4, duty: 0.6, stride: 0.6, lift: 0.2, bob: { amp: 0.03, cycles: 2 }, legs, moves } };
}

// The ghoul: about her height, two-legged but slumped forward, of a dog-like cast, rubbery grey-green skin, a long
// muzzle of teeth, pointed ears, long arms with clawed hands.
function ghoul() {
  const skin = hex(118, 124, 104), dark = hex(84, 90, 74), pale = hex(150, 152, 128), claw = hex(46, 40, 34), eye = hex(226, 220, 120);
  const boxes = [bx([0.24, 0.22, 0.36], [0, 0, 0], skin)];
  const torso = [bx([0.28, 0.58, 0.42], [0, 0.29, 0], skin), bx([0.3, 0.14, 0.56], [0, 0.56, 0], dark), bx([0.04, 0.34, 0.3], [0.14, 0.3, 0], pale)];
  for (let i = 0; i < 4; i++) torso.push(bx([0.05, 0.05, 0.05], [-0.15, 0.12 + 0.12 * i, 0], dark));
  const head = [bx([0.24, 0.24, 0.24], [0.02, 0.12, 0], skin), bx([0.24, 0.13, 0.16], [0.22, 0.07, 0], skin), bx([0.2, 0.05, 0.15], [0.2, 0.15, 0], dark),
    bx([0.04, 0.05, 0.07], [0.35, 0.11, 0], claw), bx([0.18, 0.012, 0.13], [0.24, 0.005, 0], PIT)];
  for (const s of [-1, 1]) {
    head.push(lit(bx([0.02, 0.03, 0.04], [0.14, 0.17, s * 0.075], eye)), turned(bx([0.05, 0.16, 0.07], [-0.04, 0.3, s * 0.08], skin), [-20, 0, s * 12]));
    for (const f of [0.16, 0.22, 0.28]) head.push(bx([0.014, 0.03, 0.012], [f, -0.005, s * 0.06], hex(222, 214, 190)));
  }
  const jaw = [bx([0.22, 0.04, 0.13], [0.11, -0.01, 0], pale)];
  for (const s of [-1, 1]) for (const f of [0.08, 0.14, 0.2]) jaw.push(bx([0.014, 0.025, 0.012], [f, 0.02, s * 0.05], hex(222, 214, 190)));
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.1, 0), base: [35, 0, 0], limits: [[-30, 50], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.06, 0.6, 0), base: [-38, 0, 0], limits: [[-50, 60], [-70, 70], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } },
    { name: 'jaw', from: 'head', at: at3(0.13, 0.0, 0), base: [10, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.22, 0, 0) } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], fore = [seg(0.44, 0.08, 0.03, skin), { size: [0.1, 0.12, 0.06], at: [0, -0.5, 0], colour: dark }];
    for (const x of [-0.035, 0, 0.035]) fore.push({ size: [0.022, 0.14, 0.022], at: [x, -0.62, 0.01], colour: skin }, { size: [0.018, 0.08, 0.018], at: [x, -0.73, 0.03], colour: claw });
    joints.push({ name: side + 'Shoulder', from: 'torso', at: at3(0, 0.52, s * 0.27), base: [-25, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: [seg(0.46, 0.1, 0.03, skin)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.46, 0], base: [-25, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -0.77, 0] } });
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.24, 0.05, 0.1], [0.06, -0.01, 0], dark)];
    for (const x of [-0.03, 0.03]) foot.push({ size: [0.02, 0.03, 0.05], at: [x, -0.02, 0.2], colour: claw });
    joints.push(...leg(k, 'body', at3(0, -0.08, s * 0.12), 0.46, 0.46, [seg(0.46, 0.12, 0.04, skin)], [seg(0.46, 0.09, 0.03, dark)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.03, s * 0.12), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 8, cycles: 1, phase: 0 }, { joint: 'jaw', axis: 0, amp: 6, cycles: 1, phase: 0.5 });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.92, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.03 },
    gait: { period: 0.9, duty: 0.6, stride: 0.55, lift: 0.18, bob: { amp: 0.02, cycles: 2 }, legs, moves } };
}

// The Dunwich horror: about 10 long, an egg of wriggling rope coils, grey ringed blue and purple, many thick legs half
// shutting as they step, bulging eyes all over, trunks with mouths, a half-made face on top. Unseen until powder
// falls on it (its graph's).
function dunwichHorror() {
  const grey = hex(128, 128, 136), rope = hex(100, 100, 110), ringB = hex(92, 96, 176), ringP = hex(128, 88, 168), inside = hex(70, 24, 46);
  const eyeW = hex(232, 228, 196), flesh = hex(178, 150, 126), fleshD = hex(140, 114, 98), R = Math.PI / 180;
  // The egg: blunter at the front, swelling in the middle; its half widths across and up at a place along it.
  const L = 1.5, cu = 0.1, prof = f => Math.sqrt(Math.max(0, 1 - (f / L) ** 2)) * (1 + 0.1 * f / L), rw = f => 0.8 * prof(f), ru = f => 0.7 * prof(f);
  const boxes = [];
  // Coils of rope round it, slice by slice: each coil bulging a little, the next slice's set between them.
  const at = [-1.5, -1.45, ...Array.from({ length: 16 }, (_, i) => -1.35 + i * 0.18), 1.45, 1.5];
  for (let i = 0; i < at.length; i++) {
    const f = at[i], a = rw(f) + 0.04, b = ru(f) + 0.04, n = Math.max(6, Math.round(Math.PI * (a + b) / 0.26)), bulge = 1 + 0.05 * ((i % 3) - 1);
    const ring = i % 4 === 2 ? (i % 8 === 2 ? ringB : ringP) : null;
    if (Math.abs(f) < 1.4) boxes.push(bx([0.2, 2 * b * 0.86, 2 * a * 0.86], [f, cu, 0], rope));
    for (let k = 0; k < n; k++) {
      const th = (i % 2) * Math.PI / n + 2 * Math.PI * k / n, x = a * bulge * Math.cos(th), y = b * bulge * Math.sin(th);
      const len = Math.hypot(a * Math.sin(th), b * Math.cos(th)) * 2 * Math.PI / n * 1.3;
      boxes.push(turned(bx([0.21, 0.2, len], [f, cu + y, x], ring || (k % 2 ? grey : rope)), [0, 0, Math.atan2(b * Math.cos(th), -a * Math.sin(th)) / R]));
    }
  }
  // Great bulging eyes pushing out between the coils.
  const eye = (f, deg, size) => {
    const th = deg * R, a = rw(f) + 0.1, b = ru(f) + 0.1, x = a * Math.cos(th), y = b * Math.sin(th), nx = Math.cos(th), ny = Math.sin(th);
    boxes.push(bx([size, size, size], [f, cu + y, x], eyeW), bx([size * 0.45, size * 0.45, size * 0.45], [f + 0.02, cu + y + ny * size * 0.45, x + nx * size * 0.45], PIT));
  };
  for (const [f, deg, size] of [[0.9, 20, 0.22], [0.3, 50, 0.2], [-0.4, 25, 0.24], [0.6, -30, 0.18], [-0.9, 45, 0.2], [0, -15, 0.2], [1.2, 10, 0.16]]) {
    eye(f, deg, size); eye(f - 0.12, 180 - deg + 8, size * 0.9);
  }
  for (const deg of [40, 140, 90]) eye(1.36, deg, 0.14);
  const joints = [], legs = [], moves = [];
  // The half-made face on a mound on top, turned up and forward: one side a face (brow, eye, nose, a loose mouth, no
  // chin), the other side unfinished, the ropes running across it.
  const face = [bx([0.36, 0.56, 0.66], [-0.08, 0.12, 0], fleshD), bx([0.1, 0.46, 0.56], [0.12, 0.14, 0], flesh), bx([0.12, 0.08, 0.5], [0.2, 0.36, 0], fleshD),
    bx([0.16, 0.22, 0.11], [0.24, 0.17, 0.02], flesh), bx([0.05, 0.04, 0.03], [0.32, 0.07, 0.05], PIT), bx([0.05, 0.04, 0.03], [0.32, 0.07, -0.01], PIT),
    bx([0.06, 0.06, 0.3], [0.18, -0.02, 0.02], inside), bx([0.08, 0.04, 0.32], [0.2, 0.02, 0.02], fleshD),
    bx([0.05, 0.08, 0.12], [0.18, 0.27, 0.14], eyeW), bx([0.04, 0.05, 0.05], [0.21, 0.27, 0.14], PIT), bx([0.05, 0.08, 0.12], [0.17, 0.27, -0.14], PIT)];
  for (const [u, sd, w] of [[0.32, -0.2, 0.26], [0.18, -0.2, 0.3], [0.04, -0.18, 0.26], [-0.08, -0.12, 0.4]]) face.push(bx([0.1, 0.08, w], [0.18, u, sd], rope));
  for (const b of face) { b.size = b.size.map(v => v * 1.35); b.at = b.at.map(v => v * 1.35); }
  joints.push({ name: 'face', from: 'body', at: at3(0.6, cu + ru(0.6) * 0.92, 0), base: [-30, 0, 0], limits: [[-30, 30], [-30, 30], [-20, 20]], limb: WIRE,
    part: { name: 'facePiece', boxes: face, tip: at3(0.3, 0.2, 0) } });
  moves.push({ joint: 'face', axis: 1, amp: 5, cycles: 1, phase: 0.5 });
  // Trunks big as stovepipes along each side, a mouth at each end opening and shutting.
  [0.8, 0.25, -0.3, -0.85, 1.15].forEach((f, n) => [1, -1].forEach(s => {
    const mouth = [{ size: [0.15, 0.04, 0.15], at: [0, -0.19, 0], colour: ringP }, { size: [0.09, 0.03, 0.09], at: [0, -0.21, 0], colour: inside }];
    chain(joints, moves, 'trunk' + (n + 1) + (s > 0 ? 'L' : 'R'), 'body', at3(f, cu + (n === 4 ? 0.3 : 0.2 - (n % 2) * 0.25), s * rw(f) * 0.95), [[0.24, 0.11, grey], [0.2, 0.1, rope], [0.18, 0.1, grey, mouth]],
      [0, 0, s * (n === 4 ? 130 : 100)], 14, n * 1.3 + (s > 0 ? 0 : 2));
  }));
  // Twelve short barrel legs, six a side, knees up, stepping in a wave from front to back.
  for (let i = 0; i < 12; i++) {
    const s = i < 6 ? 1 : -1, k = i % 6, f = 1.0 - k * 0.4, name = 'leg' + (i + 1);
    joints.push(...leg(name, 'body', at3(f, -0.42, s * 0.62), 0.42, 0.42, [seg(0.42, 0.3, 0.06, grey), { size: [0.34, 0.06, 0.34], at: [0, -0.22, 0], colour: ringB }],
      [seg(0.42, 0.34, 0.04, rope), { size: [0.38, 0.08, 0.38], at: [0, -0.2, 0], colour: ringP }], LEGCOL[i % 8], [{ size: [0.4, 0.1, 0.4], at: [0, -0.04, 0], colour: rope }]));
    legs.push(legGait(name, at3(f, 0.04, s * 0.92), [0, 1, 0], ((k / 6) + (s > 0 ? 0 : 0.5)) % 1, true));
  }
  return { scale: 3.4, body: { root: { name: 'body', at: [0, 1.05, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.04 },
    gait: { period: 1.6, duty: 0.7, stride: 0.4, lift: 0.18, bob: { amp: 0.04, cycles: 2 }, legs, moves } };
}

// The Dagon giant: about 14 tall, vast and loathsome, risen from the sea; of a man's outline but webbed hands and
// feet, gigantic scaly arms, a wide head with shockingly wide flabby lips and glassy bulging eyes. It wades deep.
function dagon() {
  const hide = hex(84, 104, 96), back = hex(60, 76, 72), belly = hex(170, 176, 150), scaleC = hex(70, 90, 82), lip = hex(160, 128, 126);
  const glass = hex(214, 226, 204), web = hex(110, 128, 112), nail = hex(40, 44, 40);
  const boxes = [bx([0.7, 0.55, 0.9], [0, 0, 0], hide), bx([0.74, 0.16, 0.94], [0, -0.2, 0], back)];
  const chest = [bx([0.8, 1.0, 1.2], [0, 0.5, 0], hide), bx([0.1, 0.8, 0.9], [0.4, 0.45, 0], belly), bx([0.7, 0.3, 1.3], [-0.05, 0.92, 0], back)];
  for (let r = 0; r < 5; r++) for (let c = 0; c < 5; c++) {
    const sd = -0.4 + c * 0.2 + (r % 2) * 0.1, u = 0.2 + r * 0.17;
    if (Math.abs(sd) < 0.55) chest.push(bx([0.03, 0.15, 0.2], [-0.41, u, sd * 1.1], (r + c) % 2 ? scaleC : back));
    if (Math.abs(sd) < 0.55) chest.push(bx([0.2, 0.15, 0.03], [0, u, Math.sign(sd || 1) * 0.605], scaleC));
  }
  // The head: wide and flat like a frog's, the eyes bulging glassy from its top corners, thick loose lips.
  const head = [bx([0.62, 0.42, 0.9], [0.16, 0.2, 0], hide), bx([0.52, 0.14, 0.82], [0.06, 0.45, 0], back), bx([0.16, 0.13, 0.94], [0.46, 0.08, 0], lip),
    bx([0.04, 0.03, 0.8], [0.54, 0.02, 0], PIT)];
  for (const s of [-1, 1]) head.push(bx([0.2, 0.22, 0.16], [0.32, 0.4, s * 0.42], glass), bx([0.04, 0.12, 0.08], [0.43, 0.4, s * 0.44], PIT));
  const jaw = [bx([0.5, 0.12, 0.86], [0.2, -0.04, 0], belly), bx([0.14, 0.12, 0.92], [0.44, 0.0, 0], lip)];
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.25, 0), base: [24, 0, 0], limits: [[-30, 45], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'chest', boxes: chest } },
    { name: 'neck', from: 'chest', at: at3(0.14, 0.98, 0), base: [-10, 0, 0], limits: [[-40, 40], [-50, 50], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } },
    { name: 'jaw', from: 'head', at: at3(0.06, 0.0, 0), base: [8, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.5, 0, 0) } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], upper = [{ size: [0.36, 0.36, 0.36], at: [0, 0, 0], colour: back }, seg(0.7, 0.32, 0.1, hide)];
    for (const y of [-0.2, -0.4, -0.6]) upper.push({ size: [0.34, 0.1, 0.34], at: [0, y, 0], colour: scaleC });
    // A webbed hand: four long fingers with skin between them to their last joints.
    const fore = [seg(0.66, 0.28, 0.08, hide), { size: [0.3, 0.12, 0.3], at: [0, -0.4, 0], colour: scaleC }, { size: [0.32, 0.18, 0.12], at: [0, -0.76, 0], colour: hide },
      { size: [0.34, 0.3, 0.03], at: [0, -0.98, 0], colour: web }];
    for (const x of [-0.13, -0.045, 0.045, 0.13]) fore.push({ size: [0.05, 0.36, 0.06], at: [x, -1.0, 0], colour: hide }, { size: [0.04, 0.06, 0.05], at: [x, -1.2, 0.01], colour: nail });
    joints.push({ name: side + 'Shoulder', from: 'chest', at: at3(0.02, 0.8, s * 0.72), base: [-15, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: upper } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.7, 0], base: [-25, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -1.22, 0] } });
    // A webbed foot: three long toes, skin between them.
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.4, 0.14, 0.4], [0.04, -0.02, 0], hide), bx([0.34, 0.03, 0.46], [0.36, -0.07, 0], web)];
    for (const x of [-0.17, 0, 0.17]) foot.push(bx([0.4, 0.07, 0.07], [0.36, -0.05, x], hide), bx([0.06, 0.05, 0.06], [0.58, -0.06, x], nail));
    joints.push(...leg(k, 'body', at3(0, -0.2, s * 0.28), 0.55, 0.55, [seg(0.55, 0.36, 0.12, hide)], [seg(0.55, 0.3, 0.1, hide)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.08, s * 0.28), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 0, amp: 4, cycles: 1, phase: 0 }, { joint: 'jaw', axis: 0, amp: 6, cycles: 1, phase: 1 });
  return { scale: 4.85, body: { root: { name: 'body', at: [0, 1.25, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.04 },
    gait: { period: 1.5, duty: 0.6, stride: 0.6, lift: 0.2, bob: { amp: 0.03, cycles: 2 }, legs, moves } };
}

// The festival flyer: tame, trained, ridden; not altogether crow, mole, buzzard, ant or vampire bat, nor a rotted man;
// it flops along half on webbed feet, half on membrane wings. About 1.4 tall, 5 across the wings.
function festivalFlyer() {
  const feather = hex(34, 32, 40), rot = hex(168, 156, 146), skin = hex(108, 84, 92), wingC = hex(64, 46, 56), snout = hex(196, 150, 150), nail = hex(36, 30, 30);
  const boxes = [bx([0.46, 0.38, 0.4], [0, 0, 0], feather), bx([0.3, 0.2, 0.42], [0.1, 0.18, 0], feather), bx([0.16, 0.2, 0.2], [-0.3, -0.02, 0], rot)];
  // An ant's waist and swollen banded hind body, patches of rotten skin over it.
  boxes.push(bx([0.5, 0.36, 0.34], [-0.62, 0.0, 0], skin), bx([0.06, 0.38, 0.36], [-0.5, 0.0, 0], feather), bx([0.06, 0.34, 0.32], [-0.7, 0.0, 0], feather),
    bx([0.2, 0.14, 0.02], [-0.6, 0.06, 0.17], rot), bx([0.16, 0.12, 0.02], [-0.66, -0.06, -0.17], rot));
  const joints = [], legs = [], moves = [], webs = [], poses = {};
  // A bare buzzard neck, a mole's head with a long fleshy snout and pin eyes, a crow's ruff behind it.
  joints.push({ name: 'neck', from: 'body', at: at3(0.22, 0.12, 0), base: [-40, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'neckPiece', boxes: [bx([0.34, 0.11, 0.11], [0.16, 0, 0], rot), bx([0.1, 0.2, 0.24], [0.0, 0, 0], feather)], tip: at3(0.32, 0, 0) } });
  const head = [bx([0.22, 0.18, 0.2], [0.08, 0.02, 0], skin), bx([0.2, 0.1, 0.12], [0.26, -0.01, 0], snout), bx([0.12, 0.07, 0.08], [0.4, -0.02, 0], snout),
    bx([0.03, 0.05, 0.06], [0.47, -0.02, 0], PIT), bx([0.16, 0.012, 0.09], [0.28, -0.065, 0], PIT)];
  for (const s of [-1, 1]) head.push(bx([0.02, 0.02, 0.01], [0.16, 0.06, s * 0.1], hex(230, 60, 40)));
  for (const s of [-1, 1]) for (const f of [0.2, 0.28, 0.36]) head.push(bx([0.012, 0.025, 0.012], [f, -0.08, s * 0.04], hex(220, 212, 190)));
  joints.push({ name: 'head', from: 'neckPiece', at: at3(0.32, 0, 0), base: [45, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'headPiece', boxes: head, tip: at3(0.5, 0, 0) } });
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    const w = makeWing({ side, s, from: 'body', at: at3(0.12, 0.14, s * 0.16), hip: at3(-0.3, -0.05, s * 0.16), k: 0.5, bone: skin, skin: wingC, claw: nail, limb, bow: 0.18, scallop: 0.36 });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.16, 0.04, 0.2], [0.08, -0.01, 0], skin), bx([0.16, 0.012, 0.24], [0.16, -0.02, 0], wingC)];
    for (const x of [-0.1, 0, 0.1]) foot.push(bx([0.2, 0.03, 0.03], [0.16, -0.015, x], skin), bx([0.03, 0.03, 0.03], [0.27, -0.015, x], nail));
    joints.push(...leg(k, 'body', at3(-0.12, -0.16, s * 0.14), 0.38, 0.4, [seg(0.38, 0.12, 0.04, feather)], [seg(0.4, 0.07, 0.03, rot)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(-0.06, 0.03, s * 0.16), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 8, cycles: 1, phase: 0 });
  return { scale: 1.1, body: { root: { name: 'body', at: [0, 0.86, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.02 }, poses,
    gait: { period: 0.8, duty: 0.6, stride: 0.4, lift: 0.14, bob: { amp: 0.05, cycles: 2 }, legs, moves } };
}

// The beast in the cave: a large ape gone pale in the dark, on all fours, hunched shoulders above its hips, knuckles
// down on its long front limbs, a flat face, its hair snow white and thin over grey skin, its eyes deep sunk and black.
function caveBeast() {
  const hair = hex(236, 234, 226), skin = hex(196, 186, 178), dark = hex(150, 140, 136);
  return { kind: 'caveBeast', bodyY: 1.0, spine: [0.38, -0.38], stride: 0.5, duty: 0.6, lift: 0.16, legZ: 0.3, l1: 0.42, l2: 0.42, frontDrop: -0.42,
    ownTrunk: true, period: 0.85, scale: 1, legT: 0.2, pawS: 1.4, body: hair, cream: skin, sock: dark, legLow: hair, headS: 0.5, bodyH: 0.7, bodyW: 0.66,
    neckAt: [0.62, 0.3], tail: [], tailW: [],
    // A fist on its knuckles: the back of the fingers on the ground, the hand above them.
    frontPaw: p => [bx([0.12 * p, 0.1 * p, 0.16 * p], [0, 0.02, 0], skin), bx([0.08 * p, 0.05 * p, 0.17 * p], [0.05 * p, -0.03 * p, 0], dark)],
    head(b) {
      const hs = 0.5;
      b([hs * 0.08, hs * 0.66, hs * 0.76], [hs * 0.44, -hs * 0.08, 0], skin); b([hs * 0.2, hs * 0.14, hs * 0.94], [hs * 0.46, hs * 0.22, 0], hair);
      b([hs * 0.1, hs * 0.26, hs * 0.56], [hs * 0.5, -hs * 0.26, 0], skin); b([hs * 0.03, hs * 0.03, hs * 0.32], [hs * 0.56, -hs * 0.3, 0], PIT);
      b([hs * 0.03, hs * 0.05, hs * 0.05], [hs * 0.56, -hs * 0.12, hs * 0.07], PIT); b([hs * 0.03, hs * 0.05, hs * 0.05], [hs * 0.56, -hs * 0.12, -hs * 0.07], PIT);
      for (const s of [-1, 1]) b([hs * 0.04, hs * 0.14, hs * 0.18], [hs * 0.49, hs * 0.06, s * hs * 0.2], PIT), b([hs * 0.12, hs * 0.2, hs * 0.08], [0, hs * 0.05, s * hs * 0.5], skin);
    },
    // The body tipped up at the front, a high hump of hair over the shoulders, a deep chest, narrow hips.
    dress(front) {
      front.push(turned(bx([0.95, 0.66, 0.62], [0.02, 0.1, 0], hair), [-18, 0, 0]), turned(bx([0.5, 0.8, 0.72], [0.36, 0.28, 0], hair), [-18, 0, 0]),
        turned(bx([0.46, 0.34, 0.66], [0.32, 0.66, 0], hair), [-18, 0, 0]), turned(bx([0.5, 0.2, 0.5], [0.15, -0.2, 0], skin), [-18, 0, 0]),
        bx([0.4, 0.5, 0.56], [-0.32, -0.08, 0], hair));
      for (let i = 0; i < 5; i++) front.push(turned(bx([0.12, 0.12 + (i % 2) * 0.06, 0.46], [0.42 - i * 0.18, 0.78 - i * 0.12, 0], hair), [-18, 0, 0]));
    },
  };
}

// Yog-Sothoth: a cluster of shining globes, their colours running like oil on water, drifting together, merging and
// parting again. No legs: it floats.
function yogSothoth() {
  const HUES = [[hex(150, 236, 255), hex(196, 170, 255), hex(236, 250, 255)], [hex(206, 160, 255), hex(255, 176, 236), hex(246, 236, 255)],
    [hex(160, 255, 220), hex(150, 210, 255), hex(236, 255, 246)], [hex(255, 214, 170), hex(255, 170, 214), hex(255, 246, 232)]];
  const joints = [], moves = [];
  // Each globe: a rounded ball of a pearl colour, its sheen another colour at the front and back, a bright spot.
  [[0, 0.5, 0, 0.5], [0.42, 0.72, 0.3, 0.36], [-0.4, 0.66, -0.28, 0.4], [0.3, 0.2, -0.4, 0.3], [-0.32, 0.26, 0.38, 0.34], [0.1, 1.05, -0.1, 0.3],
    [-0.12, 0.98, 0.34, 0.24], [0.5, 0.4, -0.05, 0.26], [-0.55, 0.45, 0.05, 0.28], [0.05, 0.12, 0.1, 0.22], [0.28, 0.95, 0.35, 0.2], [-0.3, 0.92, -0.38, 0.22]]
    .forEach(([f, u, sd, r], i) => {
      const [a, b, c] = HUES[i % 4], name = 'globe' + (i + 1);
      joints.push({ name, from: 'body', at: at3(f, u, sd), limits: [[-180, 180], [-180, 180], [-180, 180]], limb: WIRE, part: { name: name + 'Piece', boxes: [
        lit({ size: [r * 0.82, r * 0.82, r * 0.82], at: [0, 0, 0], colour: a }), lit({ size: [r, r * 0.6, r * 0.6], at: [0, 0, 0], colour: a }),
        lit({ size: [r * 0.6, r, r * 0.6], at: [0, 0, 0], colour: a }), lit({ size: [r * 0.6, r * 0.6, r], at: [0, 0, 0], colour: b }),
        lit({ size: [r * 0.22, r * 0.22, r * 0.06], at: [r * 0.16, r * 0.2, r * 0.5], colour: c })] } });
      // Drifting toward the middle and out again, so neighbours meet and part; turning to shift their colours.
      moves.push({ joint: name, slide: at3(-f, 0.5 - u, -sd), amp: 0.35, cycles: 1, phase: i * 0.9 }, { joint: name, axis: i % 3, amp: 60, cycles: 1, phase: i * 1.7 });
    });
  return { scale: 1.4, body: { root: { name: 'body', at: [0, 0.35, 0], anchor: at3(0, 0, 0), boxes: [] }, joints, wireSize: 0.02 },
    gait: { flies: true, period: 3.0, duty: 0.5, stride: 0.5, lift: 0, bob: { amp: 0.08, cycles: 1 }, legs: [], moves } };
}

// The Colour: a shimmer close to the ground of a colour like nothing else in the world, wisps of it rising and sinking,
// motes of it drifting round. What it does to the blocks it passes is its graph's. No legs: it drifts.
function colourOutOfSpace() {
  const core = hex(226, 128, 255), light = hex(246, 196, 255), deep = hex(176, 84, 236), pale = hex(255, 232, 255);
  // A haze of small pieces at different heights over the ground rather than one shape.
  const boxes = [], shades = [deep, core, light];
  for (let i = 0; i < 26; i++) {
    const a = i * 2.39, r = 0.12 + 0.6 * Math.sqrt(i / 26), w = 0.08 + 0.06 * (i % 3);
    boxes.push(lit(bx([w, w * 0.7, w], [r * Math.cos(a), 0.02 + 0.12 * ((i * 7) % 5) / 4, r * Math.sin(a)], shades[i % 3])));
  }
  const joints = [], moves = [];
  [[0.1, 0.1, 0.42, core], [-0.25, -0.15, 0.5, light], [0.35, -0.3, 0.34, deep], [-0.4, 0.3, 0.44, core], [0.3, 0.35, 0.36, light], [-0.05, -0.45, 0.4, deep],
    [0.55, 0.05, 0.3, light], [-0.55, -0.05, 0.32, core], [0.0, 0.5, 0.46, deep]].forEach(([f, sd, h, c], i) => {
    const name = 'wisp' + (i + 1);
    joints.push({ name, from: 'body', at: at3(f, 0.04, sd), limits: [[-40, 40], [-40, 40], [-40, 40]], limb: WIRE, part: { name: name + 'Piece', boxes: [
      lit({ size: [0.14, h * 0.5, 0.14], at: [0, h * 0.25, 0], colour: c }), lit({ size: [0.1, h * 0.4, 0.1], at: [0.05, h * 0.68, 0.03], colour: c }),
      lit({ size: [0.06, h * 0.3, 0.06], at: [0.02, h * 1.0, 0.07], colour: pale })], tip: [0, h * 1.15, 0] } });
    moves.push({ joint: name, axis: i % 2 ? 0 : 2, amp: 25, cycles: 1 + (i % 2), phase: i * 1.4 });
  });
  for (let i = 0; i < 6; i++) {
    const name = 'mote' + (i + 1), a = i * 1.05;
    joints.push({ name, from: 'body', at: at3(0.5 * Math.cos(a), 0.2 + 0.1 * (i % 3), 0.5 * Math.sin(a)), limits: [[-180, 180], [-180, 180], [-180, 180]], limb: WIRE,
      part: { name: name + 'Piece', boxes: [lit({ size: [0.07, 0.07, 0.07], at: [0, 0, 0], colour: i % 2 ? pale : light })] } });
    moves.push({ joint: name, slide: at3(Math.sin(a), 0.6, -Math.cos(a)), amp: 0.3, cycles: 1, phase: i });
  }
  return { scale: 1.5, body: { root: { name: 'body', at: [0, 0.12, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.02 },
    gait: { flies: true, period: 2.0, duty: 0.5, stride: 0.4, lift: 0, bob: { amp: 0.03, cycles: 2 }, legs: [], moves } };
}

// The Mi-Go: pinkish things about five feet long, crab-shelled bodies with great membrane wings on their backs, several
// pairs of jointed limbs, and where a head would be a folded ellipsoid covered with very short feelers.
function miGo() {
  const shell = hex(214, 140, 150), dark = hex(170, 96, 112), pale = hex(236, 186, 186), wingC = hex(150, 88, 110), feel = hex(244, 200, 196);
  const boxes = [bx([0.5, 0.3, 0.44], [0.12, 0, 0], shell), bx([0.44, 0.08, 0.4], [0.12, 0.17, 0], dark), bx([0.46, 0.26, 0.36], [-0.32, -0.02, 0], shell),
    bx([0.4, 0.07, 0.32], [-0.32, 0.13, 0], dark), bx([0.3, 0.2, 0.26], [-0.66, -0.04, 0], shell), bx([0.26, 0.06, 0.22], [-0.66, 0.08, 0], dark),
    bx([0.16, 0.14, 0.16], [-0.86, -0.06, 0], pale)];
  for (const f of [0.3, -0.05, -0.5]) boxes.push(bx([0.04, 0.32, 0.46], [f, 0, 0], dark));
  const joints = [], legs = [], moves = [], webs = [], poses = {};
  // The head: an ellipsoid folded in ridges like a brain, short feelers all over it, turning as it senses.
  const head = [bx([0.3, 0.24, 0.28], [0.12, 0.06, 0], pale), bx([0.24, 0.3, 0.22], [0.14, 0.08, 0], shell), bx([0.26, 0.2, 0.32], [0.1, 0.04, 0], pale),
    bx([0.04, 0.26, 0.3], [0.02, 0.08, 0], dark), bx([0.04, 0.26, 0.3], [0.2, 0.08, 0], dark)];
  for (let i = 0; i < 18; i++) {
    const a = i * 2.4, r = 0.13 + 0.02 * (i % 3), u = 0.08 + 0.12 * Math.sin(a * 0.7);
    head.push(bx([0.025, 0.07, 0.025], [0.12 + r * Math.cos(a), u + 0.08, r * Math.sin(a)], feel));
  }
  joints.push({ name: 'neck', from: 'body', at: at3(0.36, 0.06, 0), limits: [[-40, 40], [-60, 60], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } });
  moves.push({ joint: 'neck', axis: 1, amp: 15, cycles: 1, phase: 0 });
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    const w = makeWing({ side, s, from: 'body', at: at3(-0.05, 0.16, s * 0.14), hip: at3(-0.6, 0.06, s * 0.1), k: 0.5, bone: dark, skin: wingC, claw: dark, limb,
      fingers: [[0.95, 0.75, 0.5], [0.75, 0.6, 0.42], [0.55, 0.45, 0.32]], bow: 0.12, scallop: 0.2,
      poses: { folded: { arm: [80, -10], fore: [[-80, 20], [-88, 15]], fingers: [[88, -6], [84, -10], [80, -14]], curl: [3, -2] },
        stand: { arm: [35, 40], fore: [[-30, 62], [-42, 52]], fingers: [[38, -40], [60, -50], [80, -56]], curl: [7, -3] },
        spread: { arm: [-20, 18], fore: [[-12, 10], [0, 4]], fingers: [[16, -2], [50, -6], [84, -10]], curl: [10, -4] } } });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    // A pair of front limbs held up, each ending in a small pincer.
    joints.push({ name: side + 'Claw', from: 'body', at: at3(0.3, -0.06, s * 0.2), base: [-60, 0, s * 20], limits: [[-150, 90], [-40, 40], [-40, 40]], limb,
      part: { name: side + 'ClawArm', boxes: [seg(0.3, 0.06, 0.02, shell), { size: [0.05, 0.12, 0.08], at: [0, -0.34, 0.02], colour: dark }, { size: [0.03, 0.1, 0.03], at: [0, -0.36, -0.04], colour: dark }], tip: [0, -0.42, 0] } });
    moves.push({ joint: side + 'Claw', axis: 0, amp: 10, cycles: 1, phase: i * 3 });
    // Three pairs of walking legs, knees up like a crab's.
    for (let n = 0; n < 3; n++) {
      const name = side + 'Leg' + (n + 1), f = 0.12 - n * 0.32;
      joints.push(...leg(name, 'body', at3(f, -0.1, s * 0.2), 0.36, 0.42, [seg(0.36, 0.06, 0.02, shell)], [seg(0.42, 0.05, 0.02, dark), { size: [0.06, 0.06, 0.06], at: [0, -0.42, 0], colour: pale }], LEGCOL[(i + 2 * n) % 8]));
      legs.push(legGait(name, at3(f + 0.05, 0, s * 0.62), [0, 1, 0], ((n % 2 ? 0.5 : 0) + (s > 0 ? 0 : 0.5)) % 1));
    }
  });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.48, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.02 }, poses,
    gait: { period: 0.7, duty: 0.55, stride: 0.34, lift: 0.14, bob: { amp: 0.02, cycles: 2 }, legs, moves } };
}

// An Elder Thing: a dark grey barrel about 6 feet long, five bulging ridges, fan wings folded in the furrows, a
// yellowish starfish head with an eye on a tube at each point, five green arms below ending in paddles it walks on.
function elderThing() {
  const grey = hex(84, 88, 92), ridge = hex(64, 68, 72), lightG = hex(150, 154, 156), yellow = hex(210, 196, 110), red = hex(176, 70, 60), green = hex(96, 132, 92);
  const iris = hex(200, 40, 40), R = Math.PI / 180, boxes = [], joints = [], legs = [], moves = [];
  const rad = u => 0.15 + 0.38 * Math.cos(u / 0.75 * Math.PI / 2);
  // The barrel: slices swelling to the middle, a ridge bulging at five places round each.
  for (let i = 0; i < 9; i++) {
    const u = -0.72 + i * 0.18, r = rad(u);
    boxes.push(bx([r * 1.5, 0.2, r * 1.5], [0, u, 0], grey));
    for (let k = 0; k < 5; k++) { const a = k * 72 * R; boxes.push(bx([0.2, 0.2, 0.2], [r * Math.cos(a), u, r * Math.sin(a)], ridge)); }
  }
  // At the middle of each ridge the stalks of its folded arms, branching small.
  for (let k = 0; k < 5; k++) {
    const a = k * 72 * R, r = rad(0) + 0.1;
    boxes.push(bx([0.1, 0.12, 0.1], [r * Math.cos(a), 0, r * Math.sin(a)], lightG));
    for (const d of [-0.08, 0, 0.08]) boxes.push(bx([0.04, 0.2, 0.04], [(r + 0.04) * Math.cos(a), -0.12 + d, (r + 0.04) * Math.sin(a) + d], lightG));
  }
  // Fan wings folded flat in each furrow between the ridges.
  for (let k = 0; k < 5; k++) {
    const a = (k * 72 + 36) * R, name = 'fan' + (k + 1), r = rad(0) * 0.92;
    joints.push({ name, from: 'body', at: [r * Math.sin(a), 0.02, r * Math.cos(a)], base: [0, k * 72 + 36, 0], limits: [[-60, 60], [-90, 90], [-60, 60]], limb: WIRE,
      part: { name: name + 'Piece', boxes: [bx([0.04, 0.9, 0.22], [0.02, 0, 0], ridge), bx([0.05, 0.8, 0.04], [0.03, 0, 0.06], lightG), bx([0.05, 0.8, 0.04], [0.03, 0, -0.06], lightG)] } });
  }
  // The neck and the starfish head: an eye on a tube at each point, a red mouth on a tube between each two.
  boxes.push(bx([0.3, 0.16, 0.3], [0, 0.84, 0], lightG), bx([0.32, 0.03, 0.32], [0, 0.82, 0], grey));
  const head = [bx([0.3, 0.18, 0.3], [0, 0.04, 0], yellow)];
  for (let i = 0; i < 14; i++) { const a = i * 2.4, r = 0.04 + 0.1 * (i % 3) / 2; head.push(lit(bx([0.02, 0.07, 0.02], [r * Math.cos(a), 0.16, r * Math.sin(a)], [hex(120, 220, 255), hex(255, 140, 220), hex(200, 255, 140)][i % 3]))); }
  joints.push({ name: 'neck', from: 'body', at: at3(0, 0.92, 0), limits: [[-30, 30], [-180, 180], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } });
  moves.push({ joint: 'neck', axis: 1, amp: 20, cycles: 1, phase: 0 });
  for (let k = 0; k < 5; k++) {
    const pt = 'point' + (k + 1), mo = 'mouth' + (k + 1);
    joints.push({ name: pt, from: 'head', at: [0, 0.04, 0], base: [0, k * 72, 0], limits: [[-40, 40], [-40, 40], [-40, 40]], limb: WIRE, part: { name: pt + 'Piece', boxes: [
      bx([0.3, 0.12, 0.14], [0.2, 0, 0], yellow), bx([0.12, 0.04, 0.04], [0.4, 0.02, 0], yellow), bx([0.07, 0.07, 0.07], [0.48, 0.02, 0], yellow), bx([0.02, 0.04, 0.04], [0.52, 0.02, 0], iris)] } });
    joints.push({ name: mo, from: 'head', at: [0, 0.02, 0], base: [0, k * 72 + 36, 0], limits: [[-40, 40], [-40, 40], [-40, 40]], limb: WIRE, part: { name: mo + 'Piece', boxes: [
      bx([0.32, 0.04, 0.04], [0.24, -0.02, 0], red), bx([0.08, 0.08, 0.08], [0.42, -0.03, 0], red), bx([0.02, 0.05, 0.05], [0.465, -0.03, 0], PIT)] } });
    moves.push({ joint: pt, axis: 0, amp: 8, cycles: 1, phase: k * 1.2 });
  }
  // Five muscular green arms from the base, knees up, each ending in a five-veined paddle it walks on.
  for (let k = 0; k < 5; k++) {
    const a = k * 72 * R, name = 'arm' + (k + 1), x = Math.sin(a), z = Math.cos(a);
    joints.push(...leg(name, 'body', [0.15 * x, -0.82, 0.15 * z], 0.44, 0.48, [seg(0.44, 0.13, 0.04, green)], [seg(0.48, 0.08, 0.03, green)], LEGCOL[k],
      [{ size: [0.22, 0.02, 0.24], at: [0, -0.01, 0], colour: green }, { size: [0.02, 0.025, 0.24], at: [0, 0, 0], colour: grey }]));
    legs.push(legGait(name, [0.7 * x, 0.02, 0.7 * z], [0, 1, 0], (k * 2 / 5) % 1, true));
  }
  return { scale: 1, body: { root: { name: 'body', at: [0, 1.36, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.02 },
    gait: { period: 1.1, duty: 0.65, stride: 0.36, lift: 0.18, bob: { amp: 0.03, cycles: 2 }, legs, moves } };
}

// A shoggoth: a shapeless heap of bubbles of black iridescence about 15 feet across, faintly lit, eyes of green light
// forming and sinking all over its front; it pours along like a train with no legs.
function shoggoth() {
  const black = hex(22, 22, 28), black2 = hex(34, 32, 42), sheen = [hex(60, 110, 120), hex(90, 60, 120), hex(60, 110, 80)], eye = hex(150, 255, 120), eyeHot = hex(230, 255, 190);
  const boxes = [], joints = [], moves = [];
  const ball = (list, f, u, sd, r, c) => list.push(bx([r * 0.82, r * 0.82, r * 0.82], [f, u, sd], c), bx([r, r * 0.6, r * 0.6], [f, u, sd], c), bx([r * 0.6, r, r * 0.6], [f, u, sd], c), bx([r * 0.6, r * 0.6, r], [f, u, sd], c));
  // Bubbles heaped longer than wide and highest at the front, a faint sheen on some.
  for (let i = 0; i < 34; i++) {
    const a = i * 2.39, t = (i % 7) / 6, f = -1.9 + 3.9 * ((i * 0.618) % 1), sd = 1.6 * Math.cos(a) * (0.5 + 0.5 * Math.sin(i)), r = 0.7 + 0.5 * ((i * 0.37) % 1);
    const u = Math.max(0, 0.2 + 1.6 * t * (0.6 + 0.4 * (f + 2) / 4));
    ball(boxes, f, u, sd, r, i % 2 ? black : black2);
    if (i % 4 === 0) boxes.push(lit(bx([r * 0.3, r * 0.12, r * 0.04], [f + 0.1, u + r * 0.3, sd + (sd > 0 ? 1 : -1) * r * 0.42], sheen[i % 3])));
  }
  // Bubbles swelling out and sinking back, and eyes of green light pushing up through the front and going under again.
  for (let i = 0; i < 8; i++) {
    const a = i * 0.8 - 2.8, name = 'bubble' + (i + 1), f = 1.6 + 0.3 * Math.cos(i), u = 0.4 + 0.25 * i, sd = 1.2 * Math.sin(a);
    const list = []; ball(list, 0, 0, 0, 0.6, black2);
    joints.push({ name, from: 'body', at: at3(f, u, sd), limits: [[-30, 30], [-30, 30], [-30, 30]], limb: WIRE, part: { name: name + 'Piece', boxes: list } });
    moves.push({ joint: name, slide: at3(1, 0.2, sd * 0.3), amp: 0.2, cycles: 1, phase: i * 1.1 });
  }
  for (let i = 0; i < 16; i++) {
    const a = i * 2.39, name = 'eye' + (i + 1), f = 1.9 + 0.3 * Math.sin(i * 1.7), u = 0.5 + 1.6 * ((i * 0.618) % 1), sd = 1.3 * Math.sin(a);
    joints.push({ name, from: 'body', at: at3(f, u, sd), limits: [[-30, 30], [-30, 30], [-30, 30]], limb: WIRE,
      part: { name: name + 'Piece', boxes: [lit(bx([0.16, 0.22, 0.22], [0, 0, 0], eye)), lit(bx([0.04, 0.1, 0.1], [0.08, 0, 0], eyeHot))] } });
    moves.push({ joint: name, slide: at3(1, 0, 0), amp: 0.3, cycles: 1, phase: i * 0.9 });
  }
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.4, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.04 },
    gait: { period: 1.4, duty: 0.5, stride: 0.7, lift: 0, wade: 3, bob: { amp: 0.08, cycles: 1 }, legs: [], moves } };
}

// The Penguin King: blind, huge and albino, taller than a man, all white with a pink beak and feet, no eyes; it waddles.
function penguinKing() {
  const white = hex(240, 238, 234), shade = hex(214, 212, 210), pink = hex(232, 176, 170), skin = hex(240, 214, 208);
  const torso = [bx([0.6, 0.5, 0.62], [0, 0.25, 0], white), bx([0.68, 0.5, 0.7], [0.02, 0.65, 0], white), bx([0.58, 0.4, 0.6], [0, 1.05, 0], white),
    bx([0.44, 0.3, 0.46], [0, 1.36, 0], white), bx([0.04, 0.8, 0.5], [0.36, 0.6, 0], shade)];
  const head = [bx([0.36, 0.32, 0.36], [0.04, 0.12, 0], white), bx([0.24, 0.1, 0.1], [0.32, 0.08, 0], pink), bx([0.16, 0.07, 0.07], [0.5, 0.05, 0], pink),
    bx([0.06, 0.04, 0.05], [0.6, 0.03, 0], pink)];
  for (const s of [-1, 1]) head.push(bx([0.08, 0.05, 0.01], [0.12, 0.16, s * 0.18], skin));
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.06, 0), limits: [[-30, 30], [-30, 30], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.02, 1.5, 0), limits: [[-40, 40], [-60, 60], [-20, 20]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [{ joint: 'spine', axis: 2, amp: 7, cycles: 1, phase: 0 }, { joint: 'neck', axis: 1, amp: 10, cycles: 1, phase: 1 }];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    joints.push({ name: side + 'Flipper', from: 'torso', at: at3(0, 1.1, s * 0.34), base: [0, 0, s * 12], limits: [[-60, 60], [-30, 30], [-80, 80]], limb: LEGCOL[i],
      part: { name: side + 'FlipperPiece', boxes: [{ size: [0.06, 0.7, 0.22], at: [0, -0.35, 0], colour: white }, { size: [0.065, 0.2, 0.16], at: [0, -0.62, 0.02], colour: shade }], tip: [0, -0.7, 0] } });
    moves.push({ joint: side + 'Flipper', axis: 2, amp: 10, cycles: 1, phase: i * Math.PI });
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.3, 0.05, 0.18], [0.1, -0.01, 0], pink)];
    joints.push(...leg(k, 'body', at3(0, -0.02, s * 0.18), 0.24, 0.24, [seg(0.24, 0.16, 0.04, white)], [seg(0.24, 0.08, 0.02, pink)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.03, s * 0.2), at3(1, 0.1, 0), i * 0.5, true));
  });
  return { scale: 0.88, body: { root: { name: 'body', at: [0, 0.46, 0], anchor: at3(0, 0, 0), boxes: [bx([0.5, 0.2, 0.5], [0, 0, 0], white)] }, joints, wireSize: 0.02 },
    gait: { period: 0.6, duty: 0.6, stride: 0.22, lift: 0.08, bob: { amp: 0.03, cycles: 2 }, legs, moves } };
}

// A Deep One: of a man's outline, greyish green and shiny with a white belly, scales on the ridge of its back, a fish's
// head with great bulging eyes that never close, gills working at the sides of its neck, long webbed paws; it hops.
function deepOne() {
  const hide = hex(96, 120, 104), shine = hex(140, 166, 148), belly = hex(222, 228, 214), scaleC = hex(70, 90, 78), eyeW = hex(226, 230, 200), gill = hex(150, 70, 80);
  const boxes = [bx([0.24, 0.22, 0.36], [0, 0, 0], hide)];
  const torso = [bx([0.3, 0.6, 0.44], [0, 0.3, 0], hide), bx([0.04, 0.5, 0.34], [0.15, 0.3, 0], belly), bx([0.32, 0.06, 0.4], [0, 0.58, 0], shine)];
  for (let i = 0; i < 6; i++) torso.push(bx([0.08, 0.1, 0.08 + (i % 2) * 0.04], [-0.16, 0.06 + i * 0.1, 0], scaleC));
  // The fish head: long and narrow from the side, a wide lipless mouth, the eyes bulging at its sides.
  const head = [bx([0.34, 0.24, 0.24], [0.1, 0.1, 0], hide), bx([0.2, 0.18, 0.2], [0.32, 0.06, 0], hide), bx([0.08, 0.12, 0.16], [0.45, 0.04, 0], hide),
    bx([0.36, 0.015, 0.2], [0.3, -0.02, 0], PIT), bx([0.3, 0.04, 0.2], [0.14, 0.23, 0], shine)];
  for (const s of [-1, 1]) head.push(bx([0.13, 0.13, 0.08], [0.22, 0.14, s * 0.14], eyeW), bx([0.07, 0.07, 0.03], [0.24, 0.14, s * 0.19], PIT));
  const jaw = [bx([0.34, 0.06, 0.2], [0.16, -0.02, 0], belly)];
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.1, 0), base: [28, 0, 0], limits: [[-30, 50], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.04, 0.62, 0), base: [-30, 0, 0], limits: [[-50, 60], [-70, 70], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } },
    { name: 'jaw', from: 'head', at: at3(0.04, -0.02, 0), base: [6, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.34, 0, 0) } }];
  const legs = [], moves = [];
  // Gills at each side of the neck, opening and closing.
  for (const s of [-1, 1]) {
    const name = (s > 0 ? 'left' : 'right') + 'Gill';
    joints.push({ name, from: 'torso', at: at3(0.04, 0.56, s * 0.2), base: [0, 0, s * 10], limits: [[-40, 40], [-40, 40], [-40, 40]], limb: WIRE,
      part: { name: name + 'Piece', boxes: [bx([0.14, 0.14, 0.03], [0, 0, s * 0.02], gill), bx([0.12, 0.02, 0.035], [0, 0.03, s * 0.02], hide), bx([0.12, 0.02, 0.035], [0, -0.03, s * 0.02], hide)] } });
    moves.push({ joint: name, axis: 2, amp: 14, cycles: 3, phase: 0 });
  }
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], fore = [seg(0.42, 0.08, 0.03, hide), { size: [0.12, 0.1, 0.05], at: [0, -0.48, 0], colour: hide }, { size: [0.14, 0.18, 0.015], at: [0, -0.6, 0], colour: shine }];
    for (const x of [-0.05, 0, 0.05]) fore.push({ size: [0.02, 0.2, 0.02], at: [x, -0.62, 0.01], colour: hide });
    joints.push({ name: side + 'Shoulder', from: 'torso', at: at3(0, 0.52, s * 0.26), base: [-25, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: [seg(0.42, 0.1, 0.03, hide)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.42, 0], base: [-25, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -0.72, 0] } });
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.3, 0.04, 0.16], [0.1, -0.01, 0], hide), bx([0.26, 0.012, 0.22], [0.14, -0.02, 0], shine)];
    joints.push(...leg(k, 'body', at3(0, -0.08, s * 0.12), 0.44, 0.44, [seg(0.44, 0.14, 0.04, hide)], [seg(0.44, 0.1, 0.03, hide)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.03, s * 0.12), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 8, cycles: 1, phase: 0 });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.88, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.03 },
    gait: { period: 0.7, duty: 0.5, stride: 0.5, lift: 0.26, bob: { amp: 0.07, cycles: 2 }, legs, moves } };
}

// One of the Great Race: a ridged, scaly cone ten feet high, four limbs from its top: two great nippers, four red
// trumpets, a yellowish globe head with three dark eyes, stalks above and feelers below; it moves on its grey fringe.
function greatRace() {
  const cone = hex(122, 116, 100), ridge = hex(96, 90, 78), limb = hex(136, 130, 112), fringe = hex(130, 130, 136), red = hex(196, 60, 52), yellow = hex(214, 196, 110);
  const green = hex(96, 140, 90), grey = hex(150, 150, 150), flower = hex(222, 150, 196), boxes = [], joints = [], moves = [];
  // The cone: square slices narrowing upward, ridges round each.
  for (let i = 0; i < 10; i++) {
    const u = 0.1 + i * 0.29, w = 2.9 * (1 - i / 10) + 0.25;
    boxes.push(bx([w, 0.3, w], [0, u, 0], i % 2 ? cone : ridge));
    if (i % 2 === 0) for (const [f, sd] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) boxes.push(bx([0.12, 0.2, 0.12], [f * w / 2, u, sd * w / 2], ridge));
  }
  // The fringe round the base, rippling as it moves.
  for (let k = 0; k < 12; k++) {
    const a = k * 30, name = 'fringe' + (k + 1), R = Math.PI / 180;
    joints.push({ name, from: 'body', at: [1.5 * Math.sin(a * R), 0.04, 1.5 * Math.cos(a * R)], base: [0, a, 0], limits: [[-40, 40], [-40, 40], [-40, 40]], limb: WIRE,
      part: { name: name + 'Piece', boxes: [bx([0.4, 0.1, 0.8], [0.15, 0, 0], fringe)], tip: at3(0.35, 0, 0) } });
    moves.push({ joint: name, axis: 0, amp: 12, cycles: 2, phase: k * 0.8 });
  }
  // The four limbs from the apex, each a chain of thick pieces.
  const arm = (name, yaw, ends, wave) => {
    let from = 'body', at = at3(0, 3.0, 0);
    [[0.7, 0.3], [0.65, 0.28], [0.6, 0.26]].forEach(([len, w], i) => {
      const j = name + 'abc'[i], list = [bx([len + w * 0.4, w, w], [len / 2, 0, 0], limb), bx([0.06, w * 1.04, w * 1.04], [len * 0.5, 0, 0], ridge)];
      if (i === 2) list.push(...ends(len));
      joints.push({ name: j, from, at, base: i ? [12, 0, 0] : [-55, yaw, 0], limits: [[-60, 60], [-60, 60], [-60, 60]], limb: WIRE, part: { name: j + 'Piece', boxes: list, tip: at3(len, 0, 0) } });
      moves.push({ joint: j, axis: 0, amp: wave, cycles: 1, phase: i * 0.7 + yaw / 60 });
      from = j + 'Piece'; at = at3(len, 0, 0);
    });
  };
  const nippers = len => [bx([0.36, 0.14, 0.3], [len + 0.18, 0.1, 0], limb), bx([0.36, 0.1, 0.26], [len + 0.18, -0.12, 0], ridge), bx([0.08, 0.1, 0.22], [len + 0.38, 0.12, 0], ridge)];
  arm('nipperL', 90, nippers, 8); arm('nipperR', -90, nippers, 8);
  arm('trumpets', 180, len => [[0.08, 0.08], [0.08, -0.08], [-0.08, 0.08], [-0.08, -0.08]].flatMap(([u, sd]) => [bx([0.3, 0.07, 0.07], [len + 0.15, u, sd], red), bx([0.06, 0.14, 0.14], [len + 0.32, u, sd], red)]), 10);
  arm('headStalk', 0, len => {
    const g = [bx([0.6, 0.6, 0.6], [len + 0.3, 0, 0], yellow), bx([0.5, 0.7, 0.5], [len + 0.3, 0, 0], yellow), bx([0.7, 0.5, 0.5], [len + 0.3, 0, 0], yellow)];
    for (const sd of [-0.2, 0, 0.2]) g.push(bx([0.1, 0.14, 0.12], [len + 0.3 + 0.3 * Math.cos(sd * 3), 0.05, sd + 0.3 * Math.sin(sd * 3) * 0.3], PIT));
    for (const [f, sd] of [[0.15, 0.15], [0.15, -0.15], [0.45, 0.15], [0.45, -0.15]]) g.push(bx([0.04, 0.3, 0.04], [len + f, 0.45, sd], grey), bx([0.1, 0.06, 0.1], [len + f, 0.62, sd], flower));
    for (let i = 0; i < 8; i++) g.push(bx([0.03, 0.26, 0.03], [len + 0.12 + 0.06 * i, -0.42, (i % 2 ? 1 : -1) * 0.12], green));
    return g;
  }, 6);
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.0, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.04 },
    gait: { period: 1.8, duty: 0.5, stride: 0.5, lift: 0, wade: 3, bob: { amp: 0.04, cycles: 2 }, legs: [], moves } };
}

// A flying polyp: only partly of matter, half seen, a swollen polyp body with a crown of feelers, riding the winds
// with no wings; under it five round pads, the five-toed prints it leaves. Fading from sight is its graph's.
function flyingPolyp() {
  const shell = hex(178, 170, 204), core = hex(92, 82, 120), pale = hex(214, 208, 232), pad = hex(84, 76, 104), joints = [], moves = [], boxes = [];
  const R = Math.PI / 180, see = 0.42;
  // Swollen in the middle, narrow at the foot and the neck, a little bent; a dark core seen through a pale shell.
  for (let y = -0.35; y < 1.5; y += 0.15) {
    const t = (y + 0.35) / 1.8, r = 0.2 + 0.38 * Math.sin(Math.PI * Math.min(t * 1.1, 1)), x = 0.12 * Math.sin(t * Math.PI * 1.2);
    boxes.push({ ...bx([2 * r, 0.17, 2 * r], [x, y, 0], shell), see, turn: [0, Math.round(y * 100) % 2 ? 45 : 0, 0] }, bx([r * 0.9, 0.17, r * 0.9], [x, y, 0], core));
  }
  boxes.push(lit(bx([0.36, 0.05, 0.36], [0.1, 1.5, 0], pale)));
  for (let k = 0; k < 5; k++) {
    const a = k * 72 * R, at = [0.3 * Math.cos(a), -0.46, 0.3 * Math.sin(a)];
    boxes.push(bx([0.22, 0.08, 0.12], at, pad), bx([0.12, 0.08, 0.22], at, pad));
  }
  // A crown of feelers round its mouth: out and up, then drooping, each a dark core in a pale sheath, waving.
  const bends = [-120, 40, 35, 25], lens = [0.5, 0.45, 0.4, 0.35], ws = [0.12, 0.1, 0.08, 0.06];
  for (let k = 0; k < 8; k++) {
    const yaw = k * 45 + 22, name = 'feeler' + (k + 1);
    let from = name + 'RootPiece', at = [0, 0, 0];
    joints.push({ name: name + 'Root', from: 'body', at: [0.1 + 0.26 * Math.sin(yaw * R), 1.46, 0.26 * Math.cos(yaw * R)], base: [0, yaw, 0], limits: [[-90, 90], [-90, 90], [-90, 90]], limb: WIRE,
      part: { name: from, boxes: [] } });
    bends.forEach((bend, i) => {
      const j = name + 'abcd'[i], len = lens[i], w = ws[i];
      joints.push({ name: j, from, at, base: [bend, 0, 0], limits: [[-60, 60], [-60, 60], [-40, 40]], limb: WIRE, part: { name: j + 'Piece', tip: [0, -len, 0],
        boxes: [{ size: [w * 1.8, len + w, w * 1.8], at: [0, -len / 2, 0], colour: shell, see }, { size: [w * 0.7, len + w * 0.4, w * 0.7], at: [0, -len / 2, 0], colour: core }] } });
      moves.push({ joint: j, axis: 0, amp: 12 + 3 * i, cycles: 1, phase: k * 0.8 - i * 0.8 });
      from = j + 'Piece'; at = [0, -len, 0];
    });
  }
  return { scale: 1.3, body: { root: { name: 'body', at: [0, 0.9, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.03 },
    gait: { flies: true, period: 2.2, duty: 0.5, stride: 0.6, lift: 0, bob: { amp: 0.12, cycles: 1 }, legs: [], moves } };
}

// Brown Jenkin: no larger than a good rat, long brown hair and a rat's shape, but its sharp-toothed, bearded face
// evilly like a man's and its paws like tiny human hands.
function brownJenkin() {
  const fur = hex(110, 80, 56), dark = hex(74, 54, 40), face = hex(196, 160, 136), beard = hex(150, 136, 120), tooth = hex(236, 228, 206);
  return { kind: 'brownJenkin', bodyY: 0.45, spine: [0.32, -0.32], stride: 0.3, duty: 0.6, lift: 0.12, legZ: 0.16, l1: 0.17, l2: 0.17, period: 0.45, scale: 0.42,
    body: fur, cream: dark, sock: face, legLow: fur, headS: 0.42, bodyH: 0.44, bodyW: 0.4,
    tail: [[-0.3, -0.05], [-0.3, -0.03], [-0.28, 0], [-0.26, 0.02]], tailW: [0.07, 0.06, 0.05, 0.04], tailTip: face,
    // Tiny hands for front paws: a palm and four thin fingers.
    frontPaw: p => [bx([0.1 * p, 0.04 * p, 0.12 * p], [0.02 * p, -0.01, 0], face), ...[-0.045, -0.015, 0.015, 0.045].map(x => bx([0.08 * p, 0.025 * p, 0.018 * p], [0.1 * p, -0.015, x * p], face))],
    head(b) {
      const hs = 0.42;
      b([hs * 0.1, hs * 0.6, hs * 0.66], [hs * 0.44, -hs * 0.04, 0], face); b([hs * 0.12, hs * 0.12, hs * 0.2], [hs * 0.52, -hs * 0.02, 0], face);
      b([hs * 0.06, hs * 0.08, hs * 0.08], [hs * 0.5, hs * 0.14, hs * 0.14], PIT); b([hs * 0.06, hs * 0.08, hs * 0.08], [hs * 0.5, hs * 0.14, -hs * 0.14], PIT);
      b([hs * 0.04, hs * 0.04, hs * 0.04], [hs * 0.53, hs * 0.14, hs * 0.14], hex(255, 210, 120)); b([hs * 0.04, hs * 0.04, hs * 0.04], [hs * 0.53, hs * 0.14, -hs * 0.14], hex(255, 210, 120));
      b([hs * 0.04, hs * 0.04, hs * 0.36], [hs * 0.5, -hs * 0.22, 0], PIT);
      for (const sd of [-0.12, -0.04, 0.04, 0.12]) b([hs * 0.03, hs * 0.08, hs * 0.04], [hs * 0.52, -hs * 0.26, sd * hs], tooth);
      b([hs * 0.2, hs * 0.3, hs * 0.5], [hs * 0.4, -hs * 0.46, 0], beard);
      for (const s of [-1, 1]) b([hs * 0.12, hs * 0.22, hs * 0.08], [0, hs * 0.42, s * hs * 0.32], fur);
    },
  };
}

// The Haunter of the Dark: a blot of darkness on beating wings, black as a cloud, a three-lobed burning eye in it; it
// cannot bear the light (its graph's).
function haunter() {
  const black = hex(14, 12, 18), black2 = hex(26, 22, 32), wingC = hex(20, 18, 26), burn = hex(255, 140, 40), hot = hex(255, 230, 140);
  const boxes = [], joints = [], moves = [], webs = [], poses = {};
  // A cloud of darkness: overlapping lumps, ragged at the edges.
  let front = 0;
  for (let i = 0; i < 16; i++) {
    const a = i * 2.39, r = 0.25 + 0.35 * Math.sqrt(i / 16), w = 0.5 + 0.2 * ((i * 0.37) % 1), x = r * Math.cos(a) * 0.8;
    boxes.push(bx([w, w * 0.9, w], [x, 0.1 * Math.sin(i * 1.3), r * Math.sin(a)], i % 2 ? black : black2));
    front = Math.max(front, x + w / 2);
  }
  // The three-lobed burning eye, standing out of the cloud's front.
  for (const [u, sd] of [[0.17, 0], [-0.1, 0.16], [-0.1, -0.16]]) {
    boxes.push(lit(bx([0.06, 0.26, 0.26], [front + 0.02, u, sd], burn)), lit(bx([0.07, 0.12, 0.12], [front + 0.03, u, sd], hot)));
  }
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const w = makeWing({ side, s, from: 'body', at: at3(0, 0.25, s * 0.35), hip: at3(-0.5, 0.0, s * 0.3), k: 0.85, bone: black2, skin: wingC, claw: black, limb: LEGCOL[i], bow: 0.2, scallop: 0.4 });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
  });
  // Tatters of darkness trailing under it.
  for (let k = 0; k < 6; k++) chain(joints, moves, 'tatter' + (k + 1), 'body', at3(-0.3 + 0.12 * k, -0.4, (k % 2 ? 1 : -1) * 0.25), [[0.3, 0.12, black2], [0.26, 0.08, black]], [20, 0, 0], 14, k);
  return { scale: 1.3, body: { root: { name: 'body', at: [0, 1.4, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.03 }, poses,
    gait: { flies: true, period: 1.4, duty: 0.5, stride: 0.6, lift: 0, bob: { amp: 0.1, cycles: 1 }, legs: [], moves } };
}

// A night-gaunt: lean and black with a smooth oily skin like a whale's, horns curving in toward each other, silent bat
// wings, grasping paws, a barbed tail lashing; no face at all, only a blankness where one should be.
function nightGaunt() {
  const black = hex(22, 22, 28), oil = hex(52, 54, 68), horn = hex(40, 38, 46), wingC = hex(30, 28, 36);
  const boxes = [bx([0.2, 0.2, 0.32], [0, 0, 0], black)];
  const torso = [bx([0.24, 0.6, 0.36], [0, 0.3, 0], black), bx([0.02, 0.5, 0.2], [0.12, 0.3, 0], oil), bx([0.26, 0.08, 0.44], [0, 0.58, 0], black)];
  // The head: a smooth egg, its front a blank sheen; two horns rising out, then curving in toward each other.
  const head = [bx([0.26, 0.32, 0.24], [0.03, 0.16, 0], black), bx([0.03, 0.24, 0.18], [0.16, 0.14, 0], oil), bx([0.2, 0.04, 0.2], [0.02, 0.33, 0], oil)];
  for (const s of [-1, 1]) head.push(turned(bx([0.05, 0.18, 0.05], [-0.02, 0.38, s * 0.1], horn), [0, 0, -s * 22]), turned(bx([0.04, 0.16, 0.04], [-0.02, 0.52, s * 0.1], horn), [0, 0, s * 38]));
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.1, 0), base: [8, 0, 0], limits: [[-30, 50], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.02, 0.62, 0), base: [-6, 0, 0], limits: [[-50, 60], [-70, 70], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [], webs = [], poses = {};
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], fore = [seg(0.42, 0.07, 0.03, black), { size: [0.08, 0.1, 0.05], at: [0, -0.48, 0], colour: black }];
    // Grasping paws: three long fingers and a thumb.
    for (const x of [-0.03, 0, 0.03]) fore.push({ size: [0.018, 0.18, 0.018], at: [x, -0.6, 0.01], colour: black });
    fore.push(turned({ size: [0.018, 0.1, 0.018], at: [0, -0.54, 0.05], colour: black }, [-30, 0, 0]));
    joints.push({ name: side + 'Shoulder', from: 'torso', at: at3(0, 0.54, s * 0.22), base: [-20, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: [seg(0.44, 0.08, 0.03, black)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.44, 0], base: [-30, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -0.69, 0] } });
    const w = makeWing({ side, s, from: 'torso', at: at3(-0.14, 0.52, s * 0.1), hip: at3(-0.16, 0.02, s * 0.12), k: 0.72, bone: black, skin: wingC, claw: horn, limb, bow: 0.16, scallop: 0.32 });
    joints.push(...w.joints); webs.push(w.web); addPoses(poses, w.poses);
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.26, 0.04, 0.1], [0.08, -0.01, 0], black)];
    for (const x of [-0.03, 0.03]) foot.push({ size: [0.02, 0.03, 0.06], at: [x, -0.02, 0.22], colour: horn });
    joints.push(...leg(k, 'body', at3(0, -0.08, s * 0.11), 0.47, 0.47, [seg(0.47, 0.11, 0.04, black)], [seg(0.47, 0.08, 0.03, black)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.03, s * 0.11), at3(1, 0.1, 0), i * 0.5, true));
  });
  // The barbed tail, lashing for no reason.
  chain(joints, moves, 'tail', 'body', at3(-0.12, -0.04, 0), [[0.3, 0.06, black], [0.28, 0.05, black], [0.26, 0.04, black, [turned({ size: [0.1, 0.1, 0.025], at: [0, -0.28, 0], colour: horn }, [0, 0, 45])]]], [55, 0, 0], 24, 0);
  moves.push({ joint: 'neck', axis: 1, amp: 10, cycles: 1, phase: 0 });
  return { scale: 1, body: { root: { name: 'body', at: [0, 0.93, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.03 }, poses,
    gait: { period: 0.9, duty: 0.6, stride: 0.55, lift: 0.18, bob: { amp: 0.02, cycles: 2 }, legs, moves } };
}

// A gug: a hairy giant about 20 feet tall, its mouth running top to bottom with yellow fangs, its eyes standing out
// at the sides under hairy bony brows; each arm forks at the elbow into two forearms with taloned paws.
function gug() {
  const hair = hex(56, 46, 42), tuft = hex(38, 31, 29), skin = hex(104, 92, 86), bone = hex(150, 138, 120), fang = hex(226, 196, 90), claw = hex(40, 34, 30), eyeC = hex(214, 200, 140);
  const boxes = [bx([0.42, 0.3, 0.6], [0, 0, 0], hair)];
  const torso = [bx([0.5, 0.8, 0.74], [0, 0.4, 0], hair), bx([0.56, 0.24, 0.92], [-0.02, 0.76, 0], hair)];
  for (let r = 0; r < 5; r++) for (const sd of [-0.24, 0, 0.24]) torso.push(bx([0.05, 0.14, 0.06], [-0.27, 0.12 + r * 0.15, sd + (r % 2) * 0.06], tuft));
  for (const s of [-1, 1]) for (let r = 0; r < 4; r++) torso.push(bx([0.06, 0.14, 0.05], [0.08 - (r % 2) * 0.12, 0.16 + r * 0.16, s * 0.385], tuft));
  // The head: the mouth a tall slit down its front, fangs along both edges; eyes on short stalks under hairy brows.
  const head = [bx([0.46, 0.5, 0.48], [0.06, 0.24, 0], hair), bx([0.05, 0.48, 0.3], [0.3, 0.24, 0], skin), bx([0.03, 0.46, 0.07], [0.33, 0.24, 0], PIT)];
  for (let u = 0.05; u < 0.45; u += 0.08) for (const s of [-1, 1]) head.push(bx([0.03, 0.05, 0.035], [0.34, u, s * 0.045], fang));
  for (const s of [-1, 1]) {
    head.push(bx([0.08, 0.07, 0.06], [0.14, 0.36, s * 0.26], skin), bx([0.07, 0.08, 0.04], [0.15, 0.36, s * 0.3], eyeC), bx([0.03, 0.04, 0.02], [0.18, 0.36, s * 0.32], PIT));
    head.push(bx([0.18, 0.06, 0.12], [0.14, 0.43, s * 0.27], bone));
    for (const f of [0.08, 0.14, 0.2]) head.push(turned(bx([0.02, 0.1, 0.02], [f, 0.5, s * 0.29], tuft), [0, 0, -s * 25]));
  }
  const joints = [{ name: 'spine', from: 'body', at: at3(0, 0.12, 0), base: [12, 0, 0], limits: [[-30, 50], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.1, 0.86, 0), base: [-12, 0, 0], limits: [[-50, 60], [-70, 70], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    joints.push({ name: side + 'Shoulder', from: 'torso', at: at3(0, 0.72, s * 0.48), base: [-12, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb,
      part: { name: side + 'UpperArm', boxes: [{ size: [0.28, 0.28, 0.28], at: [0, 0, 0], colour: hair }, seg(0.55, 0.22, 0.06, hair)] } });
    // Two forearms from each elbow, splayed apart, each a paw of five talons.
    for (const [ab, splay] of [['A', 14], ['B', -14]]) {
      const fore = [seg(0.5, 0.17, 0.04, hair), { size: [0.26, 0.1, 0.24], at: [0, -0.58, 0], colour: skin }];
      for (const x of [-0.1, -0.05, 0, 0.05, 0.1]) fore.push({ size: [0.04, 0.12, 0.04], at: [x, -0.68, 0.04], colour: skin }, turned({ size: [0.03, 0.08, 0.03], at: [x, -0.76, 0.08], colour: claw }, [35, 0, 0]));
      joints.push({ name: side + 'Elbow' + ab, from: side + 'UpperArm', at: [0, -0.55, 0], base: [-25, 0, splay], limits: [[-150, 0], [0, 0], [0, 0]], limb,
        part: { name: side + 'LowerArm' + ab, boxes: fore, tip: [0, -0.8, 0] } });
    }
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.42, 0.08, 0.26], [0.08, -0.02, 0], skin)];
    for (const x of [-0.08, 0, 0.08]) foot.push({ size: [0.04, 0.05, 0.08], at: [x, -0.03, 0.32], colour: claw });
    joints.push(...leg(k, 'body', at3(0, -0.08, s * 0.2), 0.5, 0.5, [seg(0.5, 0.26, 0.06, hair)], [seg(0.5, 0.2, 0.05, hair)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.04, s * 0.2), at3(1, 0.1, 0), i * 0.5, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 6, cycles: 1, phase: 0 });
  return { scale: 2.6, body: { root: { name: 'body', at: [0, 0.98, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.04 },
    gait: { period: 1.6, duty: 0.6, stride: 0.5, lift: 0.16, bob: { amp: 0.03, cycles: 2 }, legs, moves } };
}

// A ghast: about the size of a small horse, it leaps on long hind legs like a kangaroo; its face curiously human, but
// with no nose and no forehead. It dies in the light (its graph's).
function ghast() {
  const hide = hex(140, 138, 122), dark = hex(104, 102, 90), face = hex(170, 164, 146), claw = hex(60, 56, 50), eyeW = hex(220, 214, 196);
  const boxes = [bx([0.5, 0.42, 0.44], [0, 0, 0], hide)];
  const torso = [bx([0.4, 0.72, 0.42], [0, 0.36, 0], hide), bx([0.04, 0.6, 0.3], [0.2, 0.34, 0], face), bx([0.36, 0.16, 0.46], [-0.02, 0.7, 0], dark)];
  // The head: a human face, eyes, mouth and chin, but flat where the nose should be and the skull sloping straight
  // back from the brows.
  const head = [bx([0.24, 0.24, 0.24], [0.04, 0.1, 0], hide), bx([0.03, 0.2, 0.2], [0.17, 0.08, 0], face), turned(bx([0.26, 0.1, 0.22], [-0.04, 0.24, 0], hide), [22, 0, 0]),
    bx([0.02, 0.015, 0.11], [0.19, 0.02, 0], PIT), bx([0.04, 0.05, 0.12], [0.16, -0.03, 0], face)];
  for (const s of [-1, 1]) head.push(bx([0.02, 0.035, 0.05], [0.185, 0.13, s * 0.055], eyeW), bx([0.02, 0.025, 0.025], [0.19, 0.13, s * 0.055], PIT), bx([0.08, 0.1, 0.03], [0.04, 0.12, s * 0.13], hide));
  const joints = [{ name: 'spine', from: 'body', at: at3(0.06, 0.12, 0), base: [48, 0, 0], limits: [[-30, 60], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.08, 0.76, 0), base: [-44, 0, 0], limits: [[-50, 60], [-70, 70], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], fore = [seg(0.26, 0.07, 0.03, hide), { size: [0.07, 0.07, 0.05], at: [0, -0.3, 0], colour: dark }];
    for (const x of [-0.025, 0, 0.025]) fore.push({ size: [0.015, 0.07, 0.015], at: [x, -0.37, 0.01], colour: claw });
    joints.push({ name: side + 'Shoulder', from: 'torso', at: at3(0.06, 0.6, s * 0.2), base: [-60, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: [seg(0.26, 0.08, 0.03, hide)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.26, 0], base: [-50, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -0.4, 0] } });
    // Long hind legs: a thick thigh, a long shin and a long foot it springs from.
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.46, 0.06, 0.12], [0.16, -0.01, 0], dark)];
    for (const x of [-0.035, 0.035]) foot.push({ size: [0.025, 0.04, 0.06], at: [x, -0.02, 0.42], colour: claw });
    joints.push(...leg(k, 'body', at3(-0.04, -0.1, s * 0.18), 0.52, 0.6, [seg(0.52, 0.22, 0.06, hide)], [seg(0.6, 0.1, 0.03, hide)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.03, s * 0.18), at3(1, 0.1, 0), 0, true));
  });
  moves.push({ joint: 'neck', axis: 1, amp: 8, cycles: 1, phase: 0 });
  return { scale: 1.15, body: { root: { name: 'body', at: [0, 1.0, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.03 },
    gait: { period: 0.75, duty: 0.45, stride: 0.7, lift: 0.28, bob: { amp: 0.12, cycles: 1 }, legs, moves } };
}

// A zoog: small, brown and furtive, living in the hollows of the enchanted wood's great trees, talking in flutters.
// Our own shape where the story says nothing: big night eyes, long climbing fingers, quick hops.
function zoog() {
  const fur = hex(122, 86, 54), dark = hex(88, 60, 38), belly = hex(164, 128, 92), glint = hex(250, 236, 196), claw = hex(54, 40, 30);
  const boxes = [bx([0.34, 0.3, 0.34], [0, 0, 0], fur), bx([0.04, 0.24, 0.26], [0.16, 0, 0], belly)];
  const torso = [bx([0.3, 0.3, 0.32], [0, 0.15, 0], fur), bx([0.04, 0.24, 0.22], [0.15, 0.14, 0], belly)];
  // A round head, wide eyes for the dark with a glint in each, a small mouth, ears laid flat.
  const head = [bx([0.34, 0.32, 0.36], [0.02, 0.16, 0], fur), bx([0.03, 0.02, 0.1], [0.2, 0.06, 0], PIT)];
  for (const s of [-1, 1]) head.push(bx([0.03, 0.13, 0.12], [0.19, 0.2, s * 0.09], PIT), lit(bx([0.02, 0.035, 0.035], [0.2, 0.23, s * 0.07], glint)),
    turned(bx([0.16, 0.06, 0.03], [-0.08, 0.3, s * 0.16], dark), [0, 0, s * 20]));
  const joints = [{ name: 'spine', from: 'body', at: at3(0.02, 0.1, 0), base: [12, 0, 0], limits: [[-30, 60], [-35, 35], [-20, 20]], limb: WIRE, part: { name: 'torso', boxes: torso } },
    { name: 'neck', from: 'torso', at: at3(0.02, 0.3, 0), base: [-12, 0, 0], limits: [[-50, 60], [-70, 70], [-30, 30]], limb: WIRE, part: { name: 'head', boxes: head } }];
  const legs = [], moves = [];
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i], fore = [seg(0.24, 0.05, 0.02, fur), { size: [0.06, 0.05, 0.04], at: [0, -0.27, 0], colour: dark }];
    // Long thin fingers for gripping bark.
    for (const x of [-0.02, 0, 0.02]) fore.push({ size: [0.012, 0.1, 0.012], at: [x, -0.33, 0.01], colour: claw });
    joints.push({ name: side + 'Shoulder', from: 'torso', at: at3(0.02, 0.26, s * 0.17), base: [-40, 0, 0], limits: [[-170, 60], [-60, 60], [-60, 60]], limb, part: { name: side + 'UpperArm', boxes: [seg(0.22, 0.06, 0.02, fur)] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.22, 0], base: [-50, 0, 0], limits: [[-150, 0], [0, 0], [0, 0]], limb, part: { name: side + 'LowerArm', boxes: fore, tip: [0, -0.38, 0] } });
    const k = s > 0 ? 'L' : 'R', foot = [bx([0.2, 0.04, 0.08], [0.06, -0.01, 0], dark)];
    joints.push(...leg(k, 'body', at3(-0.02, -0.08, s * 0.1), 0.3, 0.32, [seg(0.3, 0.12, 0.04, fur)], [seg(0.32, 0.06, 0.02, fur)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(0, 0.03, s * 0.1), at3(1, 0.1, 0), 0, true));
  });
  chain(joints, moves, 'tail', 'body', at3(-0.16, -0.04, 0), [[0.12, 0.06, fur], [0.1, 0.05, dark]], [60, 0, 0], 18, 0);
  moves.push({ joint: 'neck', axis: 1, amp: 22, cycles: 2, phase: 0 });
  return { scale: 0.5, body: { root: { name: 'body', at: [0, 0.58, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.02 },
    gait: { period: 0.42, duty: 0.45, stride: 0.5, lift: 0.22, bob: { amp: 0.08, cycles: 1 }, legs, moves } };
}

// A moon-beast: a great greyish-white slippery thing that swells and shrinks at will, mostly the shape of a toad
// with no eyes, a vibrating mass of short pink feelers on the end of its blunt, vague snout.
function moonBeast() {
  const hide = hex(200, 202, 194), sheen = hex(236, 240, 234), under = hex(170, 172, 164), pink = hex(232, 140, 160), tip = hex(252, 186, 196), hs = 0.62, bw = 1.1, bh = 0.8;
  return { kind: 'moonBeast', bodyY: 0.86, spine: [0.48, -0.48], stride: 0.42, duty: 0.66, lift: 0.12, legZ: 0.5, l1: 0.36, l2: 0.36, period: 1.3, scale: 1.25,
    ownTrunk: true, legT: 0.26, pawS: 1.6, body: hide, cream: under, sock: hide, legLow: hide, headS: hs, bodyH: bh, bodyW: bw,
    neckAt: [0.72, 0.18], tail: [], tailW: [],
    // A webbed hand: a broad palm and four splayed fingers.
    frontPaw: p => [bx([0.14 * p, 0.05 * p, 0.2 * p], [0.02 * p, -0.01, 0], hide), ...[-0.08, -0.03, 0.03, 0.08].map(x => bx([0.1 * p, 0.03 * p, 0.03 * p], [0.12 * p, -0.015, x * p], under))],
    // A wide flat head and blunt snout, no eyes, a mouth seam round its sides.
    head(b) {
      b([hs * 1.0, hs * 0.5, hs * 1.5], [hs * 0.1, -hs * 0.22, 0], hide); b([hs * 0.4, hs * 0.44, hs * 0.8], [hs * 0.62, -hs * 0.2, 0], hide);
      b([hs * 0.92, hs * 0.03, hs * 1.52], [hs * 0.18, -hs * 0.42, 0], PIT); b([hs * 0.7, hs * 0.04, hs * 0.5], [hs * 0.05, hs * 0.44, 0], sheen);
    },
    // A squat body tipped up at the front, a sheen down its back, flanks that swell and shrink, the feelers vibrating.
    dress(front, joints, moves, H) {
      for (const s of [-1, 1]) front.push(bx([0.62, 0.56, 0.24], [-0.42, -0.08, s * bw * 0.5], hide), bx([0.4, 0.04, 0.1], [-0.4, 0.2, s * bw * 0.6], sheen));
      front.push(turned(bx([1.4, bh, bw], [0, 0.02, 0], hide), [-10, 0, 0]), turned(bx([1.0, bh * 0.4, bw * 0.9], [0.05, -bh * 0.36, 0], under), [-10, 0, 0]),
        turned(bx([0.9, 0.04, 0.4], [-0.02, bh * 0.52, 0], sheen), [-10, 0, 0]), bx([0.5, bh * 0.7, bw * 0.84], [-0.5, -0.06, 0], hide));
      for (const [f, sd] of [[0.3, 0.3], [-0.1, -0.28], [-0.3, 0.2], [0.1, -0.05]]) front.push(bx([0.12, 0.06, 0.12], [f, bh * 0.5, sd], sheen));
      for (const [s, ph] of [[1, 0], [-1, Math.PI]]) {
        joints.push({ name: (s > 0 ? 'left' : 'right') + 'Flank', from: 'body', at: at3(0, bh * 0.3, s * bw * 0.48), limits: [[-10, 10], [-10, 10], [-20, 20]], limb: WIRE,
          part: { name: (s > 0 ? 'left' : 'right') + 'FlankPiece', boxes: [bx([0.9, 0.56, 0.1], [0, -0.28, s * 0.04], hide), bx([0.6, 0.04, 0.04], [0, -0.1, s * 0.1], sheen)] } });
        moves.push({ joint: (s > 0 ? 'left' : 'right') + 'Flank', axis: 2, amp: 9, cycles: 1, phase: ph });
      }
      let n = 0;
      for (const u of [-0.3, -0.14, 0.02, 0.18]) for (const sd of [-0.3, -0.1, 0.1, 0.3]) {
        const name = 'feeler' + ++n, from = moves.length;
        chain(joints, moves, name, 'head', at3(H[0] + hs * 0.8, H[1] - hs * 0.14 + u * hs, sd * hs), [[0.16, 0.06, pink], [0.12, 0.045, tip]], [-80 - u * 50, 0, sd * 50], 16, n * 1.7);
        for (const m of moves.slice(from)) m.cycles = 5;
      }
    },
  };
}

export const ELDRITCH = { cthulhu: cthulhu(4.2), starSpawn: cthulhu(0.85), ghoul: ghoul(), dunwichHorror: dunwichHorror(), dagon: dagon(), festivalFlyer: festivalFlyer(),
  yogSothoth: yogSothoth(), colourOutOfSpace: colourOutOfSpace(), miGo: miGo(), elderThing: elderThing(), shoggoth: shoggoth(), penguinKing: penguinKing(),
  deepOne: deepOne(), greatRace: greatRace(), flyingPolyp: flyingPolyp(), haunter: haunter(), nightGaunt: nightGaunt(), gug: gug(), ghast: ghast(), zoog: zoog() };
export const ELDRITCH_FOURS = { caveBeast: caveBeast(), brownJenkin: brownJenkin(), moonBeast: moonBeast() };
// The kinds walked on legs, for the feet-on-the-ground checks.
export const ELDRITCH_WALKERS = [...Object.keys(ELDRITCH), ...Object.keys(ELDRITCH_FOURS)].filter(k => !['yogSothoth', 'colourOutOfSpace', 'shoggoth', 'greatRace', 'flyingPolyp', 'haunter'].includes(k));
