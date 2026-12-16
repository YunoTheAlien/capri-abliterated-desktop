// The block editor: a 16x16x16 block of bits turned with the mouse. Hand turns it, Paint colours the bits on its
// surface, Edit takes bits away (left) and adds them (right). Its colours work as DesktopNeon's own picker does. A block
// is saved to My blocks or exported as a file: as six faces while whole, with its bits once any are taken away.
import * as THREE from './three.module.min.js';
import { makeWindow } from './win.js';

const N = 16, E = N - 1, ALL = N * N * N;
const SIDES = ['right', 'left', 'top', 'under', 'front', 'back'];
const LABELS = { front: 'Front', top: 'Top', left: 'Left', right: 'Right', back: 'Back', under: 'Under' };
const USES = ['None', 'Seat', 'Bed', 'Table', 'Desk', 'Stove', 'Door', 'Storage', 'Light'];
// How near a shade counts as the same for Fill, per channel: a stock block's face varies a little from bit to bit.
const NEAR = 40;
// A drag to size starts only after the press is held this long (ms); let go sooner, it was a single click.
const HOLD = 500;
const at = (x, y, z) => (y * N + z) * N + x;
const inside = (x, y, z) => x >= 0 && y >= 0 && z >= 0 && x < N && y < N && z < N;
// Each side's pixel (u, v) and the bit it shows, the same way round as the world cuts a block into bits.
const FACE_BIT = {
  top: (u, v, d) => [u, E - d, v], under: (u, v, d) => [u, d, E - v], right: (u, v, d) => [E - d, E - v, E - u],
  left: (u, v, d) => [d, E - v, u], front: (u, v, d) => [u, E - v, E - d], back: (u, v, d) => [E - u, E - v, d]
};
const DIRS = [[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]];
const QUADS = {
  '1,0,0': [[1, 0, 0], [1, 1, 0], [1, 1, 1], [1, 0, 1]], '-1,0,0': [[0, 0, 1], [0, 1, 1], [0, 1, 0], [0, 0, 0]],
  '0,1,0': [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], '0,-1,0': [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]],
  '0,0,1': [[1, 0, 1], [1, 1, 1], [0, 1, 1], [0, 0, 1]], '0,0,-1': [[0, 0, 0], [0, 1, 0], [1, 1, 0], [1, 0, 0]]
};
const ICONS = {
  hand: '<path d="M6 13V5.5a1.5 1.5 0 0 1 3 0V11M9 11V3.5a1.5 1.5 0 0 1 3 0V11M12 11V4.5a1.5 1.5 0 0 1 3 0V12M15 12V7.5a1.5 1.5 0 0 1 3 0V15c0 4-3 7-7 7s-6-2-7.5-5L2 13.5a1.4 1.4 0 0 1 2.3-1.6L6 14"/>',
  paint: '<path d="M18.5 2.5l1 1-8 9-2-2 9-8zM9 13.5l1.5 1.5c0 2.5-2 4.5-5.5 4.5 1-1 1-2 1-3s1-3 3-3z"/>',
  edit: '<path d="M11 2l8 4.5v9L11 20l-8-4.5v-9zM3 6.5l8 4.5 8-4.5M11 11v9"/>'
};
const TOOL_NAMES = { hand: 'Hand', paint: 'Paint', edit: 'Edit' };

export function hsvToRgb(h, s, v) {
  const f = n => { const k = (n + h / 60) % 6; return v - v * s * Math.max(0, Math.min(k, 4 - k, 1)); };
  return [f(5), f(3), f(1)].map(x => Math.round(x * 255));
}
export function rgbToHsv(r, g, b) {
  r /= 255; g /= 255; b /= 255;
  const max = Math.max(r, g, b), min = Math.min(r, g, b), d = max - min;
  let h = 0;
  if (d) h = max === r ? 60 * (((g - b) / d) % 6) : max === g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
  return [(h + 360) % 360, max ? d / max : 0, max];
}
const hex = n => '#' + (n >>> 0 & 0xffffff).toString(16).padStart(6, '0');
// Painted: a bit's colour changed, its material (the top byte) kept.
const painted = (v, colour) => ((v & 0xff000000) | (colour & 0xffffff)) >>> 0;
const near = (a, b) => Math.abs((a >> 16 & 255) - (b >> 16 & 255)) <= NEAR && Math.abs((a >> 8 & 255) - (b >> 8 & 255)) <= NEAR && Math.abs((a & 255) - (b & 255)) <= NEAR;

export class Painter {
  constructor(root, opts) {
    this.root = root; this.opts = opts;
    this.colour = 0x8a5a2b; this.brush = 1; this.fill = false; this.drag = false; this.picking = false; this.tool = 'paint';
    this.bits = new Uint32Array(ALL); this.undos = []; this.redos = []; this.grid = null;
    this.recent = opts.recent || [];
    this.presets = opts.presets || [{ name: 'Preset 1', colours: [0x8a5a2b, 0x6b4423, 0x3c3a37, 0x4d6b2a, 0x5fa39a, 0xc9a86a, 0xe0466c, 0x2fc4d8, 0xe5a93a, 0xdfe7ea] }];
    this.build();
    makeWindow(root, () => this.opts.close());
    addEventListener('keydown', e => {
      if (this.root.hidden || e.target.tagName === 'INPUT') return;
      if (e.code === 'KeyZ') this.step(this.undos, this.redos);
      else if (e.code === 'KeyC') this.step(this.redos, this.undos);
      if (this.opts.changed && (e.code === 'KeyZ' || e.code === 'KeyC')) this.opts.changed();
    });
  }

  build() {
    const icon = t => `<svg width="22" height="22" viewBox="0 0 22 24" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round">${ICONS[t]}</svg>`;
    // Given breadcrumbs, the title bar is the master header: title over Home > this screen, Close on the right.
    const title = this.opts.title || 'BLOCK EDITOR', head = this.opts.crumbs
      ? `<div class="wt mh"><div class="equipHeadMark"><span class="tt equipTitle">${title}</span><nav class="equipCrumbs" aria-label="${title} location">${this.opts.crumbs}</nav></div><span class="mono" data-id hidden></span><button data-close>Close</button></div>`
      : `<div class="wt"><span class="tt">${title}</span> &nbsp;<span class="mono" data-id></span><span class="x" data-close>&#10005;</span></div>`;
    this.root.innerHTML = `
      ${head}
      <div class="pbody">
        <div class="cube"><canvas></canvas><div class="size">16 &#215; 16 &#215; 16</div>
          <div class="etools">${['hand', 'paint', 'edit'].map(t => `<button data-tool="${t}" title="${TOOL_NAMES[t]}">${icon(t)}</button>`).join('')}</div>
          <div class="sides">${['front', 'top', 'left', 'right', 'back', 'under'].map(s => `<button data-side="${s}">${LABELS[s]}</button>`).join('')}${this.opts.sidesMore || ''}</div></div>
        <div class="pside">
          <div class="editorKey">COLOUR</div>
          <div class="row"><select data-preset>${this.presets.map((p, i) => `<option value="${i}">${p.name}</option>`).join('')}</select><button data-addpreset>+</button></div>
          <div class="pick"><canvas class="sv" width="180" height="180"></canvas><canvas class="hue" width="18" height="180"></canvas>
            <div class="last"><div class="lt">Last used</div><div class="lg"></div></div></div>
          <div class="row"><div class="swatch"></div><button data-drop title="Pick from the block">&#9673;</button></div>
          <div class="row"><input data-hex spellcheck="false"><button data-set>Set</button></div>
          <div class="row"><label class="chk"><input type="checkbox" data-drag>Drag</label></div>
          <div class="row"><label class="chk"><input type="checkbox" data-fill>Fill</label><span class="lbl">Size</span><input type="range" min="1" max="16" value="1" data-size><span class="mono sizev" data-sizev>1</span></div>
          ${this.opts.noUse ? '' : `<div class="row"><span class="lbl">For</span><select data-use>${USES.map(u => `<option>${u}</option>`).join('')}</select></div>`}
          ${this.opts.panelMore || ''}
          ${this.opts.foot || '<div class="row end"><button data-export>Export</button><button class="gold" data-save>Save to My blocks</button></div>'}
        </div>
      </div>`;
    const q = s => this.root.querySelector(s);
    this.cubeCanvas = q('.cube canvas'); this.sv = q('.sv'); this.hue = q('.hue');
    this.renderer = new THREE.WebGLRenderer({ canvas: this.cubeCanvas, antialias: true, alpha: true, preserveDrawingBuffer: true });
    this.scene = new THREE.Scene();
    this.scene.add(new THREE.HemisphereLight(0xffffff, 0x444444, 1.7));
    const d = new THREE.DirectionalLight(0xffffff, 1.3); d.position.set(3, 5, 4); this.scene.add(d);
    this.camera = new THREE.PerspectiveCamera(32, 1, 0.1, 20); this.camera.position.set(0, 0, 4.4);
    // The view fills what the window gives it, and follows the window as it is resized.
    new ResizeObserver(() => this.fit()).observe(this.cubeCanvas.parentElement);
    // A faint line round each bit, so every one can be told from its neighbour while painting.
    const g = document.createElement('canvas'); g.width = g.height = 16;
    const gx = g.getContext('2d'); gx.fillStyle = '#fff'; gx.fillRect(0, 0, 16, 16); gx.fillStyle = 'rgba(0,0,0,.28)'; gx.fillRect(0, 0, 16, 1); gx.fillRect(0, 0, 1, 16);
    const lines = new THREE.CanvasTexture(g); lines.magFilter = THREE.NearestFilter;
    this.material = new THREE.MeshLambertMaterial({ vertexColors: true, map: lines, side: THREE.DoubleSide });
    this.cube = new THREE.Group(); this.cube.rotation.set(0.45, -0.6, 0); this.scene.add(this.cube);
    this.mesh = new THREE.Mesh(new THREE.BufferGeometry(), this.material);
    this.mesh.scale.setScalar(1.4 / N); this.mesh.position.setScalar(-0.7); this.cube.add(this.mesh);
    this.ray = new THREE.Raycaster();
    // The square a press changes, drawn flat on the face it lands on: an edge and a faint fill, hidden where the block
    // is in front of it.
    const edge = new THREE.BufferGeometry(), fill = new THREE.BufferGeometry();
    edge.setAttribute('position', new THREE.Float32BufferAttribute(new Array(15).fill(0), 3));
    fill.setAttribute('position', new THREE.Float32BufferAttribute(new Array(12).fill(0), 3)); fill.setIndex([0, 1, 2, 0, 2, 3]);
    this.outline = new THREE.Group();
    this.outline.add(new THREE.Line(edge, new THREE.LineBasicMaterial({ color: 0xffd27a })), new THREE.Mesh(fill, new THREE.MeshBasicMaterial({ color: 0xe5a93a, transparent: true, opacity: 0.28, side: THREE.DoubleSide, depthWrite: false })));
    this.outline.visible = false; this.mesh.add(this.outline);

    // Middle and right drags turn it, a middle click takes the colour of the bit under it, the wheel zooms and Hand's
    // left pans; left turns it pressed off the block. Paint paints as the left moves; Edit takes away with a left click
    // and adds with a right click.
    let drag = null;
    this.cubeCanvas.addEventListener('contextmenu', e => e.preventDefault());
    this.cubeCanvas.addEventListener('mousedown', e => {
      e.preventDefault();
      if (this.opts.press && this.opts.press(e)) return;
      const hit = this.hit(e);
      // The right drag always turns once it moves; Hand's left pans.
      drag = { button: e.button, x: e.clientX, y: e.clientY, rx: this.cube.rotation.x, ry: this.cube.rotation.y, px: this.cube.position.x, py: this.cube.position.y, turned: false, act: false };
      // With Drag on, a press starts a rectangle on the layer of the bit pressed instead: Paint and Edit's left, and
      // Edit's right.
      if (hit && this.drag && !this.picking && this.tool !== 'hand' && !(this.tool === 'paint' && this.fill) && (e.button === 0 || e.button === 2 && this.tool === 'edit')) {
        drag.box = this.startBox(hit, e.button === 2);
        return;
      }
      if (e.button === 0 && hit && this.tool !== 'hand') { drag.act = true; this.keep(); this.use(hit, false); }
    });
    addEventListener('mousemove', e => {
      if (this.opts.move) this.opts.move(e.target === this.cubeCanvas ? e : null);
      if (!drag) { if (e.target === this.cubeCanvas) this.show(this.tool === 'hand' ? null : this.hit(e)); return; }
      if (drag.box) { const p = performance.now() - drag.box.at >= HOLD && this.onPlane(e, drag.box); if (p) { drag.box.end = p; this.frame(drag.box.start, p, drag.box.out); } return; }
      if (drag.act) { if (this.tool === 'paint' && !this.fill && !this.picking) { const hit = this.hit(e); if (hit) this.use(hit, false, true); } return; }
      if (!drag.turned && Math.abs(e.clientX - drag.x) + Math.abs(e.clientY - drag.y) < 4) return;
      drag.turned = true;
      if (this.tool === 'hand' && drag.button === 0) { this.panBy(drag, e.clientX - drag.x, e.clientY - drag.y); return; }
      this.cube.rotation.y = drag.ry + (e.clientX - drag.x) * 0.01;
      this.cube.rotation.x = Math.max(-1.4, Math.min(1.4, drag.rx + (e.clientY - drag.y) * 0.01));
      this.draw();
    });
    addEventListener('mouseup', e => {
      if (drag && drag.box) this.endBox(drag.box);
      else if (drag && drag.button === 1 && !drag.turned && this.tool !== 'hand') { const hit = this.hit(e); if (hit) this.take(hit); }
      else if (drag && drag.button === 2 && !drag.turned && this.tool === 'edit') { const hit = this.hit(e); if (hit) { this.keep(); this.use(hit, true); } }
      else if (drag && drag.button === 0 && !drag.turned && !drag.act && this.opts.click) this.opts.click(e);
      drag = null;
    });
    // The wheel moves the camera in and out.
    this.cubeCanvas.addEventListener('wheel', e => { e.preventDefault(); this.zoomBy(e.deltaY > 0 ? 1 : -1); }, { passive: false });
    for (const b of this.root.querySelectorAll('[data-side]')) b.onclick = () => this.turnTo(b.dataset.side);
    for (const b of this.root.querySelectorAll('[data-tool]')) b.onclick = () => { this.tool = b.dataset.tool; this.marks(); };

    // The colour square and hue bar.
    const svDrag = e => { const r = this.sv.getBoundingClientRect(); const s = Math.max(0, Math.min(1, (e.clientX - r.left) / r.width)), v = Math.max(0, Math.min(1, 1 - (e.clientY - r.top) / r.height)); this.setHsv(this.h, s, v); };
    const hueDrag = e => { const r = this.hue.getBoundingClientRect(); this.setHsv(Math.max(0, Math.min(359.9, (e.clientY - r.top) / r.height * 360)), this.s, this.v); };
    for (const [el, fn] of [[this.sv, svDrag], [this.hue, hueDrag]]) {
      el.addEventListener('mousedown', e => { fn(e); const mm = ev => fn(ev), up = () => { removeEventListener('mousemove', mm); removeEventListener('mouseup', up); this.used(this.colour); }; addEventListener('mousemove', mm); addEventListener('mouseup', up); });
    }
    q('[data-set]').onclick = () => { const m = /^#?([0-9a-f]{6})$/i.exec(q('[data-hex]').value.trim()); if (m) this.setColour(parseInt(m[1], 16)); };
    q('[data-hex]').addEventListener('keydown', e => { if (e.key === 'Enter') q('[data-set]').click(); e.stopPropagation(); });
    q('[data-drop]').onclick = () => { this.picking = !this.picking; q('[data-drop]').classList.toggle('on', this.picking); };
    q('[data-fill]').onchange = () => { this.fill = q('[data-fill]').checked; };
    q('[data-drag]').onchange = () => { this.drag = q('[data-drag]').checked; };
    q('[data-size]').oninput = () => { this.brush = Number(q('[data-size]').value); this.marks(); };
    q('[data-size]').addEventListener('keydown', e => e.stopPropagation());
    this.cubeCanvas.addEventListener('mouseleave', () => this.show(null));
    q('[data-preset]').onchange = () => this.drawLast();
    q('[data-addpreset]').onclick = () => { this.presets.push({ name: 'Preset ' + (this.presets.length + 1), colours: this.recent.slice(0, 12) }); const was = this.bits; this.build(); this.load(this.block); this.bits = was; this.remesh(); };
    q('[data-close]').onclick = () => this.opts.close();
    const home = q('[data-crumb="home"]'); if (home) home.onclick = () => this.opts.home();
    if (q('[data-save]')) q('[data-save]').onclick = () => this.opts.save(this.result(), this.recent, this.presets);
    if (q('[data-export]')) q('[data-export]').onclick = () => this.opts.export(this.result());
    this.setColour(this.colour, true);
    this.marks();
    if (this.opts.built) this.opts.built();
  }

  // A 16 pixel face laid over the sides named: on each, the first bit in from every pixel takes its colour, its material
  // kept. A clear pixel (null) leaves its bit as it was. One undo step.
  layFace(sides, px) {
    this.keep();
    for (const s of sides) for (let v = 0; v < N; v++) for (let u = 0; u < N; u++) {
      const c = px[v * N + u]; if (c == null) continue;
      for (let d = 0; d < N; d++) { const b = FACE_BIT[s](u, v, d), i = at(b[0], b[1], b[2]); if (this.bits[i]) { this.bits[i] = painted(this.bits[i], c); break; } }
    }
    this.remesh();
  }

  // The side turned most toward the view.
  facing() {
    let best = 'front', most = -2;
    for (const [s, d] of [['right', [1, 0, 0]], ['left', [-1, 0, 0]], ['top', [0, 1, 0]], ['under', [0, -1, 0]], ['front', [0, 0, 1]], ['back', [0, 0, -1]]]) {
      const z = new THREE.Vector3(d[0], d[1], d[2]).applyQuaternion(this.cube.quaternion).z;
      if (z > most) { most = z; best = s; }
    }
    return best;
  }

  marks() {
    this.root.querySelector('[data-fill]').checked = this.fill; this.root.querySelector('[data-drag]').checked = this.drag;
    this.root.querySelector('[data-size]').value = this.brush; this.root.querySelector('[data-sizev]').textContent = this.brush;
    for (const b of this.root.querySelectorAll('[data-tool]')) b.classList.toggle('on', b.dataset.tool === this.tool);
  }

  // A block to edit: a saved one's bits or faces, or a start from a stock block's faces.
  // A grid of bits with no fixed size (a grown body part) worked in place of the block's own, the same tools on it;
  // null goes back to the block.
  attach(grid) {
    this.grid = grid || null; this.undos = []; this.redos = [];
    (this.grid ? this.grid.space : this.mesh).add(this.outline); this.outline.visible = false;
  }
  get(x, y, z) { return this.grid ? this.grid.get(x, y, z) : inside(x, y, z) ? this.bits[at(x, y, z)] : 0; }
  put(x, y, z, v) { if (this.grid) return this.grid.set(x, y, z, v); this.bits[at(x, y, z)] = v; return true; }
  within(x, y, z) { return this.grid ? this.grid.within(x, y, z) : inside(x, y, z); }

  load(block) {
    this.block = block;
    this.root.querySelector('[data-id]').textContent = block.name;
    this.undos = []; this.redos = [];
    if (block.bits && block.bits.length === ALL) this.bits = Uint32Array.from(block.bits);
    else {
      const px = {};
      for (const s of SIDES) {
        const src = block.pixels && block.pixels[s], a = [];
        for (let v = 0; v < N; v++) for (let u = 0; u < N; u++) a.push(src ? src[v * N + u] : block.from ? Number(block.from(s, u, v)) : 0x8a5a2b);
        px[s] = a;
      }
      this.bits = Painter.fromFaces(px);
    }
    const use = this.root.querySelector('[data-use]'); if (use) use.value = block.use || 'None';
    this.remesh();
  }

  // Six faces into a whole block of bits: each bit takes the colour of the nearest face where it lies.
  static fromFaces(px) {
    const bits = new Uint32Array(ALL);
    for (let y = 0; y < N; y++) for (let z = 0; z < N; z++) for (let x = 0; x < N; x++) {
      const near = [[E - y, 'top', x, z], [y, 'under', x, E - z], [E - x, 'right', E - z, E - y], [x, 'left', z, E - y], [E - z, 'front', x, E - y], [z, 'back', E - x, E - y]];
      let n = near[0]; for (const m of near) if (m[0] < n[0]) n = m;
      bits[at(x, y, z)] = (0xff000000 | px[n[1]][n[3] * N + n[2]]) >>> 0;
    }
    return bits;
  }

  // The bits' open faces as one mesh, each bit its own colour with its edge line.
  remesh() {
    if (this.grid) { this.grid.remesh(); if (this.opts.remeshed) this.opts.remeshed(); this.draw(); return; }
    const p = [], c = [], nrm = [], uv = [], idx = [], col = new THREE.Color();
    for (let y = 0; y < N; y++) for (let z = 0; z < N; z++) for (let x = 0; x < N; x++) {
      const v = this.bits[at(x, y, z)]; if (!v) continue;
      col.setHex(v & 0xffffff);
      for (const d of DIRS) {
        const nx = x + d[0], ny = y + d[1], nz = z + d[2];
        if (inside(nx, ny, nz) && this.bits[at(nx, ny, nz)]) continue;
        const base = p.length / 3;
        QUADS[d.join(',')].forEach((k, i) => { p.push(x + k[0], y + k[1], z + k[2]); c.push(col.r, col.g, col.b); nrm.push(d[0], d[1], d[2]); uv.push(i === 0 || i === 3 ? 0 : 1, i < 2 ? 0 : 1); });
        idx.push(base, base + 1, base + 2, base, base + 2, base + 3);
      }
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3));
    g.setAttribute('color', new THREE.Float32BufferAttribute(c, 3));
    g.setAttribute('normal', new THREE.Float32BufferAttribute(nrm, 3));
    g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
    g.setIndex(idx);
    this.mesh.geometry.dispose(); this.mesh.geometry = g;
    this.draw();
  }

  // The bit under the mouse and the way out of the face it was hit on, found as the world finds them: the ray steps
  // from bit to bit through the block until it meets one, the side it came in by being the face.
  // Something else in front of it (opts.blocked, given the ray and how far the bit is) and nothing is hit.
  hit(e) {
    const h = this.bitHit(e);
    return h && this.opts.blocked && this.opts.blocked(this.ray, h.distance) ? null : h;
  }
  bitHit(e) {
    const r = this.cubeCanvas.getBoundingClientRect();
    this.ray.setFromCamera(new THREE.Vector2((e.clientX - r.left) / r.width * 2 - 1, -(e.clientY - r.top) / r.height * 2 + 1), this.camera);
    if (this.grid) return this.grid.hit(this.ray);
    this.mesh.updateMatrixWorld();
    const inv = this.mesh.matrixWorld.clone().invert();
    const o = this.ray.ray.origin.clone().applyMatrix4(inv).toArray(), d = this.ray.ray.direction.clone().transformDirection(inv).toArray();
    // Where the ray comes into the block, and by which side.
    let t0 = 0, t1 = Infinity, side = -1;
    for (let i = 0; i < 3; i++) {
      if (Math.abs(d[i]) < 1e-9) { if (o[i] < 0 || o[i] > N) return null; continue; }
      let a = -o[i] / d[i], b = (N - o[i]) / d[i]; if (a > b) [a, b] = [b, a];
      if (a > t0) { t0 = a; side = i; }
      t1 = Math.min(t1, b);
    }
    if (t0 > t1) return null;
    const step = d.map(Math.sign), cell = [0, 1, 2].map(i => Math.min(E, Math.max(0, Math.floor(o[i] + d[i] * (t0 + 1e-7)))));
    const next = [0, 1, 2].map(i => step[i] ? ((step[i] > 0 ? cell[i] + 1 : cell[i]) - o[i]) / d[i] : Infinity);
    if (side < 0) side = [0, 1, 2].reduce((m, i) => Math.abs(d[i]) > Math.abs(d[m]) ? i : m, 0);
    let t = t0;
    while (inside(cell[0], cell[1], cell[2])) {
      if (this.bits[at(cell[0], cell[1], cell[2])]) {
        const out = [0, 0, 0]; out[side] = -step[side];
        const p = new THREE.Vector3(o[0] + d[0] * t, o[1] + d[1] * t, o[2] + d[2] * t).applyMatrix4(this.mesh.matrixWorld);
        return { bit: cell.slice(), out, distance: p.distanceTo(this.ray.ray.origin) };
      }
      side = next[0] < next[1] ? (next[0] < next[2] ? 0 : 2) : (next[1] < next[2] ? 1 : 2);
      t = next[side]; cell[side] += step[side]; next[side] += Math.abs(1 / d[side]);
    }
    return null;
  }

  // The bits a brush covers on the layer across the face hit, its square centred on the bit.
  square(bit, out) {
    const b = this.brush, lo = -(b >> 1), cells = [], axes = [0, 1, 2].filter(i => !out[i]);
    for (let i = lo; i < lo + b; i++) for (let j = lo; j < lo + b; j++) {
      const c = bit.slice(); c[axes[0]] += i; c[axes[1]] += j;
      if (this.within(c[0], c[1], c[2])) cells.push(c);
    }
    return cells;
  }

  fit() {
    const w = this.cubeCanvas.parentElement.clientWidth, h = this.cubeCanvas.parentElement.clientHeight;
    if (!w || !h) return;
    this.renderer.setSize(w, h, false); this.camera.aspect = w / h; this.camera.updateProjectionMatrix(); this.draw();
  }

  // The outline over the square a press would change: Edit's right click shows nothing, as it builds in front.
  show(hit) {
    if (!hit) { if (this.outline.visible) { this.outline.visible = false; this.draw(); } return; }
    const cells = this.fill && this.tool === 'paint' || this.drag ? [hit.bit] : this.square(hit.bit, hit.out);
    this.frame([0, 1, 2].map(i => Math.min(...cells.map(c => c[i]))), [0, 1, 2].map(i => Math.max(...cells.map(c => c[i]))), hit.out);
  }

  // The square over the bits from one corner to the other, on their face that looks out along out, a hair off it.
  frame(a, b, out) {
    const lo = [0, 1, 2].map(i => Math.min(a[i], b[i])), hi = [0, 1, 2].map(i => Math.max(a[i], b[i]) + 1);
    const k = out.findIndex(v => v), [u, w] = [0, 1, 2].filter(i => i !== k), plane = (out[k] > 0 ? hi[k] : lo[k]) + out[k] * 0.04;
    const corner = (cu, cw) => { const p = [0, 0, 0]; p[k] = plane; p[u] = cu; p[w] = cw; return p; };
    const quad = [corner(lo[u], lo[w]), corner(hi[u], lo[w]), corner(hi[u], hi[w]), corner(lo[u], hi[w])];
    const [line, fill] = this.outline.children;
    line.geometry.attributes.position.array.set(quad.concat([quad[0]]).flat()); line.geometry.attributes.position.needsUpdate = true;
    fill.geometry.attributes.position.array.set(quad.flat()); fill.geometry.attributes.position.needsUpdate = true;
    line.geometry.computeBoundingSphere(); fill.geometry.computeBoundingSphere();
    this.outline.visible = true; this.draw();
  }

  // Where the mouse is on a dragged rectangle's layer, kept inside the block.
  onPlane(e, box) {
    const r = this.cubeCanvas.getBoundingClientRect();
    this.ray.setFromCamera(new THREE.Vector2((e.clientX - r.left) / r.width * 2 - 1, -(e.clientY - r.top) / r.height * 2 + 1), this.camera);
    const space = this.grid ? this.grid.space : this.mesh; space.updateMatrixWorld();
    const inv = space.matrixWorld.clone().invert(), o = this.ray.ray.origin.clone().applyMatrix4(inv), d = this.ray.ray.direction.clone().transformDirection(inv);
    const a = box.out.findIndex(v => v), da = d.getComponent(a);
    if (Math.abs(da) < 1e-6) return null;
    const t = (box.start[a] + 0.5 - o.getComponent(a)) / da;
    if (t <= 0) return null;
    if (this.grid) { const c = [0, 1, 2].map(i => i === a ? box.start[a] : Math.floor(o.getComponent(i) + d.getComponent(i) * t)); return this.within(c[0], c[1], c[2]) ? c : null; }
    return [0, 1, 2].map(i => i === a ? box.start[a] : Math.max(0, Math.min(E, Math.floor(o.getComponent(i) + d.getComponent(i) * t))));
  }

  // A rectangle started on the bit pressed, on its own layer, as the world's drag works.
  startBox(hit, more) {
    const start = hit.bit.slice(), box = { start, end: start.slice(), out: hit.out, more, at: performance.now() };
    this.frame(start, start, hit.out);
    return box;
  }

  // Let go: held long enough, the rectangle dragged; sooner, the one bit pressed, or for Edit's right click the one
  // bit in front of the face pressed, as a right click adds without Drag.
  endBox(box) {
    const quick = performance.now() - box.at < HOLD;
    if (quick) box.end = box.start.slice();
    if (quick && box.more) {
      const front = box.start.map((v, i) => v + box.out[i]);
      if (!this.within(front[0], front[1], front[2])) { this.outline.visible = false; this.draw(); return; }
      box.start = front; box.end = front.slice();
    }
    this.keep(); this.lay(box); this.outline.visible = false; this.draw();
  }

  // The colour of the bit under the mouse, as the bits tool's middle click takes it.
  take(hit) {
    const v = this.get(hit.bit[0], hit.bit[1], hit.bit[2]);
    if (v) this.setColour(v & 0xffffff);
  }

  // A dragged rectangle let go: Paint colours the bits in it, Edit's left takes them away and its right adds them.
  lay(box) {
    const lo = [0, 1, 2].map(i => Math.min(box.start[i], box.end[i])), hi = [0, 1, 2].map(i => Math.max(box.start[i], box.end[i]));
    const colour = (0xff000000 | this.colour) >>> 0;
    for (let y = lo[1]; y <= hi[1]; y++) for (let z = lo[2]; z <= hi[2]; z++) for (let x = lo[0]; x <= hi[0]; x++) {
      const v = this.get(x, y, z);
      if (this.tool === 'paint') { if (v) this.put(x, y, z, painted(v, colour)); }
      else if (box.more) { if (!v) this.put(x, y, z, colour); }
      else if (v) this.put(x, y, z, 0);
    }
    if (this.tool === 'paint' || box.more) this.used(this.colour);
    this.remesh();
  }

  // Each tool on the bit hit: the eyedropper takes its colour; Paint colours, or fills the shades near it on that face's
  // layer; Edit takes away, or adds (more) in front of the face hit.
  use(hit, more, stroke) {
    const { bit, out } = hit, here = this.get(bit[0], bit[1], bit[2]);
    if (this.picking) { this.setColour(here & 0xffffff); this.picking = false; this.root.querySelector('[data-drop]').classList.remove('on'); return; }
    const colour = (0xff000000 | this.colour) >>> 0;
    if (this.tool === 'paint' && this.fill && !stroke) {
      const from = here & 0xffffff, seen = new Set(), stack = [bit], axes = [0, 1, 2].filter(i => !out[i]);
      while (stack.length) {
        const c = stack.pop(), k = c.join(',');
        if (seen.has(k) || !this.within(c[0], c[1], c[2])) continue;
        seen.add(k);
        const v = this.get(c[0], c[1], c[2]);
        if (!v || !near(v & 0xffffff, from) || this.get(c[0] + out[0], c[1] + out[1], c[2] + out[2])) continue;
        this.put(c[0], c[1], c[2], painted(v, colour));
        for (const s of [1, -1]) for (const a of axes) { const n = c.slice(); n[a] += s; stack.push(n); }
      }
    } else if (this.tool === 'paint') {
      for (const c of this.square(bit, out)) { const v = this.get(c[0], c[1], c[2]); if (v) this.put(c[0], c[1], c[2], painted(v, colour)); }
    } else if (this.tool === 'edit' && !more) {
      for (const c of this.square(bit, out)) if (this.get(c[0], c[1], c[2])) this.put(c[0], c[1], c[2], 0);
    } else if (this.tool === 'edit') {
      for (const c of this.square([bit[0] + out[0], bit[1] + out[1], bit[2] + out[2]], out)) if (!this.get(c[0], c[1], c[2])) this.put(c[0], c[1], c[2], colour);
    }
    if (this.tool !== 'edit' || more) this.used(this.colour);
    this.remesh();
  }

  // Undo (Z) and redo (C) inside the editor, one press or stroke a step.
  keep() { this.undos.push(this.grid ? this.grid.save() : this.bits.slice()); if (this.undos.length > 60) this.undos.shift(); this.redos = []; }
  step(from, to) {
    const one = from.pop(); if (!one) return;
    if (this.grid) { to.push(this.grid.save()); this.grid.restore(one); } else { to.push(this.bits.slice()); this.bits = one; }
    this.remesh();
  }

  // A wheel step out (1) or in (-1), held between close up and the whole view well inside the far plane.
  zoomBy(step) { this.camera.position.z = Math.max(0.6, Math.min(14, this.camera.position.z * Math.pow(1.12, step))); this.draw(); }
  // Moved with the mouse: a pixel at the view's middle is a pixel on screen.
  panBy(from, dx, dy) {
    const per = 2 * this.camera.position.z * Math.tan(this.camera.fov * Math.PI / 360) / Math.max(1, this.cubeCanvas.clientHeight);
    this.cube.position.set(from.px + dx * per, from.py - dy * per, 0); this.draw();
  }
  // Back to the opening view: no pan, the stock distance.
  home() { this.camera.position.z = 4.4; this.cube.position.set(0, 0, 0); }

  turnTo(side) {
    const r = { front: [0.2, 0], back: [0.2, Math.PI], left: [0.2, Math.PI / 2], right: [0.2, -Math.PI / 2], top: [1.3, 0], under: [-1.3, 0] }[side];
    this.cube.rotation.set(r[0], r[1], 0);
    for (const b of this.root.querySelectorAll('[data-side]')) b.classList.toggle('on', b.dataset.side === side);
    this.draw();
  }

  used(c) {
    this.recent = [c].concat(this.recent.filter(x => x !== c)).slice(0, 18);
    this.drawLast();
  }

  drawLast() {
    const lg = this.root.querySelector('.lg'); lg.innerHTML = '';
    const preset = this.presets[Number(this.root.querySelector('[data-preset]').value) || 0];
    const list = this.recent.length ? this.recent : preset.colours;
    // Last used fills its column: 18 colours, three across.
    for (let i = 0; i < 18; i++) {
      const d = document.createElement('div');
      if (list[i] !== undefined) { d.style.background = hex(list[i]); d.onclick = () => this.setColour(list[i]); }
      lg.appendChild(d);
    }
  }

  // Each colour chosen goes into the history (Last used); a quiet one, as the editor opens, does not.
  setColour(c, quiet) {
    this.colour = c >>> 0 & 0xffffff;
    [this.h, this.s, this.v] = rgbToHsv(c >> 16 & 255, c >> 8 & 255, c & 255);
    this.drawPicker();
    if (quiet) this.drawLast(); else this.used(this.colour);
  }

  setHsv(h, s, v) {
    this.h = h; this.s = s; this.v = v;
    const [r, g, b] = hsvToRgb(h, s, v); this.colour = (r << 16) | (g << 8) | b;
    this.drawPicker();
  }

  drawPicker() {
    const g = this.sv.getContext('2d'), w = this.sv.width, h = this.sv.height;
    const [r, gg, b] = hsvToRgb(this.h, 1, 1);
    g.fillStyle = `rgb(${r},${gg},${b})`; g.fillRect(0, 0, w, h);
    let lin = g.createLinearGradient(0, 0, w, 0); lin.addColorStop(0, '#fff'); lin.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = lin; g.fillRect(0, 0, w, h);
    lin = g.createLinearGradient(0, 0, 0, h); lin.addColorStop(0, 'rgba(0,0,0,0)'); lin.addColorStop(1, '#000'); g.fillStyle = lin; g.fillRect(0, 0, w, h);
    g.strokeStyle = '#fff'; g.lineWidth = 1.5; g.beginPath(); g.arc(this.s * w, (1 - this.v) * h, 5, 0, 7); g.stroke();
    const hg = this.hue.getContext('2d');
    for (let y = 0; y < this.hue.height; y++) { const [a, bb, c] = hsvToRgb(y / this.hue.height * 360, 1, 1); hg.fillStyle = `rgb(${a},${bb},${c})`; hg.fillRect(0, y, this.hue.width, 1); }
    const hy = this.h / 360 * this.hue.height; hg.strokeStyle = '#fff'; hg.lineWidth = 2; hg.strokeRect(1, hy - 3, this.hue.width - 2, 6);
    this.root.querySelector('.swatch').style.background = hex(this.colour);
    this.root.querySelector('[data-hex]').value = hex(this.colour);
  }

  draw() { this.renderer.render(this.scene, this.camera); }

  // Each side as 256 colours, the first bit seen looking in at each pixel (dark grey where none is); with bits taken
  // away, the bits too, so the block places as its bits.
  result() {
    const pixels = {};
    let whole = true;
    for (let i = 0; i < ALL; i++) if (!this.bits[i]) { whole = false; break; }
    for (const s of SIDES) {
      const a = [];
      for (let v = 0; v < N; v++) for (let u = 0; u < N; u++) {
        let c = 0x1a1817;
        for (let d = 0; d < N; d++) { const b = FACE_BIT[s](u, v, d), bit = this.bits[at(b[0], b[1], b[2])]; if (bit) { c = bit & 0xffffff; break; } }
        a.push(c);
      }
      pixels[s] = a;
    }
    const use = this.root.querySelector('[data-use]');
    const made = { name: this.block.name, label: this.block.label || this.block.name, use: use ? use.value : 'None', pixels, by: this.block.by || 'you' };
    if (!whole) made.bits = Array.from(this.bits);
    return made;
  }
}
