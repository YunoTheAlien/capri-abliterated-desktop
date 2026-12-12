// The animation maker (chapter 60, pictured _Check/1835 to 1840): in the blueprint world a figure is posed by its
// joints' balls and rings, keyed on a timeline, and saved as named clips (walk, idle, attack), one at a time; the
// blueprint layers them.
import * as THREE from './shared/three.module.min.js';
import { drives, STOCK_CLIPS, easeHandles, heldKey, sampleTrack } from './figure.js';
import { lenText, lenRead, MC_PER_C } from './graph.js';
// The Collider mark (1886): the planks block slides into the stone one, stops, and snap lines spring from where they meet.
const COLLIDER_MARK = '<svg class="cmk" viewBox="0 4 48 40" width="26" height="22"><rect x="30" y="16" width="16" height="16" fill="#8a8580" stroke="#524e4a"/><rect x="31" y="17" width="14" height="3" fill="#a8a29c"/>'
  + '<g class="cmA"><rect x="2" y="16" width="16" height="16" fill="#b98a4e" stroke="#78562c"/><rect x="3" y="17" width="14" height="3" fill="#d6a866"/></g>'
  + '<path class="cmL" d="M30 12V6M27.5 12.5l-3.5-4.5M32.5 12.5l3.5-4.5M30 36v6M27.5 35.5l-3.5 4.5M32.5 35.5l3.5 4.5" stroke="#e5a93a" stroke-width="1.6" stroke-linecap="round"/></svg>';

const R = Math.PI / 180, D = 180 / Math.PI;
const AXES = [[1, 0, 0], [0, 1, 0], [0, 0, 1]].map(v => new THREE.Vector3(...v));
const RING_COLOURS = ['#eb4646', '#50d25a', '#4682ff'], ORANGE = '#ffa01e';
const EASE_NAMES = ['linear', 'ease in', 'ease out', 'ease in-out'], EASE_NUMBERS = { 'linear': 0, 'ease in': -100, 'ease out': 100 };
const FIGURES = ['body', 'spider', 'chicken', 'fox', 'ferret'];
const MOST_FRAMES = 120;
// The track and thumb of the page's one scrollbar look (placer.css), for the bar the timeline draws itself.
const barColours = () => { const css = getComputedStyle(document.documentElement); return [css.getPropertyValue('--scroll-track').trim() || '#242220', css.getPropertyValue('--scroll-thumb').trim() || '#5a5650']; };

// ctx: scene, camera, canvas, toast, readFile, writeFile, figure(kind) giving { walker, anim, body, gone() },
// enter() into the blueprint world, show(on) for the game's own bars and marks, kinds() the pieces with joints.
export function makeMaker(ctx) {
  const { scene, camera, canvas } = ctx;
  const root = document.getElementById('anim'), tip = document.getElementById('animTip');
  const st = {
    on: false, kind: 'body', fig: null, clips: [], clip: null, frame: 0, playing: false, loop: true,
    opt: { tween: true, ease: 'ease in-out', curve: null, rotate: 'keyed', turns: 0 }, onion: { on: false, before: 2, after: 2 }, ghosts: [], curveOpen: false,
    pick: null, hover: null, drag: null, key: null, orbit: { yaw: 0.6, pitch: 0.25, dist: 3, at: new THREE.Vector3() },
    rest: new Map(), saveAt: 0, ticks: new Map(), clock: 0, tab: 'clips', fold: new Set(), copied: null, mark: null, same: 'key', presets: [], preview: new Map(), poses: [], poseAt: -1, playTicked: true, walkWith: false, walkOff: 0, point: null, pointsSaved: null, home: null, jf: null,
  };
  const giz = new THREE.Group(); giz.visible = false; scene.add(giz);
  const viewRing = new THREE.Group(); scene.add(viewRing); viewRing.visible = false;
  const mat = c => new THREE.MeshBasicMaterial({ color: c, depthTest: false, transparent: true });
  const pick = { mats: new Map(), outlines: [] };

  // ---- the figure and its clips ----
  const figures = () => FIGURES.concat(ctx.kinds ? ctx.kinds() : []);
  const clipKey = c => c.name;
  function stockClips(kind) { return ((ctx.seedClips && ctx.seedClips(kind)) || STOCK_CLIPS[kind] || []).map(c => JSON.parse(JSON.stringify(c))); }
  function load(kind, then) {
    ctx.readFile('animations', kind, data => {
      const mine = data && Array.isArray(data.clips) ? data.clips.filter(c => c && c.name && c.keys) : [];
      const all = stockClips(kind).filter(c => !mine.some(m => m.name === c.name)).concat(mine);
      st.clips = all.length ? all : [blank(/^piece_/.test(kind) ? 'open' : 'walk')];
      st.ticks = new Map((data && Array.isArray(data.ticks) ? data.ticks : []).filter(t => Array.isArray(t) && st.clips.some(c => c.name === t[0]) && Number.isInteger(t[1]) && t[1] >= 0));
      st.presets = (data && Array.isArray(data.presets) ? data.presets : []).filter(x => x && x.name && Array.isArray(x.curve) && x.curve.length === 4);
      const own = (data && Array.isArray(data.poses) ? data.poses : []).filter(x => x && x.name && x.v && typeof x.v === 'object');
      st.poses = (ctx.seedPoses ? JSON.parse(JSON.stringify(ctx.seedPoses(kind))) : []).filter(x => !own.some(m => m.name === x.name)).concat(own);
      st.pointsSaved = data && Array.isArray(data.points) ? data.points : null;
      then();
    });
  }
  function blank(name) { return { name, kind: 'loop', frames: 12, fps: 12, keys: {} }; }
  function saveSoon() { st.saveAt = performance.now() + 600; }
  function saveNow() { st.saveAt = 0; const points = st.fig && st.fig.body.points().length ? st.fig.body.points() : undefined;
    ctx.writeFile('animations', st.kind, { kind: st.kind, clips: st.clips, ticks: [...st.ticks], presets: st.presets, poses: st.poses, points }); }
  function setFigure(kind, make) {
    if (st.fig) st.fig.gone();
    while (st.ghosts.length) st.ghosts.pop().gone();
    st.kind = figures().includes(kind) ? kind : 'body';
    st.fig = (make || ctx.figure)(st.kind);
    st.fig.body.wire(true);
    st.rest = new Map([...st.fig.body.joints].map(([n, j]) => [n, j.pivot.quaternion.clone()]));
    st.rest.set('anchor', [st.fig.body.base.position.clone(), st.fig.body.base.quaternion.clone()]);
    const box = new THREE.Box3().setFromObject(st.fig.body.root), size = box.getSize(new THREE.Vector3());
    st.orbit.at.copy(box.getCenter(new THREE.Vector3())); st.orbit.dist = Math.max(1.2, size.length() * 1.15) + 0.7;
    st.orbit.yaw = st.fig.walker.heading + 0.6; st.orbit.pitch = 0.25;
    st.home = [st.fig.body.root.position.clone(), st.orbit.at.clone()]; st.walkOff = 0;
    st.preview.clear(); st.poseAt = -1;
    unpick(); st.key = null; st.mark = null; st.clips = []; st.clip = null; st.ticks = new Map(); st.clock = 0;
    st.point = null;
    load(st.kind, () => { pointsFrom(st.pointsSaved); st.clip = st.clips[0]; st.frame = 0; poseNow(); draw(); });
  }
  // The figure's attachment points as its file keeps them, over its stock ones; none kept, the stock ones stay.
  function pointsFrom(list) {
    if (!list || !st.fig) return;
    for (const p of st.fig.body.points()) if (!list.some(q => q.name === p.name)) st.fig.body.dropPoint(p.name);
    for (const p of list) st.fig.body.setPoint(p.name, p);
  }

  // The figure posed: its standing pose, then the ticked clips on their levels at the clock, and the clip being made
  // at its frame on its own level, or over them all if not ticked.
  function poseNow() {
    if (!st.fig || st.drag) return;
    poseOn(st.fig, st.frame, st.clock); ghostsNow();
  }
  function poseOn(fig, frame, clock) {
    const body = fig.body, anim = fig.anim;
    for (const [n, j] of body.joints) j.pivot.quaternion.copy(st.rest.get(n));
    const [bp, bq] = st.rest.get('anchor'); body.base.position.copy(bp); body.base.quaternion.copy(bq);
    anim.layers.clear();
    if (st.playTicked) for (const [name, lv] of st.ticks) { const c = st.clips.find(x => x.name === name); if (c && c !== st.clip) anim.play(c, lv); }
    for (const l of anim.layers.values()) l.t = clock;
    if (st.clip) {
      const lv = st.ticks.has(st.clip.name) ? st.ticks.get(st.clip.name) : Math.max(-1, ...st.ticks.values()) + 1;
      anim.play(st.clip, lv); anim.layers.get(lv).t = frame / (st.clip.fps || 12);
    }
    anim.apply();
    body.root.updateMatrixWorld(true);
  }
  // Onion skin: the poses a few frames either side of the playhead on faint figures of their own, fainter further out.
  function ghostsNow() {
    const c = st.clip, want = st.on && st.fig && c && st.onion.on ? st.onion.before + st.onion.after : 0;
    while (st.ghosts.length > want) st.ghosts.pop().gone();
    while (st.ghosts.length < want) {
      const g = ctx.figure(st.kind); g.body.wire(false);
      for (const m of g.body.solids) { m.material = m.material.clone(); m.material.transparent = true; m.material.depthWrite = false; }
      st.ghosts.push(g);
    }
    if (!want) return;
    const fps = c.fps || 12, offs = [];
    for (let i = 1; i <= st.onion.before; i++) offs.push(-i);
    for (let i = 1; i <= st.onion.after; i++) offs.push(i);
    offs.forEach((d, i) => {
      const g = st.ghosts[i], f = st.frame + d, frame = c.kind === 'once' ? Math.max(0, Math.min(c.frames, f)) : ((f % c.frames) + c.frames) % c.frames;
      poseOn(g, frame, st.clock + d / fps);
      g.body.root.position.copy(st.fig.body.root.position); g.body.root.quaternion.copy(st.fig.body.root.quaternion); g.body.root.updateMatrixWorld(true);
      const far = (Math.abs(d) - 1) / Math.max(1, d < 0 ? st.onion.before : st.onion.after);
      for (const m of g.body.solids) m.material.opacity = 0.3 - 0.18 * far;
    });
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
  function pointAt(e) {
    let best = null, bestD = 12;
    for (const m of st.fig ? st.fig.body.pointMarks() : []) { const [x, y, z] = toScreen(m.getWorldPosition(new THREE.Vector3())), d = Math.hypot(x - e.clientX, y - e.clientY); if (z < 1 && d < bestD) { bestD = d; best = m.userData.point; } }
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
    if (at) at.v = v; else list.push(optOnto({ f, v }));
    list.sort((a, b) => a.f - b.f);
    if (c.off) c.off = c.off.filter(n => n !== name);
    st.key = { name, f }; saveSoon(); draw();
  }
  // A key's options: tweened or held to the next key, its ease and how it turns, set on the key picked.
  function optOnto(k) {
    const o = st.opt; k.ease = o.ease;
    if (o.tween) delete k.tween; else k.tween = false;
    if (o.curve) k.curve = o.curve.slice(); else delete k.curve;
    if (o.rotate !== 'keyed') { k.rotate = o.rotate; k.turns = o.turns; } else { delete k.rotate; delete k.turns; }
    return k;
  }
  function optFrom(k) { st.opt = { tween: !heldKey(k), ease: k.ease == null || k.ease === 'snap' ? 'ease in-out' : k.ease, curve: Array.isArray(k.curve) ? k.curve.slice() : null, rotate: k.rotate || 'keyed', turns: k.turns || 0 }; }
  function keyOpts() { const ks = sameKeys(); for (const k of ks) optOnto(k); if (ks.length) { saveSoon(); poseNow(); } drawCurve(); }
  // Same for: the key picked alone, every key on its row, or every key in the clip.
  function sameKeys() {
    const k = selectedKey(); if (!k) return [];
    if (st.same === 'row') return st.clip.keys[st.key.name];
    if (st.same === 'clip') return Object.values(st.clip.keys).flat();
    return [k];
  }
  function keyPicked() { if (st.pick && st.clip) setKey(st.pick.anchor ? 'anchor' : st.pick.joint, Math.round(st.frame), valueOf(st.pick.anchor ? 'anchor' : st.pick.joint)); }

  // The key picked (or the picked joint's at the playhead) cleared; a key on the picked joint at the playhead, or on
  // every joint the clip drives if none is picked; a frame put in or taken out at the playhead, later keys moved.
  function clearKey() {
    const c = st.clip, k = st.key || (st.pick && { name: st.pick.anchor ? 'anchor' : st.pick.joint, f: Math.round(st.frame) }); if (!c || !k) return;
    const list = c.keys[k.name] || []; c.keys[k.name] = list.filter(x => x.f !== k.f); st.key = null; saveSoon(); poseNow(); draw();
  }
  function keyAll() {
    if (st.pick) { keyPicked(); return; }
    const c = st.clip, f = Math.round(st.frame), names = drives(c);
    for (const n of names) setKey(n, f, valueOf(n));
    st.key = null; draw();
  }
  function frameInOut(by) {
    const c = st.clip, f = Math.floor(st.frame);
    if (by > 0) { if (c.frames >= MOST_FRAMES) return; c.frames++; for (const n of Object.keys(c.keys)) for (const k of c.keys[n]) if (k.f > f) k.f++; for (const m of c.marks || []) if (m.f > f) m.f++; }
    else {
      if (c.frames <= 1) return;
      for (const n of Object.keys(c.keys)) c.keys[n] = c.keys[n].filter(k => k.f !== f).map(k => (k.f > f ? Object.assign(k, { f: k.f - 1 }) : k));
      if (c.marks) c.marks = c.marks.filter(m => m.f !== f).map(m => (m.f > f ? Object.assign(m, { f: m.f - 1 }) : m));
      c.frames--; st.frame = Math.min(st.frame, c.frames);
    }
    st.key = null; saveSoon(); poseNow(); draw();
  }

  // ---- keys at the playhead: Blank (F7) the standing pose keyed, Copy and Paste, Mirror left for right ----
  const SIDE = { left: 'right', right: 'left', Left: 'Right', Right: 'Left' };
  function mirrorName(n) { const m = n.replace(/left|right|Left|Right/, x => SIDE[x]); return m !== n && st.fig.body.joints.has(m) ? m : n; }
  // Mirrored across her middle: a turn's X kept, Y and Z the other way; the anchor moved and turned the same.
  function flipped(n, v) { return n === 'anchor' ? [-v[0], v[1], v[2], v[3], -v[4], -v[5]] : [v[0], -v[1], -v[2]]; }
  function keyNames() { const c = st.clip; return st.pick ? [st.pick.anchor ? 'anchor' : st.pick.joint] : c ? drives(c) : []; }
  function valueAt(n) { const c = st.clip, list = c && c.keys[n]; return (list && list.length && sampleTrack(list, st.frame, c.frames, c.kind !== 'once')) || valueOf(n); }
  function blankKey() { const f = Math.round(st.frame); for (const n of keyNames()) setKey(n, f, n === 'anchor' ? [0, 0, 0, 0, 0, 0] : [0, 0, 0]); st.key = null; poseNow(); }
  function copyKeys() { const names = keyNames(); st.copied = names.length ? Object.fromEntries(names.map(n => [n, valueAt(n)])) : st.copied; }
  function pasteKeys() {
    if (!st.copied) return;
    const f = Math.round(st.frame);
    for (const [n, v] of Object.entries(st.copied)) if (n === 'anchor' || st.fig.body.joints.has(n)) setKey(n, f, v.slice());
    st.key = null; poseNow();
  }
  function mirrorKeys() {
    const f = Math.round(st.frame), names = keyNames(), all = [...new Set(names.concat(names.map(mirrorName)))];
    const now = Object.fromEntries(all.map(n => [n, valueAt(n)]));
    for (const n of all) setKey(mirrorName(n), f, flipped(n, now[n]));
    st.key = null; poseNow();
  }
  // The open clip copied, or copied with left and right swapped, as a new clip opened.
  function clipCopy(mirror) {
    const c = st.clip; if (!c) return;
    const base = (c.name + (mirror ? ' mirrored' : ' copy')).slice(0, 34); let name = base, n = 2;
    while (st.clips.some(x => x.name === name)) name = base + ' ' + n++;
    const x = JSON.parse(JSON.stringify(c)); x.name = name;
    if (mirror) {
      const keys = {}; for (const [j, list] of Object.entries(x.keys)) keys[mirrorName(j)] = list.map(k => Object.assign(k, { v: flipped(j, k.v) }));
      x.keys = keys; if (x.off) x.off = x.off.map(mirrorName);
    }
    st.clips.push(x); st.clip = x; st.key = null; st.mark = null; saveSoon(); poseNow();
  }
  // Marks: a clip's named flags on its frames (a footstep, a sound) for whatever plays it.
  function markAt(x) { const c = st.clip, cw = cellW(); return (c.marks || []).find(m => Math.abs(G.names + (m.f + 0.5) * cw - x) < 7); }
  // ---- the joints tools in the dock (1889 A4): the zone and the joint picked in the blueprint ----
  const OPEN_LIMITS = [[-180, 180], [-180, 180], [-180, 180]];
  // A sink depth in mc: "2mc", "1c" or a bare number of mc, kept from 1 to a whole cube; shown so.
  const mcOf = t => { const n = Math.round(lenRead(t, 'mc')); return n > 0 ? Math.min(MC_PER_C, n) : 0; };
  const mcText = n => lenText(n, 'mc');
  function zoneNow() { return st.jf ? st.jf.zones()[st.jf.zone] || null : null; }
  // The axis a joint's limits row edits: a hinge's or slide's own axis, else the one it turns on most.
  const jointAxis = j => ([0, 1, 2].includes(j.axis) ? j.axis : axisOf(j.limits || OPEN_LIMITS));
  // The axis a joint turns on most inside its limits (a door's hinge); Y when it turns freely.
  function axisOf(lim) { let a = -1, best = -1; lim.forEach((r, i) => { const s = r[1] - r[0]; if (s < 360 && s > best) { best = s; a = i; } }); return a < 0 ? 1 : a; }
  function drawJoints(c) {
    const h = st.jf, z = zoneNow(), j = h.joints().find(x => x.name === h.joint);
    for (const a of ['keyPanel', 'clipPanel', 'jointPanel', 'posePanel', 'layerPanel', 'testPanel']) el(a).hidden = true;
    el('posePanel').hidden = st.tab !== 'poses';
    el('zonePanel').hidden = !z || st.tab === 'slots'; el('pjPanel').hidden = !j || st.tab === 'slots';
    // A hidden slot picked on the Slots tab: its name, size, what it takes, its slot kind and the clip it plays.
    const sl = st.tab === 'slots' ? h.slots()[h.slot] || null : null; el('slotPanel').hidden = !sl;
    if (sl) {
      el('slotName').textContent = sl.name;
      if (document.activeElement !== el('sname')) el('sname').value = sl.name;
      if (document.activeElement !== el('ssize')) el('ssize').value = String(sl.size || 1);
      const opt = (list, v) => '<option value="">Any</option>' + list.map(n => '<option value="' + esc(n) + '"' + (n === v ? ' selected' : '') + '>' + esc(n) + '</option>').join('');
      const kinds = opt(h.itemKinds(), sl.kind || ''), types = opt(h.itemTypes(sl.kind || ''), sl.type || '');
      if (el('skind').dataset.was !== kinds) { el('skind').innerHTML = kinds; el('skind').dataset.was = kinds; } el('skind').value = sl.kind || '';
      if (el('stype').dataset.was !== types) { el('stype').innerHTML = types; el('stype').dataset.was = types; } el('stype').value = sl.type || '';
      els('sslot').forEach(b => b.classList.toggle('on', b.dataset.v === (sl.slotKind || 'plain')));
      const plays = '<option value="">-</option>' + st.clips.map(x => '<option value="' + esc(x.name) + '">' + esc(x.name) + '</option>').join('');
      if (el('splays').dataset.was !== plays) { el('splays').innerHTML = plays; el('splays').dataset.was = plays; } el('splays').value = sl.plays || '';
    }
    const fig = '<option>' + esc(h.name()) + '</option>';
    if (el('figure').dataset.was !== fig) { el('figure').innerHTML = fig; el('figure').dataset.was = fig; }
    el('figure').disabled = true;
    if (z) {
      el('zoneName').textContent = h.zoneName(z, h.zone);
      els('zkind').forEach(b => b.classList.toggle('on', b.dataset.v === z.kind));
      el('zpressRow').hidden = z.kind !== 'use'; els('zlook').forEach(b => b.classList.toggle('on', !!z[b.dataset.v]));
      el('zdepth').disabled = !z.sink; if (document.activeElement !== el('zdepth')) el('zdepth').value = mcText(z.depth || 1);
      const faces = h.faces.map((f, i) => '<option value="' + i + '">' + f + '</option>').join('');
      if (el('zface').dataset.was !== faces) { el('zface').innerHTML = faces; el('zface').dataset.was = faces; }
      el('zface').value = String(z.face);
      if (document.activeElement !== el('zreach')) el('zreach').value = lenText(z.reach || h.reach, 'c');
      const clips = '<option value="">-</option>' + st.clips.map(x => x.name).concat(st.poses.map(p => p.name).filter(n => !st.clips.some(x => x.name === n))).map(n => '<option value="' + esc(n) + '">' + esc(n) + '</option>').join('');
      for (const a of ['zplays', 'zthen']) { if (el(a).dataset.was !== clips) { el(a).innerHTML = clips; el(a).dataset.was = clips; } el(a).value = z[a === 'zplays' ? 'plays' : 'then'] || ''; }
      const lo = [0, 1, 2].map(i => Math.min(...z.cells.map(c => c[i]))), hi = [0, 1, 2].map(i => Math.max(...z.cells.map(c => c[i])));
      el('zcells').textContent = z.cells.length ? hi.map((v, i) => v - lo[i] + 1).join(' x ') : '-';
      if (document.activeElement !== el('zname')) el('zname').value = h.zoneName(z, h.zone);
      el('zhide').textContent = z.hidden ? 'Hidden' : 'Shown'; el('zhide').classList.toggle('on', !!z.hidden); el('zhide').hidden = z.kind === 'place';
      el('ztakesRow').hidden = el('zslotRow').hidden = z.kind !== 'place'; els('zslot').forEach(b => b.classList.toggle('on', b.dataset.v === (z.slotKind || 'plain'))); if (document.activeElement !== el('ztakes')) el('ztakes').value = (z.takes || h.takes()).join(', ');
    }
    if (j) {
      el('pjName').textContent = j.name;
      const has = !!c && !!st.fig && st.fig.body.joints.has(j.name), v = has ? valueAt(j.name) : null;
      els('pjdeg').forEach((x, i) => { if (document.activeElement !== x) x.value = v ? Math.round(v[i]) + '\u00b0' : ''; x.disabled = !has; });
      const lim = j.limits || OPEN_LIMITS, ax = jointAxis(j), kind = j.kind || 'ball';
      els('pjkind').forEach(b => b.classList.toggle('on', b.dataset.v === kind));
      els('pjax').forEach(b => { b.classList.toggle('on', Number(b.dataset.v) === ax); b.disabled = kind === 'ball'; });
      els('pjst').forEach((x, i) => { if (document.activeElement !== x) x.value = lenText((j.stretch || [0, 0])[i], 'c'); });
      els('pjsp').forEach((x, i) => { if (document.activeElement !== x) x.value = String((j.speed || [0, 0, 0])[i]); });
      if (document.activeElement !== el('pjlo')) el('pjlo').value = lim[ax][0] + '\u00b0';
      if (document.activeElement !== el('pjhi')) el('pjhi').value = lim[ax][1] + '\u00b0';
      el('pjaxis').textContent = 'XYZ'[ax];
      els('pjexp').forEach(x => x.classList.toggle('on', (j.exp || []).includes(x.dataset.v)));
      if (document.activeElement !== el('pjname')) el('pjname').value = j.name;
    }
  }

  // ---- the joint picked previewed Keyed, Limp, Held or Hidden (Weighted to a share), and poses kept by name ----
  function pickedJoint() { return st.pick && !st.pick.anchor ? st.pick.joint : null; }
  function preview(name, mode) {
    if (!st.fig || !st.fig.body.joints.has(name)) return;
    st.fig.anim.setJoint(name, mode);
    if (mode === 'animated') st.preview.delete(name); else st.preview.set(name, { mode, weight: 100, weighted: false });
    poseNow();
  }
  function weigh(name, w) {
    const p = st.preview.get(name); if (!p || p.mode === 'hidden') return;
    p.weight = Math.max(0, Math.min(100, w)); st.fig.anim.override([name], p.mode, p.weighted ? p.weight / 100 : 1); poseNow();
  }
  function poseSave() {
    const v = {}; for (const n of ['anchor', ...st.fig.body.joints.keys()]) v[n] = valueOf(n);
    let i = st.poses.length + 1; while (st.poses.some(x => x.name === 'pose ' + i)) i++;
    st.poses.push({ name: 'pose ' + i, v }); st.poseAt = st.poses.length - 1; saveSoon();
  }
  // A pose keyed at the playhead on the joints the clip drives and any the pose turns from standing.
  function poseKey(p) {
    const c = st.clip; if (!p || !c) return;
    const f = Math.round(st.frame), had = drives(c);
    for (const [n, v] of Object.entries(p.v)) if ((n === 'anchor' || st.fig.body.joints.has(n)) && (had.includes(n) || v.some(x => Math.abs(x) > 1e-6))) setKey(n, f, v.slice());
    st.key = null; poseNow();
  }
  const BUILT_EASES = [{ name: 'Strong in', curve: [0.55, 0.055, 0.675, 0.19] }, { name: 'Bounce', curve: [0.34, 1.4, 0.64, 1] }];
  const presetList = () => BUILT_EASES.concat(st.presets);

  // ---- the dock (1889 A): the bar over it all, the clips or the layers down the left, the timeline in the middle,
  // the key and the clip (or the layer) on the right; the big ease curve over it ----
  const B = (a, text, v) => '<button data-a="' + a + '"' + (v != null ? ' data-v="' + v + '"' : '') + '>' + text + '</button>';
  const EASES = [['ease in', 'In'], ['ease out', 'Out'], ['ease in-out', 'In-out'], ['linear', 'Linear']];
  root.innerHTML = '<div class="ab">' + B('play', '|&gt;') + B('loop', 'Loop') + B('frameIn', 'Frame') + '<span class="kb">F5</span>' + B('keyAll', 'Key') + '<span class="kb">F6</span>' + B('blank', 'Blank') + '<span class="kb">F7</span>'
    + B('onion', 'Onion') + B('snap', 'Snap') + B('copy', 'Copy') + B('paste', 'Paste') + B('mirror', 'Mirror')
    + '<span class="t mono" data-a="time"></span><input class="num mono" data-a="fps" spellcheck="false"><span class="l">fps</span><input class="num mono" data-a="frames" spellcheck="false"><span class="l">frames</span></div>'
    + '<div class="dk"><div class="dl"><div class="tabs" data-a="tabs"><span data-a="tab" data-v="clips">Clips</span><span data-a="tab" data-v="layers">Layers</span><span data-a="tab" data-v="overrides">Overrides</span><span data-a="tab" data-v="poses">Poses</span></div>'
    + '<select data-a="figure"></select><div class="ls" data-a="list"></div><div class="lf"><span data-a="count"></span><span class="gap"></span>' + B('add', '+') + B('clipCopy', 'Copy') + B('clipMirror', 'Mirror') + '</div></div>'
    + '<canvas data-a="grid"></canvas><div class="dr">'
    + '<div class="sec" data-a="markPanel" hidden><div class="h">Mark<span class="gap"></span><span class="j" data-a="markAt"></span></div>'
    + '<div class="rw"><span class="l">Name</span><input data-a="markName" spellcheck="false">' + B('markGone', 'Remove') + '</div></div>'
    + '<div class="sec" data-a="keyPanel"><div class="h">Key<span class="gap"></span><span class="j" data-a="keyName"></span></div>'
    + '<div class="rw"><span class="l">Between</span>' + B('tween', 'Tween', 'tween') + B('tween', 'Hold', 'held') + '</div>'
    + '<div class="rw"><span class="l">Ease</span><input type="range" min="-100" max="100" step="1" data-a="easeR"><input class="num mono" data-a="easeN" spellcheck="false"><canvas class="mini" data-a="curve"></canvas></div>'
    + '<div class="rw sm"><span class="l"></span>' + EASES.map(([v, t]) => B('ease', t, v)).join('') + '</div>'
    + '<div class="rw"><span class="l">Rotate</span>' + B('rotate', 'As keyed', 'keyed') + B('rotate', 'CW', 'cw') + B('rotate', 'CCW', 'ccw') + '<input class="num mono" data-a="turns" spellcheck="false"><span class="l">turns</span></div>'
    + '<div class="rw"><span class="l">Turn</span>' + ['X', 'Y', 'Z'].map((a, i) => '<span class="ax a' + i + '">' + a + '</span><input class="deg mono" data-a="deg" data-i="' + i + '" spellcheck="false">').join('') + '</div></div>'
    + '<div class="sec" data-a="jointPanel"><div class="h">Joint<span class="gap"></span><span class="j" data-a="jointName"></span></div>'
    + '<div class="rw sm"><span class="l">Preview</span>' + B('prev', 'Keyed', 'animated') + B('prev', 'Limp', 'limp') + B('prev', 'Held', 'held') + B('prev', 'Hidden', 'hidden') + '</div>'
    + '<div class="rw sm"><span class="l"></span>' + B('weighted', 'Weighted') + '<input class="num mono" data-a="weight" spellcheck="false"><span class="l">Pose</span>' + B('poseSave', 'Save') + '</div></div>'
    + '<div class="sec" data-a="posePanel"><div class="h">Pose<span class="gap"></span><span class="j" data-a="poseCount"></span></div>'
    + '<div class="rw"><span class="l">Name</span><input data-a="poseName" spellcheck="false"></div>'
    + '<div class="rw"><span class="l"></span>' + B('poseKey', 'Key') + B('poseGone', 'Remove') + '</div></div>'
    + '<div class="sec" data-a="zonePanel" hidden><div class="h">Zone<span class="gap"></span><span class="j" data-a="zoneName"></span></div>'
    + '<div class="rw sm"><span class="l">Kind</span>' + B('zkind', 'Sit', 'sit') + B('zkind', 'Lie', 'lie') + B('zkind', 'Place', 'place') + B('zkind', 'Press', 'use') + '</div>'
    + '<div class="rw sm" data-a="zpressRow"><span class="l">Look</span>' + B('zlook', 'Sink', 'sink') + B('zlook', 'Light', 'light') + B('zlook', 'Toggle', 'toggle') + '<input class="num mono" data-a="zdepth" spellcheck="false"></div>'
    + '<div class="rw"><span class="l">Faces</span><select data-a="zface"></select><input class="num mono" data-a="zreach" spellcheck="false"><span class="l">reach</span></div>'
    + '<div class="rw"><span class="l">Plays</span><select data-a="zplays"></select><span class="l">then</span><select data-a="zthen"></select></div>'
    + '<div class="rw"><span class="l">Cells</span><span class="v mono" data-a="zcells"></span>' + B('zcellsPick', 'Pick cells') + '</div>'
    + '<div class="rw"><span class="l">Name</span><input data-a="zname" spellcheck="false">' + B('zhide', 'Shown') + '</div>'
    + '<div class="rw" data-a="ztakesRow"><span class="l">Takes</span><input data-a="ztakes" spellcheck="false"></div>'
    + '<div class="rw sm" data-a="zslotRow"><span class="l">Slot</span>' + B('zslot', 'Plain', 'plain') + B('zslot', 'Burn', 'burn') + B('zslot', 'Cook', 'cook') + B('zslot', 'Smelt', 'smelt') + B('zslot', 'Fill', 'fill') + '</div></div>'
    + '<div class="sec" data-a="slotPanel" hidden><div class="h">Slot<span class="gap"></span><span class="j" data-a="slotName"></span></div>'
    + '<div class="rw"><span class="l">Name</span><input data-a="sname" spellcheck="false">' + B('sdrop', 'Remove') + '</div>'
    + '<div class="rw"><span class="l">Size</span><input class="num mono" data-a="ssize" spellcheck="false"></div>'
    + '<div class="rw"><span class="l">Takes</span><select data-a="skind"></select><select data-a="stype"></select></div>'
    + '<div class="rw sm"><span class="l">Slot</span>' + B('sslot', 'Plain', 'plain') + B('sslot', 'Burn', 'burn') + B('sslot', 'Cook', 'cook') + B('sslot', 'Smelt', 'smelt') + B('sslot', 'Fill', 'fill') + '</div>'
    + '<div class="rw"><span class="l">Plays</span><select data-a="splays"></select></div></div>'
    + '<div class="sec" data-a="pjPanel" hidden><div class="h">Joint<span class="gap"></span><span class="j" data-a="pjName"></span></div>'
    + '<div class="rw"><span class="l">Turn</span>' + ['X', 'Y', 'Z'].map((a, i) => '<span class="ax a' + i + '">' + a + '</span><input class="deg mono" data-a="pjdeg" data-i="' + i + '" spellcheck="false">').join('') + '</div>'
    + '<div class="rw sm"><span class="l">Kind</span>' + B('pjkind', 'Ball', 'ball') + B('pjkind', 'Hinge', 'hinge') + B('pjkind', 'Slide', 'slide') + '</div>'
    + '<div class="rw sm"><span class="l">Axis</span>' + ['X', 'Y', 'Z'].map((a, i) => B('pjax', a, String(i))).join('') + '</div>'
    + '<div class="rw"><span class="l">Limits</span><input class="deg mono" data-a="pjlo" spellcheck="false"><i class="xd" data-a="pjexp" data-v="min">i</i><span class="l">to</span><input class="deg mono" data-a="pjhi" spellcheck="false"><i class="xd" data-a="pjexp" data-v="max">i</i><span class="l" data-a="pjaxis"></span></div>'
    + '<div class="rw"><span class="l">Stretch</span><input class="deg mono" data-a="pjst" data-i="0" spellcheck="false"><span class="l">to</span><input class="deg mono" data-a="pjst" data-i="1" spellcheck="false"></div>'
    + '<div class="rw"><span class="l">Speed</span>' + ['X', 'Y', 'Z'].map((a, i) => '<span class="ax a' + i + '">' + a + '</span><input class="deg mono" data-a="pjsp" data-i="' + i + '" spellcheck="false">').join('') + '</div>'
    + '<div class="rw"><span class="l">Name</span><input data-a="pjname" spellcheck="false">' + B('pjdrop', 'Remove') + '</div></div>'
    + '<div class="sec" data-a="ptPanel" hidden><div class="h">Attach<span class="gap"></span><span class="j" data-a="ptName"></span></div>'
    + '<div class="rw"><span class="l">Name</span><input data-a="ptname" spellcheck="false">' + B('ptdrop', 'Remove') + '</div>'
    + '<div class="rw"><span class="l">Bone</span><select data-a="ptbone"></select></div>'
    + ['Place', 'Turn'].map((t, k) => '<div class="rw"><span class="l">' + t + '</span>' + ['X', 'Y', 'Z'].map((a, i) => '<span class="ax a' + i + '">' + a + '</span><input class="deg mono" data-a="' + (k ? 'ptturn' : 'ptat') + '" data-i="' + i + '" spellcheck="false">').join('') + '</div>').join('') + '</div>'
    + '<div class="sec" data-a="clipPanel"><div class="h">Clip</div>'
    + '<div class="rw"><span class="l">Name</span><input data-a="name" spellcheck="false" title="random_wordOrNum will allow you to trigger many animations of random"></div>'
    + '<div class="rw"><span class="l">Plays</span>' + B('kind', 'Loop', 'loop') + B('kind', 'Once', 'once') + '<button data-a="collider">' + COLLIDER_MARK + 'Collider</button></div></div>'
    + '<div class="sec" data-a="layerPanel"><div class="h">Layer<span class="gap"></span><span class="j" data-a="layerName"></span></div>'
    + '<div class="rw"><span class="l">Level</span>' + B('lvDown', '-') + '<span class="lvn mono" data-a="lvNow"></span>' + B('lvUp', '+') + '<span class="l">over</span><span class="v" data-a="over"></span></div>'
    + '<div class="rw"><span class="l">Plays</span>' + B('kind', 'Loop', 'loop') + B('kind', 'Once', 'once') + '<input class="num mono" data-a="framesL" spellcheck="false"><span class="l">frames</span></div>'
    + '<div class="rw sm"><span class="l">Joints</span><span class="chips" data-a="chips"></span></div>'
    + '<div class="rw"><span class="l">Then</span>' + B('then', 'Hold last', 'hold') + B('then', 'Let go', 'go') + '</div></div>'
    + '<div class="sec" data-a="testPanel"><div class="h">Test</div><div class="rw">' + B('playTicked', 'Play ticked') + B('fromStart', 'From frame 1') + B('walkWith', 'Walk with her') + '</div></div>'
    + '</div></div>'
    + '<div class="ae" data-a="curvebox" hidden><div class="h">Ease<span class="gap"></span><span class="j" data-a="curveKey"></span><button data-a="curveClose">&#10005;</button></div><canvas data-a="curveCv"></canvas>'
    + '<div class="rw"><span class="l">In</span><input type="range" min="-100" max="100" step="1" data-a="easeR"><input class="num mono" data-a="easeN" spellcheck="false"><span class="l">Out</span></div>'
    + '<div class="rw sm" data-a="presets"></div>'
    + '<div class="rw"><span class="l">Same for</span>' + B('same', 'This key', 'key') + B('same', 'Row', 'row') + B('same', 'Clip', 'clip') + '<span class="gap"></span><button class="gold" data-a="savePreset">Save preset</button></div></div>';
  const el = a => root.querySelector('[data-a="' + a + '"]'), els = a => [...root.querySelectorAll('[data-a="' + a + '"]')];
  const grid = el('grid'), g2 = grid.getContext('2d'), mini = el('curve');
  const G = { names: 150, ruler: 20, row: 18, top: 0, more: null };
  const esc = s => String(s).replace(/[<"&]/g, '');
  root.addEventListener('mousedown', e => e.stopPropagation());
  root.addEventListener('click', e => {
    const b = e.target.closest('[data-a]'); if (!b || b.disabled) return;
    const a = b.dataset.a, c = st.clip;
    if (a === 'play') st.playing = !st.playing;
    else if (a === 'loop') st.loop = !st.loop;
    else if (a === 'tab') { st.tab = b.dataset.v; G.top = 0; }
    else if (a === 'frameIn' && c) frameInOut(1);
    else if (a === 'keyAll' && c) keyAll();
    else if (a === 'blank' && c) blankKey();
    else if (a === 'copy' && c) copyKeys();
    else if (a === 'paste' && c) pasteKeys();
    else if (a === 'mirror' && c) mirrorKeys();
    else if (a === 'clipCopy' || a === 'clipMirror') clipCopy(a === 'clipMirror');
    else if (a === 'markGone' && c && st.mark) { c.marks = (c.marks || []).filter(m => m !== st.mark); st.mark = null; saveSoon(); }
    else if (a === 'preset') { const x = presetList()[Number(b.dataset.v)]; if (x) { st.opt.curve = x.curve.slice(); keyOpts(); } }
    // A preset kept: the curve as it is now, on the figure's file, shown with the others.
    else if (a === 'savePreset') { if (st.presets.length >= 8) return; const h = (st.opt.curve || easeHandles(st.opt)).map(v => Math.round(v * 1000) / 1000); st.presets.push({ name: 'Preset ' + (st.presets.length + 1), curve: h }); st.opt.curve = h.slice(); saveSoon(); keyOpts(); }
    else if (a === 'same') { st.same = b.dataset.v; keyOpts(); }
    else if (a === 'add' && st.tab === 'points' && st.fig) newPoint();
    else if (a === 'ptpick') st.point = b.dataset.v;
    else if (a === 'ptdrop' && st.fig && st.point) { st.fig.body.dropPoint(st.point); st.point = null; saveSoon(); }
    else if (a === 'add') { if (st.jf && st.tab === 'slots') st.jf.newSlot(); else if (st.jf && (st.tab === 'joints' || st.tab === 'parts')) st.jf.newJoint(); else if (st.tab === 'poses') { if (st.fig) poseSave(); } else if (st.fig) newClip(); }
    else if (a === 'jpick' && st.jf) { st.jf.pick('joint', b.dataset.v); st.jf.pick('tool', b.dataset.t); }
    else if (a === 'zpick' && st.jf) st.jf.pick('zone', Number(b.dataset.i));
    else if (a === 'zkind' && zoneNow()) { const z = zoneNow(); z.kind = b.dataset.v; if (z.kind === 'place') z.takes = z.takes || st.jf.takes(); else delete z.takes; st.jf.changed(); }
    else if (a === 'zcellsPick' && zoneNow()) { const k = zoneNow().kind; st.jf.pick('tool', k[0].toUpperCase() + k.slice(1)); st.jf.back(); }
    else if (a === 'zlook' && zoneNow()) { const z = zoneNow(), k = b.dataset.v; if (z[k]) delete z[k]; else z[k] = true; if (k === 'sink' && z.sink && !z.depth) z.depth = 1; st.jf.changed(); }
    else if (a === 'spick' && st.jf) st.jf.pick('slot', Number(b.dataset.i));
    else if (a === 'sdrop' && st.jf) st.jf.dropSlot();
    else if (a === 'sslot' && st.jf && st.jf.slots()[st.jf.slot]) { const s = st.jf.slots()[st.jf.slot]; if (b.dataset.v === 'plain') delete s.slotKind; else s.slotKind = b.dataset.v; st.jf.changed(); }
    else if (a === 'zslot' && zoneNow()) { const z = zoneNow(); if (b.dataset.v === 'plain') delete z.slotKind; else z.slotKind = b.dataset.v; st.jf.changed(); }
    else if (a === 'zhide' && zoneNow()) { const z = zoneNow(); if (z.hidden) delete z.hidden; else z.hidden = true; st.jf.changed(); }
    else if (a === 'pjdrop' && st.jf) st.jf.dropJoint();
    // Min or Max exposed: shown on the placed piece's item menu.
    else if (a === 'pjexp' && st.jf) {
      const j = st.jf.joints().find(x => x.name === st.jf.joint), k = b.dataset.v;
      if (j) { const x = j.exp || []; j.exp = x.includes(k) ? x.filter(v => v !== k) : x.concat([k]); if (!j.exp.length) delete j.exp; st.jf.changed(); }
    }
    else if ((a === 'pjkind' || a === 'pjax') && st.jf) {
      const j = st.jf.joints().find(x => x.name === st.jf.joint);
      if (j) { if (a === 'pjax') j.axis = Number(b.dataset.v); else if (b.dataset.v === 'ball') { delete j.kind; delete j.axis; } else { j.axis = jointAxis(j); j.kind = b.dataset.v; } st.jf.changed(); }
    }
    else if (a === 'prev') { const j = pickedJoint(); if (j) preview(j, b.dataset.v); }
    else if (a === 'weighted') { const j = pickedJoint(), p = st.preview.get(j); if (!p || p.mode === 'hidden') return; p.weighted = !p.weighted; weigh(j, p.weight); }
    else if (a === 'poseSave') poseSave();
    else if (a === 'chip' && c) {
      const x = chips()[Number(b.dataset.i)]; if (!x) return;
      const keyed = x.names.filter(n => (c.keys[n] || []).length), off = new Set(c.off || []), lit = keyed.some(n => !off.has(n));
      for (const n of keyed) if (lit) off.add(n); else off.delete(n);
      c.off = [...off]; if (!c.off.length) delete c.off; saveSoon(); poseNow();
    }
    else if (a === 'then' && c) { if (b.dataset.v === 'go') c.then = 'go'; else delete c.then; saveSoon(); poseNow(); }
    else if (a === 'playTicked') { st.playTicked = !st.playTicked; poseNow(); }
    else if (a === 'fromStart') { st.frame = 0; st.clock = 0; st.playing = true; poseNow(); }
    else if (a === 'walkWith') { st.walkWith = !st.walkWith; walkNow(0); poseNow(); }
    else if (a === 'pose') st.poseAt = Number(b.dataset.i);
    else if (a === 'poseKey') poseKey(st.poses[st.poseAt]);
    else if (a === 'poseGone' && st.poses[st.poseAt]) { st.poses.splice(st.poseAt, 1); st.poseAt = Math.min(st.poseAt, st.poses.length - 1); saveSoon(); }
    else if (a === 'pickJ') { const n = b.dataset.v, h = st.fig.body.handles.find(x => x.userData.joint === n); if (h) choose(h); }
    else if (a === 'kind' && c) { c.kind = b.dataset.v; saveSoon(); poseNow(); }
    // Collider: a piece's moving cells kept from blocks while this clip plays; off, they pass through.
    else if (a === 'collider' && c) { if (c.collider) delete c.collider; else c.collider = true; saveSoon(); }
    // Snap on the bar is Hold: the key picked, and keys made after, held to the next key.
    else if (a === 'snap' || a === 'tween') { st.opt.tween = a === 'snap' ? !st.opt.tween : b.dataset.v === 'tween'; if (!st.opt.tween) st.curveOpen = false; keyOpts(); }
    else if (a === 'ease') { const v = b.dataset.v; st.opt.ease = v in EASE_NUMBERS ? EASE_NUMBERS[v] : v; st.opt.curve = null; keyOpts(); }
    else if (a === 'rotate') { st.opt.rotate = b.dataset.v; keyOpts(); }
    else if (a === 'curve') { if (st.opt.tween) st.curveOpen = !st.curveOpen; drawCurve(); }
    else if (a === 'curveClose') { st.curveOpen = false; drawCurve(); }
    else if (a === 'onion') { st.onion.on = !st.onion.on; ghostsNow(); }
    else if ((a === 'lvUp' || a === 'lvDown') && c) { const lv = st.ticks.get(c.name); if (lv == null) { if (a === 'lvUp') tick(c.name, true); } else level(c.name, lv + (a === 'lvUp' ? 1 : -1)); }
    else if (a === 'open') openClip(st.clips[Number(b.dataset.i)]);
    else return;
    draw(); drawInputs();
  });
  root.addEventListener('input', e => {
    if (e.target.dataset.a !== 'easeR') return;
    st.opt.ease = Number(e.target.value); st.opt.curve = null; keyOpts(); draw();
  });
  root.addEventListener('change', e => {
    const a = e.target.dataset.a, c = st.clip;
    if (a === 'figure') setFigure(e.target.value);
    else if (/^pt(name|bone|at|turn)$/.test(a) && st.fig && st.point) {
      const body = st.fig.body, p = body.points().find(x => x.name === st.point), v = e.target.value;
      if (p && a === 'ptname') { e.target.blur(); const n = v.trim().replace(/[<>"\s]/g, '').slice(0, 24); if (n && !body.points().some(x => x.name === n)) { body.dropPoint(p.name); body.setPoint(n, p); st.point = n; } }
      else if (p && a === 'ptbone') body.setPoint(p.name, Object.assign(p, { bone: v }));
      else if (p) { e.target.blur(); const n = parseFloat(v); if (Number.isFinite(n)) { const k = a === 'ptat' ? 'at' : 'turn'; p[k][Number(e.target.dataset.i)] = k === 'at' ? Math.max(-4, Math.min(4, Math.round(n * 100) / 100)) : Math.round(n); body.setPoint(p.name, p); } }
      saveSoon();
    }
    else if (st.jf && /^(sname|ssize|skind|stype|splays)$/.test(a) && st.jf.slots()[st.jf.slot]) {
      const s = st.jf.slots()[st.jf.slot], v = e.target.value;
      if (a === 'sname') { e.target.blur(); const n = v.trim().slice(0, 24); if (n && !st.jf.slots().some(x => x !== s && x.name === n)) s.name = n; }
      else if (a === 'ssize') { e.target.blur(); const n = parseInt(v, 10); if (n > 0) s.size = Math.min(64, n); }
      else if (a === 'skind') { if (v) s.kind = v; else delete s.kind; if (s.type && !st.jf.itemTypes(v).includes(s.type)) delete s.type; }
      else if (a === 'stype') { if (v) s.type = v; else delete s.type; }
      else if (v) s.plays = v; else delete s.plays;
      st.jf.changed();
    }
    else if (st.jf && /^(zface|zreach|zplays|zthen|zname|ztakes|zdepth)$/.test(a) && zoneNow()) {
      const z = zoneNow(), v = e.target.value;
      if (a === 'zface') z.face = Number(v);
      else if (a === 'zreach') { e.target.blur(); const n = lenRead(v, 'c'); if (Number.isFinite(n)) z.reach = Math.max(0.5, Math.min(8, Math.round(n * 10) / 10)); }
      else if (a === 'zplays' || a === 'zthen') { const k = a === 'zplays' ? 'plays' : 'then'; if (v) z[k] = v; else delete z[k]; }
      else if (a === 'zdepth') { e.target.blur(); const mc = mcOf(v); if (mc) z.depth = mc; }
      else if (a === 'zname') { const n = v.trim().replace(/[<>"]/g, '').slice(0, 24); if (n) z.name = n; else delete z.name; }
      else { const list = v.split(',').map(x => x.trim().toLowerCase()).filter(Boolean); for (const x of st.jf.zones()) if (x.kind === 'place') x.takes = list; }
      st.jf.changed();
    }
    else if (st.jf && (a === 'pjst' || a === 'pjsp')) {
      e.target.blur();
      const j = st.jf.joints().find(x => x.name === st.jf.joint), n = a === 'pjst' ? lenRead(e.target.value, 'c') : parseFloat(e.target.value), i = Number(e.target.dataset.i);
      if (j && Number.isFinite(n)) {
        if (a === 'pjst') { const r = (j.stretch || [0, 0]).slice(); r[i] = Math.max(-4, Math.min(4, Math.round(n * 100) / 100)); r.sort((p, q) => p - q); if (r[0] || r[1]) j.stretch = r; else delete j.stretch; }
        else { const s = (j.speed || [0, 0, 0]).slice(); s[i] = Math.max(0, Math.min(100, Math.round(n * 10) / 10)); if (s.some(v => v > 0)) j.speed = s; else delete j.speed; }
        st.jf.changed();
      }
    }
    else if (st.jf && (a === 'pjdeg' || a === 'pjlo' || a === 'pjhi' || a === 'pjname')) {
      e.target.blur();
      const name = st.jf.joint, j = st.jf.joints().find(x => x.name === name), n = parseFloat(e.target.value);
      if (a === 'pjname') st.jf.renameJoint(e.target.value);
      else if (a === 'pjdeg' && Number.isFinite(n) && st.clip && st.fig && st.fig.body.joints.has(name)) { const v = valueAt(name).slice(); v[Number(e.target.dataset.i)] = n; setKey(name, Math.round(st.frame), v); poseNow(); }
      else if (j && Number.isFinite(n)) {
        const lim = (j.limits || OPEN_LIMITS).map(r => r.slice()), ax = jointAxis(j), v = Math.max(-180, Math.min(180, Math.round(n)));
        lim[ax][a === 'pjlo' ? 0 : 1] = v; if (lim[ax][0] > lim[ax][1]) lim[ax].reverse(); j.limits = lim; st.jf.changed();
      }
    }
    else if (a === 'weight') { e.target.blur(); const n = parseInt(e.target.value, 10); if (Number.isFinite(n)) weigh(pickedJoint(), n); }
    else if (a === 'poseName' && st.poses[st.poseAt]) { const n = e.target.value.trim().slice(0, 30); if (n && !st.poses.some(x => x !== st.poses[st.poseAt] && x.name === n)) { st.poses[st.poseAt].name = n; saveSoon(); } }
    else if (a === 'markName' && st.mark) { const n = e.target.value.trim().slice(0, 24); if (n) { st.mark.name = n; saveSoon(); } }
    else if (a === 'name' && c) { const n = e.target.value.trim().slice(0, 40); if (n && !st.clips.some(x => x !== c && x.name === n)) { if (st.ticks.has(c.name)) { st.ticks.set(n, st.ticks.get(c.name)); st.ticks.delete(c.name); } c.name = n; saveSoon(); } }
    else if (a === 'tick') { const x = st.clips[Number(e.target.dataset.i)]; if (x) tick(x.name, e.target.checked); }
    else if (a === 'level') { e.target.blur(); const x = st.clips[Number(e.target.dataset.i)]; if (x) level(x.name, parseInt(e.target.value, 10)); }
    else if (a === 'easeN') { e.target.blur(); const n = parseInt(e.target.value, 10); if (Number.isFinite(n)) { st.opt.ease = Math.max(-100, Math.min(100, n)); st.opt.curve = null; keyOpts(); } }
    else if (a === 'turns') { e.target.blur(); const n = parseInt(e.target.value, 10); if (Number.isFinite(n)) { st.opt.turns = Math.max(0, Math.min(99, n)); keyOpts(); } }
    else if ((a === 'fps' || a === 'frames' || a === 'framesL') && c) {
      e.target.blur(); const n = parseInt(e.target.value, 10);
      if (Number.isFinite(n)) { if (a === 'fps') c.fps = Math.max(1, Math.min(60, n)); else setFrames(c, n); saveSoon(); poseNow(); }
    } else if (a === 'deg' && st.pick && !st.pick.anchor) {
      const v = st.fig.body.angle(st.pick.joint); v[Number(e.target.dataset.i)] = Number(e.target.value) || 0;
      st.fig.body.turn(st.pick.joint, ...v); st.fig.body.root.updateMatrixWorld(true); keyPicked(); follow(); build();
    }
    draw(); drawInputs();
  });
  // A new point on the joint picked (else the anchor), at its pivot, named point1_ and on.
  function newPoint() {
    let n = 1; while (st.fig.body.points().some(x => x.name === 'point' + n + '_')) n++;
    const bone = st.pick && !st.pick.anchor ? st.pick.joint : 'anchor';
    st.point = st.fig.body.setPoint('point' + n + '_', { bone, at: [0, 0, 0], turn: [0, 0, 0] }).name; saveSoon();
  }
  function openClip(x) { if (!x || x === st.clip) return; st.clip = x; st.key = null; st.mark = null; st.frame = Math.min(x.frames, st.clock * (x.fps || 12)); poseNow(); }
  // A new clip opened; made on the Layers tab it goes on the level above the ticked ones.
  function newClip() {
    let n = 1; while (st.clips.some(x => x.name === 'clip ' + n)) n++;
    const c = blank('clip ' + n); st.clips.push(c); st.clip = c; st.frame = 0; st.key = null; st.mark = null;
    if (st.tab === 'layers') tick(c.name, true);
    saveSoon(); poseNow();
  }
  function setFrames(c, n) {
    c.frames = Math.max(1, Math.min(MOST_FRAMES, n));
    for (const name of Object.keys(c.keys)) c.keys[name] = c.keys[name].filter(k => k.f <= c.frames);
    if (c.marks) c.marks = c.marks.filter(m => m.f <= c.frames);
    st.frame = Math.min(st.frame, c.frames);
  }
  // A tick puts a clip on the level above the ticked ones, a level taken swaps the two, and one let go closes the gap.
  function tick(name, on) {
    if (!on) { const was = st.ticks.get(name); if (was == null) return; st.ticks.delete(name); for (const [n, v] of st.ticks) if (v > was) st.ticks.set(n, v - 1); }
    else if (!st.ticks.has(name)) st.ticks.set(name, Math.max(-1, ...st.ticks.values()) + 1);
    saveSoon(); poseNow();
  }
  function level(name, to) {
    const was = st.ticks.get(name); if (was == null || !Number.isInteger(to) || to < 0 || to > 9) return;
    for (const [n, v] of st.ticks) if (v === to && n !== name) st.ticks.set(n, was);
    st.ticks.set(name, to); saveSoon(); poseNow();
  }
  function selectedKey() { const k = st.key, list = k && st.clip && st.clip.keys[k.name]; return list ? list.find(x => x.f === k.f) : null; }
  // Clips ticked other than the open one play with it; the open one is always shown.
  function stack() { return st.clips.filter(x => x === st.clip || st.ticks.has(x.name)); }
  function layered() { return st.playTicked && [...st.ticks.keys()].some(n => !st.clip || n !== st.clip.name); }
  // The Layer panel's joint chips: the body's groups (the neck and head on their own), lit where the layer drives them.
  function chips() {
    const out = [];
    for (const [g, names] of groups()) {
      if (g !== 'Body' && g !== 'Joints') { out.push({ label: g, names }); continue; }
      const heads = names.filter(n => /^(neck|head)$/.test(n)), rest = names.filter(n => !heads.includes(n));
      if (rest.length) out.push({ label: g, names: rest });
      for (const n of heads) out.push({ label: n, names: [n] });
    }
    return out;
  }
  // Walk with her: the figure carried forward while it plays, back where it stood after four metres or when let go.
  function walkNow(dt) {
    if (!st.home || !st.fig) return;
    const root = st.fig.body.root, h = root.rotation.y, dir = new THREE.Vector3(Math.sin(h), 0, Math.cos(h));
    if (!st.walkWith) st.walkOff = 0; else if (st.playing) st.walkOff = (st.walkOff + dt * 1.2 * root.scale.x) % (4 * root.scale.x);
    root.position.copy(st.home[0]).addScaledVector(dir, st.walkOff); st.orbit.at.copy(st.home[1]).addScaledVector(dir, st.walkOff);
    root.updateMatrixWorld(true);
  }
  // The layers top down: the open clip first if it is not ticked (it plays over them all), then by level.
  function layerOrder() {
    const t = st.clips.filter(x => st.ticks.has(x.name)).sort((a, b) => st.ticks.get(b.name) - st.ticks.get(a.name));
    if (st.clip && !st.ticks.has(st.clip.name)) t.unshift(st.clip);
    return t;
  }
  // The joints in limb groups by their names: arms by shoulder and elbow, legs by hip and knee, the rest the body.
  const words = s => { const w = s.replace(/([a-z])([A-Z0-9])/g, '$1 $2').toLowerCase(); return w[0].toUpperCase() + w.slice(1); };
  function groupOf(name) {
    const rest = 'Body';
    if (name === 'anchor') return rest;
    let m = name.match(/^(.+?)(Shoulder|Elbow|Wrist|Hand)$/); if (m) return words(m[1]) + ' arm';
    m = name.match(/^(.+?)(Hip|Knee|Paw|Ankle|Foot)$/); if (m) return /leg/i.test(m[1]) ? words(m[1]) : words(m[1]) + ' leg';
    return rest;
  }
  function groups() {
    const out = new Map();
    if (!st.fig) return out;
    for (const n of ['anchor', ...st.fig.body.joints.keys()]) { const g = groupOf(n); if (!out.has(g)) out.set(g, []); out.get(g).push(n); }
    return out;
  }
  // The timeline's rows: on the Layers tab the layers first; then each group's head, and its joints unless folded.
  function rows() {
    const out = st.tab === 'clips' ? [{ marks: true }] : [];
    if (st.tab === 'layers') { out.push({ g: 'Layers' }); if (!st.fold.has('Layers')) for (const x of layerOrder()) out.push({ layer: x }); }
    for (const [g, names] of groups()) { out.push({ g, names }); if (!st.fold.has(g)) for (const n of names) out.push({ j: n }); }
    const zs = st.jf ? st.jf.zones() : [];
    if (zs.length) { out.push({ g: 'Zones' }); if (!st.fold.has('Zones')) zs.forEach((z, i) => out.push({ zone: i })); }
    return out;
  }
  // What a layer drives, by its groups where it drives them whole.
  function drivesText(x) {
    const d = drives(x), out = [];
    if (!d.length) return '';
    const all = groups();
    if ([...all.values()].every(ns => ns.every(n => n === 'anchor' || d.includes(n)))) return 'all';
    for (const [g, ns] of all) { const mine = ns.filter(n => d.includes(n)); if (!mine.length) continue; out.push(mine.length === ns.filter(n => n !== 'anchor').length && ns.length > 1 ? g.toLowerCase() : mine.join(' ')); }
    return out.join(', ');
  }
  function keyLabel() { const k = st.key, p = st.pick, n = k ? k.name : p ? (p.anchor ? 'anchor' : p.joint) : ''; return (n === 'anchor' ? 'Anchor' : n) + (k ? '  ' + (k.f + 1) : ''); }
  function draw() {
    if (!st.on || (!st.fig && !st.jf)) return;
    const c = st.clip, o = st.opt, num = typeof o.ease === 'number' ? o.ease : EASE_NUMBERS[o.ease];
    // The figures: her body, the creatures, and the pieces with joints (by their names).
    const opts = figures().map(k => '<option value="' + k + '">' + (k === 'body' ? 'Her body' : /^piece_/.test(k) ? k.slice(6) : k[0].toUpperCase() + k.slice(1)) + '</option>').join('');
    if (el('figure').dataset.was !== opts) { el('figure').innerHTML = opts; el('figure').dataset.was = opts; }
    el('figure').value = st.kind;
    const tabs = (st.jf ? [['parts', 'Parts'], ['zones', 'Zones'], ['slots', 'Slots'], ['clips', 'Clips'], ['joints', 'Joints'], ['poses', 'States']] : [['clips', 'Clips'], ['layers', 'Layers'], ['overrides', 'Overrides'], ['poses', 'Poses'], ['points', 'Joints']])
      .map(([v, t]) => '<span data-a="tab" data-v="' + v + '">' + t + '</span>').join('');
    if (el('tabs').dataset.was !== tabs) { el('tabs').innerHTML = tabs; el('tabs').dataset.was = tabs; }
    el('figure').disabled = false;
    els('tab').forEach(b => b.classList.toggle('on', b.dataset.v === st.tab));
    el('keyPanel').hidden = el('clipPanel').hidden = st.tab !== 'clips'; el('layerPanel').hidden = st.tab !== 'layers';
    el('jointPanel').hidden = st.tab !== 'clips' && st.tab !== 'overrides' && st.tab !== 'points'; drawPoint(); el('posePanel').hidden = st.tab !== 'poses'; el('testPanel').hidden = st.tab !== 'layers';
    const chipHtml = c ? chips().map((x, i) => { const keyed = x.names.filter(n => (c.keys[n] || []).length), on = keyed.some(n => !(c.off || []).includes(n)); return '<button data-a="chip" data-i="' + i + '"' + (on ? ' class="on"' : '') + (keyed.length ? '' : ' disabled') + '>' + esc(x.label) + '</button>'; }).join('') : '';
    if (el('chips').dataset.was !== chipHtml) { el('chips').innerHTML = chipHtml; el('chips').dataset.was = chipHtml; }
    els('then').forEach(b => b.classList.toggle('on', !!c && (c.then === 'go' ? 'go' : 'hold') === b.dataset.v));
    el('playTicked').classList.toggle('on', st.playTicked); el('walkWith').classList.toggle('on', st.walkWith);
    const pj = pickedJoint(), pv = pj && st.preview.get(pj), pose = st.poses[st.poseAt];
    el('jointName').textContent = pj || '';
    els('prev').forEach(b => { b.classList.toggle('on', !!pj && (pv ? pv.mode : 'animated') === b.dataset.v); b.disabled = !pj; });
    el('weighted').classList.toggle('on', !!pv && pv.weighted); el('weighted').disabled = !pv || pv.mode === 'hidden';
    el('weight').hidden = !pv || !pv.weighted; if (document.activeElement !== el('weight')) el('weight').value = pv ? pv.weight : '';
    if (document.activeElement !== el('poseName')) el('poseName').value = pose ? pose.name : '';
    el('poseName').disabled = el('poseKey').disabled = el('poseGone').disabled = !pose; el('poseKey').disabled = !pose || !c;
    el('poseCount').textContent = pose ? Object.keys(pose.v).length + ' joints' : '';
    el('add').hidden = st.tab === 'overrides' || (!!st.jf && st.tab === 'zones');
    if (st.jf) drawJoints(c); else el('zonePanel').hidden = el('pjPanel').hidden = el('slotPanel').hidden = true;
    drawList();
    if (document.activeElement !== el('name')) el('name').value = c ? c.name : '';
    els('kind').forEach(b => b.classList.toggle('on', !!c && c.kind === b.dataset.v));
    el('collider').classList.toggle('on', !!c && !!c.collider);
    els('tween').forEach(b => b.classList.toggle('on', (b.dataset.v === 'tween') === o.tween));
    el('snap').classList.toggle('on', !o.tween);
    els('easeR').forEach(x => { if (document.activeElement !== x) x.value = num != null && !o.curve ? num : 0; x.disabled = !o.tween; });
    els('easeN').forEach(x => { if (document.activeElement !== x) x.value = num != null && !o.curve ? num : ''; x.disabled = !o.tween; });
    const pre = EASES.map(([v, t]) => B('ease', t, v)).join('') + presetList().map((x, i) => B('preset', esc(x.name), i)).join('');
    if (el('presets').dataset.was !== pre) { el('presets').innerHTML = pre; el('presets').dataset.was = pre; }
    els('preset').forEach(b => { const x = presetList()[Number(b.dataset.v)]; b.classList.toggle('on', !!o.curve && !!x && x.curve.every((v, i) => Math.abs(v - o.curve[i]) < 1e-3)); b.disabled = !o.tween; });
    els('same').forEach(b => b.classList.toggle('on', b.dataset.v === st.same));
    const mk = st.tab === 'clips' && st.mark && c && (c.marks || []).includes(st.mark) ? st.mark : null;
    el('markPanel').hidden = !mk;
    if (mk) { if (document.activeElement !== el('markName')) el('markName').value = mk.name; el('markAt').textContent = 'frame ' + (mk.f + 1); }
    el('clipCopy').hidden = el('clipMirror').hidden = st.tab !== 'clips';
    const named = o.curve ? null : num === 0 ? 'linear' : num === -100 ? 'ease in' : num === 100 ? 'ease out' : o.ease === 'ease in-out' ? 'ease in-out' : null;
    els('ease').forEach(b => { b.classList.toggle('on', b.dataset.v === named); b.disabled = !o.tween; });
    els('rotate').forEach(b => { b.classList.toggle('on', b.dataset.v === o.rotate); b.disabled = !o.tween; });
    if (document.activeElement !== el('turns')) el('turns').value = o.turns;
    el('turns').disabled = !o.tween || o.rotate === 'keyed';
    mini.classList.toggle('on', st.curveOpen); drawMini();
    el('keyName').textContent = keyLabel();
    const lv = c ? st.ticks.get(c.name) : null, under = lv == null ? null : [...st.ticks].filter(([, v]) => v < lv).sort((a, b) => b[1] - a[1])[0];
    el('layerName').textContent = c ? c.name : ''; el('lvNow').textContent = lv == null ? '-' : lv; el('over').textContent = under ? under[0] : '';
    el('lvDown').disabled = !c || lv == null || lv === 0; el('lvUp').disabled = !c || (lv != null && lv >= 9);
    el('onion').classList.toggle('on', st.onion.on);
    el('loop').classList.toggle('on', st.loop); el('play').innerHTML = st.playing ? '||' : '|&gt;'; el('play').classList.toggle('on', st.playing);
    const fps = c ? c.fps || 12 : 12, frames = c ? c.frames : 12;
    for (const a of ['fps', 'frames', 'framesL']) if (document.activeElement !== el(a)) el(a).value = a === 'fps' ? fps : frames;
    el('time').textContent = (st.frame / fps).toFixed(2) + ' s / ' + (frames / fps).toFixed(2) + ' s    frame ' + Math.min(frames, Math.floor(st.frame) + 1) + ' / ' + frames;
    el('count').textContent = st.tab === 'points' ? (st.fig ? st.fig.body.points().length : 0) + ' points' : st.jf && st.tab !== 'clips' && st.tab !== 'poses' ? (st.tab === 'zones' ? st.jf.zones().length + ' zones' : st.tab === 'slots' ? st.jf.slots().length + (st.jf.slots().length === 1 ? ' slot' : ' slots') : st.jf.joints().length + ' ' + st.tab) : st.tab === 'overrides' ? st.preview.size + ' overrides' : st.tab === 'poses' ? st.poses.length + (st.jf ? ' states' : ' poses') : st.clips.length + (st.tab === 'layers' ? ' layers' : ' clips');
    drawGrid();
  }
  // The list down the left: the clips numbered with their kind and length, or the layers with their ticks and levels.
  function drawList() {
    const box = el('list'), f = document.activeElement; if (f && f.dataset.a === 'level' && box.contains(f)) return;
    let html;
    if (st.jf && st.tab !== 'clips' && st.tab !== 'poses') {
      const h = st.jf;
      if (st.tab === 'slots') html = h.slots().map((s, i) => '<div class="lr' + (i === h.slot ? ' open' : '') + '" data-a="spick" data-i="' + i + '"><span class="no mono">' + (i + 1) + '</span><span class="n">' + esc(s.name) + '</span><span class="k">' + (s.size || 1) + ', ' + esc(s.type || s.kind || 'any') + '</span></div>').join('');
      else if (st.tab === 'zones') html = h.zones().map((z, i) => '<div class="lr' + (i === h.zone ? ' open' : '') + '" data-a="zpick" data-i="' + i + '"><span class="no mono">' + (i + 1) + '</span><span class="n">' + esc(h.zoneName(z, i)) + '</span><span class="k">' + z.kind + '</span></div>').join('');
      else html = h.joints().map(j => '<div class="lr' + (j.name === h.joint ? ' open' : '') + '" data-a="jpick" data-v="' + esc(j.name) + '" data-t="' + (st.tab === 'parts' ? 'Cells' : 'O') + '"><span class="n">' + esc(j.name) + '</span><span class="k">'
        + (st.tab === 'parts' ? j.cells.length + ' cells' : j.at ? 'O placed' : 'no O') + '</span></div>').join('');
    } else if (st.tab === 'layers') {
      const order = st.clips.map((x, i) => [x, i]).sort((a, b) => (st.ticks.has(b[0].name) ? st.ticks.get(b[0].name) : -1) - (st.ticks.has(a[0].name) ? st.ticks.get(a[0].name) : -1));
      html = order.map(([x, i]) => {
        const lv = st.ticks.get(x.name), on = lv != null, what = drivesText(x);
        return '<div class="lr' + (on ? ' on' : '') + (x === st.clip ? ' open' : '') + '" data-a="open" data-i="' + i + '"><input type="checkbox" data-a="tick" data-i="' + i + '"' + (on ? ' checked' : '') + '>'
          + (on ? '<input class="lv mono" data-a="level" data-i="' + i + '" value="' + lv + '" spellcheck="false">' : '<span class="lv"></span>')
          + '<span class="n" title="' + esc(x.name) + '">' + esc(x.name) + '</span><span class="k" title="' + esc(what) + '">' + esc(what) + '</span></div>';
      }).join('');
    } else if (st.tab === 'points') {
      html = (st.fig ? st.fig.body.points() : []).map((p, i) => '<div class="lr' + (p.name === st.point ? ' open' : '') + '" data-a="ptpick" data-v="' + esc(p.name) + '"><span class="no mono">' + (i + 1) + '</span><span class="n">' + esc(p.name)
        + '</span><span class="k">' + (p.bone === 'anchor' ? 'Anchor' : esc(p.bone)) + '</span></div>').join('');
    } else if (st.tab === 'overrides') {
      html = [...st.preview].map(([n, p]) => '<div class="lr' + (pickedJoint() === n ? ' open' : '') + '" data-a="pickJ" data-v="' + esc(n) + '"><span class="n">' + esc(n) + '</span><span class="k">'
        + p.mode[0].toUpperCase() + p.mode.slice(1) + (p.weighted ? '  ' + p.weight + '%' : '') + '</span></div>').join('');
    } else if (st.tab === 'poses') {
      html = st.poses.map((p, i) => '<div class="lr' + (i === st.poseAt ? ' open' : '') + '" data-a="pose" data-i="' + i + '"><span class="no mono">' + (i + 1) + '</span><span class="n">' + esc(p.name) + '</span><span class="k">' + Object.keys(p.v).length + ' joints</span></div>').join('');
    } else html = st.clips.map((x, i) => '<div class="lr' + (x === st.clip ? ' open' : '') + '" data-a="open" data-i="' + i + '"><span class="no mono">' + (i + 1) + '</span><span class="n" title="' + esc(x.name) + '">' + esc(x.name)
      + '</span><span class="k">' + (x.kind === 'once' ? 'once' : 'loop') + '  ' + (x.frames / (x.fps || 12)).toFixed(2) + ' s</span></div>').join('');
    if (box.dataset.was !== html) { box.innerHTML = html; box.dataset.was = html; const o = box.querySelector('.open'); if (o) o.scrollIntoView({ block: 'nearest' }); }
  }
  // The Attach panel on the point picked: its name, its bone (a joint or the anchor), its place and turn on it.
  function drawPoint() {
    const on = st.tab === 'points' && !!st.fig, p = on && st.point ? st.fig.body.points().find(x => x.name === st.point) : null;
    el('ptPanel').hidden = !on; el('ptName').textContent = p ? p.name : '';
    if (!on) return;
    const bones = '<option value="anchor">Anchor</option>' + [...st.fig.body.joints.keys()].map(n => '<option value="' + esc(n) + '">' + esc(n) + '</option>').join('');
    if (el('ptbone').dataset.was !== bones) { el('ptbone').innerHTML = bones; el('ptbone').dataset.was = bones; }
    el('ptbone').value = p ? p.bone : 'anchor'; el('ptbone').disabled = el('ptname').disabled = el('ptdrop').disabled = !p;
    if (document.activeElement !== el('ptname')) el('ptname').value = p ? p.name : '';
    els('ptat').forEach((x, i) => { if (document.activeElement !== x) x.value = p ? p.at[i].toFixed(2) : ''; x.disabled = !p; });
    els('ptturn').forEach((x, i) => { if (document.activeElement !== x) x.value = p ? Math.round(p.turn[i]) + '\u00b0' : ''; x.disabled = !p; });
  }
  const ptTag = document.createElement('div'); ptTag.id = 'animPoint'; ptTag.hidden = true; document.body.appendChild(ptTag);
  function pointTag() {
    const at = st.on && st.tab === 'points' && st.fig && st.point ? st.fig.body.pointWorld(st.point) : null;
    ptTag.hidden = !at; if (!at) return;
    camera.updateMatrixWorld(); const [x, y, z] = toScreen(at); ptTag.hidden = z >= 1; ptTag.textContent = st.point; ptTag.style.left = x + 16 + 'px'; ptTag.style.top = y - 10 + 'px';
  }
  function drawInputs() {
    const p = st.pick, body = st.fig && st.fig.body;
    el('keyName').textContent = keyLabel();
    const v = p && body ? (p.anchor ? valueOf('anchor').slice(3) : body.angle(p.joint)) : null;
    els('deg').forEach((x, i) => { if (document.activeElement !== x) x.value = v ? Math.round(v[i]) + '\u00b0' : ''; x.disabled = !p || !!p.anchor; });
  }
  // The small curve beside the ease number; a click opens it big over the dock.
  function drawMini() {
    const s = 30, dpr = devicePixelRatio || 1; if (mini.width !== s * dpr) { mini.width = mini.height = s * dpr; mini.style.width = mini.style.height = s + 'px'; }
    const g = mini.getContext('2d'), h = st.opt.curve || easeHandles(st.opt), p = (x, y) => [4 + x * 22, 26 - y * 22];
    g.setTransform(dpr, 0, 0, dpr, 0, 0); g.clearRect(0, 0, s, s);
    g.strokeStyle = st.opt.tween ? '#e5a93a' : '#5a514a'; g.lineWidth = 1.5; g.beginPath(); g.moveTo(...p(0, 0)); g.bezierCurveTo(...p(h[0], h[1]), ...p(h[2], h[3]), ...p(1, 1)); g.stroke();
  }
  function cellW() { const frames = st.clip ? st.clip.frames : 12; return Math.max(6, (grid.clientWidth - G.names - 14) / Math.max(frames + 1, 13)); }
  // A clip's length in the open clip's frames.
  function span(x) { return x.frames / (x.fps || 12) * (st.clip ? st.clip.fps || 12 : 12); }
  function textIn(s, x, y, right) { const g = g2; g.save(); g.beginPath(); g.rect(x, y - 12, right - x, 16); g.clip(); g.fillText(s, x, y); g.restore(); }
  // A layer's bar on a row from one frame to another; a loop's bar marks where it starts again.
  function layerBar(x, from, to, y, text, gold) {
    const cw = cellW(), total = st.clip ? st.clip.frames : 12, end = Math.min(to, total); if (end <= from) return;
    const xa = G.names + from * cw + 1, xb = G.names + end * cw - 1, g = g2;
    g.fillStyle = gold ? '#8a652666' : '#24404a'; g.fillRect(xa, y + 3, xb - xa, G.row - 7);
    g.strokeStyle = gold ? '#e5a93a' : '#3e7a8a'; g.strokeRect(xa + 0.5, y + 3.5, xb - xa - 1, G.row - 8);
    if (x.kind !== 'once') { const s = span(x); g.fillStyle = '#5ef0f6'; for (let t = s; t < end - 0.01; t += s) if (t > from) g.fillRect(G.names + t * cw, y + 4, 1, G.row - 9); }
    g.fillStyle = gold ? '#f3e7d3' : '#b9d4dc'; textIn(text, xa + 4, y + 13, xb - 2);
  }
  function drawGrid() {
    const w = grid.clientWidth, h = grid.clientHeight, dpr = devicePixelRatio || 1;
    if (grid.width !== Math.round(w * dpr) || grid.height !== Math.round(h * dpr)) { grid.width = Math.round(w * dpr); grid.height = Math.round(h * dpr); }
    const g = g2; g.setTransform(dpr, 0, 0, dpr, 0, 0); g.clearRect(0, 0, w, h);
    const c = st.clip, frames = c ? c.frames : 12, cw = cellW(), x0 = G.names, lay = st.tab === 'layers';
    g.fillStyle = '#211e1c'; g.fillRect(0, 0, w, G.ruler);
    g.font = '11px Segoe UI'; g.fillStyle = '#a79c91';
    for (let f = 0; f <= frames; f++) g.fillRect(x0 + f * cw, G.ruler - 3, 1, 3);
    for (let f = 0; f < frames; f++) if (f === 0 || f === frames - 1 || ((f + 1) % 5 === 0 && (frames - f - 1) * cw >= 16)) { const t = String(f + 1); g.fillText(t, x0 + (f + 0.5) * cw - g.measureText(t).width / 2, 11); }
    g.fillStyle = '#e5a93a'; g.fillRect(x0, G.ruler - 3, frames * cw, 3); g.fillRect(x0 + frames * cw - 3, 2, 6, G.ruler - 2);
    if (c && st.onion.on) {
      const [lo, hi] = onionSpan(), xa = x0 + (lo + 0.5) * cw, xb = x0 + (hi + 0.5) * cw;
      g.fillStyle = 'rgba(94,240,246,0.14)'; g.fillRect(xa, 12, xb - xa, 8); g.fillStyle = '#5ef0f6'; g.fillRect(xa - 1, 12, 2, 8); g.fillRect(xb - 1, 12, 2, 8);
    }
    const list = rows(), lim = Math.max(1, Math.floor((h - G.ruler) / G.row)), more = list.length > lim, rw = more ? w - 10 : w;
    G.top = Math.max(0, Math.min(G.top, list.length - lim)); G.more = more ? { lim, n: list.length } : null;
    list.slice(G.top, G.top + lim).forEach((r, i) => {
      const y = G.ruler + i * G.row, yc = y + G.row / 2;
      if (r.g) {
        g.fillStyle = '#24201e'; g.fillRect(0, y, rw, G.row - 1);
        g.fillStyle = '#a79c91'; g.beginPath();
        if (st.fold.has(r.g)) { g.moveTo(8, yc - 4); g.lineTo(13, yc); g.lineTo(8, yc + 4); } else { g.moveTo(6, yc - 3); g.lineTo(14, yc - 3); g.lineTo(10, yc + 2); }
        g.fill(); g.fillStyle = '#d8cfc6'; g.font = '600 11px Segoe UI'; g.fillText(r.g, 20, y + 13); g.font = '11px Segoe UI';
        // A grey diamond where any of the group's joints has a key.
        if (!lay && c && r.names) {
          const at = new Set(); for (const n of r.names) for (const k of c.keys[n] || []) at.add(k.f);
          g.fillStyle = '#8a8178'; for (const f of at) { const x = x0 + (f + 0.5) * cw; g.beginPath(); g.moveTo(x, yc - 4); g.lineTo(x + 4, yc); g.lineTo(x, yc + 4); g.lineTo(x - 4, yc); g.fill(); }
        }
        return;
      }
      // A zone's row: what it plays when used, where that is the open clip.
      if (r.zone != null) {
        const z = st.jf.zones()[r.zone], on = st.jf.zone === r.zone, what = c && (z.plays === c.name ? 'plays ' : z.then === c.name ? 'then ' : null);
        g.fillStyle = on ? '#2b2214' : i % 2 ? '#1d1a18' : '#1a1817'; g.fillRect(0, y, rw, G.row - 1);
        g.fillStyle = st.jf.colour(z.kind) || '#5ef0f6'; g.fillRect(24, y + 5, 8, 8);
        g.fillStyle = on ? '#ffc882' : z.hidden ? '#5f564e' : '#ede6de'; textIn(st.jf.zoneName(z, r.zone), 38, y + 13, x0 - 4);
        if (what) layerBar({ kind: 'once', frames: c.frames, fps: c.fps }, 0, frames, y, what + c.name, false);
        return;
      }
      if (r.marks) {
        g.fillStyle = '#1a1817'; g.fillRect(0, y, rw, G.row - 1); g.fillStyle = '#d8cfc6'; g.fillText('Marks', 8, y + 13);
        for (const m of c ? c.marks || [] : []) {
          const x = x0 + (m.f + 0.5) * cw;
          g.fillStyle = st.mark === m ? '#ffa01e' : '#5ef0f6'; g.fillRect(x - 0.5, y + 2, 1.5, G.row - 4);
          g.beginPath(); g.moveTo(x + 1, y + 2); g.lineTo(x + 10, y + 5.5); g.lineTo(x + 1, y + 9); g.fill();
          textIn(m.name, x + 12, y + 13, x + 90);
        }
        return;
      }
      if (r.layer) {
        const x = r.layer, lv = st.ticks.get(x.name), open = x === c;
        g.fillStyle = open ? '#2b2214' : i % 2 ? '#1d1a18' : '#1a1817'; g.fillRect(0, y, rw, G.row - 1);
        g.fillStyle = open ? '#e5a93a' : '#4aa3c8'; g.fillRect(24, y + 5, 8, 8);
        g.fillStyle = open ? '#ffc882' : '#ede6de'; textIn(x.name, 38, y + 13, x0 - 20);
        g.fillStyle = '#a79c91'; if (lv != null) g.fillText(String(lv), x0 - 14, y + 13);
        layerBar(x, 0, x.kind === 'once' ? span(x) : Infinity, y, x.name + ' \u00b7 ' + (x.kind === 'once' ? 'once' : 'loop'), open);
        if (x.kind === 'once' && x.then !== 'go') { g.globalAlpha = 0.45; layerBar(x, span(x), Infinity, y, '', open); g.globalAlpha = 1; }
        return;
      }
      const name = r.j, on = !!c && drives(c).includes(name), sel = st.pick && (st.pick.anchor ? name === 'anchor' : st.pick.joint === name);
      g.fillStyle = sel ? '#2b2214' : i % 2 ? '#1d1a18' : '#1a1817'; g.fillRect(0, y, rw, G.row - 1);
      const limb = name === 'anchor' ? '#ffdc3c' : st.fig.body.joints.get(name).limb || '#7ff6ff';
      if (!lay) {
        g.strokeStyle = on ? '#e5a93a' : '#5a514a'; g.strokeRect(6.5, y + 3.5, 11, 11);
        if (on) { g.strokeStyle = '#ffc878'; g.lineWidth = 2; g.beginPath(); g.moveTo(8.5, y + 9); g.lineTo(11, y + 12); g.lineTo(15.5, y + 6); g.stroke(); g.lineWidth = 1; }
      }
      g.fillStyle = on || lay ? limb : '#3a3430'; g.fillRect(24, y + 5, 8, 8);
      g.fillStyle = sel ? '#ffc882' : on || lay ? '#ede6de' : '#5f564e'; textIn(name === 'anchor' ? 'Anchor' : name, 38, y + 13, x0 - 4);
      // On the Layers tab: the layer that moves this joint, top down, each until a once clip ends.
      if (lay) {
        let from = 0;
        for (const x of layerOrder()) {
          if (!drives(x).includes(name)) continue;
          const to = x.kind === 'once' ? span(x) : Infinity;
          if (to > from) { layerBar(x, from, to, y, x.name, x === c); from = to; }
          if (x.kind === 'once' && x.then !== 'go') { g.globalAlpha = 0.45; layerBar(x, from, Infinity, y, '', x === c); g.globalAlpha = 1; from = Infinity; }
          if (from >= frames) break;
        }
        return;
      }
      const keys = c ? c.keys[name] || [] : [];
      if (!c || !keys.length) return;
      if (!on) g.globalAlpha = 0.35;
      // Each key's span to the next drawn as its options give it: tweened an arrow on a tint, held shaded to a stop,
      // and past a once clip's last key dashed.
      keys.forEach((k, n) => {
        const nx = keys[n + 1] ? keys[n + 1].f : c.kind === 'loop' && keys.length > 1 ? frames : null;
        const xa = x0 + (k.f + 0.5) * cw;
        if (nx == null) { if (k.f < frames) { g.strokeStyle = '#74695f'; g.setLineDash([4, 3]); g.beginPath(); g.moveTo(xa + 6, yc + 0.5); g.lineTo(x0 + (frames + 0.5) * cw, yc + 0.5); g.stroke(); g.setLineDash([]); } return; }
        const xb = x0 + (nx + 0.5) * cw;
        if (heldKey(k)) { g.fillStyle = '#2c2825'; g.fillRect(xa, yc - 4, xb - xa, 8); g.strokeStyle = '#8a7f74'; g.strokeRect(xb - 6.5, yc - 4.5, 5, 9); }
        else { g.fillStyle = limb + '48'; g.fillRect(xa, yc - 4, xb - xa, 8); g.fillStyle = limb; g.fillRect(xa, yc - 0.5, xb - xa - 7, 1); g.beginPath(); g.moveTo(xb - 7, yc - 4); g.lineTo(xb - 7, yc + 4); g.lineTo(xb - 1, yc); g.fill(); }
      });
      for (const k of keys) {
        const x = x0 + (k.f + 0.5) * cw, picked = st.key && st.key.name === name && st.key.f === k.f;
        g.fillStyle = limb; g.strokeStyle = picked ? '#ffa01e' : '#0a0c14'; g.lineWidth = picked ? 2 : 1;
        g.beginPath(); g.arc(x, yc, 5, 0, Math.PI * 2); g.fill(); g.stroke(); g.lineWidth = 1;
      }
      g.globalAlpha = 1;
    });
    if (more) {
      const th = h - G.ruler, bh = Math.max(20, th * lim / list.length), by = G.ruler + (th - bh) * G.top / (list.length - lim);
      const [track, thumb] = barColours();
      g.fillStyle = track; g.fillRect(w - 8, G.ruler, 6, th); g.fillStyle = thumb; g.fillRect(w - 8, by, 6, bh);
    }
    const px = x0 + (st.frame + 0.5) * cw;
    g.fillStyle = '#ff505a'; g.beginPath(); g.moveTo(px - 6, 0); g.lineTo(px + 6, 0); g.lineTo(px, 11); g.fill(); g.fillRect(px - 1, 0, 2, h);
  }
  function scrub(f) { st.frame = f; st.clock = f / (st.clip.fps || 12); }
  function onionSpan() { const c = st.clip, f = Math.floor(st.frame); return [Math.max(0, f - st.onion.before), Math.min(c.frames, f + st.onion.after)]; }
  // The ease curve of the key picked: its two handles dragged, kept on the key; Reset goes back to its ease number.
  const cbox = el('curvebox'), cv = el('curveCv'), CV = 250, PAD = 16;
  let cdrag = -1;
  const cvPoint = (x, y) => [PAD + x * CV, PAD + (1 - y) * CV];
  function drawCurve() {
    const open = st.on && st.curveOpen && st.opt.tween; cbox.hidden = !open; if (!open) return;
    const k = st.key, list = k && st.clip ? st.clip.keys[k.name] || [] : [], nx = k && list.find(x => x.f > k.f);
    el('curveKey').textContent = k ? (k.name === 'anchor' ? 'Anchor' : k.name) + '  ' + (k.f + 1) + (nx ? ' > ' + (nx.f + 1) : '') : '';
    const w = CV + PAD * 2, dpr = devicePixelRatio || 1; if (cv.width !== w * dpr) { cv.width = cv.height = w * dpr; }
    // Shown smaller when the window is short, so the box stays inside the page.
    const other = cbox.offsetHeight - cv.offsetHeight, room = root.getBoundingClientRect().top - other - 14;
    cv.style.width = cv.style.height = Math.max(120, Math.min(w, Math.floor(room))) + 'px';
    const g = cv.getContext('2d'), h = st.opt.curve || easeHandles(st.opt);
    g.setTransform(dpr, 0, 0, dpr, 0, 0); g.clearRect(0, 0, w, w);
    g.strokeStyle = '#2e2a27'; for (let i = 0; i <= 4; i++) { const a = PAD + i * CV / 4; g.beginPath(); g.moveTo(a + 0.5, PAD); g.lineTo(a + 0.5, PAD + CV); g.moveTo(PAD, a + 0.5); g.lineTo(PAD + CV, a + 0.5); g.stroke(); }
    g.strokeStyle = '#4a433d'; g.beginPath(); g.moveTo(...cvPoint(0, 0)); g.lineTo(...cvPoint(1, 1)); g.stroke();
    g.strokeStyle = '#5ef0f6'; g.beginPath(); g.moveTo(...cvPoint(0, 0)); g.lineTo(...cvPoint(h[0], h[1])); g.moveTo(...cvPoint(1, 1)); g.lineTo(...cvPoint(h[2], h[3])); g.stroke();
    g.strokeStyle = '#e5a93a'; g.lineWidth = 2; g.beginPath(); g.moveTo(...cvPoint(0, 0)); g.bezierCurveTo(...cvPoint(h[0], h[1]), ...cvPoint(h[2], h[3]), ...cvPoint(1, 1)); g.stroke(); g.lineWidth = 1;
    for (const i of [0, 2]) { g.fillStyle = '#5ef0f6'; g.beginPath(); g.arc(...cvPoint(h[i], h[i + 1]), 5, 0, Math.PI * 2); g.fill(); }
    g.fillStyle = '#ede6de'; for (const p of [[0, 0], [1, 1]]) { g.beginPath(); g.arc(...cvPoint(...p), 3.5, 0, Math.PI * 2); g.fill(); }
  }
  cv.addEventListener('mousedown', e => {
    const r = cv.getBoundingClientRect(), h = st.opt.curve || easeHandles(st.opt), sc = (CV + PAD * 2) / r.width;
    cdrag = [0, 2].find(i => Math.hypot(...cvPoint(h[i], h[i + 1]).map((v, n) => v - [e.clientX - r.left, e.clientY - r.top][n] * sc)) < 10 * sc);
    if (cdrag == null) cdrag = -1; else st.opt.curve = h;
  });
  addEventListener('mousemove', e => {
    if (cdrag < 0) return;
    const r = cv.getBoundingClientRect(), sc = (CV + PAD * 2) / r.width;
    const x = Math.max(0, Math.min(1, ((e.clientX - r.left) * sc - PAD) / CV)), y = Math.max(-0.5, Math.min(1.5, 1 - ((e.clientY - r.top) * sc - PAD) / CV));
    st.opt.curve[cdrag] = Math.round(x * 1000) / 1000; st.opt.curve[cdrag + 1] = Math.round(y * 1000) / 1000; keyOpts(); draw();
  });
  addEventListener('mouseup', () => { cdrag = -1; });
  // The timeline: a keyed joint's tick leaves it out or back in, a click on the ruler or a row moves the playhead, a key
  // is picked and dragged along its row, the end mark sets the clip's length, the bar at the right scrolls the rows.
  let gdrag = null;
  grid.addEventListener('mousedown', e => {
    const r = grid.getBoundingClientRect(), x = e.clientX - r.left, y = e.clientY - r.top, c = st.clip; if (!c) return;
    if (G.more && x > r.width - 10 && y > G.ruler) { gdrag = { scroll: true, y: e.clientY, top: G.top }; return; }
    const cw = cellW(), f = Math.max(0, Math.round((x - G.names) / cw - 0.5)), row = rows()[Math.floor((y - G.ruler) / G.row) + G.top];
    const onionAt = st.onion.on && y >= 10 ? onionSpan().map(v => G.names + (v + 0.5) * cw) : null;
    if (y < G.ruler && onionAt && Math.min(...onionAt.map(v => Math.abs(v - x))) < 5) { gdrag = { onion: Math.abs(onionAt[0] - x) < Math.abs(onionAt[1] - x) ? 'before' : 'after' }; return; }
    if (y < G.ruler) { if (Math.abs(x - (G.names + c.frames * cw)) < 6) gdrag = { end: true }; else { scrub(Math.min(c.frames, f)); st.playing = false; gdrag = { head: true }; poseNow(); } draw(); return; }
    if (!row) return;
    // On the Marks row a mark is picked and dragged, or one put where there is none.
    if (row.marks) {
      if (x < G.names) return;
      let m = markAt(x);
      if (!m) { c.marks = c.marks || []; m = { f: Math.min(c.frames, f), name: 'mark' }; c.marks.push(m); c.marks.sort((a, b) => a.f - b.f); saveSoon(); }
      st.mark = m; st.key = null; gdrag = { mark: m }; draw(); return;
    }
    // A group's head folds it or opens it; a layer's row opens its clip.
    if (row.g) { if (st.fold.has(row.g)) st.fold.delete(row.g); else st.fold.add(row.g); draw(); return; }
    if (row.layer) { openClip(row.layer); draw(); drawInputs(); return; }
    if (row.zone != null) { st.jf.pick('zone', row.zone); return; }
    if (st.jf && x < G.names) { if (row.j !== 'anchor') st.jf.pick('joint', row.j); return; }
    const name = row.j, keyed = st.tab !== 'layers';
    if (keyed && x < 20) { if (!(c.keys[name] || []).length) return; const off = c.off || []; c.off = off.includes(name) ? off.filter(n => n !== name) : [...off, name]; saveSoon(); poseNow(); draw(); return; }
    if (x < G.names) { const h = name === 'anchor' ? st.fig.body.diamond : st.fig.body.handles.find(b => b.userData.joint === name); choose(h); return; }
    const k = keyed && (c.keys[name] || []).find(k => Math.abs(G.names + (k.f + 0.5) * cw - x) < 7);
    if (k) { st.key = { name, f: k.f }; st.mark = null; optFrom(k); gdrag = { key: k, name }; }
    scrub(Math.min(c.frames, k ? k.f : f)); st.playing = false; poseNow(); draw(); drawInputs();
  });
  addEventListener('mousemove', e => {
    if (!gdrag || !st.clip) return;
    const r = grid.getBoundingClientRect(), cw = cellW(), c = st.clip;
    const f = Math.max(0, Math.round((e.clientX - r.left - G.names) / cw - 0.5));
    if (gdrag.scroll) { if (G.more) G.top = Math.round(gdrag.top + (e.clientY - gdrag.y) / Math.max(1, r.height - G.ruler) * G.more.n); draw(); return; }
    if (gdrag.end) { setFrames(c, Math.round((e.clientX - r.left - G.names) / cw)); saveSoon(); }
    else if (gdrag.key) { const list = c.keys[gdrag.name]; const to = Math.min(c.frames, f); if (!list.some(k => k !== gdrag.key && k.f === to)) { gdrag.key.f = to; list.sort((a, b) => a.f - b.f); st.key.f = to; st.frame = to; saveSoon(); } }
    else if (gdrag.mark) { gdrag.mark.f = Math.min(c.frames, f); c.marks.sort((a, b) => a.f - b.f); saveSoon(); }
    else if (gdrag.head) scrub(Math.min(c.frames, f));
    else if (gdrag.onion) st.onion[gdrag.onion] = Math.max(0, Math.min(8, gdrag.onion === 'before' ? Math.floor(st.frame) - f : f - Math.floor(st.frame)));
    poseNow(); draw();
  });
  addEventListener('mouseup', () => { gdrag = null; });
  grid.addEventListener('wheel', e => { G.top += Math.sign(e.deltaY); draw(); e.stopPropagation(); }, { passive: true });

  // ---- the view: right drag turns round the figure, the wheel brings it nearer ----
  let orbiting = null;
  canvas.addEventListener('contextmenu', e => { if (st.on && !st.jf) e.preventDefault(); });
  canvas.addEventListener('mousedown', e => {
    if (!st.on || st.jf) return;
    if (e.button === 2) { orbiting = { x: e.clientX, y: e.clientY }; return; }
    if (e.button !== 0) return;
    const under = ringUnder(e);
    if (under) { startDrag(e, under); st.drag.e = e; return; }
    const mark = st.tab === 'points' && pointAt(e); if (mark) { st.point = mark; draw(); return; }
    choose(handleAt(e));
  });
  addEventListener('mousemove', e => {
    if (!st.on || st.jf) return;
    if (orbiting) { st.orbit.yaw -= (e.clientX - orbiting.x) * 0.008; st.orbit.pitch = Math.max(-1.2, Math.min(1.4, st.orbit.pitch + (e.clientY - orbiting.y) * 0.008)); orbiting = { x: e.clientX, y: e.clientY }; return; }
    if (st.drag) { st.drag.e = e; dragTo(e); return; }
    if (e.target !== canvas) return;
    const was = st.hover, now = ringUnder(e);
    st.hover = now && now.axis != null ? now : null;
    if (!!was !== !!st.hover || (was && st.hover && (was.axis !== st.hover.axis || Math.abs(was.t - st.hover.t) > 0.05))) hoverArrows();
    canvas.style.cursor = now ? 'grab' : handleAt(e) ? 'pointer' : 'default';
  });
  addEventListener('mouseup', e => { if (e.button === 2) orbiting = null; if (st.drag && e.button === 0) endDrag(); });
  canvas.addEventListener('wheel', e => { if (st.on && !st.jf) st.orbit.dist = Math.max(0.6, Math.min(30, st.orbit.dist * (e.deltaY > 0 ? 1.12 : 0.89))); }, { passive: true });

  function view() {
    const o = st.orbit;
    camera.position.set(o.at.x + Math.sin(o.yaw) * Math.cos(o.pitch) * o.dist, o.at.y + Math.sin(o.pitch) * o.dist, o.at.z + Math.cos(o.yaw) * Math.cos(o.pitch) * o.dist);
    // The figure in the middle of the view above the panel, not of the whole window.
    const lift = o.dist * Math.tan(camera.fov * R / 2) * root.offsetHeight / Math.max(1, canvas.clientHeight);
    camera.lookAt(o.at.x, o.at.y - lift, o.at.z);
  }

  return {
    get on() { return st.on && !st.jf; },
    // The joints tools in the dock: opened on the blueprint world's host (its joints, zones, picks and the piece's wire
    // copy once saved as a piece), redrawn when the tools change, closed with them.
    openJoints(host) {
      if (st.on && !st.jf) this.close();
      if (!st.jf) { st.jf = host; st.on = true; root.hidden = false; st.tab = 'clips'; G.top = 0; }
      const kind = host.kind();
      if (kind && (!st.fig || st.kind !== kind)) setFigure(kind, k => host.figure(k));
      else if (!kind) { if (st.fig) st.fig.gone(); st.fig = null; st.kind = null; st.clips = []; st.clip = null; unpick(); }
      draw(); return true;
    },
    closeJoints() { return !!st.jf && this.close(); },
    jointsDrawn() { if (st.jf) draw(); },
    jointsFigure() { return !!(st.jf && st.fig); },
    st,
    // Opened in the blueprint world on a figure ('body' her stock body, or a creature); closed back to the game.
    open(kind) {
      if (st.on) { if (kind && kind !== st.kind) setFigure(kind); return true; }
      ctx.enter(() => {
        st.on = true; root.hidden = false; ctx.show(false);
        if (window.lockLet) window.lockLet(); else if (document.pointerLockElement) document.exitPointerLock();
        setFigure(kind || st.kind);
      });
      return true;
    },
    close() {
      if (!st.on) return false;
      if (st.saveAt) saveNow();
      unpick(); if (st.fig) st.fig.gone(); st.fig = null;
      while (st.ghosts.length) st.ghosts.pop().gone();
      st.curveOpen = false; drawCurve();
      st.on = false; root.hidden = true; tip.hidden = true; ptTag.hidden = true;
      if (!st.jf) ctx.show(true);
      st.jf = null;
      return true;
    },
    key(e) {
      if (e.target && e.target.tagName === 'INPUT') { if (e.code === 'Escape') e.target.blur(); return; }
      if (e.code === 'Escape') this.close();
      else if (e.code === 'Space') { e.preventDefault(); st.playing = !st.playing; draw(); }
      else if ((e.code === 'Delete' || e.code === 'Backspace') && st.mark && st.clip) { st.clip.marks = (st.clip.marks || []).filter(m => m !== st.mark); st.mark = null; saveSoon(); draw(); }
      else if ((e.code === 'Delete' || e.code === 'Backspace') && st.key && st.clip) clearKey();
      else if (e.code === 'F7' && st.clip) { e.preventDefault(); blankKey(); draw(); }
      // As the animation editor: F5 a frame put in, F6 a key, F7 a blank key, Shift+F5 a frame out, Shift+F6 a key cleared.
      else if ((e.code === 'F5' || e.code === 'F6') && st.clip) { e.preventDefault(); if (e.code === 'F6') { if (e.shiftKey) clearKey(); else keyAll(); } else frameInOut(e.shiftKey ? -1 : 1); }
      else if (e.code === 'KeyK') keyPicked();
    },
    tick(dt) {
      if (!st.on || !st.fig) return;
      const live = st.preview.size > 0;
      if (live) st.fig.anim.step(dt);
      if (st.walkWith) walkNow(dt);
      if (st.playing && st.clip && !st.drag) {
        const c = st.clip, fps = c.fps || 12;
        if (layered()) {
          st.clock += dt;
          const longest = Math.max(...stack().map(x => x.frames / (x.fps || 12)));
          if (st.clock > longest) { if (st.loop) st.clock %= longest; else { st.clock = longest; st.playing = false; } }
          st.frame = c.kind === 'once' ? Math.min(c.frames, st.clock * fps) : (st.clock * fps) % c.frames;
        } else {
          st.frame += dt * fps;
          if (st.frame > c.frames) st.frame = st.loop ? st.frame % c.frames : (st.playing = false, c.frames);
          st.clock = st.frame / fps;
        }
        poseNow(); draw();
      } else if (live && !st.drag) poseNow();
      if (!st.jf) view();
      follow(); pointTag();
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
    frameAt(f) { st.frame = f; st.clock = f / (st.clip ? st.clip.fps || 12 : 12); poseNow(); draw(); },
    // For the self-test and pictures: a clip ticked on a level (null lets it go), the ticks, the clock in seconds.
    layer(name, lv) { if (!st.clips.some(x => x.name === name)) return false; if (lv == null) tick(name, false); else { tick(name, true); level(name, lv); } draw(); return true; },
    ticks() { return [...st.ticks]; },
    clockAt(s) { st.clock = s; const c = st.clip; if (c) st.frame = c.kind === 'once' ? Math.min(c.frames, s * (c.fps || 12)) : (s * (c.fps || 12)) % c.frames; poseNow(); draw(); },
    play(on) { st.playing = !!on; draw(); return st.playing; },
    // For the self-test and pictures: a key picked by joint and frame, its options set, onion skin, the ease curve.
    pickKey(name, f) { const k = st.clip && (st.clip.keys[name] || []).find(x => x.f === f); if (!k) return false; st.key = { name, f }; optFrom(k); draw(); drawCurve(); return true; },
    keyOptions(o) { Object.assign(st.opt, o || {}); keyOpts(); draw(); return Object.assign({}, st.opt); },
    onion(on, before, after) { st.onion.on = !!on; if (Number.isInteger(before)) st.onion.before = before; if (Number.isInteger(after)) st.onion.after = after; ghostsNow(); draw(); return st.ghosts.length; },
    // For the self-test and pictures: the left tab, a group folded, the timeline's rows, the dock itself, its bar's colours.
    bar: () => barColours(),
    tab(t) { st.tab = els('tab').some(b => b.dataset.v === t) ? t : 'clips'; G.top = 0; draw(); return st.tab; },
    fold(g, on) { if (on) st.fold.add(g); else st.fold.delete(g); draw(); return rows().map(r => r.g || r.j || r.layer.name); },
    dock: root,
    // For the self-test: a joint previewed by name ('animated', 'limp', 'held', 'hidden').
    preview(name, mode) { preview(name, mode); draw(); return st.preview.has(name) ? st.preview.get(name).mode : 'animated'; },
    // For the self-test and pictures: the open clip's marks set (each { f, name }) and read back.
    marks(list) { const c = st.clip; if (!c) return []; if (Array.isArray(list)) { c.marks = list.map(m => ({ f: m.f, name: m.name })); st.mark = null; saveSoon(); draw(); } return c.marks || []; },
    easeCurve(open) { st.curveOpen = !!open; drawCurve(); draw(); return !cbox.hidden; },
    keyDown(code, shift) { this.key({ code, shiftKey: !!shift, target: null, preventDefault() {} }); return st.clip ? st.clip.frames : 0; },
    saveNow,
    // For the self-test and pictures: a point picked on the Joints tab, the figure's points.
    pickPoint(name) { st.point = st.fig && st.fig.body.points().some(p => p.name === name) ? name : null; draw(); return st.point; },
    points() { return st.fig ? st.fig.body.points() : []; },
    ready() { return !!st.fig && st.clips.length > 0; },
  };
}
