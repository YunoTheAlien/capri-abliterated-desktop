// The Looks drawer under the block editor: the other open packs' faces for the block's own faces, by pack, laid on the
// side in view or on all six. Its header folds it shut and open, kept for the next opening.
import { LOOK_PACKS, LOOK_FACES, TMS, TMS_ON } from './looks.js';

const OPEN = 'placer.looksOpen';
// The look libraries are keyed by material, independent of the current artwork's filename.
const riverMaterial = { turf:'grass_top', 'turf-edge':'dirt_grass', loam:'dirt', limestone:'stone',
  shingle:'gravel_dirt', cobbles:'greystone', planks:'wood', bark:'trunk_side', 'end-grain':'trunk_top' };
const base = f => {
  const name = f.replace(/^.*\//, '').replace(/\.png$/, '');
  return f.startsWith('riverside/') ? riverMaterial[name] || name : name;
};

export class LooksDrawer {
  // url: a textures file to its picture's address; faces: the face files of the block being edited, none for a block
  // of its own; changed: the drawer's height moved.
  constructor(painter, opts) {
    this.painter = painter; this.opts = opts; this.pack = 'all'; this.all = true; this.faces = []; this.laid = null;
    this.open = localStorage.getItem(OPEN) !== '0';
    const el = this.el = document.createElement('div');
    el.className = 'looks';
    const chips = ['all', ...LOOK_PACKS.map(p => p.id)].map(id => `<button data-lpack="${id}">${id === 'all' ? 'All' : LOOK_PACKS.find(p => p.id === id).label}</button>`).join('');
    el.innerHTML = `<div class="lhead" data-lfold><span>Looks</span><i class="tri"></i></div>
      <div class="lbody"><div class="lchips">${chips}<label class="chk lall"><input type="checkbox" data-lall>All sides</label></div><div class="lgrid"></div></div>`;
    el.querySelector('[data-lfold]').onclick = () => this.fold(!this.open);
    for (const b of el.querySelectorAll('[data-lpack]')) b.onclick = () => { this.pack = b.dataset.lpack; this.draw(); };
    const all = el.querySelector('[data-lall]');
    all.checked = this.all; all.onchange = () => { this.all = all.checked; };
    el.querySelector('.lgrid').onclick = e => { const t = e.target.closest('[data-look]'); if (t) this.lay(t.dataset.look); };
    this.attach(); this.fold(this.open, true);
  }

  // Back under the editor when the editor was built again.
  attach() { if (this.el.parentNode !== this.painter.root) this.painter.root.appendChild(this.el); }

  fold(open, quiet) {
    this.open = open; this.el.classList.toggle('shut', !open);
    if (!quiet) try { localStorage.setItem(OPEN, open ? '1' : '0'); } catch (e) {}
    if (this.opts.changed) this.opts.changed(this);
  }

  // The looks for faces named (every face when none): each pack's own face of that name, and Too Many Stones' kind for it.
  list(faces) {
    const names = new Set(faces.map(base)), every = !names.size, out = [];
    for (const p of LOOK_PACKS) {
      if (p.id === 'tms') { for (const [face, kind] of Object.entries(TMS_ON)) if (every || names.has(face)) for (const f of TMS[kind] || []) out.push({ pack: p.id, file: 'looks/tms/' + f + '.png', name: f }); }
      else for (const f of LOOK_FACES[p.id] || []) if (every || names.has(f)) out.push({ pack: p.id, file: 'looks/' + p.id + '/' + f + '.png', name: f });
    }
    const seen = new Set();
    return out.filter(l => !seen.has(l.file) && seen.add(l.file));
  }

  // Filled for the block now in the editor.
  show(faces) { this.faces = faces || []; this.laid = null; this.attach(); this.draw(); if (this.opts.changed) this.opts.changed(this); }

  draw() {
    for (const b of this.el.querySelectorAll('[data-lpack]')) b.classList.toggle('on', b.dataset.lpack === this.pack);
    const label = id => (LOOK_PACKS.find(p => p.id === id) || {}).label;
    this.shown = this.list(this.faces).filter(l => this.pack === 'all' || l.pack === this.pack);
    this.el.querySelector('.lgrid').innerHTML = this.shown.map(l => `<div data-look="${l.file}" title="${label(l.pack)}: ${l.name.replace(/^tms_/, '').replace(/_/g, ' ')}" style="background-image:url('${this.opts.url(l.file)}')"${l.file === this.laid ? ' class="on"' : ''}></div>`).join('');
  }

  // A look laid on the side in view, or on all six with All sides.
  lay(file) {
    const im = new Image();
    im.onload = () => {
      const c = document.createElement('canvas'); c.width = c.height = 16;
      const g = c.getContext('2d'); g.imageSmoothingEnabled = false; g.drawImage(im, 0, 0, 16, 16);
      const d = g.getImageData(0, 0, 16, 16).data, px = [];
      for (let i = 0; i < 256; i++) px.push(d[i * 4 + 3] < 128 ? null : (d[i * 4] << 16) | (d[i * 4 + 1] << 8) | d[i * 4 + 2]);
      this.painter.layFace(this.all ? ['right', 'left', 'top', 'under', 'front', 'back'] : [this.painter.facing()], px);
      this.laid = file;
      for (const t of this.el.querySelectorAll('[data-look]')) t.classList.toggle('on', t.dataset.look === file);
    };
    im.src = this.opts.url(file);
  }
}
