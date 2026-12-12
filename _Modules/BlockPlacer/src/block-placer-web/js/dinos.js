// The dinosaurs (Medium 25), built from the real animals and sized against her 1.83, each with a crystal form on the
// same skeleton: cyan crystal, lit as the crystal caves' is, where it has plates, horns, spikes or a crest.
import { at3, bx, hex, LEGCOL, lit, turned, seg, leg, legGait, wing as makeWing } from './bodykit.js';

const WIRE = '#f0f0f0', IVORY = hex(226, 214, 188), HORN_TIP = hex(138, 122, 106), EYE = hex(28, 22, 20), MOUTH = hex(96, 50, 58);
const SHINE = [hex(96, 212, 250), hex(130, 230, 255)], SHINE_TIP = hex(206, 248, 255);
// A crystal at (f, u, sd), h tall and w wide, leaning p forward and r to the side: a shaft, a narrower tip, a point.
function shard(list, f, u, sd, h, w, p = 0, r = 0, n = 0) {
  const R = Math.PI / 180, d = [Math.cos(r * R) * Math.sin(p * R), Math.cos(r * R) * Math.cos(p * R), -Math.sin(r * R)];
  const along = k => [f + d[0] * k, u + d[1] * k, sd + d[2] * k], c = SHINE[n % 2];
  list.push(lit(turned(bx([w, h * 0.72, w], along(h * 0.36), c), [p, 0, r])), lit(turned(bx([w * 0.6, h * 0.3, w * 0.6], along(h * 0.8), c), [p, 0, r])),
    lit(turned(bx([w * 0.28, h * 0.14, w * 0.28], along(h * 0.97), SHINE_TIP), [p, 0, r])));
}

// The raptor (Deinonychus and Utahraptor kind): about 1 to the hip and 3.3 long, feathered, long arms folded with
// feather vanes, a sickle claw held up off each foot, a stiff level tail ending in a feather fan. Crystal: a spine row.
function raptor(c) {
  const back = hex(70, 58, 52), hide = hex(128, 94, 68), band = hex(92, 70, 56), belly = hex(214, 198, 166), feather = hex(56, 44, 42), vane = hex(168, 118, 78);
  const claw = hex(36, 30, 30), eye = hex(255, 186, 60);
  const boxes = [bx([0.8, 0.4, 0.34], [0, 0, 0], hide), bx([0.78, 0.1, 0.36], [0, 0.17, 0], back), bx([0.6, 0.1, 0.28], [0.05, -0.19, 0], belly),
    bx([0.34, 0.42, 0.3], [0.42, -0.04, 0], hide), bx([0.3, 0.1, 0.32], [0.42, 0.16, 0], back)];
  for (const f of [-0.25, 0, 0.25]) boxes.push(bx([0.07, 0.22, 0.37], [f, 0.1, 0], band));
  for (const s of [-1, 1]) boxes.push(bx([0.32, 0.34, 0.08], [-0.15, -0.05, s * 0.19], hide));
  if (c) [0.4, 0.2, 0, -0.2, -0.38].forEach((f, i) => shard(boxes, f, 0.2, 0, 0.24 - 0.02 * i, 0.08, -18, 0, i));
  const joints = [], legs = [], moves = [];
  const neck = [bx([0.34, 0.16, 0.14], [0.15, 0, 0], hide), bx([0.3, 0.06, 0.12], [0.15, -0.08, 0], belly), bx([0.3, 0.04, 0.15], [0.15, 0.08, 0], back)];
  if (c) shard(neck, 0.15, 0.08, 0, 0.14, 0.06, -30, 0, 1);
  joints.push({ name: 'neck', from: 'body', at: at3(0.5, 0.12, 0), base: [-45, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'neckPiece', boxes: neck, tip: at3(0.3, 0, 0) } });
  // A long low skull, the snout narrowing, a mouth line with small teeth, amber eyes, short feathers behind.
  const head = [bx([0.2, 0.15, 0.14], [0.08, 0.02, 0], hide), bx([0.24, 0.09, 0.09], [0.28, 0, 0], hide), bx([0.4, 0.04, 0.12], [0.18, 0.08, 0], back),
    bx([0.3, 0.015, 0.095], [0.27, -0.04, 0], MOUTH)];
  for (const s of [-1, 1]) {
    for (const f of [0.2, 0.26, 0.32, 0.38]) head.push(bx([0.015, 0.03, 0.015], [f, -0.06, s * 0.04], IVORY));
    head.push(lit(bx([0.04, 0.035, 0.01], [0.1, 0.05, s * 0.072], eye)), bx([0.012, 0.03, 0.012], [0.105, 0.05, s * 0.078], EYE));
  }
  for (let i = 0; i < 3; i++) head.push(turned(bx([0.02, 0.08, 0.03], [-0.02 - i * 0.04, 0.1, 0], feather), [-40, 0, 0]));
  joints.push({ name: 'head', from: 'neckPiece', at: at3(0.3, 0, 0), base: [55, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'headPiece', boxes: head, tip: at3(0.42, 0, 0) } });
  const jaw = [bx([0.32, 0.04, 0.08], [0.16, -0.01, 0], belly)];
  for (const s of [-1, 1]) for (const f of [0.14, 0.2, 0.26]) jaw.push(bx([0.015, 0.025, 0.015], [f, 0.02, s * 0.03], IVORY));
  joints.push({ name: 'jaw', from: 'headPiece', at: at3(0.06, -0.05, 0), base: [8, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.34, 0, 0) } });
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    // Long arms folded back along the sides, feather vanes trailing each bone, three clawed fingers.
    joints.push({ name: side + 'Shoulder', from: 'body', at: at3(0.42, -0.08, s * 0.17), base: [55, 0, 0], limits: [[-150, 90], [-40, 40], [-40, 40]], limb,
      part: { name: side + 'UpperArm', boxes: [seg(0.26, 0.06, 0.03, hide), { size: [0.015, 0.2, 0.08], at: [0, -0.14, -0.05], colour: feather }] } });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.26, 0], base: [-110, 0, 0], limits: [[-150, 20], [0, 0], [0, 0]], limb,
      part: { name: side + 'Forearm', boxes: [seg(0.24, 0.05, 0.02, hide), { size: [0.015, 0.26, 0.16], at: [0, -0.13, -0.09], colour: feather },
        { size: [0.016, 0.24, 0.04], at: [0, -0.13, -0.18], colour: vane }] } });
    const hand = [seg(0.2, 0.045, 0.02, hide), { size: [0.015, 0.3, 0.14], at: [0, -0.16, -0.08], colour: feather }, { size: [0.016, 0.28, 0.04], at: [0, -0.16, -0.16], colour: vane }];
    for (const x of [-0.02, 0, 0.02]) hand.push({ size: [0.016, 0.08, 0.02], at: [x, -0.24, 0.02], colour: hide }, turned({ size: [0.014, 0.06, 0.02], at: [x, -0.3, 0.03], colour: claw }, [30, 0, 0]));
    joints.push({ name: side + 'Wrist', from: side + 'Forearm', at: [0, -0.24, 0], base: [70, 0, 0], limits: [[-60, 100], [-20, 20], [-20, 20]], limb, part: { name: side + 'Hand', boxes: hand, tip: [0, -0.3, 0] } });
    // Legs: a feathered thigh, a long shin, a foot on two toes with the sickle claw on the inner one held up.
    const k = s > 0 ? 'L' : 'R';
    const thigh = [seg(0.5, 0.16, 0.06, hide), { size: [0.2, 0.3, 0.24], at: [0, -0.12, 0], colour: hide }, { size: [0.18, 0.16, 0.26], at: [0, -0.28, -0.04], colour: feather }];
    const shin = [seg(0.55, 0.08, 0.03, hide), { size: [0.09, 0.2, 0.1], at: [0, -0.1, 0], colour: hide }];
    const foot = [{ size: [0.1, 0.05, 0.2], at: [0, -0.02, 0.06], colour: hide }, { size: [0.03, 0.04, 0.05], at: [0.03, -0.03, 0.18], colour: claw },
      { size: [0.03, 0.04, 0.05], at: [-0.01, -0.03, 0.18], colour: claw }, { size: [0.04, 0.04, 0.06], at: [0, -0.01, -0.08], colour: claw },
      turned({ size: [0.03, 0.07, 0.03], at: [-0.05 * s, 0.02, 0.08], colour: hide }, [-30, 0, 0]),
      turned({ size: [0.025, 0.1, 0.03], at: [-0.05 * s, 0.07, 0.11], colour: IVORY }, [60, 0, 0]), turned({ size: [0.02, 0.06, 0.025], at: [-0.05 * s, 0.06, 0.17], colour: IVORY }, [120, 0, 0])];
    joints.push(...leg(k, 'body', at3(-0.12, -0.12, s * 0.2), 0.5, 0.55, thigh, shin, LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(-0.05, 0.06, s * 0.2), at3(1, 0.1, 0), i * 0.5, true));
  });
  // The tail: five pieces held stiff and level, thinner to the tip, banded, a fan of feathers at its end.
  let from = 'body', at = at3(-0.4, 0.05, 0);
  [[0.4, 0.26], [0.38, 0.2], [0.36, 0.15], [0.34, 0.11], [0.32, 0.08]].forEach(([len, w], i) => {
    const name = 'tail' + (i + 1), list = [{ size: [w, w, len + w * 0.4], at: [0, 0, -len / 2], colour: hide }, { size: [w + 0.02, w * 0.25, len], at: [0, w * 0.4, -len / 2], colour: back }];
    if (i % 2) list.push({ size: [w + 0.03, w * 0.6, 0.06], at: [0, w * 0.15, -len / 2], colour: band });
    if (i === 4) list.push({ size: [0.22, 0.02, 0.3], at: [0, 0, -len - 0.1], colour: feather }, { size: [0.26, 0.02, 0.08], at: [0, 0, -len - 0.24], colour: vane });
    if (c && i < 3) shard(list, -len / 2, w / 2, 0, 0.16 - 0.04 * i, 0.06, -30, 0, i);
    joints.push({ name, from, at, base: [i ? 0 : -4, 0, 0], limits: [[-30, 30], [-45, 45], [-15, 15]], limb: WIRE, part: { name: name + 'Piece', boxes: list, tip: [0, 0, -len] } });
    moves.push({ joint: name, axis: 1, amp: 4, cycles: 1, phase: -i * 0.9 });
    from = name + 'Piece'; at = [0, 0, -len];
  });
  moves.push({ joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  return { scale: 1, body: { root: { name: 'body', at: [0, 1.12, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.02 },
    gait: { period: 0.55, duty: 0.5, stride: 0.6, lift: 0.14, bob: { amp: 0.02, cycles: 2 }, legs, moves } };
}

// The club tail (Ankylosaurus kind): about 1.5 tall and wide and low, armour studs in rows down its back, spikes
// along its flanks, a wide beaked head with horns at its corners, a stiff tail ending in a bone club.
// Crystal: the studs, the spikes, the horns and the club.
function clubTail(c) {
  const hide = hex(118, 104, 74), dark = hex(84, 72, 52), stud = hex(160, 146, 110);
  return { kind: c ? 'crystalClubTail' : 'clubTail', bodyY: 1.0, spine: [0.85, -0.85], stride: 0.5, duty: 0.62, lift: 0.14, legZ: 0.5, l1: 0.42, l2: 0.38,
    period: 1.1, scale: 1, legT: 0.3, pawS: 1.7, body: hide, cream: hex(176, 160, 120), sock: hex(58, 50, 40), legLow: dark, headS: 0.6, bodyH: 0.8, bodyW: 1.5,
    neckAt: [1.15, 0], tail: [[-0.5, 0], [-0.5, 0], [-0.45, 0], [-0.4, 0]], tailW: [0.5, 0.38, 0.28, 0.2],
    head(b, head, H) {
      b([0.3, 0.3, 0.44], [0.36, -0.08, 0], hide); b([0.1, 0.18, 0.3], [0.52, -0.12, 0], dark); b([0.62, 0.08, 0.66], [0.02, 0.29, 0], dark);
      for (const s of [-1, 1]) {
        b([0.06, 0.06, 0.02], [0.18, 0.08, s * 0.305], EYE);
        if (c) { shard(head, H[0] - 0.22, H[1] + 0.2, s * 0.3, 0.22, 0.1, -40, -s * 40, 0); shard(head, H[0] - 0.15, H[1] - 0.15, s * 0.3, 0.16, 0.08, -20, -s * 70, 1); }
        else { b([0.16, 0.12, 0.12], [-0.22, 0.22, s * 0.33], stud); b([0.14, 0.12, 0.12], [-0.15, -0.15, s * 0.33], stud); }
      }
    },
    dress(front) {
      const bh = this.bodyH, bw = this.bodyW;
      front.push(bx([2.3, 0.06, 1.4], [0, bh / 2 + 0.01, 0], dark));
      let n = 0;
      for (let f = -1.08; f <= 1.1; f += 0.36) for (const sd of [-0.55, -0.2, 0.2, 0.55]) {
        if (c) shard(front, f, bh / 2, sd, 0.24, 0.1, 0, -Math.sign(sd) * 15, n++);
        else front.push(bx([0.2, 0.1, 0.18], [f, bh / 2 + 0.07, sd], stud));
      }
      for (const f of [0.9, 0.45, 0, -0.45, -0.9]) for (const s of [-1, 1]) {
        if (c) shard(front, f, 0.05, s * bw / 2, 0.3, 0.1, 0, -s * 72, n++);
        else front.push(bx([0.22, 0.16, 0.26], [f, 0.05, s * (bw / 2 + 0.1)], stud));
      }
    },
    // The club: two bone lobes either side of the tip, or a cluster of crystals on a stone core.
    tailEnd(len) {
      const list = [{ size: [0.4, 0.34, 0.36], at: [0, 0, -len - 0.14], colour: dark }];
      if (c) { const cl = []; shard(cl, -len - 0.14, 0.12, 0, 0.3, 0.16, -20, 0, 0); shard(cl, -len - 0.14, 0, 0.15, 0.28, 0.14, 0, -70, 1); shard(cl, -len - 0.14, 0, -0.15, 0.28, 0.14, 0, 70, 0); list.push(...cl); }
      else list.push({ size: [0.64, 0.3, 0.46], at: [0, 0, -len - 0.16], colour: stud });
      return list;
    },
  };
}

// The three-horn (Triceratops kind): about 2.5 tall at the back, a heavy body, a huge head held low with a beak, a
// short nose horn, two long brow horns sweeping forward and a wide bony frill edged with knobs.
// Crystal: the horns and the frill's edge.
function threeHorn(c) {
  const hide = hex(104, 112, 84), dark = hex(60, 56, 48), frill = hex(150, 86, 58), edge = hex(214, 190, 140);
  return { kind: c ? 'crystalThreeHorn' : 'threeHorn', bodyY: 1.75, spine: [1.0, -1.0], stride: 0.8, duty: 0.6, lift: 0.2, legZ: 0.55, l1: 0.75, l2: 0.7,
    period: 1.1, scale: 1, legT: 0.4, pawS: 2.0, body: hide, cream: hex(176, 170, 134), sock: hex(54, 52, 44), legLow: hex(82, 88, 66), headS: 1.0,
    bodyH: 1.4, bodyW: 1.45, neckAt: [1.2, -0.3], tail: [[-0.5, -0.1], [-0.45, -0.12], [-0.4, -0.1]], tailW: [0.6, 0.45, 0.3],
    head(b, head, H) {
      const R = Math.PI / 180;
      b([0.6, 0.55, 0.66], [0.6, -0.12, 0], hide); b([0.26, 0.4, 0.36], [0.98, -0.2, 0], dark);
      head.push(turned(bx([0.14, 1.3, 1.8], [H[0] - 0.35, H[1] + 0.55, 0], frill), [-30, 0, 0]));
      const top = [H[0] - 0.35 - Math.sin(30 * R) * 0.66, H[1] + 0.55 + Math.cos(30 * R) * 0.66];
      [-0.8, -0.53, -0.27, 0, 0.27, 0.53, 0.8].forEach((sd, n) => { if (c) shard(head, top[0], top[1], sd, 0.26, 0.1, -30, -sd * 30, n); else head.push(bx([0.12, 0.16, 0.14], [top[0], top[1] + 0.06, sd], edge)); });
      if (c) shard(head, H[0] + 0.72, H[1] + 0.12, 0, 0.36, 0.13, 20, 0, 1); else b([0.14, 0.28, 0.14], [0.72, 0.25, 0], IVORY);
      for (const s of [-1, 1]) {
        b([0.06, 0.08, 0.02], [0.25, 0.12, s * 0.505], EYE); b([0.14, 0.14, 0.14], [0.2, -0.3, s * 0.52], IVORY);
        const o = [H[0] + 0.25, H[1] + 0.4, s * 0.28];
        if (c) shard(head, o[0], o[1], o[2], 1.0, 0.15, 55, 0, 0);
        else {
          const d = [Math.sin(55 * R), Math.cos(55 * R)];
          head.push(turned(bx([0.14, 0.7, 0.14], [o[0] + d[0] * 0.35, o[1] + d[1] * 0.35, o[2]], IVORY), [55, 0, 0]),
            turned(bx([0.09, 0.26, 0.09], [o[0] + d[0] * 0.82, o[1] + d[1] * 0.82, o[2]], HORN_TIP), [55, 0, 0]));
        }
      }
    },
    dress(front) { front.push(bx([1.0, 0.3, 1.2], [0.5, this.bodyH / 2 + 0.1, 0], hide)); },
  };
}

// The plated back (Stegosaurus kind): about 3 tall at its plates, short front legs so its back arches highest over
// the hips, a small head held low, two alternating rows of plates and four spikes on the tail.
// Crystal: the plates and the tail spikes.
function platedBack(c) {
  const hide = hex(112, 120, 86), dark = hex(64, 60, 48), plate = hex(170, 84, 52), plateTop = hex(226, 152, 92);
  return { kind: c ? 'crystalPlatedBack' : 'platedBack', bodyY: 1.6, spine: [0.9, -0.9], stride: 0.7, duty: 0.6, lift: 0.2, legZ: 0.42, l1: 0.75, l2: 0.68,
    frontDrop: 0.45, period: 1.15, scale: 1, legT: 0.34, pawS: 1.8, body: hide, cream: hex(188, 180, 140), sock: hex(60, 56, 46), legLow: hex(88, 94, 68),
    headS: 0.5, bodyH: 1.0, bodyW: 1.1, neckAt: [1.3, -0.62], tail: [[-0.55, 0.12], [-0.55, 0.02], [-0.5, -0.04], [-0.45, -0.06]], tailW: [0.55, 0.42, 0.3, 0.22],
    head(b) {
      b([0.3, 0.18, 0.24], [0.32, -0.1, 0], hide); b([0.08, 0.12, 0.18], [0.48, -0.12, 0], dark);
      for (const s of [-1, 1]) b([0.05, 0.05, 0.02], [0.12, 0.06, s * 0.255], EYE);
    },
    dress(front) {
      const bh = this.bodyH;
      front.push(bx([1.4, 0.25, 0.9], [-0.35, bh / 2 + 0.08, 0], hide), bx([0.7, 0.7, 0.85], [1.05, -0.35, 0], hide), bx([0.55, 0.36, 0.4], [1.28, -0.46, 0], hide));
      let n = 0;
      for (let f = 1.2; f >= -1.31; f -= 0.25) {
        // A tall thin plate, the tallest over the hips as high as the body and its back are deep: a broad foot, a narrower middle, a point.
        const h = Math.max(0.32, 1.35 * bh - 0.6 * Math.abs(f + 0.35)), sd = n % 2 ? 0.1 : -0.1, base = bh / 2 + (f > -1.0 && f < 0.3 ? 0.2 : 0.02);
        const piece = [[h * 0.6, h * 0.46, h * 0.2], [h * 0.42, h * 0.36, h * 0.6], [h * 0.2, h * 0.26, h * 0.9]];
        piece.forEach(([w, ht, u], k) => front.push(c ? lit(bx([w, ht, 0.09], [f, base + u, sd], k === 2 ? SHINE_TIP : SHINE[(n + k) % 2])) : bx([w, ht, 0.08], [f, base + u, sd], k ? plateTop : plate)));
        n++;
      }
    },
    // Four spikes at the tail's end, two each side, leaning back and out.
    tailEnd(len) {
      const list = [];
      for (const s of [-1, 1]) for (const dz of [0.05, 0.3]) {
        const colour = c ? SHINE[dz > 0.1 ? 1 : 0] : IVORY;
        list.push(Object.assign({ size: [0.07, 0.55, 0.07], at: [s * (0.1 + 0.82 * 0.27), 0.1 + 0.4 * 0.27, -len + dz - 0.4 * 0.27], colour, turn: [-45, 0, -s * 55] }, c ? { glow: true } : {}));
      }
      return list;
    },
  };
}

// The crested (Parasaurolophus kind): about 3 tall at its crest, on two legs or four with shorter arms, a duck bill
// and a long hollow crest sweeping back from its head, dark bands across its back. Crystal: the crest.
function crested(c) {
  const hide = hex(132, 118, 82), dark = hex(92, 80, 56), bill = hex(80, 72, 60), crest = hex(176, 72, 50);
  return { kind: c ? 'crystalCrested' : 'crested', bodyY: 1.75, spine: [0.9, -0.9], stride: 0.75, duty: 0.6, lift: 0.2, legZ: 0.38, l1: 0.85, l2: 0.75,
    frontDrop: 0.5, period: 1.0, scale: 1, legT: 0.3, pawS: 1.6, body: hide, cream: hex(196, 182, 140), sock: hex(60, 54, 42), legLow: dark, headS: 0.55,
    bodyH: 1.1, bodyW: 1.0, neckAt: [1.4, 0.55], tail: [[-0.6, 0.05], [-0.6, 0], [-0.55, -0.02], [-0.5, -0.03], [-0.45, -0.03]], tailW: [0.6, 0.48, 0.36, 0.26, 0.18],
    head(b, head, H) {
      b([0.42, 0.18, 0.36], [0.42, -0.12, 0], bill); b([0.3, 0.12, 0.3], [0.25, 0.02, 0], hide);
      for (const s of [-1, 1]) b([0.06, 0.06, 0.02], [0.08, 0.1, s * 0.285], EYE);
      if (c) shard(head, H[0] - 0.05, H[1] + 0.22, 0, 1.15, 0.17, -62, 0, 0);
      else head.push(turned(bx([0.16, 1.05, 0.16], [H[0] - 0.5, H[1] + 0.5, 0], crest), [-62, 0, 0]), turned(bx([0.1, 0.18, 0.1], [H[0] - 0.95, H[1] + 0.76, 0], dark), [-62, 0, 0]));
    },
    dress(front) {
      const bh = this.bodyH;
      front.push(turned(bx([0.8, 0.44, 0.44], [1.2, 0.3, 0], hide), [-35, 0, 0]));
      for (const f of [-0.7, -0.3, 0.1, 0.5]) front.push(bx([0.16, 0.3, 1.04], [f, bh * 0.38, 0], dark));
    },
  };
}

// The sail back (Spinosaurus kind): about 15 long, low, a tall sail of spines down its back, a long
// narrow jaw like a crocodile's with a nostril set back, strong arms with a hooked thumb claw for fishing, a deep
// paddle tail; it wades. Crystal: the sail.
function sailBack(c) {
  const hide = hex(96, 88, 70), back = hex(66, 60, 50), belly = hex(196, 180, 146), sail = hex(176, 78, 52), spine = hex(120, 50, 36), claw = hex(36, 30, 30);
  const boxes = [bx([1.3, 0.45, 0.42], [0, 0, 0], hide), bx([1.28, 0.1, 0.44], [0, 0.2, 0], back), bx([1.0, 0.1, 0.34], [0.05, -0.23, 0], belly),
    bx([0.4, 0.46, 0.38], [0.62, -0.04, 0], hide)];
  for (const s of [-1, 1]) boxes.push(bx([0.4, 0.38, 0.08], [-0.3, -0.05, s * 0.23], hide));
  // The sail: spines rising from the back, tallest over the middle, the skin between them.
  let n = 0;
  for (let f = 0.62; f >= -0.72; f -= 0.12) {
    const h = Math.max(0.12, 0.72 - 0.95 * Math.pow(Math.abs(f + 0.05) / 0.7, 2) * 0.7);
    if (c) boxes.push(lit(bx([0.13, h, 0.05], [f, 0.22 + h / 2, 0], SHINE[n % 2])), lit(bx([0.05, 0.08, 0.06], [f, 0.24 + h, 0], SHINE_TIP)));
    else boxes.push(bx([0.13, h, 0.04], [f, 0.22 + h / 2, 0], sail), bx([0.03, h + 0.04, 0.06], [f, 0.24 + h / 2, 0], spine));
    n++;
  }
  const joints = [], legs = [], moves = [];
  joints.push({ name: 'neck', from: 'body', at: at3(0.78, 0.1, 0), base: [-30, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'neckPiece', boxes: [bx([0.42, 0.22, 0.2], [0.18, 0, 0], hide), bx([0.38, 0.06, 0.16], [0.18, -0.1, 0], belly)], tip: at3(0.38, 0, 0) } });
  const head = [bx([0.24, 0.18, 0.18], [0.1, 0.02, 0], hide), bx([0.56, 0.1, 0.1], [0.48, -0.01, 0], hide), bx([0.12, 0.08, 0.13], [0.74, -0.02, 0], hide),
    bx([0.5, 0.012, 0.105], [0.48, -0.045, 0], MOUTH), bx([0.18, 0.05, 0.06], [0.22, 0.12, 0], back), bx([0.04, 0.03, 0.04], [0.4, 0.045, 0], EYE)];
  for (const s of [-1, 1]) {
    head.push(bx([0.035, 0.03, 0.01], [0.14, 0.07, s * 0.092], hex(230, 180, 60)), bx([0.015, 0.03, 0.012], [0.145, 0.07, s * 0.098], EYE));
    for (const f of [0.3, 0.38, 0.46, 0.54, 0.62, 0.72]) head.push(bx([0.018, 0.04, 0.015], [f, -0.065, s * 0.045], IVORY));
  }
  joints.push({ name: 'head', from: 'neckPiece', at: at3(0.38, 0, 0), base: [38, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'headPiece', boxes: head, tip: at3(0.8, 0, 0) } });
  const jaw = [bx([0.62, 0.05, 0.09], [0.32, -0.01, 0], belly)];
  for (const s of [-1, 1]) for (const f of [0.25, 0.35, 0.45, 0.55]) jaw.push(bx([0.016, 0.035, 0.014], [f, 0.025, s * 0.035], IVORY));
  joints.push({ name: 'jaw', from: 'headPiece', at: at3(0.1, -0.06, 0), base: [6, 0, 0], limits: [[0, 40], [0, 0], [0, 0]], limb: WIRE, part: { name: 'jawPiece', boxes: jaw, tip: at3(0.64, 0, 0) } });
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    joints.push({ name: side + 'Shoulder', from: 'body', at: at3(0.62, -0.12, s * 0.2), base: [-20, 0, 0], limits: [[-150, 90], [-40, 40], [-40, 40]], limb,
      part: { name: side + 'UpperArm', boxes: [seg(0.26, 0.1, 0.04, hide)] } });
    const hand = [seg(0.24, 0.08, 0.03, hide), { size: [0.09, 0.06, 0.08], at: [0, -0.26, 0], colour: hide },
      turned({ size: [0.03, 0.12, 0.03], at: [0.04 * s, -0.32, 0.05], colour: claw }, [40, 0, 0])];
    for (const x of [-0.02, 0.02]) hand.push({ size: [0.02, 0.07, 0.02], at: [x, -0.31, 0.03], colour: claw });
    joints.push({ name: side + 'Elbow', from: side + 'UpperArm', at: [0, -0.26, 0], base: [-50, 0, 0], limits: [[-150, 20], [0, 0], [0, 0]], limb, part: { name: side + 'Forearm', boxes: hand, tip: [0, -0.34, 0] } });
    const k = s > 0 ? 'L' : 'R';
    const foot = [{ size: [0.14, 0.06, 0.28], at: [0, -0.02, 0.08], colour: hide }, { size: [0.05, 0.05, 0.06], at: [0.04, -0.03, 0.24], colour: claw },
      { size: [0.05, 0.05, 0.06], at: [-0.04, -0.03, 0.24], colour: claw }];
    joints.push(...leg(k, 'body', at3(-0.2, -0.1, s * 0.22), 0.55, 0.62, [seg(0.55, 0.2, 0.06, hide), { size: [0.24, 0.3, 0.3], at: [0, -0.12, 0], colour: hide }],
      [seg(0.62, 0.11, 0.04, hide)], LEGCOL[i + 2], foot));
    legs.push(legGait(k, at3(-0.12, 0.06, s * 0.22), at3(1, 0.1, 0), i * 0.5, true));
  });
  // The paddle tail: tall and thin, a fin above and below it, deepest past its middle.
  let from = 'body', at = at3(-0.65, 0.05, 0);
  [[0.4, 0.28, 0.05], [0.4, 0.24, 0.1], [0.38, 0.2, 0.16], [0.36, 0.16, 0.2], [0.34, 0.12, 0.18], [0.3, 0.09, 0.12]].forEach(([len, w, fin], i) => {
    const name = 'tail' + (i + 1), list = [{ size: [w * 0.7, w, len + w * 0.3], at: [0, 0, -len / 2], colour: hide }, { size: [w * 0.72, w * 0.3, len], at: [0, w * 0.35, -len / 2], colour: back },
      { size: [0.03, fin, len * 0.9], at: [0, w / 2 + fin / 2 - 0.02, -len / 2], colour: c ? back : sail }, { size: [0.03, fin * 0.7, len * 0.9], at: [0, -w / 2 - fin * 0.35 + 0.02, -len / 2], colour: back }];
    joints.push({ name, from, at, base: [i ? 2 : -4, 0, 0], limits: [[-30, 30], [-45, 45], [-15, 15]], limb: WIRE, part: { name: name + 'Piece', boxes: list, tip: [0, 0, -len] } });
    moves.push({ joint: name, axis: 1, amp: 6, cycles: 1, phase: -i * 0.9 });
    from = name + 'Piece'; at = [0, 0, -len];
  });
  moves.push({ joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  return { scale: 3.18, body: { root: { name: 'body', at: [0, 1.2, 0], anchor: at3(0, 0, 0), boxes }, joints, wireSize: 0.02 },
    gait: { period: 1.1, duty: 0.55, stride: 0.5, lift: 0.12, bob: { amp: 0.02, cycles: 2 }, legs, moves } };
}

// The flyer (Pteranodon kind): about 5 across its wings and her height at its crest, a small furred body, a long
// toothless beak and a crest pointing back; each wing one long finger with the skin back to the legs, small clawed
// fingers at the wrist; on the ground it walks with its wings folded. Crystal: the head crest.
const FLYER_FINGER = [[1.05, 0.95, 0.75]];
const FLYER_POSES = {
  folded: { arm: [75, -25], fore: [[-80, 40], [-86, 34]], fingers: [[98, 22]], curl: [4, -3] },
  stand: { arm: [40, 10], fore: [[-10, 30], [-20, 20]], fingers: [[60, -30]], curl: [8, -4] },
  spread: { arm: [-12, 8], fore: [[-5, 4], [2, 1]], fingers: [[20, -3]], curl: [7, -3] },
};
function flyer(c) {
  const fur = hex(206, 198, 184), back = hex(120, 110, 100), skin = hex(150, 104, 84), beak = hex(222, 190, 120), crestC = hex(190, 80, 50), claw = hex(40, 34, 30);
  const boxes = [bx([0.42, 0.26, 0.24], [0, 0, 0], fur), bx([0.4, 0.06, 0.25], [0, 0.12, 0], back), bx([0.2, 0.2, 0.2], [0.24, 0.04, 0], fur)];
  const joints = [], legs = [], moves = [], webs = [], poses = {};
  joints.push({ name: 'neck', from: 'body', at: at3(0.3, 0.08, 0), base: [-55, 0, 0], limits: [[-40, 40], [-40, 40], [-20, 20]], limb: WIRE,
    part: { name: 'neckPiece', boxes: [bx([0.64, 0.1, 0.1], [0.3, 0, 0], fur)], tip: at3(0.62, 0, 0) } });
  const head = [bx([0.18, 0.14, 0.13], [0.06, 0.02, 0], fur), bx([0.2, 0.1, 0.1], [0.24, -0.01, 0], beak), bx([0.2, 0.075, 0.075], [0.42, -0.015, 0], beak),
    bx([0.18, 0.05, 0.05], [0.6, -0.02, 0], beak), bx([0.12, 0.03, 0.03], [0.74, -0.025, 0], beak)];
  for (const s of [-1, 1]) head.push(bx([0.035, 0.035, 0.01], [0.08, 0.06, s * 0.07], EYE));
  if (c) shard(head, 0.0, 0.08, 0, 0.6, 0.08, -68, 0, 0);
  else head.push(turned(bx([0.08, 0.6, 0.04], [-0.24, 0.2, 0], crestC), [-68, 0, 0]));
  joints.push({ name: 'head', from: 'neckPiece', at: at3(0.62, 0, 0), base: [55, 0, 0], limits: [[-30, 30], [-40, 40], [-20, 20]], limb: WIRE, part: { name: 'headPiece', boxes: head, tip: at3(0.8, 0, 0) } });
  [['left', 1], ['right', -1]].forEach(([side, s], i) => {
    const limb = LEGCOL[i];
    const w = makeWing({ side, s, from: 'body', at: at3(0.2, 0.08, s * 0.12), hip: at3(-0.2, -0.1, s * 0.1), k: 0.46, bone: back, skin, claw, limb,
      fingers: FLYER_FINGER, poses: FLYER_POSES, bow: 0.1, scallop: 0.2 });
    joints.push(...w.joints); webs.push(w.web); for (const [kk, v] of Object.entries(w.poses)) Object.assign(poses[kk] = poses[kk] || {}, v);
    const k = s > 0 ? 'L' : 'R';
    joints.push(...leg(k, 'body', at3(-0.15, -0.1, s * 0.1), 0.32, 0.34, [seg(0.32, 0.07, 0.03, fur)], [seg(0.34, 0.05, 0.02, back)], LEGCOL[i + 2],
      [{ size: [0.06, 0.03, 0.12], at: [0, -0.01, 0.04], colour: claw }]));
    legs.push(legGait(k, at3(-0.1, 0.03, s * 0.1), at3(-1, 0.1, 0), i * 0.5, true));
  });
  joints.push({ name: 'tail1', from: 'body', at: at3(-0.21, 0, 0), limits: [[-30, 30], [-30, 30], [-15, 15]], limb: WIRE,
    part: { name: 'tail1Piece', boxes: [{ size: [0.04, 0.04, 0.14], at: [0, 0, -0.07], colour: fur }], tip: [0, 0, -0.14] } });
  moves.push({ joint: 'neck', axis: 0, amp: 3, cycles: 2, phase: 1 });
  return { scale: 1.075, body: { root: { name: 'body', at: [0, 0.72, 0], anchor: at3(0, 0, 0), boxes }, joints, webs, wireSize: 0.015 }, poses,
    gait: { period: 0.6, duty: 0.55, stride: 0.22, lift: 0.08, flies: true, bob: { amp: 0.015, cycles: 2 }, legs, moves } };
}

// The long neck (Brachiosaurus kind): about 8 tall at its head, on straight pillar legs, the front ones longer so its
// back slopes down from the shoulders to the hips and on into the tail; a long neck rising steeply in four pieces, a
// small head with an arched crest over the nose; it walks slowly. Crystal: a ridge down its neck.
function longNeck(c) {
  const hide = hex(116, 122, 128), dark = hex(84, 88, 94), cream = hex(178, 180, 170);
  return { kind: c ? 'crystalLongNeck' : 'longNeck', bodyY: 3.3, spine: [1.6, -1.6], stride: 0.7, duty: 0.7, lift: 0.22, legZ: 0.72, l1: 1.4, l2: 1.2,
    pillar: 0.54, ownTrunk: true, frontDrop: -0.66, period: 2.0, scale: 1, legT: 0.7, pawS: 3.4, body: hide, cream, sock: hex(60, 62, 66), legLow: hide,
    headS: 0.7, bodyH: 1.8, bodyW: 2.0, tail: [[-1.0, -0.3], [-1.0, -0.25], [-0.9, -0.2], [-0.8, -0.15], [-0.7, -0.1], [-0.6, -0.05]],
    tailW: [0.95, 0.78, 0.6, 0.45, 0.32, 0.2],
    neck(joints, moves) {
      let from = 'body', at = at3(1.75, 0.95, 0);
      [[1.15, 0.8, -65], [1.1, 0.68, 8], [1.05, 0.58, 10], [1.0, 0.48, 25]].forEach(([len, w, tilt], i) => {
        const name = 'neck' + (i + 1), list = [bx([len + w * 0.4, w, w], [len / 2, 0, 0], hide), bx([len, w * 0.25, w * 0.8], [len / 2, -w * 0.45, 0], cream)];
        if (c) for (const d of [0.25, 0.7]) shard(list, len * d, w / 2 - 0.05, 0, 0.75 - i * 0.1, 0.22, 20, 0, i);
        joints.push({ name, from, at, base: [tilt, 0, 0], limits: [[-30, 30], [-30, 30], [-15, 15]], limb: WIRE, part: { name: name + 'Piece', boxes: list, tip: at3(len, 0, 0) } });
        moves.push({ joint: name, axis: 1, amp: 3, cycles: 1, phase: -i * 0.7 });
        from = name + 'Piece'; at = at3(len, 0, 0);
      });
      return { from, at: at3(0.85, 0, 0) };
    },
    head(b) {
      b([0.36, 0.26, 0.4], [0.42, -0.1, 0], hide); b([0.3, 0.22, 0.34], [0.12, 0.4, 0], dark);
      for (const s of [-1, 1]) b([0.06, 0.06, 0.02], [0.08, 0.12, s * 0.355], EYE);
    },
    // The body tipped up at the front: deep at the shoulders, narrowing over the hips, a rounded chest and belly.
    dress(front) {
      front.push(turned(bx([3.4, 1.6, 1.9], [0.05, 0.1, 0], hide), [-12, 0, 0]), turned(bx([3.0, 0.22, 1.5], [0.05, 0.95, 0], dark), [-12, 0, 0]),
        turned(bx([1.5, 1.9, 2.0], [1.3, 0.4, 0], hide), [-12, 0, 0]), turned(bx([1.1, 1.5, 2.06], [-1.25, -0.15, 0], hide), [-8, 0, 0]),
        turned(bx([2.6, 0.3, 1.6], [0.1, -0.72, 0], cream), [-12, 0, 0]), turned(bx([0.7, 1.2, 1.7], [2.05, 0.5, 0], cream), [-12, 0, 0]));
    },
  };
}

export const DINOS = { raptor: raptor(false), crystalRaptor: raptor(true), sailBack: sailBack(false), crystalSailBack: sailBack(true), flyer: flyer(false), crystalFlyer: flyer(true) };
export const DINO_FOURS = { clubTail: clubTail(false), crystalClubTail: clubTail(true), threeHorn: threeHorn(false), crystalThreeHorn: threeHorn(true),
  platedBack: platedBack(false), crystalPlatedBack: platedBack(true), crested: crested(false), crystalCrested: crested(true), longNeck: longNeck(false), crystalLongNeck: longNeck(true) };
// The kinds walked on legs, for the feet-on-the-ground checks.
export const DINO_WALKERS = [...Object.keys(DINOS), ...Object.keys(DINO_FOURS)];
