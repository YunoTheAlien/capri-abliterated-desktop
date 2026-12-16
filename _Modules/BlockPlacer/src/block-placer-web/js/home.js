// HOME: the screen Tab opens, three columns of every menu screen (Player, Create, World and System), the player's
// card and condition, and the things made or picked last. Tab reopens whichever menu screen was open last.
import { atlasImg, atlasFill } from './item-atlas.js';

// Each row: its route, label and painted picture. Rows whose screen is not made yet show dimmed and open nothing.
const COLUMNS = [
  ['PLAYER', [['equipment', 'Equipment', 'gui/navigation', 'equipment'], ['storage', 'Storage', 'gui/navigation', 'storage'],
    ['tames', 'Tames', 'gui/navigation', 'tames'], ['advancements', 'Advancements', 'gui/home-directory', 'advancements']]],
  ['CREATE', [['build', 'Build', 'gui/home-directory', 'build'], ['model', 'Model editor', 'gui/navigation', 'model_editor'],
    ['skins', 'Skin library', 'gui/home-directory', 'skin_library'], ['painter', 'Block editor', 'tools/special-magic-utility', 'editor_handheld'],
    ['blueprints', 'Blueprinting', 'gui/navigation', 'blueprinting']]],
  ['WORLD & SYSTEM', [['continue', 'Continue', 'gui/home-directory', 'continue'], ['saves', 'Save & load', 'gui/home-directory', 'save_load'],
    ['worlds', 'Worlds', 'gui/home-directory', 'worlds'], ['mods', 'Mods', 'gui/home-directory', 'mods'], ['settings', 'Settings', 'gui/build-directory', 'settings']]],
];
const ROWS = new Map(COLUMNS.flatMap(([, rows]) => rows.map(r => [r[0], r])));
const RECENT_KEY = 'placer.homeRecent', RECENT_MOST = 2;
// A screen that cannot open falls back to the one it sits in, then to Home.
const PARENT = { skins: 'equipment', model: 'equipment', painter: 'build', blueprints: 'build', worlds: 'saves', equipment: 'storage', tames: 'storage' };
const esc = t => String(t).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');
const ARROW = '<svg class="homeGo" viewBox="0 0 10 16"><path d="M2 2l6 6-6 6"/></svg>';
const keptRecent = () => { try { const r = JSON.parse(localStorage.getItem(RECENT_KEY) || '[]'); return Array.isArray(r) ? r.filter(x => x && x.label && x.route).slice(0, RECENT_MOST) : []; } catch (e) { return []; } };

// ctx: makeWindow, routes (route to a function opening it), player() giving name, level, xp, need and picture,
// condition() giving the rings' html, openMade(entry) opening a made thing, isTab(e), grab(), release().
export function makeHome(ctx) {
  const st = { last: 'home', live: false, recent: keptRecent(), q: '' };
  let root = null;
  const routeOf = key => { while (key && !ctx.routes[key]) key = PARENT[key]; return key || 'home'; };
  const row = ([key, label, sheet, cell]) => {
    const made = !!ctx.routes[key];
    return '<button class="homeRow' + (made ? '' : ' off') + '" data-home="' + key + '"' + (made ? '' : ' disabled') + ' data-label="' + esc(label.toLowerCase()) + '">'
      + atlasImg(sheet, cell, 'hi') + '<span>' + esc(label) + '</span>' + ARROW + '</button>';
  };
  const recentRow = (r, i) => '<button class="homeRow" data-recent="' + i + '" title="' + esc(r.label) + '">'
    + (r.icon ? '<i class="hi homePic" style="background-image:url(' + esc(r.icon) + ')"></i>' : atlasImg(r.atlas[0], r.atlas[1], 'hi')) + '<span>' + esc(r.label) + '</span>' + ARROW + '</button>';
  function build() {
    root = document.createElement('div'); root.id = 'homew'; root.className = 'win'; root.hidden = true;
    for (const name of ['hide', 'panel', 'row', 'selected', 'portrait', 'directory-icons']) {
      const path = 'home/' + name + '.png';
      root.style.setProperty('--home-' + name, 'url("' + (window.placerFaces?.[path] || 'textures/' + path) + '")');
    }
    root.innerHTML = '<div class="paneTitle"><div class="equipHeadMark"><strong class="equipTitle">HOME</strong><nav class="equipCrumbs" aria-label="Home location"><span class="equipCrumbHere" title="Home">' + atlasImg('gui/navigation', 'home') + '</span><i>&rsaquo;</i></nav></div>'
      + '<label class="homeSearch">' + atlasImg('gui/build-directory', 'search') + '<input spellcheck="false" placeholder="Search screens" aria-label="Search screens"></label><button data-home="close">Close</button></div>'
      + '<div class="homeCols">'
      + '<section class="homeCol"><strong>PLAYER</strong><button class="homeCard" data-home="equipment" title="Player status" aria-label="Player status"></button>' + COLUMNS[0][1].map(row).join('') + '</section>'
      + '<section class="homeCol"><strong>CREATE</strong>' + COLUMNS[1][1].map(row).join('') + '<strong class="homeSub">' + atlasImg('gui/build-directory', 'recent') + 'RECENT</strong><div class="homeRecent"></div></section>'
      + '<section class="homeCol"><strong>WORLD &amp; SYSTEM</strong>' + COLUMNS[2][1].map(row).join('') + '<strong class="homeSub">CONDITION</strong><div class="homeRings rings"></div></section>'
      + '</div>';
    const glyphs = ['equipment', 'storage', 'tames', 'advancements', 'build', 'model', 'skins', 'painter',
      'blueprints', 'continue', 'saves', 'worlds', 'mods', 'settings'];
    for (const button of root.querySelectorAll('.homeRow[data-home]')) {
      const i = glyphs.indexOf(button.dataset.home);
      if (i >= 0) button.style.setProperty('--glyph-position', (i % 5 * 25) + '% ' + (Math.floor(i / 5) * 50) + '%');
    }
    document.body.appendChild(root);
    ctx.makeWindow(root, () => close(true));
    root.addEventListener('click', e => {
      const r = e.target.closest('[data-recent]');
      if (r) { const made = st.recent[+r.dataset.recent], to = made ? routeOf(made.route) : 'home'; if (to === made?.route) { show(false); st.last = to; st.live = true; ctx.openMade(made); } else if (to !== 'home') go(to); return; }
      const b = e.target.closest('[data-home]'); if (!b || b.disabled) return;
      if (b.dataset.home === 'close' || b.dataset.home === 'continue') { close(true); return; }
      go(b.dataset.home);
    });
    const input = root.querySelector('.homeSearch input');
    input.addEventListener('input', () => { st.q = input.value.trim().toLowerCase(); filter(); });
    // Tab still shuts Home from the search field; every other key is the field's.
    input.addEventListener('keydown', e => { if (!ctx.isTab(e)) e.stopPropagation(); });
  }
  function filter() { for (const b of root.querySelectorAll('.homeCol>.homeRow')) b.hidden = !!st.q && !b.dataset.label.includes(st.q); }
  function draw() {
    const p = ctx.player(), pct = Math.max(0, Math.min(100, p.xp / Math.max(1, p.need) * 100));
    root.querySelector('.homeCard').innerHTML = '<i class="homePortrait"' + (p.picture ? ' style="background-image:url(' + esc(p.picture) + ')"' : '') + '></i><div><b>' + esc(p.name) + '</b><span>' + atlasImg('gui/home-directory', 'player_status') + 'Level ' + p.level + '</span><small>' + atlasImg('gui/home-directory', 'progression') + 'EXP <em>' + Math.floor(p.xp) + ' / ' + p.need + '</em></small><u style="--exp:' + pct + '%"></u></div>';
    root.querySelector('.homeRecent').innerHTML = st.recent.map(recentRow).join('');
    root.querySelector('.homeRings').innerHTML = ctx.condition();
    atlasFill(root); filter();
  }
  // Home shown (true) or shut; shut by a person (back) goes back to the game.
  function show(on) {
    if (!root) build();
    if (on) { ctx.grab(); st.last = 'home'; st.live = false; root.hidden = false; draw(); return true; }
    root.hidden = true; return false;
  }
  function close(back) { show(false); if (back) ctx.release(); }
  // A screen opened from Home or Tab: it becomes the screen Tab reopens, and its page is followed until it shuts.
  function go(key) {
    const open = ctx.routes[key]; if (!open) return false;
    show(false); st.last = key; st.live = true;
    open(); return true;
  }
  return {
    show, close, go, shown: () => !!root && !root.hidden, last: () => st.last,
    // Tab: the last menu screen again, Home if none or if it was Home.
    reopen() { const to = routeOf(st.last); return to === 'home' ? show(true) : go(to); },
    // A screen opened by its own tool (the hammer) is the last one too; E's Storage is not, and stops following.
    opened(key) { if (ctx.routes[key]) { st.last = key; st.live = true; } },
    unfollow() { st.live = false; },
    // The page a followed screen was left on, so Tab brings back that page.
    left(key) { if (st.live && ctx.routes[key]) st.last = key; st.live = false; },
    // Something made or picked in Create (a set, a skin, a block or a structure) heads the recent ones.
    made(entry) {
      if (!entry || !entry.label || !entry.route) return;
      st.recent = [entry, ...st.recent.filter(r => !(r.route === entry.route && r.label === entry.label))].slice(0, RECENT_MOST);
      try { localStorage.setItem(RECENT_KEY, JSON.stringify(st.recent)); } catch (e) {}
      if (root && !root.hidden) draw();
    },
    rows: () => [...ROWS.keys()], routeOf, recent: () => st.recent.map(r => r.label),
    // For the self-test: the recent ones put back as they were.
    keepRecent(list) { st.recent = list ? list.slice() : keptRecent(); try { localStorage.setItem(RECENT_KEY, JSON.stringify(st.recent)); } catch (e) {} },
    recentKept: () => st.recent.slice(),
  };
}
