// The maker's handles on one thing, for any view: red, green and blue rings turning it on its own axes, arrows moving
// it along them, the axis lines with their letters and a white dot at its point. Drawn over everything.
import * as THREE from './shared/three.module.min.js';

const R = Math.PI / 180, D = 180 / Math.PI;
const AXES = [[1, 0, 0], [0, 1, 0], [0, 0, 1]].map(v => new THREE.Vector3(...v));
export const RING_COLOURS = ['#eb4646', '#50d25a', '#4682ff'];

export function makeGizmo(scene, layer) {
  const g = new THREE.Group(); g.visible = false; scene.add(g);
  const mat = c => new THREE.MeshBasicMaterial({ color: c, depthTest: false, transparent: true });
  const st = { r: 0.3, hits: [], arrowHits: [], rings: [], moves: [], drag: null, hot: null };
  function arcTube(r, axis, tube, colour) {
    const ref = axis === 1 ? new THREE.Vector3(0, 0, 1) : new THREE.Vector3(0, -1, 0), other = AXES[axis].clone().cross(ref), pts = [];
    for (let i = 0; i <= 96; i++) { const t = -Math.PI + 2 * Math.PI * i / 96; pts.push(ref.clone().multiplyScalar(Math.cos(t) * r).addScaledVector(other, Math.sin(t) * r)); }
    const m = new THREE.Mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts, true), 192, tube, 6, true), mat(colour));
    m.renderOrder = 20; return m;
  }
  function sprite(text, colour, size) {
    const c = document.createElement('canvas'); c.width = c.height = 64;
    const x = c.getContext('2d'); x.font = '600 44px Segoe UI, sans-serif'; x.fillStyle = colour; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillText(text, 32, 34);
    const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), depthTest: false, transparent: true }));
    s.scale.setScalar(size); s.renderOrder = 24; return s;
  }
  function clear() { while (g.children.length) { const c = g.children.pop(); if (c.geometry) c.geometry.dispose(); } st.hits = []; st.arrowHits = []; st.rings = []; st.moves = []; st.hot = null; }
  const same = (a, b) => !!a && !!b && (a.move != null ? a.move === b.move : a.axis === b.axis && b.move == null);
  function highlight(under, active) {
    st.hot = under ? Object.assign({}, under, { active: !!active }) : null;
    for (let a = 0; a < 3; a++) {
      if (st.rings[a]) st.rings[a].material.color.set(same(under, { axis: a }) ? active ? '#ffffff' : '#ffd46b' : RING_COLOURS[a]);
      for (const o of st.moves[a] || []) if (o.material && o.material.color) o.material.color.set(same(under, { move: a }) ? active ? '#ffffff' : '#ffd46b' : RING_COLOURS[a]);
    }
  }
  // Built at a size (blocks across a ring), every part on the view's layer.
  function build(r) {
    clear(); st.r = r;
    for (let a = 0; a < 3; a++) {
      const ring = arcTube(r * (1 - a * 0.01), a, r * 0.022, RING_COLOURS[a]); g.add(ring); st.rings[a] = ring;
      const hit = arcTube(r, a, r * 0.09, '#000'); hit.material.visible = false; hit.userData.axis = a; g.add(hit); st.hits.push(hit);
      const up = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), AXES[a]);
      const line = new THREE.Mesh(new THREE.CylinderGeometry(r * 0.01, r * 0.01, r * 0.62, 6), mat(RING_COLOURS[a]));
      line.position.copy(AXES[a]).multiplyScalar(r * 0.31); line.quaternion.copy(up); line.renderOrder = 21; g.add(line);
      const letter = sprite('xyz'[a], RING_COLOURS[a], r * 0.22); letter.position.copy(AXES[a]).multiplyScalar(r * 0.78); g.add(letter);
      const shaft = new THREE.Mesh(new THREE.CylinderGeometry(r * 0.02, r * 0.02, r * 1.3, 6), mat(RING_COLOURS[a])), head = new THREE.Mesh(new THREE.ConeGeometry(r * 0.08, r * 0.24, 10), mat(RING_COLOURS[a]));
      shaft.position.copy(AXES[a]).multiplyScalar(r * 0.95); shaft.quaternion.copy(up); head.position.copy(AXES[a]).multiplyScalar(r * 1.7); head.quaternion.copy(up);
      shaft.renderOrder = head.renderOrder = 22; g.add(shaft, head);
      st.moves[a] = [line, shaft, head];
      const hitA = new THREE.Mesh(new THREE.CylinderGeometry(r * 0.1, r * 0.1, r * 1.6, 6), mat('#000')); hitA.material.visible = false;
      hitA.position.copy(AXES[a]).multiplyScalar(r * 1.05); hitA.quaternion.copy(up); hitA.userData.move = a; g.add(hitA); st.arrowHits.push(hitA);
    }
    const dot = new THREE.Mesh(new THREE.SphereGeometry(r * 0.05, 12, 8), mat('#ffffff')); dot.renderOrder = 23; g.add(dot);
    if (layer != null) g.traverse(o => o.layers.set(layer));
  }
  function planeHit(ray, O, n) {
    const den = ray.direction.dot(n); if (Math.abs(den) < 1e-4) return null;
    const t = O.clone().sub(ray.origin).dot(n) / den;
    return t > 0 ? ray.origin.clone().addScaledVector(ray.direction, t) : null;
  }
  function along(ray, O, dir) {
    const w0 = ray.origin.clone().sub(O), b = ray.direction.dot(dir), d = ray.direction.dot(w0), e = dir.dot(w0), den = 1 - b * b;
    return den < 1e-6 ? 0 : (e - b * d) / den;
  }
  return {
    group: g, build,
    // Placed on a point with that thing's own turn.
    at(O, q) { g.position.copy(O); g.quaternion.copy(q); g.visible = true; },
    hide() { g.visible = false; st.drag = null; highlight(null, false); },
    shown: () => g.visible,
    // What a raycaster meets first: an arrow ({ move: axis }) or a ring ({ axis }).
    under(raycaster) {
      if (!g.visible) return null;
      g.updateMatrixWorld(true);
      const hits = raycaster.intersectObjects([...st.hits, ...st.arrowHits], false); if (!hits.length) return null;
      const h = hits[0].object; return h.userData.move != null ? { move: h.userData.move } : { axis: h.userData.axis };
    },
    start(ray, under) {
      const axisW = AXES[under.move != null ? under.move : under.axis].clone().applyQuaternion(g.quaternion);
      st.drag = { under, O: g.position.clone(), axisW, from: under.move != null ? null : planeHit(ray, g.position, axisW), along: under.move != null ? along(ray, g.position, axisW) : 0 };
      highlight(under, true);
    },
    // How far the drag has gone: blocks along the arrow's world axis, or degrees round the ring's axis.
    drag(ray, fine, snap) {
      const dg = st.drag; if (!dg) return null;
      if (dg.under.move != null) { let t = along(ray, dg.O, dg.axisW) - dg.along; if (fine) t *= 0.25; return { move: dg.under.move, by: t, axisW: dg.axisW.clone() }; }
      const now = dg.from && planeHit(ray, dg.O, dg.axisW); if (!now) return { axis: dg.under.axis, deg: 0 };
      const a = dg.from.clone().sub(dg.O), b = now.clone().sub(dg.O);
      let deg = Math.atan2(a.clone().cross(b).dot(dg.axisW), a.dot(b)) * D; if (fine) deg *= 0.25; if (snap) deg = Math.round(deg / 15) * 15;
      return { axis: dg.under.axis, deg };
    },
    end() { st.drag = null; highlight(null, false); },
    hover(under) { if (!st.drag) highlight(under, false); return st.hot; },
    hot: () => st.hot && Object.assign({}, st.hot),
    dragging: () => !!st.drag,
  };
}
export const DEG = D, RAD = R;
