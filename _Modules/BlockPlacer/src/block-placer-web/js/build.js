// BUILD: the Builder Hammer's catalogue of finished blocks and structures, by owner and category, with the
// selected design and its materials. The Block editor and Blueprinting make what it lists.
import { atlasImg, atlasFill } from './item-atlas.js';

const esc = t => String(t).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');
const ARROW = '<svg class="buildGo" viewBox="0 0 10 16"><path d="M2 2l6 6-6 6"/></svg>';
const OWN_WORD = { stock: 'Stock', mine: 'Mine', hers: 'Hers' };
const icon = e => e.colour ? '<i class="buildPic" style="background-color:' + esc(e.colour) + '"></i>' : '<i class="buildPic" style="background-image:url(' + esc(e.icon || '') + ')"></i>';

// ctx: makeWindow, entries(mode) giving { key, label, icon or colour, cat, own, kind, bar, cost, count, buildable, have },
// creative(), chosen() giving the key built now, choose(entry), hold(entry), drag(el, entry), home(), isTab(e), grab(), release().
export function makeBuild(ctx) {
  const st = { mode: 'blocks', own: 'all', cat: 'All', q: '', pick: null, scroll: 0 };
  let root = null;
  function build() {
    root = document.createElement('div'); root.id = 'buildw'; root.className = 'win'; root.hidden = true;
    root.innerHTML = '<div class="paneTitle mh"><div class="equipHeadMark"><strong class="equipTitle">BUILD</strong><nav class="equipCrumbs" aria-label="Build location">'
      + '<button data-build="home" title="Home" aria-label="Home">' + atlasImg('gui/navigation', 'home') + '</button><i>&rsaquo;</i>'
      + '<span class="equipCrumbHere" title="Build" aria-label="Build">' + atlasImg('gui/home-directory', 'build') + '</span></nav></div>'
      + '<label class="buildSearch mhFind">' + atlasImg('gui/build-directory', 'search') + '<input spellcheck="false" placeholder="Search blocks and structures" aria-label="Search blocks and structures"></label><button data-build="close">Close</button></div>'
      + '<div class="buildBar"><div class="buildModes">'
      + '<button data-mode="blocks">' + atlasImg('gui/build-directory', 'blocks') + '<span>Blocks</span></button>'
      + '<button data-mode="structures">' + atlasImg('gui/build-directory', 'structures') + '<span>Structures</span></button></div>'
      + '<div class="buildOwn">' + ['all', 'mine', 'hers'].map(o => '<button data-own="' + o + '" title="' + (o === 'all' ? 'All' : OWN_WORD[o]) + '">' + atlasImg('gui/build-directory', o) + '<span>' + (o === 'all' ? 'All' : OWN_WORD[o]) + '</span></button>').join('') + '</div>'
      + '<span class="buildCreative" title="Creative">' + atlasImg('gui/build-directory', 'creative') + '<span>Creative</span></span></div>'
      + '<div class="buildCols"><section class="buildCats"><strong>CATEGORIES</strong><div class="buildCatList"></div></section>'
      + '<section class="buildList"><strong class="buildListHead"></strong><div class="buildGrid"></div></section>'
      + '<section class="buildPicked"><strong>SELECTED</strong><div class="buildCard"></div></section></div>';
    document.body.appendChild(root);
    ctx.makeWindow(root, () => close(true));
    root.addEventListener('click', e => {
      const t = e.target.closest('[data-build],[data-mode],[data-own],[data-cat],[data-entry]'); if (!t || t.disabled) return;
      if (t.dataset.build === 'close') { close(true); return; }
      if (t.dataset.build === 'home') { close(false); ctx.home(); return; }
      if (t.dataset.build === 'choose') { choose(); return; }
      if (t.dataset.mode) { st.mode = t.dataset.mode; st.cat = 'All'; st.pick = null; st.scroll = 0; }
      else if (t.dataset.own) { st.own = t.dataset.own; st.cat = 'All'; st.scroll = 0; }
      else if (t.dataset.cat) { st.cat = t.dataset.cat; st.scroll = 0; }
      else if (t.dataset.entry) { st.pick = t.dataset.entry; const e = shown().find(x => x.key === st.pick); if (e) ctx.hold(e); }
      draw();
    });
    root.addEventListener('dblclick', e => { const t = e.target.closest('[data-entry]'); if (t) { st.pick = t.dataset.entry; choose(); } });
    const input = root.querySelector('.buildSearch input');
    input.addEventListener('input', () => { st.q = input.value.trim().toLowerCase(); st.scroll = 0; draw(); });
    // Tab still shuts Build from the search field; every other key is the field's.
    input.addEventListener('keydown', e => { if (!ctx.isTab(e)) e.stopPropagation(); });
    root.querySelector('.buildGrid').addEventListener('scroll', e => { st.scroll = e.target.scrollTop; });
  }
  // What the filters let through: blocks in Survival are only what is carried, under every filter.
  const owned = e => (ctx.creative() || st.mode !== 'blocks' || e.count > 0 || e.have) && (st.own === 'all' || e.own === st.own);
  const shown = () => ctx.entries(st.mode).filter(owned);
  function draw() {
    const all = shown(), cats = ['All', ...new Set(all.map(e => e.cat))];
    if (!cats.includes(st.cat)) st.cat = 'All';
    const list = all.filter(e => (st.cat === 'All' ? !e.only : e.cat === st.cat) && (!st.q || e.label.toLowerCase().includes(st.q)));
    for (const b of root.querySelectorAll('[data-mode]')) b.classList.toggle('on', b.dataset.mode === st.mode);
    for (const b of root.querySelectorAll('[data-own]')) b.classList.toggle('on', b.dataset.own === st.own);
    root.querySelector('.buildCreative').hidden = !ctx.creative();
    root.querySelector('.buildCatList').innerHTML = cats.map(c => {
      const first = c === 'All' ? null : all.find(e => e.cat === c);
      return '<button class="buildCat' + (c === st.cat ? ' on' : '') + '" data-cat="' + esc(c) + '">' + (first ? icon(first) : atlasImg('gui/build-directory', 'all', 'buildPic')) + '<span>' + esc(c) + '</span>' + ARROW + '</button>';
    }).join('');
    root.querySelector('.buildListHead').textContent = (st.cat === 'All' ? 'ALL ' : st.cat.toUpperCase() + ' ') + (st.mode === 'blocks' ? 'BLOCKS' : 'STRUCTURES');
    const chosen = ctx.chosen(), grid = root.querySelector('.buildGrid');
    if (!list.some(e => e.key === st.pick)) st.pick = (list.find(e => e.key === chosen) || list[0] || {}).key || null;
    grid.innerHTML = list.length ? list.map(e => '<button class="buildTile' + (e.key === st.pick ? ' on' : '') + (e.key === chosen ? ' built' : '') + '" data-entry="' + esc(e.key) + '" title="' + esc(e.label) + '">'
      + icon(e) + '<span>' + esc(e.label) + '</span>' + (e.count > 0 && (!ctx.creative() || e.only) ? '<em>' + e.count + '</em>' : '') + '</button>').join('') : '<p class="buildNone">Nothing here</p>';
    for (const el of grid.querySelectorAll('[data-entry]')) { const e = list.find(x => x.key === el.dataset.entry); if (e && e.bar != null) ctx.drag(el, e); }
    grid.scrollTop = st.scroll;
    const e = list.find(x => x.key === st.pick);
    root.querySelector('.buildCard').innerHTML = e ? '<div class="buildCardTop">' + icon(e) + '<div><b>' + esc(e.label) + '</b><span>' + atlasImg('gui/build-directory', e.own === 'stock' ? 'all' : e.own) + esc(OWN_WORD[e.own]) + '</span><span>'
      + atlasImg('gui/build-directory', st.mode) + esc(e.kind) + '</span></div></div>'
      + (e.cost && e.cost.length ? '<ul class="buildCost">' + e.cost.map(([label, pic, n]) => '<li>' + icon({ icon: pic }) + '<span>' + esc(label) + '</span><em>' + n + '</em></li>').join('') + '</ul>' : '')
      + '<button class="buildChoose" data-build="choose"' + (e.buildable ? '' : ' disabled') + '>' + atlasImg('tools/special-magic-utility', 'building_wand') + '<span>' + (e.creature ? 'Place creature' : 'Select for building') + '</span></button>' : '<p class="buildNone">Nothing selected</p>';
    atlasFill(root);
  }
  function choose() {
    const e = shown().find(x => x.key === st.pick); if (!e || !e.buildable) return false;
    const shut = ctx.choose(e); if (shut) close(true); else draw(); return true;
  }
  // Shown (true) or shut; the hammer in Creative lands at Blocks, All.
  function show(on, fromHammer) {
    if (!root) build();
    if (on) {
      if (fromHammer && ctx.creative()) Object.assign(st, { mode: 'blocks', own: 'all', cat: 'All', scroll: 0 });
      ctx.grab(); root.hidden = false; draw(); return true;
    }
    root.hidden = true; return false;
  }
  function close(back) { show(false); if (back) ctx.release(); }
  return {
    show, close, shown: () => !!root && !root.hidden, redraw: () => { if (root && !root.hidden) draw(); },
    // Filters for the self-test and the route: mode, ownership, category, search and the picked entry.
    state: () => Object.assign({}, st),
    set(part) { Object.assign(st, part); if (root) root.querySelector('.buildSearch input').value = st.q; if (root && !root.hidden) draw(); return Object.assign({}, st); },
    tiles: () => root ? [...root.querySelectorAll('.buildTile')].map(el => el.dataset.entry) : [], choose,
  };
}
