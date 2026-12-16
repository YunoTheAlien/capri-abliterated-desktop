// Every window of the page: its title bar moves it, kept on the screen; the grip in its corner resizes it, its view
// following; Esc closes the one open. Each is pinned where it first shows, so a resize grows it from that corner.
const windows = [];

function pin(root) {
  if (root.hidden) return;
  // A keyed window with no box saved under its key takes its own opening size again on each show.
  if (root.dataset.box && !boxOf(root.dataset.box) && root.dataset.pinned) { for (const k of ['left', 'top', 'width', 'height', 'transform']) root.style[k] = ''; delete root.dataset.pinned; }
  if (root.dataset.pinned) { if (root.dataset.box) fit(root); return; }
  const r = root.getBoundingClientRect();
  if (!r.width) return;
  Object.assign(root.style, { left: r.left + 'px', top: r.top + 'px', width: r.width + 'px', height: r.height + 'px', transform: 'none' });
  root.dataset.pinned = '1';
  if (root.dataset.box) fit(root);
}
// A window given a key keeps the size and place set by hand, saved under it; it is only pulled back, never saved so,
// to keep its bottom-right corner on the page, also after the page is resized.
const boxOf = key => {
  try { const b = JSON.parse(localStorage.getItem(key) || 'null'); return b && ['left', 'top', 'width', 'height'].every(k => Number.isFinite(b[k]) && b[k] >= 0) ? b : null; } catch (e) { return null; }
};
const boxNow = root => { const r = root.getBoundingClientRect(); return { left: r.left, top: r.top, width: r.width, height: r.height }; };
// Saved as drawn, so never under the window's own least size; only when it changed.
function keep(root, was) {
  const b = boxNow(root);
  if (was && ['left', 'top', 'width', 'height'].every(k => Math.abs(b[k] - was[k]) < 0.5)) return;
  try { localStorage.setItem(root.dataset.box, JSON.stringify(b)); } catch (e) {}
}
// The saved box (or the one it has), then pulled back by its drawn size so its bottom-right corner is on the page.
function fit(root) {
  const b = boxOf(root.dataset.box) || boxNow(root);
  Object.assign(root.style, { width: Math.min(b.width, innerWidth) + 'px', height: Math.min(b.height, innerHeight) + 'px', transform: 'none' });
  const r = root.getBoundingClientRect();
  Object.assign(root.style, { left: Math.max(0, Math.min(b.left, innerWidth - r.width)) + 'px', top: Math.max(0, Math.min(b.top, innerHeight - r.height)) + 'px' });
}
addEventListener('resize', () => { for (const w of windows) if (w.root.dataset.box && w.root.dataset.pinned && !w.root.hidden) pin(w.root); });

export function makeWindow(root, close, key) {
  windows.push({ root, close });
  if (key) root.dataset.box = key;
  root.classList.add('movable');
  new MutationObserver(() => requestAnimationFrame(() => pin(root))).observe(root, { attributes: true, attributeFilter: ['hidden'] });
  requestAnimationFrame(() => pin(root));
  // A grip of its own, not the browser's resize corner, which a scrolling panel in that corner covers.
  const grip = document.createElement('i'); grip.className = 'wgrip'; root.appendChild(grip);
  grip.addEventListener('mousedown', e => {
    if (e.button !== 0) return;
    pin(root); e.preventDefault(); e.stopPropagation();
    const r = root.getBoundingClientRect(), x0 = e.clientX, y0 = e.clientY, was = boxNow(root);
    const size = ev => {
      root.style.width = Math.max(300, Math.min(innerWidth - r.left - 4, r.width + ev.clientX - x0)) + 'px';
      root.style.height = Math.max(200, Math.min(innerHeight - r.top - 4, r.height + ev.clientY - y0)) + 'px';
    };
    const up = () => { removeEventListener('mousemove', size); removeEventListener('mouseup', up); if (root.dataset.box) keep(root, was); };
    addEventListener('mousemove', size); addEventListener('mouseup', up);
  });
  root.addEventListener('mousedown', e => {
    // Full-screen-style workspaces replace .wt with their own single paneTitle.  That visible bar is still the move
    // handle; controls and breadcrumbs inside it remain ordinary clicks.
    if (!e.target.closest('.wt, .paneTitle') || e.target.closest('[data-close], button, input, select, a')) return;
    pin(root);
    e.preventDefault();
    const r = root.getBoundingClientRect(), dx = e.clientX - r.left, dy = e.clientY - r.top, was = boxNow(root);
    const whole = root.dataset.box ? [r.width, r.height] : [120, 40];
    const move = ev => {
      root.style.left = Math.max(0, Math.min(innerWidth - whole[0], ev.clientX - dx)) + 'px';
      root.style.top = Math.max(0, Math.min(innerHeight - whole[1], ev.clientY - dy)) + 'px';
    };
    const up = () => { removeEventListener('mousemove', move); removeEventListener('mouseup', up); if (root.dataset.box) keep(root, was); };
    addEventListener('mousemove', move); addEventListener('mouseup', up);
  });
}

// Places a window as it is placed on the frame after it shows. The checks call it, as they finish before that frame.
export const windowPlace = pin;
// A page holding Esc for itself (a key being bound) says so here, and Esc then closes no window.
export const escHeld = { now: () => false };
// Esc closes the open window last made, before anything else hears the key.
addEventListener('keydown', e => {
  if (e.code !== 'Escape' || escHeld.now()) return;
  for (let i = windows.length - 1; i >= 0; i--) {
    if (windows[i].root.hidden) continue;
    e.preventDefault(); e.stopImmediatePropagation();
    windows[i].close();
    return;
  }
}, true);
