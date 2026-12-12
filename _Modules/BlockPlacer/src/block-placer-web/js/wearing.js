// The WEARING window (2095) and BAG beside it: the figure on the dark grid with its slots down both sides and the
// Extras row under it. Edit and Model editor open the block editor on the figure held in a pose: a worn thing or a
// body part picked, painted, and moved or turned from its anchor. The same window opens on her as BODY AND CLOTHING.
import * as THREE from './shared/three.module.min.js';
import { Painter } from './shared/painter.js';
import { GROW, growSet } from './grow.js';
import { makeGizmo, DEG, RAD } from './gizmo.js';
import { WEARABLES, slotList, SLOT_ICONS, FIT_POSES } from './wear.js';

const POSE_LABEL = { 'T pose': 'T pose', sit: 'sit', lie: 'lie', aim: 'aim' };
const KEYS = ['skin', 'hair', 'top', 'bottom', 'shoes'];
const AXES = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
const hexOf = n => '#' + (n & 0xffffff).toString(16).padStart(6, '0');
const itemOfKey = key => String(key).split(':')[0];

// ctx: scene, canvas, placer, makeWindow, wearer(who) giving { body, key }, figureAt(who) giving { at, yaw } of its
// feet, storeSide(q), bagTake(item), bagGive(item), itemLook(name), slotsOf(who), worn(who, item, on), shown(who),
// released(), toast(text), tips(root), wornBits(who, item), wornBitsOwn(who, item), setWornBits(who, item, bits),
// keepColours(who).
export function makeWearing(ctx) {
  const { placer } = ctx;
  const st = { who: null, sel: null, yaw: Math.PI, q: '', slots: new Map() };
  let root = null, bagRoot = null, vr = null;
  // The view: the figure alone over the window's grid, from a camera circling it.
  const vScene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(30, 1, 0.05, 60);
  vScene.add(new THREE.HemisphereLight(0xffffff, 0x444444, 1.7));
  const sun = new THREE.DirectionalLight(0xffffff, 1.3); sun.position.set(3, 5, 4); vScene.add(sun);

  // ---- WEARING and BAG ----
  const slotHtml = s => '<i class="ws" data-slot="' + s.key + '" data-name="' + s.name + '" data-tip="' + s.name + '"><svg viewBox="0 0 24 24"><path d="' + SLOT_ICONS[s.icon] + '"/></svg></i>';
  function build() {
    const all = slotList(), extras = all.filter(s => s.side === 'extras');
    root = document.createElement('div'); root.id = 'wearw'; root.className = 'win'; root.hidden = true;
    root.innerHTML = '<div class="wt"><span class="tt"></span><button data-a="edit">Edit</button><button data-a="model">Model editor</button><button class="x"><svg viewBox="0 0 10 10"><path d="M2 2L8 8M8 2L2 8"/></svg></button></div>'
      + '<div class="wb"><div class="wc">' + all.filter(s => s.side === 'left').map(slotHtml).join('') + '</div><div class="wv"><canvas></canvas></div>'
      + '<div class="wc">' + all.filter(s => s.side === 'right').map(slotHtml).join('') + '</div>'
      + '<div class="wx"><div class="xr">' + extras.map(slotHtml).join('') + '</div><div class="xh"><span>' + extras.length + ' slots</span></div></div></div>';
    document.body.appendChild(root);
    bagRoot = document.createElement('div'); bagRoot.id = 'bagw'; bagRoot.className = 'win'; bagRoot.hidden = true;
    bagRoot.innerHTML = '<div class="wt"><span class="tt">BAG</span><span class="x">&#10005;</span></div><div class="inv">'
      + '<label class="srch"><svg width="12" height="12" viewBox="0 0 12 12"><circle cx="5" cy="5" r="3.6" fill="none" stroke="currentColor" stroke-width="1.4"/><path d="M7.7 7.7L11 11" stroke="currentColor" stroke-width="1.4"/></svg><input spellcheck="false"></label>'
      + '<div class="sl"></div><div class="ft"></div></div>';
    document.body.appendChild(bagRoot);
    for (const r of [root, bagRoot]) { ctx.makeWindow(r, () => open(null)); r.querySelector('.x').onclick = () => open(null); if (ctx.tips) ctx.tips(r); }
    vr = new THREE.WebGLRenderer({ canvas: root.querySelector('.wv canvas'), alpha: true, antialias: true });
    bagRoot.querySelector('input').oninput = e => { st.q = e.target.value.trim().toLowerCase(); draw(); };
    root.addEventListener('click', e => {
      const b = e.target.closest('button'), s = e.target.closest('[data-slot]');
      if (s) { st.sel = st.slots.get(s.dataset.slot) ? s.dataset.slot : null; draw(); return; }
      if (!b) return;
      if (b.dataset.a === 'edit') edOpen(st.who, st.sel ? st.slots.get(st.sel) : null);
      else if (b.dataset.a === 'model') edOpen(st.who, null);
    });
    // Dragged: a thing from BAG onto the slot that takes it; a worn thing back onto BAG.
    const drag = { item: null, slot: null };
    for (const r of [root, bagRoot]) {
      r.addEventListener('dragstart', e => { const t = e.target.closest('[data-item], [data-slot]'); if (!t) return; drag.item = t.dataset.item || null; drag.slot = t.dataset.slot || null; e.dataTransfer.setData('text/plain', 'wear'); e.dataTransfer.effectAllowed = 'move'; });
      r.addEventListener('dragover', e => { const s = e.target.closest('[data-slot]'); if ((drag.item && s && takes(s.dataset.slot, drag.item)) || (drag.slot && e.target.closest('#bagw'))) e.preventDefault(); });
      r.addEventListener('drop', e => {
        e.preventDefault(); const s = e.target.closest('[data-slot]');
        if (drag.item && s) put(s.dataset.slot, drag.item); else if (drag.slot && e.target.closest('#bagw')) takeOff(drag.slot);
        drag.item = drag.slot = null; draw();
      });
    }
    // A drag across the view swivels the camera round the figure.
    root.querySelector('.wv').addEventListener('mousedown', e => {
      if (e.button !== 0) return; e.preventDefault();
      const x0 = e.clientX, y0 = st.yaw, move = ev => { st.yaw = y0 + (ev.clientX - x0) * 0.012; }, up = () => { removeEventListener('mousemove', move); removeEventListener('mouseup', up); };
      addEventListener('mousemove', move); addEventListener('mouseup', up);
    });
  }
  const takes = (slotKey, item) => { const w = WEARABLES[item], s = slotList().find(x => x.key === slotKey); return !!w && !!s && w.slot === s.takes && !st.slots.get(slotKey); };

  // ---- what is worn, slot by slot ----
  function put(slotKey, item) {
    if (!takes(slotKey, item) || !ctx.bagTake(item)) return false;
    if (!placer.wear(st.who, item)) { ctx.bagGive(item); ctx.toast('Does not fit'); return false; }
    ctx.slotsOf(st.who).set(slotKey, item); ctx.worn(st.who, item, true); return true;
  }
  function takeOff(slotKey) {
    const item = st.slots.get(slotKey); if (!item) return false;
    placer.unwear(st.who, item); ctx.slotsOf(st.who).delete(slotKey); ctx.bagGive(item); ctx.worn(st.who, item, false);
    if (st.sel === slotKey) st.sel = null;
    return true;
  }

  // ---- the view ----
  // A body is lent to another scene while it is drawn there and put back after.
  function lend(body, scene, fn) {
    const home = body.root.parent, vis = body.root.visible;
    scene.add(body.root); body.root.visible = true; fn();
    if (home) home.add(body.root); else scene.remove(body.root);
    body.root.visible = vis;
  }
  function tick() {
    if (!root || root.hidden) return;
    if (!ctx.figureAt(st.who)) open(null);
  }
  function render() {
    if (!root || root.hidden) return;
    const f = ctx.figureAt(st.who), w = ctx.wearer(st.who), c = root.querySelector('.wv canvas');
    if (!f || !w) return;
    const wd = c.clientWidth, ht = c.clientHeight; if (wd < 2 || ht < 2) return;
    const pr = devicePixelRatio || 1;
    if (c.width !== Math.round(wd * pr) || c.height !== Math.round(ht * pr)) { vr.setPixelRatio(pr); vr.setSize(wd, ht, false); }
    cam.aspect = wd / ht; cam.updateProjectionMatrix();
    const mid = f.at.clone(); mid.y += 0.92; const yaw = f.yaw + st.yaw;
    cam.position.set(mid.x + Math.sin(yaw) * 5.6, mid.y + 0.3, mid.z + Math.cos(yaw) * 5.6); cam.lookAt(mid);
    lend(w.body, vScene, () => vr.render(vScene, cam));
  }

  // ---- drawn ----
  // A worn thing's icon cut to what it draws, so it fills its slot; drawn again once cut.
  const trimmed = new Map();
  function trimIcon(url) {
    if (trimmed.has(url)) return trimmed.get(url);
    trimmed.set(url, null);
    const img = new Image();
    img.onload = () => {
      const c = document.createElement('canvas'); c.width = img.width; c.height = img.height;
      const x = c.getContext('2d'); x.drawImage(img, 0, 0);
      const d = x.getImageData(0, 0, c.width, c.height).data; let l = c.width, t = c.height, r = -1, b = -1;
      for (let y = 0; y < c.height; y++) for (let i = 0; i < c.width; i++) if (d[(y * c.width + i) * 4 + 3] > 8) { l = Math.min(l, i); r = Math.max(r, i); t = Math.min(t, y); b = Math.max(b, y); }
      if (r < 0) { trimmed.set(url, { src: url, w: img.width, h: img.height }); draw(); return; }
      const o = document.createElement('canvas'); o.width = r - l + 1; o.height = b - t + 1;
      o.getContext('2d').drawImage(c, l, t, o.width, o.height, 0, 0, o.width, o.height);
      trimmed.set(url, { src: o.toDataURL(), w: o.width, h: o.height }); draw();
    };
    img.src = url;
    return null;
  }
  function draw() {
    if (!root || root.hidden) return;
    st.slots = ctx.slotsOf(st.who);
    root.querySelector('.tt').textContent = st.who === 'you' ? 'WEARING' : 'BODY AND CLOTHING';
    for (const el of root.querySelectorAll('[data-slot]')) {
      const item = st.slots.get(el.dataset.slot), L = item && ctx.itemLook(item);
      const T = L && L.icon ? trimIcon(L.icon) : null;
      el.classList.toggle('full', !!item); el.draggable = !!item; el.style.backgroundImage = T ? 'url(' + T.src + ')' : '';
      el.dataset.iw = T ? T.w : ''; el.dataset.ih = T ? T.h : '';
      el.dataset.tip = item && L ? L.label : el.dataset.name;
      el.classList.toggle('pick', !!item && st.sel === el.dataset.slot);
    }
    const s = ctx.storeSide(st.q); bagRoot.querySelector('.sl').innerHTML = s.side; bagRoot.querySelector('.ft').textContent = s.foot;
  }

  // Open on the player ('you') or her ('her'); null shuts both windows and the editor, its changes let go.
  function open(who) {
    if (!root) build();
    const was = !root.hidden || edShown();
    if (edShown()) edLeave(false);
    st.who = who; st.q = ''; st.yaw = Math.PI; st.sel = null; bagRoot.querySelector('input').value = '';
    root.hidden = bagRoot.hidden = !who; ctx.shown(who);
    if (who) { if (window.lockLet) window.lockLet(); else if (document.pointerLockElement) document.exitPointerLock(); draw(); }
    else if (was) ctx.released();
    return !!who;
  }

  // ---- the block editor on the figure ----
  const ed = { P: null, root: null, who: null, w: null, pick: null, kept: null, pose: 'T pose', holder: null, home: null, giz: null, gizOn: true, swap: null };
  // The looks history: each change in the editor a step of the figure's whole looks, kept between visits for the days
  // Settings keeps them; the editor's Undo and Redo walk it, and Reset is a step like any other.
  const hist = { key: null, steps: [], at: -1, timer: 0 }, HIST_MOST = 200, DAY = 86400000;
  const ray = new THREE.Raycaster(), EMPTY = new THREE.BufferGeometry();
  const edShown = () => !!ed.root && !ed.root.hidden;
  const field = (lab, key) => '<div class="row"><span class="lbl">' + lab + '</span>' + 'XYZ'.split('').map((a, i) => '<b class="a' + i + '">' + a + '</b><input data-' + key + '="' + i + '" spellcheck="false">').join('') + '</div>';
  function edBuild() {
    const r = document.createElement('div'); r.id = 'wearEd'; r.className = 'win'; r.hidden = true; document.body.appendChild(r);
    ed.root = r;
    ed.P = new Painter(r, {
      noUse: true,
      sidesMore: '<span class="pgap"></span>' + FIT_POSES.map(p => '<button data-pose="' + p + '">' + POSE_LABEL[p] + '</button>').join('')
        + '<label class="chk hide"><input type="checkbox" data-hide>Hide others</label><span class="hs"></span>',
      panelMore: '<div class="att"><div class="ah"><b>Attach</b></div><div class="row"><span class="lbl">Name</span><input data-an readonly></div>'
        + '<div class="row"><span class="lbl">Bone</span><select data-ab disabled></select></div>' + field('Place', 'p') + field('Turn', 't') + '</div>'
        + '<div class="att grow"><div class="row"><b>Grow</b><span class="lbl">Reach</span><input data-gr size="5" spellcheck="false">'
        + '<span class="lbl">Limit</span><input data-gc size="8" spellcheck="false"></div></div>',
      foot: '<div class="row end"><button data-a="reset">Reset</button><button class="gold" data-a="confirm">Confirm</button></div>',
      close: () => edLeave(false, true),
      press: e => edPress(e),
      click: e => edClick(e),
      remeshed: () => edGrew(),
      blocked: (r, d) => edBlocked(r, d),
    });
    ed.holder = new THREE.Group(); ed.holder.position.y = -0.92; ed.P.cube.add(ed.holder);
    ed.giz = makeGizmo(ed.P.scene, null);
    // The gimbal's own key right of the Hand, on or off whatever the tool, kept for the next opening; hidden, a click
    // still picks a part.
    try { ed.gizOn = localStorage.getItem('placer.gimbal') !== '0'; } catch (e) {}
    r.querySelector('.etools').insertAdjacentHTML('beforeend', '<button class="gz" data-a="giz" title="Gimbal"><svg width="22" height="22" viewBox="0 0 22 24" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round">'
      + '<path d="M3 15l4.5-2.25L12 15v5.5l-4.5 2.25L3 20.5zM3 15l4.5 2.25L12 15M7.5 17.25v5.5M12 15V3.5M9.5 6L12 3.5 14.5 6M12 15h8M17.5 12.5L20 15l-2.5 2.5"/></svg></button>');
    r.querySelector('[data-a=giz]').classList.toggle('on', ed.gizOn);
    // Trim, under the tools: a grown part's bits not joined to its own body taken away, one undo step.
    r.querySelector('.etools').insertAdjacentHTML('beforeend', '<button class="tr" data-a="trim" title="Trim"><svg width="22" height="22" viewBox="0 0 22 24" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round">'
      + '<circle cx="6" cy="7" r="2.6"/><circle cx="6" cy="17" r="2.6"/><path d="M8.2 8.4L19 16.5M8.2 15.6L19 7.5"/></svg></button>');
    r.addEventListener('click', e => {
      const b = e.target.closest('button'); if (!b) return;
      if (b.dataset.pose) { ed.pose = b.dataset.pose; placer.fitHold(ed.who, ed.pose); edDraw(); }
      else if (b.dataset.a === 'giz') edGizmo(!ed.gizOn);
      else if (b.dataset.a === 'trim') { edTrim(); histSettle(); }
      else if (b.dataset.a === 'reset') histReset();
      else if (b.dataset.a === 'confirm') edConfirm();
    });
    r.addEventListener('change', e => {
      if (e.target.matches('[data-hide]')) { edHide(e.target.checked); return; }
      if (e.target.matches('[data-gr], [data-gc]')) { const v = parseFloat(String(e.target.value).replace(/[^0-9.]/g, '')); if (Number.isFinite(v)) growSet(e.target.matches('[data-gr]') ? v : null, e.target.matches('[data-gc]') ? v : null); edDraw(); return; }
      const p = e.target.dataset.p, t = e.target.dataset.t, v = parseFloat(e.target.value); if ((p == null && t == null) || !ed.pick || !Number.isFinite(v)) return;
      if (ed.pick.kind === 'worn') { const o = placer.wearOffset(ed.who, ed.pick.key); if (p != null) o.at[+p] = v; else o.turn[+t] = v; placer.wearOffset(ed.who, ed.pick.key, o.at, o.turn); }
      else if (t != null && ed.pick.joint) { const a = ed.w.body.lean(ed.pick.joint); a[+t] = v; ed.w.body.lean(ed.pick.joint, a); }
      edDraw();
    });
    r.addEventListener('keydown', e => { if (e.target.tagName === 'INPUT') e.stopPropagation(); });
    for (const k of ['pointerup', 'change']) r.addEventListener(k, () => setTimeout(histSettle, 0));
    // Undo and Redo step the painter's own bits while it has some, else the looks history.
    const own = ed.P.step.bind(ed.P);
    ed.P.step = (from, to) => { if (!from.length) return histGo(from === ed.P.undos ? -1 : 1); const r = own(from, to); histSettle(); return r; };
  }
  function histOpen(who) {
    const key = ctx.wearer(who).key; clearTimeout(hist.timer); hist.key = key; hist.steps = []; hist.at = -1;
    ctx.looksRead(key, data => {
      if (hist.key !== key) return;
      const from = Date.now() - ctx.looksDays() * DAY, had = (data && Array.isArray(data.steps) ? data.steps : []).filter(s => s && s.t >= from && s.look);
      hist.steps = had.concat(hist.steps); hist.at = hist.steps.length - 1; histSettle();
    });
    histSettle();
  }
  // The figure's looks now, a worn thing being painted with the painter's bits: a step when it differs from the last.
  function histSettle() {
    if (!edShown() || !hist.key) return false;
    const now = ctx.lookOf(ed.who), s = ed.swap, last = hist.steps[hist.at]; if (!now) return false;
    if (s && ed.P.bits.some((v, i) => v !== s.start[i])) now.bits = now.bits.filter(([k]) => k !== s.item).concat([[s.item, Array.from(ed.P.bits)]]);
    if (last && JSON.stringify(last.look) === JSON.stringify(now)) return false;
    hist.steps = hist.steps.slice(0, hist.at + 1); hist.steps.push({ t: Date.now(), look: now });
    if (hist.steps.length > HIST_MOST) hist.steps.splice(0, hist.steps.length - HIST_MOST);
    hist.at = hist.steps.length - 1; histSave(); return true;
  }
  function histGo(d) {
    histSettle();
    const to = hist.at + d; if (!edShown() || to < 0 || to >= hist.steps.length) return false;
    const pick = ed.pick, look = hist.steps[to].look, want = new Map(look.bits || []); edUnpick(); ed.pick = null; hist.at = to;
    for (const [k] of ctx.lookOf(ed.who).bits) if (!want.has(k)) ctx.setWornBits(ed.who, k, null);
    for (const [k, v] of want) ctx.setWornBits(ed.who, k, v);
    ctx.lookSet(ed.who, look);
    edPick(pick); histSave(); return true;
  }
  // Reset a step of its own: the painter's steps go, so Undo walks the looks history and brings the look back.
  function histReset() { edReset(); ed.P.undos = []; ed.P.redos = []; histSettle(); }
  // What is kept of it: the steps inside the set days, and the last one always.
  function histKept() {
    const from = Date.now() - ctx.looksDays() * DAY, last = hist.steps.length - 1, keep = [];
    let at = -1; hist.steps.forEach((s, i) => { if (s.t >= from || i === last) { keep.push(s); if (i <= hist.at) at = keep.length - 1; } });
    return { steps: keep, at };
  }
  function histSave() {
    clearTimeout(hist.timer); const key = hist.key;
    hist.timer = setTimeout(() => ctx.looksWrite(key, histKept()), 300);
  }
  // Held in a pose in the editor, the WEARING windows aside; a worn thing picked (key), or none.
  function edOpen(who, key) {
    if (!ed.P) edBuild();
    const w = ctx.wearer(who); if (!w) return false;
    ed.who = who; ed.w = w;
    ed.kept = { own: new Map((placer.worn(who) || []).map(x => [x.key, x.own])), leans: new Map(w.body.leans()), tint: Object.fromEntries(KEYS.map(k => [k, w.body.colour(k)])), bits: new Map(), parts: new Map() };
    ed.pose = 'T pose'; placer.fitHold(who, ed.pose);
    const b = w.body.root; ed.home = { parent: b.parent, pos: b.position.clone(), rot: b.rotation.clone(), vis: b.visible };
    b.userData.held = true; ed.holder.add(b); b.position.set(0, 0, 0); b.rotation.set(0, 0, 0); b.visible = true;
    root.hidden = bagRoot.hidden = true; ed.root.hidden = false;
    if (window.lockLet) window.lockLet(); else if (document.pointerLockElement) document.exitPointerLock();
    ed.P.fit(); ed.P.home(); ed.P.turnTo('front');
    edPick(key ? { kind: 'worn', key: wornKeyOf(key) } : null);
    histOpen(who);
    return true;
  }
  const wornKeyOf = item => { const k = (placer.worn(ed.who) || []).map(x => x.key).find(x => x === item || itemOfKey(x) === item); return k || item; };
  // Done: the body back in the world; kept changes stay, else each is put back as it was.
  function edLeave(keep, back) {
    if (ed.hid) edHide(false);
    edUnpick();
    if (!keep && ed.kept) {
      for (const [k, o] of ed.kept.own) placer.wearOffset(ed.who, k, o.at, o.turn);
      for (const [item, was] of ed.kept.bits) ctx.setWornBits(ed.who, item, was);
      for (const [part, was] of ed.kept.parts) edGrowBack(part, was);
      for (const [n] of ed.w.body.leans()) if (!ed.kept.leans.has(n)) ed.w.body.lean(n, [0, 0, 0]);
      for (const [n, l] of ed.kept.leans) ed.w.body.lean(n, l);
      ed.w.body.tint(ed.kept.tint);
    }
    if (keep) placer.fitConfirm(ed.who); else placer.fitHold(ed.who, null);
    const b = ed.w.body.root, h = ed.home;
    if (h.parent) h.parent.add(b); else ed.holder.remove(b);
    b.position.copy(h.pos); b.rotation.copy(h.rot); b.visible = h.vis; b.userData.held = false;
    ed.root.hidden = true; ed.kept = null;
    if (back) { root.hidden = bagRoot.hidden = false; draw(); }
  }
  function edConfirm() { if (ctx.keepColours) ctx.keepColours(ed.who); edLeave(true); open(null); ctx.released(); }
  function edReset() {
    const p = ed.pick; if (!p) return;
    if (p.kind === 'worn') {
      const o = ed.kept.own.get(p.key); if (o) placer.wearOffset(ed.who, p.key, o.at, o.turn);
      const item = itemOfKey(p.key); if (ed.kept.bits.has(item)) { if (ed.swap) ed.swap.start = Uint32Array.from(ed.P.bits); ctx.setWornBits(ed.who, item, ed.kept.bits.get(item)); edPick(p); return; }
    } else {
      if (p.colour) ed.w.body.tint({ [p.colour]: ed.kept.tint[p.colour] });
      if (p.joint) ed.w.body.lean(p.joint, ed.kept.leans.get(p.joint) || [0, 0, 0]);
      placer.fitHold(ed.who, ed.pose);
      if (ed.kept.parts.has(p.part)) { edUnpick(); edGrowBack(p.part, ed.kept.parts.get(p.part)); edPick(p); return; }
    }
    edDraw();
  }
  // A part's bits as they were when the editor opened: its saved chunks, or its boxes (null).
  function edGrowBack(part, was) {
    const body = ed.w.body;
    if (was) { const g = body.grow(part, true); g.restore(was); g.remesh(); } else body.grow(part, false);
  }
  // A worn thing picked: the painter's bits stand in for it where it is worn, so painting paints it there.
  function edPick(p) {
    if (ed.hid) edHide(false);
    edUnpick(); ed.pick = p;
    const P = ed.P, title = P.root.querySelector('[data-id]'), size = P.root.querySelector('.size');
    if (p && p.kind === 'worn') {
      const obj = ed.w.body.wornObject(p.key), item = itemOfKey(p.key);
      if (!obj) { ed.pick = null; return edPick(null); }
      const bits = ctx.wornBits(ed.who, item);
      if (!ed.kept.bits.has(item)) ed.kept.bits.set(item, ctx.wornBitsOwn(ed.who, item));
      P.load({ name: item, bits: Array.from(bits) });
      ed.swap = { obj, item, geo: obj.geometry, start: Uint32Array.from(P.bits) }; obj.geometry = EMPTY;
      obj.add(P.mesh); P.mesh.scale.setScalar(1 / 16); P.mesh.position.setScalar(-0.5); P.mesh.visible = true;
      size.textContent = sizeOf(P.bits);
    } else if (p) {
      // A body part picked: its boxes become bits the tools work on, in place on the figure; left as it was, it goes
      // back to its boxes when let go.
      const body = ed.w.body, had = body.grown(p.part), g = body.grow(p.part, true);
      P.mesh.visible = false; title.textContent = p.part;
      if (g) {
        if (!ed.kept.parts.has(p.part)) ed.kept.parts.set(p.part, had ? g.save() : null);
        ed.grew = { part: p.part, g, fresh: !had, changes: g.changes };
        g.look(P.material); P.attach(g); size.textContent = grownSize(g);
      } else size.textContent = p.size;
    } else {
      P.mesh.visible = false; title.textContent = ''; size.textContent = '';
    }
    edDraw();
  }
  // After each change to a grown part: its size, and the limit said when a bit was refused.
  function edGrew() {
    const gr = ed.grew; if (!gr) return;
    ed.P.root.querySelector('.size').textContent = grownSize(gr.g);
    if (gr.g.full) { gr.g.full = false; edSay('Bit limit reached'); }
  }
  // A grown part's size in bits across the figure's own axes, as a part's box reads, whichever way its bone lies.
  function grownSize(g) {
    const root = ed.w.body.root, b = new THREE.Box3(), m = new THREE.Matrix4(); root.updateMatrixWorld(true);
    const inv = root.matrixWorld.clone().invert();
    for (const mesh of g.meshes.values()) { mesh.geometry.computeBoundingBox(); b.union(mesh.geometry.boundingBox.clone().applyMatrix4(m.multiplyMatrices(inv, mesh.matrixWorld))); }
    return b.isEmpty() ? '' : b.getSize(new THREE.Vector3()).multiplyScalar(16).toArray().map(v => Math.max(1, Math.round(v))).join(' \u00d7 ');
  }
  // Another part or worn thing nearer than the bit hit: a press there never reaches the thing edited behind it.
  function edBlocked(r, d) {
    if (!ed.w) return false;
    const own = new Set(); ed.P.mesh.traverse(o => own.add(o)); ed.P.outline.traverse(o => own.add(o));
    if (ed.grew) for (const m of ed.grew.g.meshes.values()) own.add(m);
    const list = (placer.worn(ed.who) || []).map(x => ed.w.body.wornObject(x.key)).filter(Boolean).concat(ed.w.body.solids.filter(m => m.visible));
    const h = r.intersectObjects(list, true).find(x => x.object.isMesh && !own.has(x.object));
    return !!h && h.distance < d - 1e-3;
  }
  function edSay(text) { const say = ed.root.querySelector('.hs'); clearTimeout(ed.sayT); say.textContent = text; ed.sayT = setTimeout(() => { say.textContent = ''; }, 2500); }
  function edTrim() {
    const gr = ed.grew; if (!gr) return 0;
    ed.P.keep(); const n = gr.g.trim(); if (!n) ed.P.undos.pop(); ed.P.remesh(); return n;
  }
  function edUnpick() {
    const P = ed.P, s = ed.swap; if (!P) return;
    if (s) {
      s.obj.remove(P.mesh); if (s.obj.geometry === EMPTY) s.obj.geometry = s.geo;
      if (P.bits.some((v, i) => v !== s.start[i])) ctx.setWornBits(ed.who, s.item, P.bits);
      P.cube.add(P.mesh); P.mesh.scale.setScalar(1.4 / 16); P.mesh.position.setScalar(-0.7);
      ed.swap = null;
    }
    const gr = ed.grew;
    if (gr) {
      P.attach(null); gr.g.look(null); ed.grew = null;
      if (gr.fresh && gr.g.changes === gr.changes) ed.w.body.grow(gr.part, false);
    }
    P.mesh.visible = false; ed.pick = null; ed.giz.hide();
  }
  function sizeOf(bits) {
    const lo = [16, 16, 16], hi = [-1, -1, -1];
    for (let i = 0; i < bits.length; i++) if (bits[i]) { const c = [i % 16, Math.floor(i / 256), Math.floor(i / 16) % 16]; for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], c[k]); hi[k] = Math.max(hi[k], c[k]); } }
    return hi[0] < 0 ? '' : (hi[0] - lo[0] + 1) + ' \u00d7 ' + (hi[1] - lo[1] + 1) + ' \u00d7 ' + (hi[2] - lo[2] + 1);
  }
  function rayAt(e) { const r = ed.P.cubeCanvas.getBoundingClientRect(); ray.setFromCamera(new THREE.Vector2((e.clientX - r.left) / r.width * 2 - 1, -(e.clientY - r.top) / r.height * 2 + 1), ed.P.camera); return ray; }
  // A click on the figure: the worn thing or body part under it picked; with Paint, a body part takes the colour.
  function edClick(e) {
    rayAt(e);
    const body = ed.w.body, worn = (placer.worn(ed.who) || []).map(x => [x.key, body.wornObject(x.key)]).filter(x => x[1]);
    const hit = ray.intersectObjects(worn.map(x => x[1]).concat(body.solids.filter(m => m.visible)), true)[0];
    if (!hit) { edPick(null); return; }
    let o = hit.object, key = null;
    while (o && !key) { const f = worn.find(x => x[1] === o); if (f) key = f[0]; o = o.parent; }
    if (key) { if (!ed.pick || ed.pick.key !== key) edPick({ kind: 'worn', key }); return; }
    if (ed.P.tool === 'paint' && hit.object.userData.colour && KEYS.includes(hit.object.userData.colour)) body.tint({ [hit.object.userData.colour]: hexOf(ed.P.colour) });
    edPick(partOf(hit.object));
  }
  function edGizmo(on) {
    ed.gizOn = !!on;
    try { localStorage.setItem('placer.gimbal', ed.gizOn ? '1' : '0'); } catch (e) {}
    ed.root.querySelector('[data-a=giz]').classList.toggle('on', ed.gizOn);
    edDraw(); return ed.gizOn;
  }
  // The handles at the editor's size, their x, y, z letters out past the arrow tips.
  function edHandles() {
    const r = 0.24; let a = 0; ed.giz.build(r);
    for (const o of ed.giz.group.children) if (o.isSprite) { o.scale.setScalar(r * 0.42); o.position.fromArray(AXES[a]).multiplyScalar(r * 2.1); a++; }
  }
  // Hide others: only the picked part or worn piece drawn, centred to turn round, never zoomed in; nothing picked says so.
  function edHide(on) {
    const box = ed.root.querySelector('[data-hide]'), say = ed.root.querySelector('.hs');
    clearTimeout(ed.sayT); say.textContent = '';
    if (on && !ed.pick) { box.checked = false; say.textContent = 'No part picked'; ed.sayT = setTimeout(() => { say.textContent = ''; }, 2500); return false; }
    if (ed.hid) { for (const [o, m] of ed.hid) o.layers.mask = m; ed.hid = null; ed.holder.position.set(0, -0.92, 0); }
    box.checked = !!on;
    if (on) {
      const p = ed.pick, obj = p.kind === 'worn' ? ed.w.body.wornObject(p.key) : null, pv = obj ? null : ed.w.body.parts.get(p.part);
      const mine = o => {
        if (pv) { if (o.parent === pv) return true; for (let x = o.parent; x; x = x.parent) if (x.userData.grown) return x.parent === pv; return false; }
        for (let x = o; x; x = x.parent) if (x === obj) return true; return false;
      };
      ed.hid = new Map();
      ed.w.body.root.traverse(o => { if ((o.isMesh || o.isLine || o.isSprite || o.isPoints) && !mine(o)) { ed.hid.set(o, o.layers.mask); o.layers.set(31); } });
    }
    edDraw(); return !!on;
  }
  // The picked thing's own box: a worn piece with its bits, or a part's own blocks without the parts hung below it.
  function edMine() {
    const p = ed.pick, b = new THREE.Box3();
    if (p.kind === 'worn') return b.setFromObject(ed.w.body.wornObject(p.key));
    for (const m of (ed.w.body.parts.get(p.part) || { children: [] }).children) if (m.isMesh) b.expandByObject(m);
    const g = ed.w.body.grown(p.part); if (g) for (const m of g.meshes.values()) b.expandByObject(m);
    return b;
  }
  // A grown part's bits hang in their own space on the part.
  function partOf(mesh) {
    const body = ed.w.body, pivot = mesh.parent.userData.grown ? mesh.parent.parent : mesh.parent;
    const part = [...body.parts].find(([, p]) => p === pivot), joint = [...body.joints].find(([, j]) => j.pivot === pivot);
    const box = new THREE.Box3().setFromObject(mesh), d = box.getSize(new THREE.Vector3()).multiplyScalar(16).toArray().map(v => Math.max(1, Math.round(v)));
    return { kind: 'part', part: part ? part[0] : '', joint: joint ? joint[0] : null, colour: mesh.userData.colour, size: d.join(' \u00d7 ') };
  }
  // The handles: a worn thing moves along the arrows and turns on the rings from its anchor; a part turns at its joint.
  function edPress(e) {
    if (e.button !== 0 || !ed.pick || !ed.giz.shown()) return false;
    rayAt(e); const under = ed.giz.under(ray); if (!under) return false;
    if (ed.pick.kind === 'part' && under.move != null) return true;
    ed.giz.start(ray.ray, under);
    const p = ed.pick, start = p.kind === 'worn' ? placer.wearOffset(ed.who, p.key) : { turn: ed.w.body.lean(p.joint) };
    const q0 = p.kind === 'worn' ? ed.w.body.wornObject(p.key).parent.quaternion.clone() : null;
    const move = ev => { rayAt(ev); const d = ed.giz.drag(ray.ray, ev.altKey, ev.shiftKey); if (d) edApply(p, d, start, q0); };
    const up = () => { removeEventListener('mousemove', move); removeEventListener('mouseup', up); ed.giz.end(); };
    addEventListener('mousemove', move); addEventListener('mouseup', up);
    return true;
  }
  function edApply(p, d, start, q0) {
    if (p.kind === 'part') { if (d.axis == null) return; const a = start.turn.slice(); a[d.axis] += d.deg; ed.w.body.lean(p.joint, a.map(v => Math.round(v * 10) / 10)); edDraw(); return; }
    const at = start.at.slice(); let turn = start.turn.slice();
    const off = ed.w.body.wornObject(p.key).parent;
    if (d.move != null) {
      const local = d.axisW.clone().multiplyScalar(d.by).applyQuaternion(off.parent.getWorldQuaternion(new THREE.Quaternion()).invert());
      at[0] += local.x; at[1] += local.y; at[2] += local.z;
    } else {
      const q = q0.clone().multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(...AXES[d.axis]), d.deg * RAD)), eu = new THREE.Euler().setFromQuaternion(q, 'YXZ');
      turn = [eu.x * DEG, eu.y * DEG, eu.z * DEG];
    }
    placer.wearOffset(ed.who, p.key, at.map(v => Math.round(v * 1000) / 1000), turn.map(v => Math.round(v * 10) / 10));
    edDraw();
  }
  function edDraw() {
    if (!edShown()) return;
    const P = ed.P, p = ed.pick, body = ed.w.body; ed.P.cube.updateMatrixWorld(true);
    let at = null, frame = null, an = '', ab = '', place = null, turn = null;
    if (ed.hid && p) { const c = edMine().getCenter(new THREE.Vector3()); P.cube.worldToLocal(c); ed.holder.position.sub(c); P.cube.updateMatrixWorld(true); }
    if (p && p.kind === 'worn') {
      const off = body.wornObject(p.key).parent, w = (placer.worn(ed.who) || []).find(x => x.key === p.key), o = placer.wearOffset(ed.who, p.key);
      at = off; an = w ? w.point : ''; ab = ((placer.points(ed.who) || []).find(x => x.name === an) || {}).bone || ''; place = o.at; turn = o.turn;
      P.root.querySelector('[data-id]').textContent = p.key;
    } else if (p) {
      const j = p.joint && body.joints.get(p.joint); at = j ? j.pivot : null; frame = at && at.parent; an = p.part; ab = p.joint || ''; turn = p.joint ? body.lean(p.joint) : null;
    }
    if (at && ed.gizOn) { if (!ed.giz.shown()) edHandles(); ed.giz.at(at.getWorldPosition(new THREE.Vector3()), (frame || at).getWorldQuaternion(new THREE.Quaternion())); } else ed.giz.hide();
    const r = P.root; r.querySelector('[data-an]').value = an;
    r.querySelector('[data-ab]').innerHTML = '<option>' + ab + '</option>';
    r.querySelectorAll('[data-p]').forEach((inp, i) => { if (document.activeElement !== inp) inp.value = place ? place[i].toFixed(2) : p ? '0.00' : ''; inp.disabled = !place; });
    r.querySelectorAll('[data-t]').forEach((inp, i) => { if (document.activeElement !== inp) inp.value = turn ? Math.round(turn[i]) + '\u00b0' : ''; inp.disabled = !turn; });
    for (const b of r.querySelectorAll('[data-pose]')) b.classList.toggle('on', b.dataset.pose === ed.pose);
    r.querySelector('[data-a=reset]').disabled = !p; r.querySelector('[data-a=trim]').disabled = !ed.grew;
    // Grow only for a body part: a worn piece keeps its own block of bits.
    r.querySelector('.att.grow').style.display = ed.grew ? '' : 'none';
    for (const [k, v] of [['gr', GROW.reach], ['gc', GROW.cap]]) { const inp = r.querySelector('[data-' + k + ']'); if (document.activeElement !== inp) inp.value = String(v); }
    P.draw();
  }
  return {
    open, tick, render, draw, shown: () => !!root && (!root.hidden || edShown()), who: () => st.who,
    // For the self-test: slots by key, the selected slot, Edit and Model editor, and the editor's own steps.
    put: (slot, item) => { const ok = put(slot, item); draw(); return ok; }, takeOff: slot => { const ok = takeOff(slot); draw(); return ok; },
    select: slot => { st.sel = slot; draw(); return st.sel; }, edit: () => edOpen(st.who, st.sel ? st.slots.get(st.sel) : null), model: () => edOpen(st.who, null),
    swivel: deg => { st.yaw = deg * RAD; return st.yaw; },
    // Each filled slot's icon as drawn: its box inside the slot, the slot's size and the inset.
    iconBoxes: () => [...root.querySelectorAll('.ws.full')].map(el => {
      const r = el.getBoundingClientRect(), cs = getComputedStyle(el), inset = parseFloat(cs.paddingLeft) + parseFloat(cs.borderLeftWidth);
      const iw = +el.dataset.iw, ih = +el.dataset.ih, aw = r.width - 2 * inset, ah = r.height - 2 * inset, k = iw && ih ? Math.min(aw / iw, ah / ih) : 0;
      return { slot: el.dataset.slot, w: r.width, h: r.height, inset, dw: iw * k, dh: ih * k, fit: cs.backgroundSize };
    }),
    slotsShown: () => [...root.querySelectorAll('[data-slot]')].map(e => e.dataset.slot + '=' + (st.slots.get(e.dataset.slot) || '')),
    ed: {
      shown: edShown, painter: () => ed.P,
      // The looks history: its steps and where it stands, a step taken now, Undo and Redo.
      history: () => ({ steps: hist.steps.length, at: hist.at, list: hist.steps, kept: histKept() }), settle: () => histSettle(), undo: () => histGo(-1), redo: () => histGo(1), pick: key => { edPick(key ? { kind: 'worn', key: wornKeyOf(key) } : null); return ed.pick && ed.pick.key; },
      pickPart(name) {
        const pv = ed.w.body.parts.get(name), g = ed.w.body.grown(name), m = g ? [...g.meshes.values()][0] : pv && pv.children.find(c => c.isMesh);
        if (!m) return null; edPick(partOf(m)); return ed.pick.part;
      },
      // A grown part's bits: the picked part's grid, its count, the figure's count, Trim.
      grown: () => (ed.grew ? ed.grew.g : null), trim: () => edTrim(), growShown: () => ed.root.querySelector('.att.grow').offsetHeight > 0, say: () => ed.root.querySelector('.hs').textContent,
      // The side panel inside its column, neither way scrolled, the colour picker's hue bar in it.
      fitsSide: () => { const s = ed.root.querySelector('.pside'), h = ed.root.querySelector('.hue').getBoundingClientRect(), b = s.getBoundingClientRect(); return [s.scrollWidth - s.clientWidth, s.scrollHeight - s.clientHeight, h.width > 0 && h.right <= b.right ? 1 : 0]; },
      hide: on => edHide(!!on), hidden: () => (ed.hid ? ed.hid.size : 0), hideSay: () => ed.root.querySelector('.hs').textContent,
      // The view: its canvas for the mouse, how far in, panned and turned it is, a tool picked, back to where it opened.
      canvas: () => ed.P.cubeCanvas, view: () => ({ z: ed.P.camera.position.z, at: ed.P.cube.position.toArray(), turn: ed.P.cube.rotation.y }),
      tool: t => { ed.P.tool = t; ed.P.marks(); }, home: () => { ed.P.home(); ed.P.turnTo('front'); },
      // How much of the view the picked thing's box takes, its wider side, 1 the whole view.
      fills: () => {
        const P = ed.P, b = edMine(), pts = []; P.cube.updateMatrixWorld(true); P.camera.updateMatrixWorld(); P.camera.updateProjectionMatrix();
        for (let i = 0; i < 8; i++) pts.push(new THREE.Vector3(i & 1 ? b.max.x : b.min.x, i & 2 ? b.max.y : b.min.y, i & 4 ? b.max.z : b.min.z).project(P.camera));
        const w = Math.max(...pts.map(p => p.x)) - Math.min(...pts.map(p => p.x)), h = Math.max(...pts.map(p => p.y)) - Math.min(...pts.map(p => p.y));
        return Math.round(Math.max(w, h) / 2 * 100) / 100;
      },
      mineAt: () => { const c = edMine().getCenter(new THREE.Vector3()); ed.P.cube.worldToLocal(c); return c.toArray().map(v => Math.round(v * 100) / 100); },
      turnPart(axis, deg) { const p = ed.pick; if (!p || p.kind !== 'part' || !p.joint) return null; edApply(p, { axis, deg }, { turn: ed.w.body.lean(p.joint) }); return ed.w.body.lean(p.joint); },
      paintPart(colour) { if (!ed.pick || ed.pick.kind !== 'part') return false; ed.w.body.tint({ [ed.pick.colour]: hexOf(colour) }); edDraw(); return true; },
      pose: p => { ed.pose = p; placer.fitHold(ed.who, p); edDraw(); return ed.pose; },
      reset: () => { histReset(); return true; }, confirm: () => { edConfirm(); return true; }, cancel: () => { edLeave(false, true); return true; },
      gizmo: () => ed.giz.shown(), gimbal: on => on === undefined ? ed.gizOn : edGizmo(on), boxes: () => { let n = 0; ed.P.scene.traverse(o => { if (o.type === 'BoxHelper' || o.type === 'Box3Helper') n++; }); return n; }, place: () => [...ed.root.querySelectorAll('[data-p]')].map(i => i.value), title: () => ed.root.querySelector('[data-id]').textContent,
      size: () => ed.root.querySelector('.size').textContent, draw: () => edDraw(),
      side: s => { ed.P.turnTo(s); edDraw(); const on = ed.root.querySelector('[data-side].on'); return on ? on.dataset.side : ''; },
    },
  };
}
