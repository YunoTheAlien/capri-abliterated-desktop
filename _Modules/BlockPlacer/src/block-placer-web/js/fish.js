// Live fish: one swimming body for every kind, its length, depth, width, tail and fins by kind and its colours from the
// kind's own (spawning.js); marks where the kind has them. Head along +z; the tail beats faster the faster it swims.
import * as THREE from './shared/three.module.min.js';
import { FISH_TYPES } from './spawning.js';

const S = (len, deep, wide, tail, fin, extra) => ({ len, deep, wide, tail, fin, extra: extra || null });
export const FISH_SHAPES = {
  cod: S(0.62, 0.2, 0.13, 0.16, 0.08, 'barbel'), herring: S(0.38, 0.11, 0.07, 0.1, 0.05), mackerel: S(0.46, 0.13, 0.09, 0.13, 0.06, 'stripes'),
  tuna: S(0.95, 0.3, 0.22, 0.3, 0.14, 'finlets'), anglerfish: S(0.5, 0.3, 0.28, 0.12, 0.08, 'lure'), clownfish: S(0.24, 0.13, 0.07, 0.08, 0.06, 'bands'),
  parrotfish: S(0.45, 0.2, 0.11, 0.12, 0.07, 'beak'), pufferfish: S(0.3, 0.27, 0.27, 0.08, 0.05, 'spines'), salmon: S(0.7, 0.18, 0.12, 0.18, 0.08, 'spots'),
  trout: S(0.5, 0.14, 0.09, 0.13, 0.06, 'spots'), carp: S(0.55, 0.22, 0.13, 0.15, 0.1, 'barbel'), perch: S(0.34, 0.15, 0.07, 0.09, 0.09, 'bands'),
  catfish: S(0.66, 0.16, 0.16, 0.14, 0.06, 'whiskers'), pike: S(0.8, 0.14, 0.1, 0.15, 0.06, 'spots'), eel: S(1.0, 0.08, 0.08, 0.05, 0.03, 'eel'),
  icefish: S(0.4, 0.12, 0.08, 0.11, 0.06, 'clear')
};

// Each kind's boxes merged once into one body and one tail, coloured per corner, shared by every fish of the kind and
// freed when the last of it goes: two draws a fish, three with a lit lure.
const shared = new Map();
function merged(list) {
  const pos = [], nor = [], col = [], idx = [], c = new THREE.Color();
  for (const b of list) {
    const g = new THREE.BoxGeometry(b.w, b.h, b.l); g.translate(b.x, b.y, b.z); c.set(b.c);
    const base = pos.length / 3, p = g.attributes.position.array;
    pos.push(...p); nor.push(...g.attributes.normal.array);
    for (let v = 0; v < p.length / 3; v++) col.push(c.r, c.g, c.b);
    for (const n of g.index.array) idx.push(n + base);
    g.dispose();
  }
  const out = new THREE.BufferGeometry();
  out.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); out.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3));
  out.setAttribute('color', new THREE.Float32BufferAttribute(col, 3)); out.setIndex(idx);
  return out;
}
function kindParts(kind) {
  if (shared.has(kind)) return shared.get(kind);
  const f = FISH_TYPES[kind], s = FISH_SHAPES[kind], root = [], tail = [], glow = [];
  const box = (list, w, h, l, x, y, z, c) => list.push({ w, h, l, x, y, z, c });
  const L = s.len, D = s.deep, W = s.wide, mark = 'rgb(28, 28, 28)';
  // Body, belly and head; an eye each side; a fin on the back and one each side.
  box(root, W, D, L * 0.68, 0, 0, -L * 0.02, f.body);
  box(root, W * 0.92, D * 0.34, L * 0.6, 0, -D * 0.36, -L * 0.02, f.belly);
  box(root, W * 0.84, D * 0.78, L * 0.2, 0, -D * 0.04, L * 0.41, f.body);
  for (const x of [-1, 1]) { box(root, 0.012, D * 0.18, D * 0.18, x * (W * 0.42 + 0.006), D * 0.12, L * 0.44, '#f4f4f0'); box(root, 0.014, D * 0.1, D * 0.1, x * (W * 0.42 + 0.008), D * 0.12, L * 0.455, '#101010'); }
  if (s.extra !== 'eel') box(root, 0.02, s.fin, L * 0.26, 0, D / 2 + s.fin / 2, -L * 0.04, f.body);
  for (const x of [-1, 1]) box(root, s.fin * 0.9, 0.015, s.fin * 1.1, x * (W / 2 + s.fin * 0.4), -D * 0.2, L * 0.2, f.belly);
  // The tail: a narrowing stalk and a fin, both on the pivot.
  box(tail, W * 0.55, D * 0.55, L * 0.16, 0, 0, -L * 0.08, f.body);
  box(tail, 0.02, Math.max(s.tail * 1.5, D * 0.7), s.tail, 0, 0, -L * 0.16 - s.tail / 2, f.body);
  // Marks by kind.
  if (s.extra === 'bands') for (const z of [L * 0.3, 0, -L * 0.28]) { box(root, W + 0.012, D + 0.012, L * 0.07, 0, 0, z, '#f8f6f0'); box(root, W + 0.006, D + 0.006, L * 0.1, 0, 0, z, mark); }
  if (s.extra === 'stripes') for (let z = -L * 0.28; z < L * 0.3; z += L * 0.12) box(root, W + 0.01, D * 0.3, L * 0.03, 0, D * 0.33, z, mark);
  if (s.extra === 'spots') for (const [x, y, z] of [[1, 0.2, 0.2], [-1, 0.25, 0.05], [1, 0.1, -0.15], [-1, 0.15, -0.25], [1, 0.3, -0.05]]) box(root, 0.012, D * 0.1, D * 0.1, x * (W / 2 + 0.004), D * y, L * z, mark);
  if (s.extra === 'lure') { box(root, 0.02, D * 0.6, 0.02, 0, D * 0.75, L * 0.42, f.belly); box(glow, 0.06, 0.06, 0.06, 0, D * 1.08, L * 0.5, '#f6ec74'); box(root, W * 0.9, D * 0.14, 0.04, 0, -D * 0.22, L * 0.52, '#e8e4d8'); }
  if (s.extra === 'whiskers' || s.extra === 'barbel') for (const x of [-1, 1]) box(root, 0.012, 0.012, s.extra === 'whiskers' ? L * 0.25 : L * 0.08, x * W * 0.3, -D * 0.25, L * (s.extra === 'whiskers' ? 0.6 : 0.53), '#2a2420');
  if (s.extra === 'beak') box(root, W * 0.6, D * 0.3, L * 0.08, 0, -D * 0.1, L * 0.54, '#f0f0e0');
  if (s.extra === 'spines') for (const [x, y] of [[1, 0], [-1, 0], [0, 1], [0, -1], [0.7, 0.7], [-0.7, 0.7], [0.7, -0.7], [-0.7, -0.7]]) box(root, 0.03, 0.03, 0.03, x * (W / 2 + 0.02), y * (D / 2 + 0.02), 0, '#f4ecc0');
  if (s.extra === 'finlets') for (let z = -L * 0.3; z < -L * 0.1; z += L * 0.05) box(root, 0.015, 0.03, 0.03, 0, D / 2 + 0.015, z, '#e8d040');
  // A lit part (the anglerfish's lure) draws unlit as its own third piece.
  const clear = s.extra === 'clear', parts = { body: merged(root), tail: merged(tail), tailAt: -L * 0.36, size: L, users: 0,
    mat: new THREE.MeshLambertMaterial({ vertexColors: true, transparent: clear, opacity: clear ? 0.8 : 1 }),
    glow: glow.length ? merged(glow) : null, glowMat: glow.length ? new THREE.MeshBasicMaterial({ vertexColors: true }) : null };
  shared.set(kind, parts);
  return parts;
}

// A fish's body: a group with its tail on a pivot to beat, its kind and size; dispose() lets go of its kind's parts.
export function makeFishBody(type) {
  const kind = FISH_SHAPES[type] && FISH_TYPES[type] ? type : 'cod', sh = kindParts(kind), root = new THREE.Group();
  let gone = false; sh.users++;
  root.add(new THREE.Mesh(sh.body, sh.mat));
  const tail = new THREE.Group(); tail.position.set(0, 0, sh.tailAt); tail.add(new THREE.Mesh(sh.tail, sh.mat)); root.add(tail);
  if (sh.glow) root.add(new THREE.Mesh(sh.glow, sh.glowMat));
  return {
    root, tail, type, size: sh.size,
    // The tail's beat at time t (seconds), quicker and wider swimming fast; the body sways a little against it.
    wag(t, speed) { const a = Math.sin(t * (4 + speed * 8)) * (0.25 + Math.min(0.35, speed * 0.25)); tail.rotation.y = a; root.children[0].rotation.y = -a * 0.15; },
    dispose() {
      if (gone) return; gone = true;
      if (--sh.users > 0) return;
      sh.body.dispose(); sh.tail.dispose(); sh.mat.dispose(); if (sh.glow) { sh.glow.dispose(); sh.glowMat.dispose(); } shared.delete(kind);
    }
  };
}
