// The animation maker (chapter 60, pictured _Check/1835 to 1840): in the blueprint world a figure is posed by its
// joints' balls and rings, keyed on a timeline, and saved as named clips (walk, idle, attack), one at a time; the
// blueprint layers them.
import * as THREE from './shared/three.module.min.js';
import { drives, STOCK_CLIPS } from './figure.js';

const R = Math.PI / 180, D = 180 / Math.PI;
const AXES = [[1, 0, 0], [0, 1, 0], [0, 0, 1]].map(v => new THREE.Vector3(...v));
const RING_COLOURS = ['#eb4646', '#50d25a', '#4682ff'], ORANGE = '#ffa01e';
const EASE_NAMES = ['ease in-out', 'linear', 'ease in', 'ease out'];
const FIGURES = ['body', 'spider', 'chicken', 'fox', 'ferret'];
const MOST_FRAMES = 120;

// ctx: scene, camera, canvas, toast, readFile, writeFile, figure(kind) giving { walker, anim, body, gone() },
// enter() into the blueprint world, show(on) for the game's own bars and marks.
export function makeMaker(ctx) {
  const { scene, camera, canvas } = ctx;
  const root = document.getElementById('anim'), tip = document.getElementById('animTip');
  const st = {
    on: false, kind: 'body', fig: null, clips: [], clip: null, frame: 0, playing: false, loop: true, ease: 'ease in-out', snap: false,
    pick: null, hover: null, drag: null, key: null, orbit: { yaw: 0.6, pitch: 0.25, dist: 3, at: new THREE.Vector3() },
    rest: new Map(), saveAt: 0,
  };
  const giz = new THREE.Group(); giz.visible = false; scene.add(giz);
  const viewRing = new THREE.Group(); scene.add(viewRing); viewRing.visible = false;
  const mat = c => new THREE.MeshBasicMaterial({ color: c, depthTest: false, transparent: true });
  const pick = { mats: new Map(), outlines: [] };

  // ---- the figure and its clips ----
  const clipKey = c => c.name;
  function stockClips(kind) { return (STOCK_CLIPS[kind] || []).map(c => JSON.parse(JSON.stringify(c))); }
  function load(kind, then) {
    ctx.readFile('animations', kind, data => {
      const mine = data && Array.isArray(data.clips) ? data.clips.filter(c => c && c.name && c.keys) : [];
      const all = stockClips(kind).filter(c => !mine.some(m => m.name === c.name)).concat(mine);
      st.clips = all.length ? all : [blank('walk')];
      then();
    });
  }
  function blank(name) { return { name, kind: 'loop', frames: 12, fps: 12, keys: {} }; }
  function saveSoon() { st.saveAt = performance.now() + 600; }
  function saveNow() { st.saveAt = 0; ctx.writeFile('animations', st.kind, { kind: st.kind, clips: st.clips }); }
  function setFigure(kind) {
    if (st.fig) st.fig.gone();
    st.kind = FIGURES.includes(kind) ? kind : 'body';
    st.fig = ctx.figure(st.kind);
    st.fig.body.wire(true);
    st.rest = new Map([...st.fig.body.joints].map(([n, j]) => [n, j.pivot.quaternion.clone()]));
    st.rest.set('anchor', [st.fig.body.base.position.clone(), st.fig.body.base.quaternion.clone()]);
    const box = new THREE.Box3().setFromObject(st.fig.body.root), size = box.getSize(new THREE.Vector3());
    st.orbit.at.copy(box.getCenter(new THREE.Vector3())); st.orbit.dist = Math.max(1.2, size.length() * 1.15) + 0.7;
    st.orbit.yaw = st.fig.walker.heading + 0.6; st.orbit.pitch = 0.25;
    unpick(); st.key = null; st.clips = []; st.clip = null;
    load(st.kind, () => { st.clip = st.clips[0]; st.frame = 0; poseNow(); draw(); });
  }

  // The figure posed: its standing pose, then the clip being made.
  function poseNow(dt = 0) {
    if (!st.fig || st.drag) return;
    const body = st.fig.body, anim = st.fig.anim;
    for (const [n, j] of body.joints) j.pivot.quaternion.copy(st.rest.get(n));
    const [bp, bq] = st.rest.get('anchor'); body.base.position.copy(bp); body.base.quaternion.copy(bq);
    anim.layers.clear();
    if (st.clip) anim.play(st.clip, 0);
    const secs = st.frame / (st.clip ? st.clip.fps || 12 : 12);
    for (const l of anim.layers.values()) l.t = secs;
    anim.apply();
    body.root.updateMatrixWorld(true);
  }

  // ---- picking: a ball, the O between them, or the anchor diamond, nearest on screen ----
  const mouse = new THREE.Vector2(), ray = new THREE.Raycaster();
  function toScreen(v) { const p = v.clone().project(camera), r = canvas.getBoundingClientRect(); return [(p.x + 1) / 2 * r.width + r.left, (1 - p.y) / 2 * r.height + r.top, p.z]; }
  function aimRay(e) { const r = canvas.getBoundingClientRect(); mouse.set((e.clientX - r.left) / r.width * 2 - 1, -(e.clientY - r.top) / r.height * 2 + 1); ray.setFromCamera(mouse, camera); return ray; }
  function handleAt(e) {
    if (!st.fig) return null;
    let best = null, bestD = 14;
    for (const h of st.fig.body.handles) {
      const [x, y, z] = toScreen(h.getWorldPosition(new THREE.Vector3()));
      const d = Math.hypot(x - e.clientX, y - e.clientY);
      if (z < 1 && d < bestD) { bestD = d; best = h; }
    }
    return best;
  }
  function unpick() {
    for (const [m, was] of pick.mats) m.material = was; pick.mats.clear();
    for (const o of pick.outlines) o.parent && o.parent.remove(o); pick.outlines.length = 0;
    st.pick = null; giz.visible = false; viewRing.visible = false; drawInputs();
  }
  function sideOf(j) { const out = []; st.fig.body.parts.get(j.part).traverse(o => { if (o.isMesh && st.fig.body.solids.includes(o)) out.push(o); }); return out; }
  function outline(meshes) {
    const m = new THREE.MeshBasicMaterial({ color: ORANGE, side: THREE.BackSide });
    for (const mesh of meshes) { const o = new THREE.Mesh(mesh.geometry, m); o.scale.setScalar(1.08); mesh.add(o); pick.outlines.push(o); }
  }
  // A joint's O or its outer ball picks it, to turn its outer side; the diamond picks the anchor.
  function choose(h) {
    unpick();
    if (!h) return;
    const body = st.fig.body;
    let p = null;
    if (h.userData.anchor) p = { anchor: true };
    else if (h.userData.joint) p = { joint: h.userData.joint };
    else return;
    st.pick = p;
    if (p.anchor) outline(body.solids.slice());
    else outline(sideOf(body.joints.get(p.joint)));
    const hi = mat(ORANGE);
    for (const b of body.handles) if ((p.anchor && b.userData.anchor) || (!p.anchor && b.userData.joint === p.joint)) { pick.mats.set(b, b.material); b.material = hi; }
    build(); drawInputs(); draw();
  }

  // ---- the rings: square to the picked part, on its O; outside the joint's limits dim ----
  const parts = { rings: [], hits: [], arrows: [], arrowHits: [], extra: new THREE.Group() };
  function frameOf() {
    const body = st.fig.body;
    if (st.pick.anchor) return { pivot: body.base, O: body.diamond.getWorldPosition(new THREE.Vector3()), q: body.base.getWorldQuaternion(new THREE.Quaternion()) };
    const j = body.joints.get(st.pick.joint);
    return { pivot: j.pivot, j, O: j.pivot.getWorldPosition(new THREE.Vector3()), q: j.pivot.getWorldQuaternion(new THREE.Quaternion()) };
  }
  function radius() { const b = st.fig.body; return b.size * 6.5 * b.root.scale.x; }
  function arcTube(r, from, to, axis, tube, colour) {
    const ref = axis === 1 ? new THREE.Vector3(0, 0, 1) : new THREE.Vector3(0, -1, 0), other = AXES[axis].clone().cross(ref), pts = [];
    const n = Math.max(4, Math.ceil(Math.abs(to - from) / (Math.PI / 48)));
    for (let i = 0; i <= n; i++) { const t = from + (to - from) * i / n; pts.push(ref.clone().multiplyScalar(Math.cos(t) * r).addScaledVector(other, Math.sin(t) * r)); }
    const m = new THREE.Mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts), n * 2, tube, 6, false), mat(colour));
    m.renderOrder = 20; return m;
  }
  function clearGroup(g) { while (g.children.length) { const c = g.children.pop(); c.geometry && c.geometry.dispose(); } }
  function build() {
    clearGroup(giz); parts.rings = []; parts.hits = []; parts.arrows = []; parts.arrowHits = [];
    if (!st.pick) return;
    const r = radius(), f = frameOf(), body = st.fig.body;
    const cur = st.pick.anchor ? [0, 0, 0] : body.angle(st.pick.joint), lim = st.pick.anchor ? null : body.joints.get(st.pick.joint).limits;
    for (let a = 0; a < 3; a++) {
      const rr = r * (1 - a * 0.01), dim = new THREE.Color(RING_COLOURS[a]).multiplyScalar(0.38).getStyle();
      const g = new THREE.Group(); g.userData.axis = a;
      const open = !lim || lim[a][1] - lim[a][0] >= 360;
      if (open) g.add(arcTube(rr, -Math.PI, Math.PI, a, r * 0.022, RING_COLOURS[a]));
      else {
        const lo = Math.max(-Math.PI, (lim[a][0] - cur[a]) * R), hi = Math.min(Math.PI, (lim[a][1] - cur[a]) * R);
        g.add(arcTube(rr, -Math.PI, Math.PI, a, r * 0.012, dim));
        if (hi > lo) g.add(arcTube(rr, lo, hi, a, r * 0.024, RING_COLOURS[a]));
      }
      const hit = arcTube(rr, -Math.PI, Math.PI, a, r * 0.09, '#000'); hit.material.visible = false; hit.userData.axis = a;
      g.add(hit); giz.add(g); parts.rings.push(g); parts.hits.push(hit);
      // The axis line and its letter from O.
      const line = new THREE.Mesh(new THREE.CylinderGeometry(r * 0.01, r * 0.01, r * 0.62, 6), mat(RING_COLOURS[a]));
      line.position.copy(AXES[a]).multiplyScalar(r * 0.31); line.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), AXES[a]); line.renderOrder = 21; giz.add(line);
      const letter = sprite('xyz'[a], RING_COLOURS[a], r * 0.22); letter.position.copy(AXES[a]).multiplyScalar(r * 0.78); giz.add(letter);
      if (st.pick.anchor) {
        const shaft = new THREE.Mesh(new THREE.CylinderGeometry(r * 0.02, r * 0.02, r * 1.3, 6), mat(RING_COLOURS[a])), head = new THREE.Mesh(new THREE.ConeGeometry(r * 0.08, r * 0.24, 10), mat(RING_COLOURS[a]));
        const up = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), AXES[a]);
        shaft.position.copy(AXES[a]).multiplyScalar(r * 0.95); shaft.quaternion.copy(up); head.position.copy(AXES[a]).multiplyScalar(r * 1.7); head.quaternion.copy(up);
        shaft.renderOrder = head.renderOrder = 22; giz.add(shaft, head);
        const hitA = new THREE.Mesh(new THREE.CylinderGeometry(r * 0.1, r * 0.1, r * 1.6, 6), mat('#000')); hitA.material.visible = false;
        hitA.position.copy(AXES[a]).multiplyScalar(r * 1.05); hitA.quaternion.copy(up); hitA.userData.move = a; giz.add(hitA); parts.arrowHits.push(hitA);
      }
    }
    const dot = new THREE.Mesh(new THREE.SphereGeometry(r * 0.05, 12, 8), mat('#ffffff')); dot.renderOrder = 23; giz.add(dot);
    giz.add(parts.extra);
    // The grey view ring turns the part round the line of sight.
    clearGroup(viewRing);
    const vr = new THREE.Mesh(new THREE.TorusGeometry(r * 1.22, r * 0.008, 6, 96), mat('#969eac')); vr.renderOrder = 19; viewRing.add(vr);
    const vh = new THREE.Mesh(new THREE.TorusGeometry(r * 1.22, r * 0.07, 6, 48), mat('#000')); vh.material.visible = false; vh.userData.view = true; viewRing.add(vh);
    parts.viewHit = vh;
    follow(); giz.visible = true; viewRing.visible = true; hoverArrows();
  }
  function follow() {
    if (!st.pick) return;
    const f = frameOf(); giz.position.copy(f.O); giz.quaternion.copy(f.q);
    viewRing.position.copy(f.O); viewRing.quaternion.copy(camera.quaternion);
  }
  function sprite(text, colour, size) {
    const c = document.createElement('canvas'); c.width = c.height = 64;
    const g = c.getContext('2d'); g.font = '600 44px Segoe UI, sans-serif'; g.fillStyle = colour; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(text, 32, 34);
    const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), depthTest: false, transparent: true }));
    s.scale.setScalar(size); s.renderOrder = 24; return s;
  }
  // Curved arrows either way along the ring under the mouse.
  function hoverArrows() {
    clearGroup(parts.extra);
    if (!st.hover || st.hover.axis == null) return;
    const a = st.hover.axis, r = radius() * 1.16, t = st.hover.t;
    for (const s of [1, -1]) {
      const from = t + s * 0.16, to = t + s * 0.58;
      parts.extra.add(arcTube(r, Math.min(from, to), Math.max(from, to), a, radius() * 0.018, RING_COLOURS[a]));
      const ref = a === 1 ? new THREE.Vector3(0, 0, 1) : new THREE.Vector3(0, -1, 0), other = AXES[a].clone().cross(ref);
      const at = ref.clone().multiplyScalar(Math.cos(to) * r).addScaledVector(other, Math.sin(to) * r);
      const along = ref.clone().multiplyScalar(-Math.sin(to)).addScaledVector(other, Math.cos(to)).multiplyScalar(s);
      const cone = new THREE.Mesh(new THREE.ConeGeometry(radius() * 0.06, radius() * 0.16, 10), mat(RING_COLOURS[a]));
      cone.position.copy(at); cone.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), along.normalize()); cone.renderOrder = 22; parts.extra.add(cone);
    }
  }
  function ringUnder(e) {
    if (!st.pick) return null;
    const r = aimRay(e), hits = r.intersectObjects([...parts.hits, ...parts.arrowHits, parts.viewHit].filter(Boolean), false);
    if (!hits.length) return null;
    const h = hits[0].object;
    if (h.userData.move != null) return { move: h.userData.move };
    if (h.userData.view) return { view: true };
    const local = giz.worldToLocal(hits[0].point.clone()), a = h.userData.axis;
    const ref = a === 1 ? new THREE.Vector3(0, 0, 1) : new THREE.Vector3(0, -1, 0), other = AXES[a].clone().cross(ref);
    return { axis: a, t: Math.atan2(local.dot(other), local.dot(ref)) };
  }

  // ---- dragging: a ring turns the part on its own axis; an arrow moves the anchor; Shift snaps 15, Alt is fine ----
  function planeHit(e, O, n) {
    const r = aimRay(e).ray, den = r.direction.dot(n);
    if (Math.abs(den) < 1e-4) return null;
    const t = O.clone().sub(r.origin).dot(n) / den;
    return t > 0 ? r.origin.clone().addScaledVector(r.direction, t) : null;
  }
  function startDrag(e, under) {
    const f = frameOf();
    const axisW = under.view ? camera.getWorldDirection(new THREE.Vector3()).negate() : under.move != null ? AXES[under.move].clone().applyQuaternion(f.q) : AXES[under.axis].clone().applyQuaternion(f.q);
    st.drag = { under, O: f.O.clone(), axisW, startQ: f.pivot.quaternion.clone(), startPos: f.pivot.position.clone(), worldQ: f.q.clone(), x: e.clientX, y: e.clientY,
      from: under.move != null ? null : planeHit(e, f.O, axisW), along: under.move != null ? alongAxis(e, f.O, axisW) : 0 };
  }
  function alongAxis(e, O, dir) {
    const r = aimRay(e).ray, w0 = r.origin.clone().sub(O), b = r.direction.dot(dir), d = r.direction.dot(w0), e2 = dir.dot(w0), den = 1 - b * b;
    return den < 1e-6 ? 0 : (e2 - b * d) / den;
  }
  function dragTo(e) {
    const dg = st.drag, body = st.fig.body, f = frameOf();
    if (dg.under.move != null) {
      const t = alongAxis(e, dg.O, dg.axisW) - dg.along;
      const world = body.base.parent.localToWorld(dg.startPos.clone()).addScaledVector(dg.axisW, e.altKey ? t * 0.25 : t);
      body.base.position.copy(body.base.parent.worldToLocal(world));
      showTip(e, 'xyz'[dg.under.move].toUpperCase() + '  ' + (t >= 0 ? '+' : '') + t.toFixed(2));
    } else {
      let deg;
      const now = dg.from && planeHit(e, dg.O, dg.axisW);
      if (dg.from && now) {
        const a = dg.from.clone().sub(dg.O), b = now.clone().sub(dg.O);
        deg = Math.atan2(a.clone().cross(b).dot(dg.axisW), a.dot(b)) * D;
      } else deg = (e.clientX - dg.x) * 0.5;
      if (e.altKey) deg *= 0.25;
      if (e.shiftKey) deg = Math.round(deg / 15) * 15;
      turnBy(dg, deg);
    }
    body.root.updateMatrixWorld(true); follow();
    if (!st.pick.anchor) { rebuildArcs(); drawInputs(); }
  }
  // Turned on the axis in the part's own frame (or the view's), then held inside the joint's limits.
  function turnBy(dg, deg) {
    const body = st.fig.body, pivot = frameOf().pivot;
    let q;
    if (dg.under.view) { const parentQ = pivot.parent.getWorldQuaternion(new THREE.Quaternion()); const w = new THREE.Quaternion().setFromAxisAngle(dg.axisW, deg * R).multiply(dg.worldQ); q = parentQ.invert().multiply(w); }
    else q = dg.startQ.clone().multiply(new THREE.Quaternion().setFromAxisAngle(AXES[dg.under.axis], deg * R));
    if (st.pick.anchor) { pivot.quaternion.copy(q); showTipAt(dg, 'Turn  ' + Math.round(deg) + '°'); return; }
    const j = body.joints.get(st.pick.joint), off = j.restQ ? j.restQ.clone().invert().multiply(q) : q;
    const e = new THREE.Euler().setFromQuaternion(off, 'YXZ');
    const v = body.turn(st.pick.joint, e.x * D, e.y * D, e.z * D);
    const a = dg.under.view ? 1 : dg.under.axis;
    showTipAt(dg, dg.under.view ? 'View  ' + Math.round(deg) + '°' : 'XYZ'[a] + '  ' + Math.round(v[a]) + '°');
  }
  function rebuildArcs() { const keep = st.hover; build(); st.hover = keep; hoverArrows(); }
  function endDrag() {
    const dg = st.drag; st.drag = null; tip.hidden = true;
    if (dg) keyPicked();
  }
  function showTip(e, text) { tip.hidden = false; tip.textContent = text; tip.style.left = e.clientX + 22 + 'px'; tip.style.top = e.clientY + 20 + 'px'; }
  function showTipAt(dg, text) { if (dg.e) showTip(dg.e, text); else { tip.hidden = false; tip.textContent = text; } }

  // ---- keys ----
  function valueOf(name) {
    const body = st.fig.body;
    if (name !== 'anchor') return body.angle(name).map(v => Math.round(v * 100) / 100);
    const [bp] = st.rest.get('anchor'), e = new THREE.Euler().setFromQuaternion(body.base.quaternion, 'YXZ');
    return [body.base.position.x - bp.x, body.base.position.y - bp.y, body.base.position.z - bp.z, e.x * D, e.y * D, e.z * D].map(v => Math.round(v * 1000) / 1000);
  }
  function setKey(name, f, v) {
    const c = st.clip; if (!c) return;
    const list = c.keys[name] = c.keys[name] || [];
    const at = list.find(k => k.f === f);
    if (at) at.v = v; else list.push({ f, v, ease: st.snap ? 'snap' : st.ease });
    list.sort((a, b) => a.f - b.f);
    if (c.off) c.off = c.off.filter(n => n !== name);
    st.key = { name, f }; saveSoon(); draw();
  }
  function keyPicked() { if (st.pick && st.clip) setKey(st.pick.anchor ? 'anchor' : st.pick.joint, Math.round(st.frame), valueOf(st.pick.anchor ? 'anchor' : st.pick.joint)); }

  // ---- the panel: the bar and the grid ----
  root.innerHTML = '<div class="ab">'
    + '<button data-a="play">|&gt;</button><button data-a="loop" class="on">Loop</button>'
    + '<select data-a="figure">' + FIGURES.map(k => '<option value="' + k + '">' + (k === 'body' ? 'Her body' : k[0].toUpperCase() + k.slice(1)) + '</option>').join('') + '</select>'
    + '<span class="l">Clip</span><select data-a="clip"></select><span class="l">Name</span><input data-a="name" spellcheck="false">'
    + '<span class="l">Kind</span><button data-a="kind" data-v="loop">Loop</button><button data-a="kind" data-v="once">Once</button>'
    + '<span class="t mono" data-a="time"></span></div>'
    + '<div class="ab"><span class="gap"></span><button data-a="snap" data-v="snap">Snap</button><button data-a="snap" data-v="tween">Tween</button><select data-a="ease">' + EASE_NAMES.map(n => '<option>' + n + '</option>').join('') + '</select>'
    + '<button data-a="key">Key</button><span class="j" data-a="joint"></span>'
    + ['X', 'Y', 'Z'].map((a, i) => '<span class="ax a' + i + '">' + a + '</span><input class="deg" data-a="deg" data-i="' + i + '" spellcheck="false">').join('') + '</div>'
    + '<div class="ag"><canvas data-a="grid"></canvas></div>';
  const el = a => root.querySelector('[data-a="' + a + '"]'), els = a => [...root.querySelectorAll('[data-a="' + a + '"]')];
  const grid = el('grid'), g2 = grid.getContext('2d');
  const G = { names: 150, ruler: 20, row: 18, left: 0 };
  root.addEventListener('mousedown', e => e.stopPropagation());
  root.addEventListener('click', e => {
    const b = e.target.closest('[data-a]'); if (!b) return;
    const a = b.dataset.a, c = st.clip;
    if (a === 'play') { st.playing = !st.playing; }
    else if (a === 'loop') st.loop = !st.loop;
    else if (a === 'kind' && c) { c.kind = b.dataset.v; saveSoon(); }
    else if (a === 'snap') { st.snap = b.dataset.v === 'snap'; const k = selectedKey(); if (k) { k.ease = st.snap ? 'snap' : st.ease; saveSoon(); } }
    else if (a === 'key') keyPicked();
    else return;
    draw(); drawInputs();
  });
  root.addEventListener('change', e => {
    const a = e.target.dataset.a, c = st.clip;
    if (a === 'figure') setFigure(e.target.value);
    else if (a === 'clip') {
      if (e.target.value === '+') { let n = 1; while (st.clips.some(x => x.name === 'clip ' + n)) n++; st.clips.push(blank('clip ' + n)); st.clip = st.clips[st.clips.length - 1]; saveSoon(); }
      else st.clip = st.clips.find(x => clipKey(x) === e.target.value) || st.clip;
      st.frame = 0; st.key = null; poseNow();
    } else if (a === 'name' && c) { const n = e.target.value.trim().slice(0, 40); if (n && !st.clips.some(x => x !== c && x.name === n)) { c.name = n; saveSoon(); } }
    else if (a === 'ease') { st.ease = e.target.value; const k = selectedKey(); if (k && k.ease !== 'snap') { k.ease = st.ease; saveSoon(); } }
    else if (a === 'deg' && st.pick && !st.pick.anchor) {
      const v = st.fig.body.angle(st.pick.joint); v[Number(e.target.dataset.i)] = Number(e.target.value) || 0;
      st.fig.body.turn(st.pick.joint, ...v); st.fig.body.root.updateMatrixWorld(true); keyPicked(); follow(); build();
    }
    draw(); drawInputs();
  });
  function selectedKey() { const k = st.key, list = k && st.clip && st.clip.keys[k.name]; return list ? list.find(x => x.f === k.f) : null; }
  function rows() { return st.fig ? ['anchor', ...st.fig.body.joints.keys()] : []; }
  function draw() {
    if (!st.on || !st.fig) return;
    const c = st.clip;
    el('clip').innerHTML = st.clips.map(x => '<option' + (x === c ? ' selected' : '') + '>' + x.name.replace(/</g, '') + '</option>').join('') + '<option value="+">+ New clip</option>';
    el('figure').value = st.kind;
    if (document.activeElement !== el('name')) el('name').value = c ? c.name : '';
    els('kind').forEach(b => b.classList.toggle('on', !!c && c.kind === b.dataset.v));
    els('snap').forEach(b => b.classList.toggle('on', (b.dataset.v === 'snap') === st.snap));
    el('ease').value = st.ease; el('ease').disabled = st.snap;
    el('loop').classList.toggle('on', st.loop); el('play').innerHTML = st.playing ? '||' : '|&gt;'; el('play').classList.toggle('on', st.playing);
    const fps = c ? c.fps || 12 : 12, frames = c ? c.frames : 12;
    el('time').textContent = (st.frame / fps).toFixed(2) + ' s / ' + (frames / fps).toFixed(2) + ' s    frame ' + Math.min(frames, Math.floor(st.frame) + 1) + ' / ' + frames + '    ' + fps + ' fps';
    drawGrid();
  }
  function drawInputs() {
    const p = st.pick, body = st.fig && st.fig.body;
    el('joint').textContent = p ? (p.anchor ? 'Anchor' : p.joint) : '';
    const v = p && body ? (p.anchor ? valueOf('anchor').slice(3) : body.angle(p.joint)) : null;
    els('deg').forEach((x, i) => { if (document.activeElement !== x) x.value = v ? Math.round(v[i]) + '°' : ''; x.disabled = !p || !!p.anchor; });
  }
  function cellW() { const frames = st.clip ? st.clip.frames : 12; return Math.max(6, (grid.clientWidth - G.names - 10) / Math.max(frames + 1, 13)); }
  function drawGrid() {
    const w = grid.clientWidth, h = grid.clientHeight, dpr = devicePixelRatio || 1;
    if (grid.width !== Math.round(w * dpr) || grid.height !== Math.round(h * dpr)) { grid.width = Math.round(w * dpr); grid.height = Math.round(h * dpr); }
    const g = g2; g.setTransform(dpr, 0, 0, dpr, 0, 0); g.clearRect(0, 0, w, h);
    const c = st.clip, frames = c ? c.frames : 12, cw = cellW(), x0 = G.names, fps = c ? c.fps || 12 : 12;
    g.fillStyle = '#211e1c'; g.fillRect(0, 0, w, G.ruler);
    g.font = '11px Segoe UI'; g.fillStyle = '#a79c91';
    for (let f = 0; f <= frames; f++) { const x = x0 + f * cw; g.fillRect(x, G.ruler - (f % 6 ? 3 : 6), 1, f % 6 ? 3 : 6); if (f % 6 === 0) g.fillText((f / fps).toFixed(2), x + 2, 11); }
    g.fillStyle = '#e5a93a'; g.fillRect(x0, G.ruler - 3, frames * cw, 3); g.fillRect(x0 + frames * cw - 3, 2, 6, G.ruler - 2);
    const list = rows(), lim = Math.floor((h - G.ruler) / G.row);
    G.top = Math.max(0, Math.min(G.top || 0, list.length - lim));
    list.slice(G.top, G.top + lim).forEach((name, i) => {
      const y = G.ruler + i * G.row, on = !!c && drives(c).includes(name), sel = st.pick && (st.pick.anchor ? name === 'anchor' : st.pick.joint === name);
      g.fillStyle = sel ? '#2b2214' : i % 2 ? '#1d1a18' : '#1a1817'; g.fillRect(0, y, w, G.row - 1);
      g.strokeStyle = on ? '#e5a93a' : '#5a514a'; g.strokeRect(6.5, y + 3.5, 11, 11);
      if (on) { g.strokeStyle = '#ffc878'; g.lineWidth = 2; g.beginPath(); g.moveTo(8.5, y + 9); g.lineTo(11, y + 12); g.lineTo(15.5, y + 6); g.stroke(); g.lineWidth = 1; }
      const limb = name === 'anchor' ? '#ffdc3c' : st.fig.body.joints.get(name).limb || '#7ff6ff';
      g.fillStyle = on ? limb : '#3a3430'; g.fillRect(24, y + 5, 8, 8);
      g.fillStyle = sel ? '#ffc882' : on ? '#ede6de' : '#5f564e'; g.fillText(name === 'anchor' ? 'Anchor' : name, 38, y + 13);
      const keys = c ? c.keys[name] || [] : [], yc = y + G.row / 2;
      if (!c || !keys.length) return;
      if (!on) g.globalAlpha = 0.35;
      keys.forEach((k, n) => {
        const nx = keys[n + 1] ? keys[n + 1].f : c.kind === 'loop' && keys.length > 1 ? frames : null;
        if (nx == null) return;
        const xa = x0 + (k.f + 0.5) * cw, xb = x0 + (nx + 0.5) * cw;
        if (k.ease === 'snap') { g.fillStyle = '#26221f'; g.fillRect(xa, yc - 4, xb - xa, 8); g.strokeStyle = '#74695f'; g.strokeRect(xb - 6.5, yc - 4.5, 5, 9); }
        else { g.fillStyle = limb + '48'; g.fillRect(xa, yc - 4, xb - xa, 8); g.fillStyle = limb; g.fillRect(xa, yc - 0.5, xb - xa - 7, 1); g.beginPath(); g.moveTo(xb - 7, yc - 4); g.lineTo(xb - 7, yc + 4); g.lineTo(xb - 1, yc); g.fill(); }
      });
      for (const k of keys) {
        const x = x0 + (k.f + 0.5) * cw, picked = st.key && st.key.name === name && st.key.f === k.f;
        g.fillStyle = limb; g.strokeStyle = picked ? '#ffa01e' : '#0a0c14'; g.lineWidth = picked ? 2 : 1;
        g.beginPath(); if (k.ease === 'snap') g.rect(x - 5, yc - 5, 10, 10); else g.arc(x, yc, 5, 0, Math.PI * 2); g.fill(); g.stroke(); g.lineWidth = 1;
      }
      g.globalAlpha = 1;
    });
    const px = x0 + (st.frame + 0.5) * cw;
    g.fillStyle = '#ff505a'; g.beginPath(); g.moveTo(px - 6, 0); g.lineTo(px + 6, 0); g.lineTo(px, 11); g.fill(); g.fillRect(px - 1, 0, 2, h);
  }
  // The grid: a keyed joint's tick leaves it out or back in, a click on the ruler or a row moves the playhead, a key
  // is picked and dragged along its row, the end mark sets the clip's length.
  let gdrag = null;
  grid.addEventListener('mousedown', e => {
    const r = grid.getBoundingClientRect(), x = e.clientX - r.left, y = e.clientY - r.top, c = st.clip; if (!c) return;
    const cw = cellW(), f = Math.max(0, Math.round((x - G.names) / cw - 0.5)), row = Math.floor((y - G.ruler) / G.row) + (G.top || 0), name = rows()[row];
    if (y < G.ruler) { if (Math.abs(x - (G.names + c.frames * cw)) < 6) gdrag = { end: true }; else { st.frame = Math.min(c.frames, f); st.playing = false; gdrag = { head: true }; poseNow(); } draw(); return; }
    if (!name) return;
    if (x < 20) { if (!(c.keys[name] || []).length) return; const off = c.off || []; c.off = off.includes(name) ? off.filter(n => n !== name) : [...off, name]; saveSoon(); poseNow(); draw(); return; }
    if (x < G.names) { const h = name === 'anchor' ? st.fig.body.diamond : st.fig.body.handles.find(b => b.userData.joint === name); choose(h); return; }
    const k = (c.keys[name] || []).find(k => Math.abs(G.names + (k.f + 0.5) * cw - x) < 7);
    if (k) { st.key = { name, f: k.f }; st.snap = k.ease === 'snap'; if (!st.snap) st.ease = k.ease; gdrag = { key: k, name }; }
    st.frame = Math.min(c.frames, k ? k.f : f); st.playing = false; poseNow(); draw(); drawInputs();
  });
  addEventListener('mousemove', e => {
    if (!gdrag || !st.clip) return;
    const r = grid.getBoundingClientRect(), cw = cellW(), c = st.clip;
    const f = Math.max(0, Math.round((e.clientX - r.left - G.names) / cw - 0.5));
    if (gdrag.end) { c.frames = Math.max(1, Math.min(MOST_FRAMES, Math.round((e.clientX - r.left - G.names) / cw))); for (const n of Object.keys(c.keys)) c.keys[n] = c.keys[n].filter(k => k.f <= c.frames); st.frame = Math.min(st.frame, c.frames); saveSoon(); }
    else if (gdrag.key) { const list = c.keys[gdrag.name]; const to = Math.min(c.frames, f); if (!list.some(k => k !== gdrag.key && k.f === to)) { gdrag.key.f = to; list.sort((a, b) => a.f - b.f); st.key.f = to; st.frame = to; saveSoon(); } }
    else if (gdrag.head) st.frame = Math.min(c.frames, f);
    poseNow(); draw();
  });
  addEventListener('mouseup', () => { gdrag = null; });
  grid.addEventListener('wheel', e => { G.top = (G.top || 0) + Math.sign(e.deltaY); draw(); e.stopPropagation(); }, { passive: true });

  // ---- the view: right drag turns round the figure, the wheel brings it nearer ----
  let orbiting = null;
  canvas.addEventListener('contextmenu', e => { if (st.on) e.preventDefault(); });
  canvas.addEventListener('mousedown', e => {
    if (!st.on) return;
    if (e.button === 2) { orbiting = { x: e.clientX, y: e.clientY }; return; }
    if (e.button !== 0) return;
    const under = ringUnder(e);
    if (under) { startDrag(e, under); st.drag.e = e; return; }
    choose(handleAt(e));
  });
  addEventListener('mousemove', e => {
    if (!st.on) return;
    if (orbiting) { st.orbit.yaw -= (e.clientX - orbiting.x) * 0.008; st.orbit.pitch = Math.max(-1.2, Math.min(1.4, st.orbit.pitch + (e.clientY - orbiting.y) * 0.008)); orbiting = { x: e.clientX, y: e.clientY }; return; }
    if (st.drag) { st.drag.e = e; dragTo(e); return; }
    if (e.target !== canvas) return;
    const was = st.hover, now = ringUnder(e);
    st.hover = now && now.axis != null ? now : null;
    if (!!was !== !!st.hover || (was && st.hover && (was.axis !== st.hover.axis || Math.abs(was.t - st.hover.t) > 0.05))) hoverArrows();
    canvas.style.cursor = now ? 'grab' : handleAt(e) ? 'pointer' : 'default';
  });
  addEventListener('mouseup', e => { if (e.button === 2) orbiting = null; if (st.drag && e.button === 0) endDrag(); });
  canvas.addEventListener('wheel', e => { if (st.on) st.orbit.dist = Math.max(0.6, Math.min(30, st.orbit.dist * (e.deltaY > 0 ? 1.12 : 0.89))); }, { passive: true });

  function view() {
    const o = st.orbit;
    camera.position.set(o.at.x + Math.sin(o.yaw) * Math.cos(o.pitch) * o.dist, o.at.y + Math.sin(o.pitch) * o.dist, o.at.z + Math.cos(o.yaw) * Math.cos(o.pitch) * o.dist);
    // The figure in the middle of the view above the panel, not of the whole window.
    const lift = o.dist * Math.tan(camera.fov * R / 2) * root.offsetHeight / Math.max(1, canvas.clientHeight);
    camera.lookAt(o.at.x, o.at.y - lift, o.at.z);
  }

  return {
    get on() { return st.on; },
    st,
    // Opened in the blueprint world on a figure ('body' her stock body, or a creature); closed back to the game.
    open(kind) {
      if (st.on) { if (kind && kind !== st.kind) setFigure(kind); return true; }
      ctx.enter(() => {
        st.on = true; root.hidden = false; ctx.show(false);
        if (document.pointerLockElement) document.exitPointerLock();
        setFigure(kind || st.kind);
      });
      return true;
    },
    close() {
      if (!st.on) return false;
      if (st.saveAt) saveNow();
      unpick(); if (st.fig) st.fig.gone(); st.fig = null;
      st.on = false; root.hidden = true; tip.hidden = true; ctx.show(true);
      return true;
    },
    key(e) {
      if (e.target && e.target.tagName === 'INPUT') { if (e.code === 'Escape') e.target.blur(); return; }
      if (e.code === 'Escape') this.close();
      else if (e.code === 'Space') { e.preventDefault(); st.playing = !st.playing; draw(); }
      else if ((e.code === 'Delete' || e.code === 'Backspace') && st.key && st.clip) { const list = st.clip.keys[st.key.name] || []; st.clip.keys[st.key.name] = list.filter(k => k.f !== st.key.f); st.key = null; saveSoon(); poseNow(); draw(); }
      else if (e.code === 'KeyK') keyPicked();
    },
    tick(dt) {
      if (!st.on || !st.fig) return;
      if (st.playing && st.clip && !st.drag) {
        const c = st.clip, fps = c.fps || 12;
        st.frame += dt * fps;
        if (st.frame > c.frames) st.frame = st.loop ? st.frame % c.frames : (st.playing = false, c.frames);
        poseNow(); draw();
      }
      view(); follow();
      if (st.saveAt && performance.now() > st.saveAt) saveNow();
    },
    // For the self-test: a joint picked by name, turned on a ring axis by degrees, and the rings' axes read back.
    pickJoint(name) { const h = name === 'anchor' ? st.fig.body.diamond : st.fig.body.handles.find(b => b.userData.joint === name); choose(h); return !!st.pick; },
    turnRing(axis, deg) { const f = frameOf(); st.drag = { under: { axis }, startQ: f.pivot.quaternion.clone(), worldQ: f.q.clone() }; turnBy(st.drag, deg); st.drag = null; tip.hidden = true; st.fig.body.root.updateMatrixWorld(true); follow(); build(); keyPicked(); return st.fig.body.angle(st.pick.joint); },
    ringAxes() { giz.updateMatrixWorld(true); return parts.rings.map((g, a) => AXES[a].clone().applyQuaternion(g.getWorldQuaternion(new THREE.Quaternion()))); },
    partAxes() { const q = frameOf().pivot.getWorldQuaternion(new THREE.Quaternion()); return AXES.map(v => v.clone().applyQuaternion(q)); },
    ringCentre() { return giz.getWorldPosition(new THREE.Vector3()); },
    jointCentre() { return frameOf().O; },
    clips() { return st.clips; },
    clip(name) { const c = st.clips.find(x => x.name === name); if (c) { st.clip = c; st.frame = 0; poseNow(); draw(); } return !!c; },
    frameAt(f) { st.frame = f; poseNow(); draw(); },
    play(on) { st.playing = !!on; draw(); return st.playing; },
    saveNow,
    ready() { return !!st.fig && st.clips.length > 0; },
  };
}
