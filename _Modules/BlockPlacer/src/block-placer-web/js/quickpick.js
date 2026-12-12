// The colour bits tool's quick picker, opened with E: DesktopNeon's picker parts (the square and hue bar, #hex and Set)
// with the history of colours used, small enough to change colour and get straight back to building.
import { hsvToRgb, rgbToHsv } from './shared/painter.js';
import { makeWindow } from './shared/win.js';

const hex = n => '#' + (n >>> 0 & 0xffffff).toString(16).padStart(6, '0');

export class QuickPick {
  constructor(root, opts) {
    this.root = root; this.opts = opts;
    root.innerHTML = `
      <div class="wt">BIT COLOUR<span class="x" data-close>&#10005;</span></div>
      <div class="qbody">
        <div class="pick"><canvas class="sv" width="160" height="160"></canvas><canvas class="hue" width="16" height="160"></canvas>
          <div class="last"><div class="lt">Last used</div><div class="lg"></div></div></div>
        <div class="row"><div class="swatch"></div></div>
        <div class="row"><input data-hex spellcheck="false"><button data-set>Set</button></div>
        <div class="row"><label class="chk"><input type="checkbox" data-flag="drag">Drag</label><label class="chk"><input type="checkbox" data-flag="grid">Plane grid</label><label class="chk"><input type="checkbox" data-flag="minimal">Minimal view</label></div>
      </div>`;
    this.sv = root.querySelector('.sv'); this.hue = root.querySelector('.hue');
    const svDrag = e => { const r = this.sv.getBoundingClientRect(); this.setHsv(this.h, Math.max(0, Math.min(1, (e.clientX - r.left) / r.width)), Math.max(0, Math.min(1, 1 - (e.clientY - r.top) / r.height))); };
    const hueDrag = e => { const r = this.hue.getBoundingClientRect(); this.setHsv(Math.max(0, Math.min(359.9, (e.clientY - r.top) / r.height * 360)), this.s, this.v); };
    for (const [el, fn] of [[this.sv, svDrag], [this.hue, hueDrag]])
      el.addEventListener('mousedown', e => { fn(e); const mm = ev => fn(ev), up = () => { removeEventListener('mousemove', mm); removeEventListener('mouseup', up); this.opts.picked(this.colour); }; addEventListener('mousemove', mm); addEventListener('mouseup', up); });
    root.querySelector('[data-set]').onclick = () => { const m = /^#?([0-9a-f]{6})$/i.exec(root.querySelector('[data-hex]').value.trim()); if (m) { this.set(parseInt(m[1], 16)); this.opts.picked(this.colour); } };
    root.querySelector('[data-hex]').addEventListener('keydown', e => { if (e.key === 'Enter') root.querySelector('[data-set]').click(); e.stopPropagation(); });
    root.querySelector('[data-close]').onclick = () => this.opts.close();
    for (const c of root.querySelectorAll('[data-flag]')) c.onchange = () => this.opts.flag(c.dataset.flag, c.checked);
    // The colour square grows with the window.
    makeWindow(root, () => this.opts.close());
    new ResizeObserver(() => this.fit()).observe(this.sv);
  }

  // The square and bar drawn at the size they are shown.
  fit() {
    const w = Math.round(this.sv.clientWidth), h = Math.round(this.sv.clientHeight);
    if (!w || !h || w === this.sv.width && h === this.sv.height) return;
    this.sv.width = w; this.sv.height = h; this.hue.height = h;
    if (this.recent) this.draw();
  }

  open(colour, recent) {
    this.recent = recent; this.root.hidden = false;
    this.fit(); this.set(colour);
    for (const c of this.root.querySelectorAll('[data-flag]')) c.checked = this.opts.flag(c.dataset.flag);
  }

  set(c) {
    this.colour = c >>> 0 & 0xffffff;
    [this.h, this.s, this.v] = rgbToHsv(c >> 16 & 255, c >> 8 & 255, c & 255);
    this.draw();
  }

  setHsv(h, s, v) { this.h = h; this.s = s; this.v = v; const [r, g, b] = hsvToRgb(h, s, v); this.colour = (r << 16) | (g << 8) | b; this.draw(); }

  draw() {
    const g = this.sv.getContext('2d'), w = this.sv.width, hh = this.sv.height, [r, gg, b] = hsvToRgb(this.h, 1, 1);
    g.fillStyle = `rgb(${r},${gg},${b})`; g.fillRect(0, 0, w, hh);
    let lin = g.createLinearGradient(0, 0, w, 0); lin.addColorStop(0, '#fff'); lin.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = lin; g.fillRect(0, 0, w, hh);
    lin = g.createLinearGradient(0, 0, 0, hh); lin.addColorStop(0, 'rgba(0,0,0,0)'); lin.addColorStop(1, '#000'); g.fillStyle = lin; g.fillRect(0, 0, w, hh);
    g.strokeStyle = '#fff'; g.lineWidth = 1.5; g.beginPath(); g.arc(this.s * w, (1 - this.v) * hh, 5, 0, 7); g.stroke();
    const hg = this.hue.getContext('2d');
    for (let y = 0; y < this.hue.height; y++) { const [a, bb, c] = hsvToRgb(y / this.hue.height * 360, 1, 1); hg.fillStyle = `rgb(${a},${bb},${c})`; hg.fillRect(0, y, this.hue.width, 1); }
    hg.strokeStyle = '#fff'; hg.lineWidth = 2; hg.strokeRect(1, this.h / 360 * this.hue.height - 3, this.hue.width - 2, 6);
    this.root.querySelector('.swatch').style.background = hex(this.colour);
    this.root.querySelector('[data-hex]').value = hex(this.colour);
    const lg = this.root.querySelector('.lg'); lg.innerHTML = '';
    for (let i = 0; i < 12; i++) {
      const d = document.createElement('div'), c = this.recent[i];
      if (c !== undefined) { d.style.background = hex(c); d.onclick = () => { this.set(c); this.opts.picked(c); }; }
      lg.appendChild(d);
    }
  }
}
