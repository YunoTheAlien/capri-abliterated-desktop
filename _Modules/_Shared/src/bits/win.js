// Every window of the page: its title bar moves it, kept on the screen; the grip in its corner resizes it, its view
// following; Esc closes the one open. Each is pinned where it first shows, so a resize grows it from that corner.
const windows = [];

function pin(root) {
  if (root.hidden || root.dataset.pinned) return;
  const r = root.getBoundingClientRect();
  if (!r.width) return;
  Object.assign(root.style, { left: r.left + 'px', top: r.top + 'px', width: r.width + 'px', height: r.height + 'px', transform: 'none' });
  root.dataset.pinned = '1';
}

export function makeWindow(root, close) {
  windows.push({ root, close });
  root.classList.add('movable');
  new MutationObserver(() => requestAnimationFrame(() => pin(root))).observe(root, { attributes: true, attributeFilter: ['hidden'] });
  requestAnimationFrame(() => pin(root));
  // A grip of its own, not the browser's resize corner, which a scrolling panel in that corner covers.
  const grip = document.createElement('i'); grip.className = 'wgrip'; root.appendChild(grip);
  grip.addEventListener('mousedown', e => {
    if (e.button !== 0) return;
    pin(root); e.preventDefault(); e.stopPropagation();
    const r = root.getBoundingClientRect(), x0 = e.clientX, y0 = e.clientY;
    const size = ev => {
      root.style.width = Math.max(300, Math.min(innerWidth - r.left - 4, r.width + ev.clientX - x0)) + 'px';
      root.style.height = Math.max(200, Math.min(innerHeight - r.top - 4, r.height + ev.clientY - y0)) + 'px';
    };
    const up = () => { removeEventListener('mousemove', size); removeEventListener('mouseup', up); };
    addEventListener('mousemove', size); addEventListener('mouseup', up);
  });
  root.addEventListener('mousedown', e => {
    if (!e.target.closest('.wt') || e.target.closest('[data-close], button, input, select')) return;
    pin(root);
    e.preventDefault();
    const r = root.getBoundingClientRect(), dx = e.clientX - r.left, dy = e.clientY - r.top;
    const move = ev => {
      root.style.left = Math.max(0, Math.min(innerWidth - 120, ev.clientX - dx)) + 'px';
      root.style.top = Math.max(0, Math.min(innerHeight - 40, ev.clientY - dy)) + 'px';
    };
    const up = () => { removeEventListener('mousemove', move); removeEventListener('mouseup', up); };
    addEventListener('mousemove', move); addEventListener('mouseup', up);
  });
}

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
