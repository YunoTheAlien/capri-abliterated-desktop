// STORAGE owns Equipment, Bag and Tames. The live figure has its own optional CHARACTER window, so opening the bag
// never makes its slots squeeze or slide around a model. Model editor opens the block editor on the figure held in a
// pose: a worn thing or body part picked, painted, and moved or turned from its anchor.
import * as THREE from './shared/three.module.min.js';
import { Painter } from './shared/painter.js';
import { GROW, growSet } from './grow.js';
import { makeGizmo, DEG, RAD } from './gizmo.js';
import { atlasImg, atlasFill, atlasNow } from './item-atlas.js';
import { WEARABLES, wearGrid, wearSkins, slotList, SLOT_ICONS, FIT_POSES, gridPicture } from './wear.js';

const POSE_LABEL = { 'T pose': 'T pose', sit: 'sit', lie: 'lie', aim: 'aim' };
const KEYS = ['hair', 'top', 'bottom', 'shoes'];
const AXES = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
const hexOf = n => '#' + (n & 0xffffff).toString(16).padStart(6, '0');
const itemOfKey = key => String(key).split(':')[0];
const esc = text => String(text).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/"/g, '&quot;');
// The compact body zones are presentation only. Every saved legacy slot remains an ordinary keyed slot underneath,
// including duplicate rings, hand accessories and charms.
// Small filled icons for the stats and the Stats / Compare buttons, coloured by CSS.
const ico = (cls, body) => '<svg class="' + cls + '" viewBox="0 0 24 24">' + body + '</svg>';
// The painted interface pictures for the stats, the Stats / Compare buttons and the condition rings.
const STAT_CELLS = {
  health: ['stats-condition', 'max_health'], armour: ['stats-condition', 'armour'], warmth: ['stats-condition', 'warmth'],
  speed: ['stats-condition', 'speed'], carry: ['stats-condition', 'carry'], ward: ['stats-condition', 'ward'], hunger: ['stats-condition', 'hunger'],
  weight: ['stats-secondary', 'weight'], poison: ['stats-secondary', 'poison_resist'], poison_resist: ['stats-secondary', 'poison_resist'],
  melee: ['stats-secondary', 'melee'], ranged: ['stats-secondary', 'ranged'], magic: ['stats-secondary', 'magic'],
  stamina: ['stats-secondary', 'stamina'], walk: ['stats-secondary', 'walk'], swim: ['stats-secondary', 'swim'], durability: ['stats-secondary', 'durability']
};
const statIcon = (key, cls = 'si') => STAT_CELLS[key] ? atlasImg('gui/' + STAT_CELLS[key][0], STAT_CELLS[key][1], cls) : '';
const viewIcon = key => atlasImg('gui/common-actions', key === 'current' ? 'stats' : 'compare', 'vi');
const STAR = ico('star', '<path d="M12 2.5l2.9 6 6.6.8-4.9 4.5 1.3 6.5L12 17l-5.9 3.3 1.3-6.5L2.5 9.3l6.6-.8z"/>');
const PLAYER_ZONES = [
  ['Appearance', 'Skin', [], true],
  ['Armour', 'Head', ['Head']], ['Armour', 'Chest', ['Body']], ['Armour', 'Back', ['Back']], ['Armour', 'Waist / belt', ['Belt']],
  ['Armour', 'Arms', ['Bracelet']], ['Armour', 'Hands', ['Hands', 'Main hand', 'Off hand', 'Hand accessory']], ['Armour', 'Legs', ['Legs']], ['Armour', 'Feet', ['Feet']],
  ['Trinkets', 'Neck', ['Neck', 'Necklace']], ['Trinkets', 'Ring 1', ['Ring'], false, 0], ['Trinkets', 'Ring 2', ['Ring'], false, 1], ['Trinkets', 'Belt charm', ['Charm']], ['Trinkets', 'Spellbook', ['Spellbook']],
  ['Wearables', 'Head form', ['Head form']], ['Wearables', 'Body form', ['Body form']], ['Wearables', 'Hair', ['Hair']], ['Wearables', 'Ears', ['Head accessory']], ['Wearables', 'Tail', ['Back accessory']], ['Wearables', 'Body feature', ['Body accessory']],
].map(([group, name, takes, skin, slotIndex]) => ({ group, name, takes, skin: !!skin, slotIndex }));
const TAME_ZONES = [
  ['Appearance', 'Skin', [], true],
  ['Armour', 'Head', ['Head']], ['Armour', 'Neck', ['Neck']], ['Armour', 'Body', ['Body']], ['Armour', 'Back', ['Back accessory']],
  ['Armour', 'Front legs', ['Bracelet']], ['Armour', 'Hind legs', ['Legs']], ['Armour', 'Feet', ['Feet']],
  ['Trinkets', 'Collar', ['Necklace']], ['Trinkets', 'Charm', ['Charm']],
  ['Gear', 'Harness', ['Body accessory']], ['Gear', 'Pack', ['Back']], ['Gear', 'Saddle', ['Belt']],
].map(([group, name, takes, skin]) => ({ group, name, takes, skin: !!skin }));
const zoneSlots = zone => {
  const slots = zone && !zone.skin ? slotList().filter(slot => zone.takes.includes(slot.takes)) : [];
  return zone && Number.isInteger(zone.slotIndex) ? slots.filter((slot, index) => index % 2 === zone.slotIndex) : slots;
};

// ctx: scene, canvas, placer, makeWindow, wearer(who) giving { body, key }, figureAt(who) giving { at, yaw } of its
// feet, storeSide(q), bagTake(item), bagGive(item), itemLook(name), slotsOf(who), worn(who, item, on), shown(who),
// released(), toast(text), tips(root), wornBits(who, item), wornBitsOwn(who, item), setWornBits(who, item, bits),
// keepColours(who).
export function makeWearing(ctx) {
  const { placer } = ctx, SETS_KEY = 'placer.equipmentSets.v1', MODEL_SKINS_KEY = 'placer.modelSkins.v1', ITEM_SKINS_KEY = 'placer.itemSkins.v1';
  const st = { who: null, sel: null, zone: 'Skin', compare: null, compareAt: -1, skinPick: '', itemSkinPick: '', equipView: 'current', setName: '', yaw: Math.PI + 0.16, q: '', tab: 'bag', bagPick: '', bagPickAt: '', bagSort: 'kind', bagKind: 'all', bagGrouped: true, source: 'bag', part: '', chest: null, slots: new Map(), charBeforeEdit: false };
  let savedSets = {}, savedSkins = {}, itemSkins = {};
  try { savedSets = JSON.parse(localStorage.getItem(SETS_KEY) || '{}') || {}; } catch (e) { savedSets = {}; }
  try { savedSkins = JSON.parse(localStorage.getItem(MODEL_SKINS_KEY) || '{}') || {}; } catch (e) { savedSkins = {}; }
  try { itemSkins = JSON.parse(localStorage.getItem(ITEM_SKINS_KEY) || '{}') || {}; } catch (e) { itemSkins = {}; }
  let root = null, bagRoot = null, charRoot = null, vr = null, stage = null;
  const zonesNow = () => typeof st.who === 'number' ? TAME_ZONES : PLAYER_ZONES;
  // The view: the figure alone over the window's grid, from a camera circling it.
  const vScene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(30, 1, 0.05, 60);
  vScene.add(new THREE.HemisphereLight(0xffedcf, 0x34271d, 1.55));
  const sun = new THREE.DirectionalLight(0xffd39a, 1.45); sun.position.set(3, 5, 4); vScene.add(sun);
  const rim = new THREE.DirectionalLight(0x8cb7d2, 0.65); rim.position.set(-4, 2, -3); vScene.add(rim);
  const previewFloor = new THREE.Mesh(new THREE.CircleGeometry(0.72, 32), new THREE.MeshBasicMaterial({ color: 0x120d08, transparent: true, opacity: 0.56, depthWrite: false }));
  previewFloor.rotation.x = -Math.PI / 2; vScene.add(previewFloor);

  // ---- STORAGE and CHARACTER ----
  // Each zone's painted picture while nothing is worn there or waiting in the bag: player and tame zones apart.
  const ZONE_GUI = {
    you: { Skin: 'player-equipment-zones/skin', Head: 'player-equipment-zones/head', Chest: 'player-equipment-zones/chest', Back: 'player-equipment-zones/back',
      'Waist / belt': 'player-equipment-zones/waist_belt', Arms: 'player-equipment-zones/arms', Hands: 'player-equipment-zones/hands', Legs: 'player-equipment-zones/legs',
      Feet: 'trinkets-wearables/feet', Neck: 'trinkets-wearables/neck', 'Ring 1': 'trinkets-wearables/ring_1', 'Ring 2': 'trinkets-wearables/ring_2',
      'Belt charm': 'trinkets-wearables/belt_charm', Spellbook: 'trinkets-wearables/spellbook', Hair: 'trinkets-wearables/hair', Ears: 'trinkets-wearables/ears',
      Tail: 'extra-zones-tame-gear/tail', 'Body feature': 'extra-zones-tame-gear/body_feature' },
    tame: { Skin: 'tame-zones-gear/tame_skin', Head: 'tame-zones-gear/tame_head', Neck: 'tame-zones-gear/tame_neck', Body: 'tame-zones-gear/tame_body',
      Back: 'tame-zones-gear/tame_back', 'Front legs': 'tame-zones-gear/front_legs', 'Hind legs': 'tame-zones-gear/hind_legs', Feet: 'tame-zones-gear/tame_feet',
      Collar: 'extra-zones-tame-gear/collar', Charm: 'extra-zones-tame-gear/charm', Harness: 'extra-zones-tame-gear/harness', Pack: 'extra-zones-tame-gear/pack',
      Saddle: 'extra-zones-tame-gear/saddle' },
  };
  let guiRedraw = 0;
  const redrawSoon = () => { if (!guiRedraw) guiRedraw = requestAnimationFrame(() => { guiRedraw = 0; if (root && !root.hidden) draw(); }); };
  const zoneGui = (z, tame) => { const at = ZONE_GUI[tame ? 'tame' : 'you'][z.name]; return at ? atlasNow('gui/' + at.split('/')[0], at.split('/')[1], redrawSoon) : null; };
  const zoneHtml = z => {
    const slot = zoneSlots(z)[0], path = z.skin ? 'M5 6c2-2 4-3 7-3s5 1 7 3l-2 4v9H7v-9zM9 3c0 2 1 3 3 3s3-1 3-3' : slot && SLOT_ICONS[slot.icon];
    return '<button class="equipZone" data-zone="' + esc(z.name) + '"><i class="equipZoneIcon">' + (path ? '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5"><path d="' + path + '"/></svg>' : '')
      + '</i><span>' + esc(z.name) + '</span><b>0</b></button>';
  };
  function build() {
    root = document.createElement('div'); root.id = 'wearw'; root.className = 'win'; root.hidden = true;
    root.innerHTML = '<div class="wt mh"><div class="equipHeadMark storageHeadMark"><span class="tt equipTitle">STORAGE</span><nav class="equipCrumbs" aria-label="Storage location"><button data-a="homeEquipment" title="Home" aria-label="Home">' + atlasImg('gui/navigation', 'home') + '</button><i>&rsaquo;</i><span class="equipCrumbHere" title="Storage" aria-label="Storage">' + atlasImg('gui/navigation', 'storage') + '</span></nav></div><div class="tabs ctabs"><span data-tab="equipment">Equipment</span><span data-tab="bag" class="on">Storage</span><span data-tab="tames">Tames</span></div><label class="bagTopSearch mhFind">' + atlasImg('gui/build-directory', 'search') + '<input data-a="bagSearch" spellcheck="false" placeholder="Search items"></label><select class="bagFilter" data-a="bagFilter"><option>All items</option><option>General</option><option>Materials</option><option>Food</option><option>Tools</option></select><button data-a="character">Show character</button><button data-a="model">Model editor</button><button class="x" aria-label="Close"><svg viewBox="0 0 10 10"><path d="M2 2L8 8M8 2L2 8"/></svg><span>Close</span></button></div>'
      + '<section class="equipBody" data-panel="equipment" hidden><div class="paneTitle mh"><div class="equipHeadMark"><strong class="equipTitle">EQUIPMENT</strong><nav class="equipCrumbs" aria-label="Equipment location"><button class="equipHome" data-a="homeEquipment" title="Home" aria-label="Home">' + atlasImg('gui/navigation', 'home') + '</button><i>&rsaquo;</i><button class="tameCrumb" data-a="crumbTames" title="Tames" aria-label="Tames">' + atlasImg('gui/navigation', 'tames') + '</button><i class="tameCrumb">&rsaquo;</i><span class="tameCrumb equipCrumbHere" data-a="crumbName">' + atlasImg('gui/navigation', 'current_tame') + '</span><span class="youCrumb equipCrumbHere" title="Equipment" aria-label="Equipment">' + atlasImg('gui/navigation', 'equipment') + '</span></nav></div><div class="equipSetBar"><select data-a="set"></select><button data-a="wearSet">Wear set</button><button data-a="saveSet">Save current</button><button data-a="closeEquipment">Close</button></div></div><div class="equipShell">'
      + '<aside class="equipZones"></aside>'
      + '<main class="equipCentre"><div class="equipStats"></div><div class="equipProgress"></div><div class="equipCondition"></div><div class="equipSkins"></div><div class="equipFigure" hidden></div></main>'
      + '<aside class="equipItems"><strong class="equipItemsTitle">SLOT</strong><div class="equipSlotHead"></div><div class="equipCurrent"></div><div class="equipVisibility"><label class="equipShow"><input type="checkbox" checked> <span>Show</span></label></div><h3>AVAILABLE ALTERNATIVES</h3><div class="equipCandidates"></div><div class="equipSelected"></div><div class="equipActions"><button data-eqview="current">Stats</button><button data-eqview="compare">Compare</button></div><p class="equipHint" hidden></p></aside>'
      + '</div><div class="equipFoot">27 saved slots grouped by body area</div></section>'
      + '<section id="bagw" class="bagPane" data-panel="bag"><div class="bagShell"><aside class="bagSources"><strong>CARRIED</strong><div class="bagSourceCards"></div><strong>NEARBY</strong><div class="bagNearby">No nearby storage connected.</div></aside><main class="inv"><div class="bagInvHead"><strong>BACKPACK</strong><label class="bagSort"><span>Sort</span><select data-a="bagSort"><option value="name">Name</option><option value="kind" selected>Kind</option><option value="recent">Recent</option></select></label><button class="bagGroup on" data-a="bagGroup" aria-pressed="true">Grouped</button></div>'
      + '<div class="sl"></div><div class="ft"></div></main><aside class="bagDetail"><div class="bagPicked"></div><section class="bagFacts"><h3>Stats</h3><div class="bagStats"></div></section><section class="bagHarvest" hidden></section><section class="bagUses" hidden><h3>Used in</h3><ul></ul></section></aside></div></section>'
      + '<div id="tamesBody" class="tamesBody" data-panel="tames" hidden><div class="paneTitle tamesTitle mh"><div class="equipHeadMark"><strong class="equipTitle">TAMES</strong><nav class="equipCrumbs" aria-label="Tames location"><button class="equipHome" data-a="homeEquipment" title="Home" aria-label="Home">' + atlasImg('gui/navigation', 'home') + '</button><i>&rsaquo;</i><span class="equipCrumbHere" title="Tames" aria-label="Tames">' + atlasImg('gui/navigation', 'tames') + '</span></nav></div><label class="tameSearch mhFind">' + atlasImg('gui/build-directory', 'search') + '<input id="tameSearch" spellcheck="false" placeholder="Search tames"></label><select id="tameSort"><option value="near">Closest first</option><option value="name">Name</option><option value="kind">Kind</option></select><button data-a="closeEquipment">Close</button></div><div id="tameList"></div></div>';
    document.body.appendChild(root);
    charRoot = document.createElement('div'); charRoot.id = 'charw'; charRoot.className = 'win'; charRoot.hidden = true;
    const callout = (label, zone) => '<button class="charCallout" data-charzone="' + zone + '"><span>' + label + '</span><i></i></button>';
    charRoot.innerHTML = '<div class="wt"><span class="tt">CHARACTER</span><button class="x"><svg viewBox="0 0 10 10"><path d="M2 2L8 8M8 2L2 8"/></svg></button></div><div class="modelBody"><div class="characterStage">'
      + '<div class="charCallouts left">' + callout('Head', 'Head') + callout('Arms', 'Arms') + callout('Hands', 'Hands') + callout('Legs', 'Legs') + '</div>'
      + '<div class="wv"><canvas></canvas></div>'
      + '<div class="charCallouts right">' + callout('Chest', 'Chest') + callout('Back', 'Back') + callout('Waist', 'Waist / belt') + callout('Feet', 'Feet') + '</div>'
      + '</div></div>';
    document.body.appendChild(charRoot); stage = charRoot.querySelector('.characterStage');
    bagRoot = root.querySelector('#bagw');
    new ResizeObserver(fitGroupRows).observe(bagRoot.querySelector('.sl'));
    boxFromOld(); ctx.makeWindow(root, () => open(null), 'placer.wearBox'); root.querySelector('.x').onclick = () => open(null); if (ctx.tips) ctx.tips(root);
    ctx.makeWindow(charRoot, () => showCharacter(false)); charRoot.querySelector('.x').onclick = () => showCharacter(false); if (ctx.tips) ctx.tips(charRoot);
    vr = new THREE.WebGLRenderer({ canvas: charRoot.querySelector('.wv canvas'), alpha: true, antialias: true });
    root.querySelector('[data-a="bagSearch"]').oninput = e => { st.q = e.target.value.trim().toLowerCase(); draw(); };
    // A pick hands the keys back, so Q and the rest work again at once.
    root.querySelector('[data-a="bagFilter"]').onchange = e => { st.bagKind = e.target.value.toLowerCase().replace(' items', ''); e.target.blur(); draw(); };
    root.querySelector('[data-a="bagSort"]').onchange = e => { st.bagSort = e.target.value; e.target.blur(); draw(); };
    root.addEventListener('click', e => {
      const tab = e.target.closest('.ctabs [data-tab]'); if (tab) { showTab(tab.dataset.tab); return; }
      const zone = e.target.closest('[data-zone]'), slot = e.target.closest('[data-eqslot]'), item = e.target.closest('[data-eqitem]'), modelSkin = e.target.closest('[data-modelskin]'), itemSkin = e.target.closest('[data-itemskin]'), itemBase = e.target.closest('[data-itembase]');
      if (zone) { st.zone = zone.dataset.zone; st.sel = (zoneSlots(zonesNow().find(z => z.name === st.zone))[0] || {}).key || null; st.compare = null; st.compareAt = -1; st.skinPick = ''; st.itemSkinPick = ''; draw(); return; }
      if (slot) { st.sel = slot.dataset.eqslot; st.compare = null; st.compareAt = -1; draw(); return; }
      if (item) { st.compare = item.dataset.eqitem; st.compareAt = Number(item.dataset.eqindex); draw(); return; }
      if (modelSkin) { useModelSkin(modelSkin.dataset.modelskin); return; }
      if (itemSkin) { useItemSkin(st.sel && st.slots.get(st.sel), itemSkin.dataset.itemskin); return; }
      if (itemBase) { useItemBase(st.sel && st.slots.get(st.sel)); return; }
      const bagItem = e.target.closest('#bagw [data-item]');
      if (bagItem) { st.bagPick = bagItem.dataset.item || ''; st.bagPickAt = bagItem.dataset.at || ''; draw(); return; }
      const move = e.target.closest('[data-move-stack]');
      if (move) {
        const cell = bagRoot.querySelector('.g6 .pick[data-item]');
        if (cell) transferTo(move.closest('.bagSourceCard'),cell.dataset.item,Number(cell.dataset.n));
        return;
      }
      // A Nearby chest card shows that chest's things in the middle; a Carried card, the bag's.
      const chestCard = e.target.closest('#bagw .bagNearby [data-chest]'), carried = e.target.closest('#bagw .bagSourceCards .bagSourceCard');
      if (chestCard) { st.source = st.chest = chestCard.dataset.chest; st.bagPick = ''; draw(); return; }
      if (carried) { st.part = carried.dataset.part; st.source = 'bag'; st.bagPick = ''; draw(); return; }
      const b = e.target.closest('button');
      if (!b) return;
      if (b.dataset.a === 'bagGroup') { st.bagGrouped = !st.bagGrouped; draw(); return; }
      if (b.dataset.eqview) { if (b.dataset.eqview === 'compare' && !st.compare) { ctx.toast('Choose an item to compare'); return; } st.equipView = st.equipView === b.dataset.eqview ? 'figure' : b.dataset.eqview; draw(); return; }
      if (b.dataset.a === 'homeEquipment') { if (ctx.home) { ctx.home(); open(null); } else if (typeof st.who === 'number') open('you', 'bag'); else showTab('bag'); return; }
      if (b.dataset.a === 'crumbTames') { open('you', 'tames'); return; }
      if (b.dataset.a === 'wearSet') { wearSet(); return; }
      if (b.dataset.a === 'saveSet') { saveSet(); return; }
      if (b.dataset.a === 'saveModelSkin') { saveModelSkin(); return; }
      if (b.dataset.a === 'saveItemSkin') { saveItemSkin(st.sel && st.slots.get(st.sel)); return; }
      if (b.dataset.a === 'editItemSkin') { editItemSkin(st.sel && st.slots.get(st.sel)); return; }
      if (b.dataset.a === 'editModelSkin') { edOpen(st.who, null); return; }
      if (b.dataset.a === 'closeEquipment') { open(null); return; }
      if (b.dataset.a === 'character') showCharacter(charRoot.hidden);
      // One Model editor (Edit and it were the same screen): the selected slot's worn thing picked, else nothing.
      if (b.dataset.a === 'model') edOpen(st.who, st.sel ? st.slots.get(st.sel) : null);
    });
    root.querySelector('[data-a=set]').addEventListener('change', e => { st.setName = e.target.value; draw(); });
    root.addEventListener('dblclick', e => {
      // Storage: a chest's stack goes to the bag; a bag stack goes to the chest last opened, while one is near.
      const cell = e.target.closest('#bagw [data-item]');
      if (cell) { moveCell(cell.dataset.src, cell.dataset.chest, cell.dataset.item, Number(cell.dataset.n) || 1); return; }
      const modelSkin = e.target.closest('[data-modelskin]'), itemSkin = e.target.closest('[data-itemskin]');
      if (modelSkin) { useModelSkin(modelSkin.dataset.modelskin); return; }
      if (itemSkin) { useItemSkin(st.sel && st.slots.get(st.sel), itemSkin.dataset.itemskin); return; }
      const item = e.target.closest('[data-eqitem]'), worn = e.target.closest('[data-eqslot],.equipCurrent');
      if (item && item.dataset.source === 'worn') { takeOff(st.sel); st.compare = null; st.compareAt = -1; draw(); }
      else if (item && st.sel) { put(st.sel, item.dataset.eqitem, item.dataset.source); st.compare = null; st.compareAt = -1; if (st.equipView === 'compare') st.equipView = 'current'; draw(); }
      else if (worn && st.sel && st.slots.get(st.sel)) { takeOff(st.sel); draw(); }
    });
    root.querySelector('.equipShow input').addEventListener('change', e => { if (st.sel) ctx.slotShown(st.who, st.sel, e.target.checked); draw(); });
    // Dragged: a thing from BAG onto the slot that takes it; a worn thing back onto BAG.
    const drag = { item: null, slot: null, n: 0, src: null, chest: null };
    for (const r of [root]) {
      r.addEventListener('dragstart', e => { const t = e.target.closest('[data-item], [data-slot]'); if (!t) return; drag.item = t.dataset.item || null; drag.slot = t.dataset.slot || null; drag.n = Number(t.dataset.n) || 0; drag.src = t.dataset.src || null; drag.chest = t.dataset.chest || null; if (ctx.barOffer) ctx.barOffer(drag.item, drag.src, drag.chest, drag.n); e.dataTransfer.setData('text/plain', 'wear'); e.dataTransfer.effectAllowed = 'move'; });
      r.addEventListener('dragover', e => { if (cardDrop(e.target)) { e.preventDefault(); return; } const s = e.target.closest('[data-slot]'); if ((drag.item && s && takes(s.dataset.slot, drag.item)) || (drag.slot && e.target.closest('#bagw'))) e.preventDefault(); });
      r.addEventListener('drop', e => {
        e.preventDefault(); const s = e.target.closest('[data-slot]'), card = cardDrop(e.target);
        if (card) transferTo(card,drag.item,drag.n || 1);
        else if (drag.item && s) put(s.dataset.slot, drag.item, drag.src === 'chest' ? 'chest' : 'bag'); else if (drag.slot && e.target.closest('#bagw')) takeOff(drag.slot);
        drag.item = drag.slot = null; draw();
      });
      r.addEventListener('dragend', () => { drag.item = drag.slot = null; if (ctx.barOffer) ctx.barOffer(null); });
    }
    // A thing dragged off both windows (not onto empty space in one) is thrown, its cell's own count.
    document.addEventListener('dragover', e => { if (drag.item && drag.src !== 'chest' && ctx.offWindows && ctx.offWindows(e.target)) e.preventDefault(); });
    document.addEventListener('drop', e => { if (e.defaultPrevented || !drag.item || drag.src === 'chest' || !ctx.offWindows || !ctx.offWindows(e.target)) return; e.preventDefault(); ctx.throwOut(drag.item, drag.n); drag.item = drag.slot = null; draw(); });
    // A drag across the separate character view swivels the camera round the figure.
    charRoot.querySelector('.wv').addEventListener('mousedown', e => {
      if (e.button !== 0) return; e.preventDefault();
      const x0 = e.clientX, y0 = st.yaw, move = ev => { st.yaw = y0 + (ev.clientX - x0) * 0.012; }, up = () => { removeEventListener('mousemove', move); removeEventListener('mouseup', up); };
      addEventListener('mousemove', move); addEventListener('mouseup', up);
    });
    root.addEventListener('click', e => {
      const pick = e.target.closest('.equipFigure [data-charzone]'); if (!pick) return;
      const zone = zonesNow().find(z => z.name === pick.dataset.charzone); if (!zone) return;
      st.zone = zone.name; st.sel = (zoneSlots(zone)[0] || {}).key || null; st.compare = null; st.compareAt = -1; draw();
    });
    charRoot.addEventListener('click', e => {
      const pick = e.target.closest('[data-charzone]'); if (!pick) return;
      const zone = zonesNow().find(z => z.name === pick.dataset.charzone); if (!zone) return;
      st.zone = zone.name; st.sel = (zoneSlots(zone)[0] || {}).key || null; st.compare = null; st.compareAt = -1; draw();
    });
  }
  // One hand size and place for the three pages; a box saved under the old Storage key is taken over once.
  function boxFromOld() {
    try {
      const old = localStorage.getItem('placer.storageBox');
      if (old && !localStorage.getItem('placer.wearBox')) localStorage.setItem('placer.wearBox', old);
      for (const k of ['placer.storageBox', 'placer.equipmentBox', 'placer.tamesBox']) localStorage.removeItem(k);
    } catch (e) {}
  }
  function showTab(name) {
    if (!root) build();
    st.tab = name === 'tames' && st.who !== 'you' ? 'equipment' : ['equipment', 'bag', 'tames'].includes(name) ? name : 'bag';
    root.classList.toggle('equipmentMode', st.tab === 'equipment');
    root.classList.toggle('storageMode', st.tab === 'bag');
    root.classList.toggle('tamesMode', st.tab === 'tames');
    for (const t of root.querySelectorAll('.ctabs [data-tab]')) t.classList.toggle('on', t.dataset.tab === st.tab);
    for (const panel of root.querySelectorAll('[data-panel]')) panel.hidden = panel.dataset.panel !== st.tab;
    if (ctx.tabChanged) ctx.tabChanged(st.tab);
    draw();
    return st.tab;
  }
  function syncPreviewButtons(show) {
    for (const button of root.querySelectorAll('[data-a="character"]')) {
      const tame = typeof st.who === 'number';
      button.classList.toggle('on', show);
      button.setAttribute('aria-pressed', show ? 'true' : 'false');
      button.textContent = (show ? 'Hide ' : 'Show ') + (tame ? 'tame' : 'character');
    }
  }
  function showCharacter(on) {
    if (!root) build();
    // In Equipment the figure takes the centre pane in place of the stats; the window is for the other tabs.
    if (st.tab === 'equipment' && st.who && !root.hidden) { st.equipView = on ? 'figure' : 'current'; charRoot.hidden = true; draw(); return !!on; }
    const show = !!on && !!st.who && !root.hidden;
    charRoot.hidden = !show;
    syncPreviewButtons(show);
    if (show) render();
    return show;
  }
  const takes = (slotKey, item) => { const w = WEARABLES[item], s = slotList().find(x => x.key === slotKey); return !!w && !!s && w.slot === s.takes; };

  // ---- saved equipment sets ----
  // Presets are app-level conveniences, not a second inventory. Wearing one reuses current pieces first and takes the
  // remaining pieces from the bag; the whole change is checked before any item moves.
  const setProfile = () => String(ctx.setProfile ? ctx.setProfile(st.who) : st.who || 'character');
  const setsFor = () => Array.isArray(savedSets[setProfile()]) ? savedSets[setProfile()] : [];
  function keepSets() { try { localStorage.setItem(SETS_KEY, JSON.stringify(savedSets)); } catch (e) {} }
  function saveSet() {
    if (!st.who) return false;
    let name = String(st.setName || '').trim();
    if (!name) {
      const suggested = 'Set ' + (setsFor().length + 1), answer = typeof prompt === 'function' ? prompt('Name this equipment set', suggested) : suggested;
      if (answer == null || !String(answer).trim()) return false;
      name = String(answer).trim().slice(0, 30);
    }
    const list = setsFor().slice(), record = { name, slots: [...st.slots], shown: [...st.slots.keys()].map(slot => [slot, ctx.slotShown(st.who, slot)]) }, at = list.findIndex(set => set.name.toLowerCase() === name.toLowerCase());
    if (at < 0) list.push(record); else list[at] = record;
    savedSets[setProfile()] = list; st.setName = name; keepSets(); ctx.toast('Saved ' + name);
    if (ctx.made && st.who === 'you') ctx.made({ label: name, atlas: ['gui/common-actions', 'wear_set'], route: 'equipment' });
    draw(); return true;
  }
  function wearSet() {
    const set = setsFor().find(one => one.name === st.setName); if (!set) { ctx.toast('Choose a set'); return false; }
    const wanted = new Map((Array.isArray(set.slots) ? set.slots : []).filter(([slot, item]) => takes(slot, item))), shown = new Map(Array.isArray(set.shown) ? set.shown : []), changed = [...new Set([...st.slots.keys(), ...wanted.keys()])].filter(slot => st.slots.get(slot) !== wanted.get(slot));
    const removed = changed.filter(slot => st.slots.has(slot)).map(slot => [slot, st.slots.get(slot)]), pool = new Map();
    for (const [, item] of removed) pool.set(item, (pool.get(item) || 0) + 1);
    const targets = changed.filter(slot => wanted.has(slot)).map(slot => [slot, wanted.get(slot)]), bagNeed = [];
    for (const [, item] of targets) { const n = pool.get(item) || 0; if (n) pool.set(item, n - 1); else bagNeed.push(item); }
    const stow = []; for (const [item, n] of pool) for (let i = 0; i < n; i++) stow.push(item);
    const check = ctx.equipmentSetCheck ? ctx.equipmentSetCheck(bagNeed, stow) : { ok: bagNeed.every(item => (ctx.bagItems ? ctx.bagItems() : []).includes(item)) };
    if (!check.ok) { ctx.toast(check.reason || 'Set items are not in the bag'); return false; }
    const taken = []; for (const item of bagNeed) { if (!ctx.bagTake(item)) { for (const back of taken) ctx.bagGive(back); ctx.toast('Set items changed'); return false; } taken.push(item); }
    const beforeShown = new Map(removed.map(([slot]) => [slot, ctx.slotShown(st.who, slot)]));
    for (const [slot, item] of removed) { placer.unwear(st.who, item); st.slots.delete(slot); ctx.worn(st.who, item, false); }
    const putOn = [];
    for (const [slot, item] of targets) {
      if (!placer.wear(st.who, item)) {
        for (const [putSlot, putItem] of putOn) { placer.unwear(st.who, putItem); st.slots.delete(putSlot); ctx.worn(st.who, putItem, false); }
        for (const itemBack of taken) ctx.bagGive(itemBack);
        for (const [oldSlot, oldItem] of removed) if (placer.wear(st.who, oldItem)) { st.slots.set(oldSlot, oldItem); ctx.slotShown(st.who, oldSlot, beforeShown.get(oldSlot)); ctx.worn(st.who, oldItem, true); }
        ctx.toast('That set does not fit'); draw(); return false;
      }
      st.slots.set(slot, item); ctx.slotShown(st.who, slot, shown.get(slot) !== false); ctx.worn(st.who, item, true); putOn.push([slot, item]);
    }
    for (const item of stow) ctx.bagGive(item);
    st.compare = null; st.compareAt = -1; ctx.toast('Wearing ' + set.name); draw(); return true;
  }

  // ---- saved model and item skins ----
  // A model skin is the body itself. Equipment skins are a different library keyed by an explicit compatible layout;
  // neither one carries item stats or silently equips gear.
  const modelSkinsFor = () => Array.isArray(savedSkins[setProfile()]) ? savedSkins[setProfile()] : [];
  const familyOf = item => item && WEARABLES[item] ? (WEARABLES[item].skinFamily || 'item:' + item) : '';
  const savedItemSkinsFor = item => { const list = itemSkins[familyOf(item)]; return Array.isArray(list) ? list : []; };
  const stockItemSkinsFor = item => wearSkins(item).map(skin => ({ name: skin.name, family: familyOf(item), bits: Array.from(skin.bits), icon: bitsIcon(skin.bits), stock: true }));
  const itemSkinsFor = item => stockItemSkinsFor(item).concat(savedItemSkinsFor(item));
  const cloneData = value => JSON.parse(JSON.stringify(value));
  function keepModelSkins() { try { localStorage.setItem(MODEL_SKINS_KEY, JSON.stringify(savedSkins)); return true; } catch (e) { ctx.toast('Skin library is full'); return false; } }
  function keepItemSkins() { try { localStorage.setItem(ITEM_SKINS_KEY, JSON.stringify(itemSkins)); return true; } catch (e) { ctx.toast('Skin library is full'); return false; } }
  function askedName(question, suggested) {
    const answer = typeof prompt === 'function' ? prompt(question, suggested) : suggested;
    return answer == null ? '' : String(answer).trim().slice(0, 30);
  }
  function saveModelSkin() {
    const now = ctx.lookOf && ctx.lookOf(st.who); if (!now) return false;
    const list = modelSkinsFor().slice(), name = askedName('Name this model skin', 'Skin ' + (list.length + 1)); if (!name) return false;
    // Worn-item paint and offsets belong to their own item-skin library, so only body appearance is copied here.
    const record = { name, look: cloneData({ colours: now.colours || {}, leans: now.leans || [], parts: now.parts || [] }), at: Date.now() }, found = list.findIndex(one => one.name.toLowerCase() === name.toLowerCase());
    if (found < 0) list.push(record); else list[found] = record;
    savedSkins[setProfile()] = list; if (!keepModelSkins()) return false;
    if (ctx.made && st.who === 'you') ctx.made({ label: name, atlas: ['gui/home-directory', 'skin_library'], route: 'skins' });
    st.skinPick = name; ctx.toast('Saved ' + name); draw(); return true;
  }
  function useModelSkin(name) {
    const skin = modelSkinsFor().find(one => one.name === name), now = ctx.lookOf && ctx.lookOf(st.who); if (!skin || !now || !ctx.lookSet) return false;
    const look = Object.assign({}, now, cloneData(skin.look || {}));
    if (!ctx.lookSet(st.who, look)) return false;
    st.skinPick = name; ctx.toast('Showing ' + name); draw(); return true;
  }
  // A small front projection of a 16-cube item skin for its library tile.
  function bitsIcon(bits) { return gridPicture(bits); }
  function itemSkinRecord(item, name, bits) { return { name, family: familyOf(item), bits: Array.from(bits), icon: bitsIcon(bits), at: Date.now() }; }
  function saveItemSkin(item, overwrite, bitsOverride) {
    const family = familyOf(item), bits = bitsOverride || (item && ctx.wornBits ? ctx.wornBits(st.who, item) : null); if (!family || !bits) return false;
    const list = savedItemSkinsFor(item).slice(), existing = overwrite && st.itemSkinPick ? list.findIndex(one => one.name === st.itemSkinPick) : -1;
    const name = existing >= 0 ? list[existing].name : askedName('Name this item skin', 'Skin ' + (list.length + 1)); if (!name) return false;
    const record = itemSkinRecord(item, name, bits), same = existing >= 0 ? existing : list.findIndex(one => one.name.toLowerCase() === name.toLowerCase());
    if (same < 0) list.push(record); else list[same] = record;
    itemSkins[family] = list; if (!keepItemSkins()) return false;
    if (ctx.made) ctx.made({ label: name, icon: record.icon || '', atlas: ['gui/home-directory', 'skin_library'], route: 'skins', who: st.who, slot: st.sel });
    st.itemSkinPick = name; ctx.toast((existing >= 0 ? 'Overwrote ' : 'Saved ') + name); draw(); return true;
  }
  function useItemSkin(item, name) {
    const skin = itemSkinsFor(item).find(one => one.name === name); if (!skin || !ctx.setWornBits || !ctx.setWornBits(st.who, item, skin.bits)) return false;
    st.itemSkinPick = name; ctx.toast('Showing ' + name); draw(); return true;
  }
  function useItemBase(item) {
    if (!item || !ctx.setWornBits || !ctx.setWornBits(st.who, item, null)) return false;
    st.itemSkinPick = ''; ctx.toast('Showing base ' + ((WEARABLES[item] || {}).label || 'item')); draw(); return true;
  }
  function editItemSkin(item) {
    if (!item || !edOpen(st.who, item)) return false;
    ed.skinEdit = { item, family: familyOf(item), name: st.itemSkinPick || '' };
    edDraw(); return true;
  }
  function saveEditedItemSkin(overwrite) {
    if (!ed.skinEdit) return false;
    const item = ed.skinEdit.item, bits = ed.swap && ed.swap.item === item ? Uint32Array.from(ed.P.bits) : ctx.wornBits(ed.who, item);
    if (!saveItemSkin(item, overwrite, bits)) return false;
    if (ctx.keepColours) ctx.keepColours(ed.who);
    edLeave(true, true); return true;
  }

  // ---- what is worn, slot by slot ----
  function put(slotKey, item, from) {
    const fromChest = from === 'chest' && ctx.chestTake;
    if (!takes(slotKey, item) || !(fromChest ? ctx.chestTake(item) : ctx.bagTake(item))) return false;
    // What comes off goes to the bag, else back to the chest the new one left; with room in neither nothing changes.
    const old = st.slots.get(slotKey), oldTo = !old ? null : !ctx.bagCanTake || ctx.bagCanTake(old) ? 'bag' : fromChest ? 'chest' : null;
    if (old && !oldTo) { if (fromChest) ctx.chestGive(item); else ctx.bagGive(item); ctx.toast('Bag is full'); return false; }
    if (old) { placer.unwear(st.who, old); ctx.slotsOf(st.who).delete(slotKey); ctx.worn(st.who, old, false); }
    if (!placer.wear(st.who, item)) {
      if (fromChest) ctx.chestGive(item); else ctx.bagGive(item);
      if (old && placer.wear(st.who, old)) { ctx.slotsOf(st.who).set(slotKey, old); ctx.worn(st.who, old, true); }
      ctx.toast('Does not fit'); return false;
    }
    ctx.slotsOf(st.who).set(slotKey, item); ctx.slotShown(st.who, slotKey, true); ctx.worn(st.who, item, true);
    if (oldTo === 'chest') ctx.chestGive(old); else if (old) ctx.bagGive(old);
    return true;
  }
  // A drop target for a stack: a Carried card takes a chest's, a Nearby chest card the bag's.
  function cardDrop(target) {
    if (!drag.item) return null;
    const chest = target.closest('#bagw .bagNearby [data-chest]'), carried = target.closest('#bagw .bagSourceCards [data-part]');
    return chest || carried;
  }
  function transferTo(card,item,n) {
    const source = st.source === 'bag' ? {part:st.part} : {chest:st.source};
    const message = ctx.transferStack(item,n,source,card.dataset);
    if (message) ctx.toast(message);
    draw();
  }
  function moveCell(src, key, item, n, into) {
    if (!ctx.chestMove || !item) return 0;
    const near = ctx.nearby ? ctx.nearby() : [], to = into || (near.some(c => c.key === st.chest) ? st.chest : near[0] && near[0].key);
    const moved = src === 'chest' && key ? ctx.chestMove(key, item, n, true) : src === 'bag' && to ? ctx.chestMove(to, item, n, false) : 0;
    if (!moved && (src === 'chest' || to)) ctx.toast(src === 'chest' ? 'Bag is full' : 'Chest is full');
    draw(); return moved;
  }
  function takeOff(slotKey) {
    const item = st.slots.get(slotKey); if (!item) return false;
    if (ctx.bagCanTake && !ctx.bagCanTake(item)) { ctx.toast('Bag is full'); return false; }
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
    if (!root || (root.hidden && charRoot.hidden)) return;
    if (!ctx.figureAt(st.who)) open(null);
  }
  function renderOne(c, renderer) {
    const f = ctx.figureAt(st.who), w = ctx.wearer(st.who);
    if (!f || !w) return;
    const wd = c.clientWidth, ht = c.clientHeight; if (wd < 2 || ht < 2) return;
    const pr = devicePixelRatio || 1;
    if (c.width !== Math.round(wd * pr) || c.height !== Math.round(ht * pr)) { renderer.setPixelRatio(pr); renderer.setSize(wd, ht, false); }
    cam.aspect = wd / ht; cam.updateProjectionMatrix();
    let mid = f.at.clone(); mid.y += 0.92; const yaw = f.yaw + st.yaw; let distance = wd / ht < 0.72 ? 4.15 : 3.85;
    // A tame is framed by its own bounds; the player keeps the fixed standing frame.
    if (typeof st.who === 'number') { const box = new THREE.Box3().setFromObject(w.body.root), size = box.getSize(new THREE.Vector3()); if (!box.isEmpty()) { mid = box.getCenter(new THREE.Vector3()); distance = Math.max(1.6, Math.max(size.x, size.y, size.z) * 2.7); } }
    previewFloor.position.set(f.at.x, f.at.y + 0.008, f.at.z);
    cam.position.set(mid.x + Math.sin(yaw) * distance, mid.y + 0.18, mid.z + Math.cos(yaw) * distance); cam.lookAt(mid);
    lend(w.body, vScene, () => renderer.render(vScene, cam));
  }
  function render() {
    if (!charRoot) return;
    const inPane = root && !root.hidden && stage.parentNode === root.querySelector('.equipFigure') && !stage.parentNode.hidden;
    if (!charRoot.hidden || inPane) renderOne(stage.querySelector('.wv canvas'), vr);
  }
  // The one figure stage moves between the Character window and the Equipment centre pane.
  function placeStage() {
    if (!root || !charRoot) return;
    const pane = root.querySelector('.equipFigure'), figure = st.tab === 'equipment' && st.equipView === 'figure' && !!st.who;
    pane.hidden = !figure;
    for (const el of root.querySelectorAll('.equipStats,.equipProgress,.equipCondition,.equipSkins')) el.classList.toggle('figureHidden', figure);
    const home = figure ? pane : charRoot.querySelector('.modelBody');
    if (stage.parentNode !== home) home.appendChild(stage);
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
  const statsOf = item => Object.assign({ armour: 0, health: 0, carry: 0 }, (WEARABLES[item] || {}).stats || {}, WEARABLES[item] && WEARABLES[item].carries ? { carry: WEARABLES[item].carries } : {});
  // The selected item's card names its base material, from its painted family; its stats stand in the centre table.
  const MATERIALS = { 'padded-cloth': 'Padded cloth', 'light-leather-fur': 'Leather and fur', leather: 'Leather', 'reinforced-studded-leather': 'Studded leather',
    'heavy-hardened-leather': 'Hardened leather', copper: 'Copper', iron: 'Iron', gold: 'Gold', diamond: 'Diamond' };
  const materialOf = item => { const w = WEARABLES[item]; return w && w.atlas ? MATERIALS[w.atlas[0]] || '' : ''; };
  const TOTAL_STAT_KEYS = ['health', 'armour', 'warmth', 'speed', 'carry', 'ward', 'weight', 'poison', 'melee'];
  function totalStats(replaceSlot, replaceItem) {
    const out = Object.fromEntries(TOTAL_STAT_KEYS.map(key => [key, 0]));
    for (const [slot, item] of st.slots) {
      const v = statsOf(slot === replaceSlot && replaceItem ? replaceItem : item);
      for (const k of Object.keys(out)) out[k] += v[k] || 0;
    }
    if (replaceSlot && replaceItem && !st.slots.has(replaceSlot)) for (const [k, v] of Object.entries(statsOf(replaceItem))) out[k] += v || 0;
    return out;
  }
  const itemPicture = item => { const L = item && ctx.itemLook(item); return L && L.icon ? ' style="background-image:url(' + esc(L.icon) + ')"' : ''; };
  const skinPicture = skin => skin && skin.icon ? ' style="background-image:url(' + esc(skin.icon) + ')"' : '';
  function drawItemSkinLibrary(item, zone, editable) {
    const box = root.querySelector('.equipSkins');
    box.hidden = false;
    if (zone.skin) {
      const skins = modelSkinsFor();
      box.innerHTML = '<strong>SKINS &middot; CHARACTER</strong><div class="skinShelf">'
        + '<button class="skinTile current on"><i class="modelSkinThumb"></i><span>Current</span></button>'
        + skins.map(skin => '<button class="skinTile' + (skin.name === st.skinPick ? ' on' : '') + '" data-modelskin="' + esc(skin.name) + '"><i class="modelSkinThumb"></i><span>' + esc(skin.name) + '</span></button>').join('')
        + '<div class="skinButtons"><button data-a="editModelSkin">' + atlasImg('gui/common-actions', 'edit') + 'Edit</button><button data-a="saveModelSkin">Save skin</button></div></div>';
      return;
    }
    if (!item) {
      const label = (zone.group === 'Armour' ? zone.name + ' armour' : zone.name).toUpperCase();
      box.innerHTML = '<strong>SKINS &middot; ' + esc(label) + '</strong><div class="skinShelf"><button class="skinTile current" disabled><i></i><span>Base item</span></button><p class="skinEmpty">Nothing worn</p></div>';
      return;
    }
    const skins = itemSkinsFor(item), liveIcon = bitsIcon(editable ? ctx.wornBits(st.who, item) : wearGrid(item)), baseIcon = bitsIcon(wearGrid(item)), label = (zone.group === 'Armour' ? zone.name + ' armour' : zone.name).toUpperCase(), disabled = editable ? '' : ' disabled';
    box.innerHTML = '<strong>SKINS &middot; ' + esc(label) + '</strong><div class="skinShelf">'
      + '<button class="skinTile current"><i' + (liveIcon ? skinPicture({ icon: liveIcon }) : itemPicture(item)) + '></i><span>' + (editable ? 'Current' : 'Preview') + '</span></button>'
      + '<button class="skinTile' + (!st.itemSkinPick ? ' on' : '') + '" data-itembase' + disabled + '><i' + skinPicture({ icon: baseIcon }) + '></i><span>Base</span></button>'
      + skins.map(skin => '<button class="skinTile' + (skin.name === st.itemSkinPick ? ' on' : '') + '" data-itemskin="' + esc(skin.name) + '"' + disabled + '><i' + skinPicture(skin) + '></i><span>' + esc(skin.name) + '</span></button>').join('')
      + '<div class="skinButtons"><button data-a="editItemSkin"' + disabled + '>' + atlasImg('gui/common-actions', 'edit') + 'Edit</button><button data-a="saveItemSkin"' + disabled + '>Save skin</button></div></div>';
  }
  const CALLOUTS = {
    you: [['Head', 'Head'], ['Arms', 'Arms'], ['Hands', 'Hands'], ['Legs', 'Legs'], ['Chest', 'Chest'], ['Back', 'Back'], ['Waist', 'Waist / belt'], ['Feet', 'Feet']],
    tame: [['Head', 'Head'], ['Neck', 'Neck'], ['Front legs', 'Front legs'], ['Hind legs', 'Hind legs'], ['Body', 'Body'], ['Back', 'Back'], ['Saddle', 'Saddle'], ['Feet', 'Feet']],
  };
  function drawCharacterCallouts() {
    if (!charRoot) return;
    const fallback = { Head: 'Hair' }, list = CALLOUTS[typeof st.who === 'number' ? 'tame' : 'you'];
    stage.querySelectorAll('[data-charzone]').forEach((button, i) => { button.dataset.charzone = list[i][1]; button.querySelector('span').textContent = list[i][0]; button.classList.toggle('on', list[i][1] === st.zone); });
    for (const button of stage.querySelectorAll('[data-charzone]')) {
      let zone = zonesNow().find(z => z.name === button.dataset.charzone), item = zone && zoneSlots(zone).map(slot => st.slots.get(slot.key)).find(Boolean);
      if (!item && fallback[button.dataset.charzone]) { zone = zonesNow().find(z => z.name === fallback[button.dataset.charzone]); item = zone && zoneSlots(zone).map(slot => st.slots.get(slot.key)).find(Boolean); }
      const look = item && ctx.itemLook(item), icon = button.querySelector('i');
      icon.style.backgroundImage = look && look.icon ? 'url(' + look.icon + ')' : 'none'; button.classList.toggle('filled', !!item); button.title = look ? look.label : button.querySelector('span').textContent + ' slot';
    }
  }
  function drawEquipment() {
    const zones = zonesNow(), zone = zones.find(z => z.name === st.zone) || zones[0], groups = [...new Set(zones.map(z => z.group))];
    st.zone = zone.name;
    const zoneRoot = root.querySelector('.equipZones');
    zoneRoot.innerHTML = '<strong class="equipZonesTitle">ZONES</strong>' + groups.map(group => '<h3>' + group + '</h3>' + zones.filter(z => z.group === group).map(zoneHtml).join('')).join('');
    const fits = item => { const w = WEARABLES[item]; return !!w && zone.takes.includes(w.slot); };
    const slots = zoneSlots(zone), bagItems = zone.skin ? [] : (ctx.bagItems ? ctx.bagItems() : []).filter(fits), chestItems = zone.skin || st.who !== 'you' ? [] : (ctx.nearItems ? ctx.nearItems() : []).filter(fits);
    const paneTitle = root.querySelector('.equipBody .paneTitle'), setSelect = paneTitle.querySelector('[data-a=set]'), sets = setsFor(), trail = ctx.equipmentTrail ? ctx.equipmentTrail(st.who) : ['Storage'], tameScreen = typeof st.who === 'number';
    paneTitle.querySelector('.equipTitle').textContent = 'EQUIPMENT';
    for (const crumb of paneTitle.querySelectorAll('.tameCrumb')) crumb.hidden = !tameScreen;
    paneTitle.querySelector('.youCrumb').hidden = tameScreen;
    root.classList.toggle('tameEquip', tameScreen);
    const nameCrumb = paneTitle.querySelector('[data-a=crumbName]'), tameName = trail[trail.length - 1] || 'Creature';
    nameCrumb.title = tameName; nameCrumb.setAttribute('aria-label', tameName);
    if (st.setName && !sets.some(set => set.name === st.setName)) st.setName = '';
    setSelect.innerHTML = '<option value="">' + (tameScreen ? 'Trail set' : 'Explorer') + '</option>' + sets.map(set => '<option value="' + esc(set.name) + '"' + (set.name === st.setName ? ' selected' : '') + '>' + esc(set.name) + '</option>').join('');
    paneTitle.querySelector('[data-a=wearSet]').disabled = !st.setName;
    if (!slots.some(s => s.key === st.sel)) st.sel = (slots[0] || {}).key || null;
    const hiddenKinds = new Set([...st.slots.values()].flatMap(item => (WEARABLES[item] && WEARABLES[item].hides) || []));
    for (const b of root.querySelectorAll('.equipZone')) {
      const z = zones.find(x => x.name === b.dataset.zone), zSlots = zoneSlots(z), allBag = (ctx.bagItems ? ctx.bagItems() : []).concat(st.who === 'you' && ctx.nearItems ? ctx.nearItems() : []), matches = z.skin ? [] : allBag.filter(item => WEARABLES[item] && z.takes.includes(WEARABLES[item].slot)), count = z.skin ? 1 + modelSkinsFor().length : matches.length;
      // A real gear picture wins over the generic body-slot outline: worn first, then the first matching item in the
      // bag. Character and tame equipment share this path, so packs only need to supply itemLook.icon once.
      const pictured = zSlots.map(slot => st.slots.get(slot.key)).find(Boolean) || matches[0], look = pictured && ctx.itemLook(pictured), icon = b.querySelector('.equipZoneIcon');
      const painted = !(look && look.icon) && zoneGui(z, tameScreen);
      icon.classList.toggle('gear', !!(look && look.icon)); icon.classList.toggle('painted', !!painted); icon.style.backgroundImage = look && look.icon ? 'url(' + look.icon + ')' : painted ? 'url(' + painted + ')' : 'none';
      b.classList.toggle('on', z.name === zone.name); b.classList.toggle('suppressed', !z.skin && z.takes.some(kind => hiddenKinds.has(kind))); b.querySelector('b').textContent = count;
    }
    const slotHead = root.querySelector('.equipSlotHead'), itemsTitle = root.querySelector('.equipItemsTitle'), visibility = root.querySelector('.equipVisibility'), show = root.querySelector('.equipShow'), listTitle = root.querySelector('.equipItems>h3'), candidates = root.querySelector('.equipCandidates'), detail = root.querySelector('.equipSelected'), actions = root.querySelector('.equipActions'), hint = root.querySelector('.equipHint');
    let current = null;
    if (zone.skin) {
      st.sel = null; st.compare = null; st.compareAt = -1; if (st.equipView === 'compare') st.equipView = 'current';
      const skins = modelSkinsFor(), selectedSkin = skins.find(one => one.name === st.skinPick);
      itemsTitle.textContent = 'MODEL SKINS';
      slotHead.innerHTML = '<strong>CURRENT MODEL</strong>';
      root.querySelector('.equipCurrent').innerHTML = '<div class="eqCurrentPic modelSkinPic"><svg viewBox="0 0 24 24"><circle cx="12" cy="7" r="3"/><path d="M6.5 20v-3c0-3.5 2-6 5.5-6s5.5 2.5 5.5 6v3"/></svg></div><div><small>CURRENT</small><b>' + esc(selectedSkin ? selectedSkin.name : 'Current appearance') + '</b><span>Select a saved skin below</span></div>';
      visibility.hidden = true; listTitle.textContent = 'SAVED SKINS'; listTitle.hidden = false;
      candidates.innerHTML = skins.length ? skins.map(skin => '<button data-modelskin="' + esc(skin.name) + '" class="eqCandidate' + (skin.name === st.skinPick ? ' on' : '') + '"><i class="modelSkinThumb"></i><span><b>' + esc(skin.name) + '</b><small>Model appearance</small></span><em>SKIN</em></button>').join('') : '<p class="equipNone">No saved model skins.</p>';
      detail.innerHTML = selectedSkin ? '<div><b>' + esc(selectedSkin.name) + '</b><span>Whole model <em>appearance</em></span></div>' : '';
      actions.innerHTML = '<button data-a="editModelSkin">Model editor</button><button data-a="saveModelSkin">Save skin</button>';
      hint.textContent = selectedSkin ? '' : 'No skin'; hint.hidden = !!selectedSkin;
    } else {
      // The zone's count already stands beside it in the list, so the title is its name alone.
      itemsTitle.textContent = zone.name.toUpperCase();
      slotHead.innerHTML = '<strong>CURRENT SLOT</strong><div' + (slots.length === 1 ? ' hidden' : '') + '>' + slots.map((slot, i) => {
        const item = st.slots.get(slot.key), icon = itemPicture(item), name = item ? ctx.itemLook(item).label : slot.name + (slots.length > 1 ? ' ' + (i + 1) : '');
        return '<button data-eqslot="' + esc(slot.key) + '" class="eqSlot' + (item ? ' full' : '') + (st.sel === slot.key ? ' on' : '') + '" data-tip="' + esc(name) + '"' + icon + '><span>' + (i + 1) + '</span></button>';
      }).join('') + '</div>';
      current = st.sel && st.slots.get(st.sel); const currentLook = current && ctx.itemLook(current), selectedKind = (slotList().find(s => s.key === st.sel) || {}).takes;
      root.querySelector('.equipCurrent').innerHTML = current
        ? '<div class="eqCurrentPic"' + itemPicture(current) + '></div><div><small>CURRENT</small><b>' + esc(currentLook.label) + '</b></div>'
        : '<div class="eqCurrentPic empty"></div><div><small>CURRENT</small><b>Empty</b><span>Choose an item below</span></div>';
      visibility.hidden = !current; show.querySelector('input').checked = st.sel ? ctx.slotShown(st.who, st.sel) : true;
      show.querySelector('span').textContent = hiddenKinds.has(selectedKind) ? 'Show (blocked by worn armour)' : 'Show'; listTitle.textContent = 'AVAILABLE ALTERNATIVES'; listTitle.hidden = true;
      const candidateRows = bagItems.concat(chestItems), wornRow = current ? '<button data-eqitem="' + esc(current) + '" data-eqindex="-1" data-source="worn" class="eqCandidate worn"><i' + itemPicture(current) + '></i><span><b>' + esc(currentLook.label) + '</b></span><em>WORN</em></button>' : '';
      candidates.innerHTML = wornRow + (candidateRows.length ? candidateRows.map((item, i) => {
        const L = ctx.itemLook(item), v = statsOf(item), details = [['armour', v.armour], ['health', v.health]].filter(x => x[1]).map(x => cap(x[0]) + ' +' + x[1]).join(' / ');
        const src = i < bagItems.length ? 'bag' : 'chest';
        return '<button data-eqitem="' + esc(item) + '" data-eqindex="' + i + '" data-source="' + src + '" class="eqCandidate' + (st.compare === item && st.compareAt === i ? ' on' : '') + '"><i' + itemPicture(item) + '></i><span><b>' + esc(L.label) + '</b><small>' + esc(details || 'Appearance item') + '</small></span><em>' + src.toUpperCase() + '</em></button>';
      }).join('') : (current ? '' : '<p class="equipNone">No matching items in the bag.</p>'));
      const selected = st.compare && ctx.itemLook(st.compare);
      detail.innerHTML = selected ? '<i' + itemPicture(st.compare) + '></i><div><b>' + esc(selected.label) + '</b>' + (materialOf(st.compare) ? '<span class="eqMaterial">' + materialOf(st.compare) + '</span>' : '') + '</div>' : '';
      actions.innerHTML = '<button data-eqview="current">' + viewIcon('current') + '<span>Stats</span></button><button data-eqview="compare">' + viewIcon('compare') + '<span>Compare</span></button>'; hint.textContent = ''; hint.hidden = true;
    }
    const p = ctx.progress ? ctx.progress() : { level: 1, xp: 0, next: 80, skills: 0, health: 10, carry: 12 };
    const xpPct = Math.max(0, Math.min(100, p.xp / Math.max(1, p.next) * 100));
    root.querySelector('.equipProgress').innerHTML = '<strong>PROGRESSION</strong><div><b class="lvl">' + atlasImg('gui/stats-condition', 'progression', 'vi') + 'Level <em>' + p.level + '</em></b><span class="exp"><small>EXP&nbsp; ' + Math.floor(p.xp).toLocaleString('en') + ' / ' + p.next.toLocaleString('en') + '</small><i><u style="width:' + xpPct + '%"></u></i></span><span class="sp">' + STAR + 'Skill points <em>' + p.skills + '</em></span></div>' + (!zone.skin && st.equipView === 'compare' && st.compare ? '<p class="cmpHint">Preview</p>' : '');
    const comparing = !zone.skin && st.equipView === 'compare' && !!st.compare, before = totalStats(), after = comparing && st.sel ? totalStats(st.sel, st.compare) : before, old = statsOf(current), next = statsOf(st.compare), delta = comparing ? (next.armour + next.health) - (old.armour + old.health) : 0, sign = delta > 0 ? '+' + delta : String(delta);
    const statRows = [['Max health', 'health', p.health], ['Armour', 'armour', 0], ['Warmth', 'warmth', 0], ['Speed', 'speed', 100], ['Carry', 'carry', p.carry], ['Ward', 'ward', 0]].map(([name, key, base]) => [name, key, Number(base) + before[key], Number(base) + after[key], before[key]]);
    const columns = comparing ? '<div class="statColumns comparing"><b>STAT</b><b>CURRENT</b><b>SELECTED</b><b>CHANGE</b></div>' : '<div class="statColumns current"><b>STAT</b><b>CURRENT</b><b>BONUS</b></div>';
    // Comparing: the worn and the selected item side by side, every stat a table row with an arrow and the change;
    // the condition and skins step aside until the comparison ends.
    const pct = key => (key === 'speed' || key === 'poison' ? '%' : ''), change = (a, b, key) => '<em class="' + (b >= a ? 'good' : 'bad') + '">' + (b > a ? '+' : '') + (b - a) + pct(key) + '</em>';
    const cmpCard = (cls, title, item) => { const L = item && ctx.itemLook(item); return '<div class="cmpCard' + cls + '"><small>' + title + (L ? ' · <b>' + esc(L.label) + '</b>' : ' · <b>Empty</b>') + '</small><i' + itemPicture(item) + '></i></div>'; };
    root.classList.toggle('comparingView', comparing);
    if (comparing) root.querySelector('.equipStats').innerHTML = '<div class="equipStatsTitle"><strong>COMPARING <em class="' + (delta >= 0 ? 'good' : 'bad') + '">' + sign + '</em></strong></div>'
      + '<div class="cmpCards">' + cmpCard('', 'CURRENT', current) + cmpCard(' sel', 'SELECTED', st.compare) + '</div>'
      + '<div class="cmpTable"><div class="statColumns cmp"><b>STAT</b><b>CURRENT</b><b></b><b>SELECTED</b><b>CHANGE</b></div>'
      + statRows.concat([['Weight', 'weight'], ['Poison resist', 'poison'], ['Melee', 'melee']].map(([name, key]) => [name, key, before[key], after[key]])).map(([name, key, a, b]) => '<div class="statRow cmp" data-stat="' + key + '"><span>' + (statIcon(key) || '<i class="si blank"></i>') + name + '</span><b>' + a + pct(key) + '</b><i>&rarr;</i><b class="' + (b > a ? 'up' : b < a ? 'down' : '') + '">' + b + pct(key) + '</b>' + change(a, b, key) + '</div>').join('') + '</div>';
    else root.querySelector('.equipStats').innerHTML = '<div class="equipStatsTitle"><strong>CURRENT</strong></div>' + columns
      + statRows.map(([name, key, a, b, bonus]) => comparing
        ? '<div class="statRow comparing" data-stat="' + key + '"><span>' + statIcon(key) + name + '</span><b>' + a + (key === 'speed' ? '%' : '') + '</b><b>' + b + (key === 'speed' ? '%' : '') + '</b><em class="' + (b >= a ? 'good' : 'bad') + '">' + (b > a ? '+' : '') + (b - a) + (key === 'speed' ? '%' : '') + '</em></div>'
        : '<div class="statRow current" data-stat="' + key + '"><span>' + statIcon(key) + name + '</span><b>' + a + (key === 'speed' ? '%' : '') + '</b><em>' + (bonus ? (bonus > 0 ? '+' : '') + bonus + (key === 'speed' ? '%' : '') + ' equipment' : '') + '</em></div>').join('');
    syncPreviewButtons(!charRoot.hidden);
    const condition = ctx.condition ? ctx.condition(st.who) : { health: [p.health, p.health], hunger: [10, 10], armour: [0, 10] };
    condition.armour = [condition.armour[0] + before.armour, Math.max(condition.armour[1], condition.armour[0] + before.armour)];
    root.querySelector('.equipCondition').innerHTML = '<b>CONDITION</b><div>' + [['health', 'Health'], ['hunger', 'Hunger'], ['armour', 'Armour']].map(([key, label]) => {
      const value = condition[key][0], most = condition[key][1], pct = Math.max(0, Math.min(100, value / Math.max(1, most) * 100));
      return '<span class="conditionOne ' + key + '"><i style="--condition:' + pct + '%">' + statIcon(key, 'ci') + '<em>' + value + '/' + most + '</em></i><small>' + label + '</small></span>';
    }).join('') + '</div>';
    drawItemSkinLibrary(zone.skin ? null : (current || st.compare || bagItems[0]), zone, !!current);
    for (const b of root.querySelectorAll('[data-eqview]')) {
      b.classList.toggle('on', b.dataset.eqview === st.equipView); b.disabled = b.dataset.eqview === 'compare' && !st.compare;
    }
  }
  // Pad only the last visible row. The number of columns follows the resized window.
  function fitGroupRows() {
    const grids = [...bagRoot.querySelectorAll('section[data-bagkind]:not([hidden]) .g6')];
    if (!grids.length || !grids[0].clientWidth) return;
    const columns = getComputedStyle(grids[0]).gridTemplateColumns.split(' ').length;
    for (const grid of grids) {
      const pads = [...grid.querySelectorAll('.pad')];
      const used = grid.childElementCount - pads.length;
      const needed = (columns - used % columns) % columns;
      for (const pad of pads.slice(needed)) pad.remove();
      if (needed > pads.length) grid.insertAdjacentHTML('beforeend', '<i class="empty pad"></i>'.repeat(needed - pads.length));
    }
  }
  // A source keeps its own picture when its contents change.
  function moveButton(name,current) {
    const label = 'Move stack to ' + esc(name);
    return '<button type="button" class="bagMoveIcon" data-move-stack aria-label="'+label+'" title="'+label+'"'+(current ? ' disabled' : '')+'><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 12h13m-5-5 5 5-5 5m5-12h4v14h-4"/></svg></button>';
  }
  function containerIcon(part,cls) {
    let art = 'gui/extra-zones-tame-gear#pack';
    if (part.name === 'Body') art = 'wearables/iron#chest';
    else if (part.name === 'Backpack') art = 'gui/hotbar-items#backpack';
    else if (part.takes === 'Tools') art = 'gui/player-equipment-zones#waist_belt';
    return '<i class="'+cls+'" data-atlas="'+art+'"></i>';
  }
  const cap = text => text.charAt(0).toUpperCase() + text.slice(1);
  function draw() {
    if (!root || root.hidden) return;
    st.slots = ctx.slotsOf(st.who);
    root.querySelector('.tt').textContent = st.who === 'you' ? 'STORAGE' : 'BODY AND CLOTHING';
    if (charRoot) charRoot.querySelector('.tt').textContent = st.who === 'you' ? 'CHARACTER' : 'CREATURE';
    drawEquipment();
    drawCharacterCallouts(); placeStage(); render(); atlasFill(root);
    const near = ctx.nearby ? ctx.nearby() : [], shown = near.find(c => c.key === st.source);
    if (!shown) st.source = 'bag';
    const s = ctx.storeSide(st.q, st.bagSort, st.bagKind, st.bagGrouped, shown ? shown.key : null, st.part || ''), groups = Array.isArray(s.groups) ? s.groups : [], parts = Array.isArray(s.parts) ? s.parts : [];
    if (!shown) st.part = s.activePart;
    bagRoot.querySelector('.sl').innerHTML = s.catalog; bagRoot.querySelector('.ft').textContent = s.foot;
    const heading=bagRoot.querySelector('.bagInvHead>strong');
    const name=document.createElement('span'), total=document.createElement('small');
    name.textContent=(shown?.name || s.activePart || 'Storage').toUpperCase();
    total.textContent=' · '+s.foot;
    heading.replaceChildren(name,total);
    heading.title=heading.textContent;
    // Nearby: each chest within reach, the shown one lit; another writer's card is left as it is when none is near.
    const nearRoot = bagRoot.querySelector('.bagNearby');
    if (near.length) nearRoot.innerHTML = near.map(c => '<div class="bagSourceCard' + (shown && shown.key === c.key ? ' on' : '') + '" data-chest="' + esc(c.key) + '"><i class="bagSourceIcon"' + (c.icon ? ' style="background-image:url(' + esc(c.icon) + ')"' : '') + '></i><span><b>' + esc(c.name) + '</b><em>' + c.used + ' / ' + c.size + '</em><u style="--used:' + Math.round(c.used / Math.max(1, c.size) * 100) + '%"></u><small>' + esc(c.note || 'Chest') + '</small></span>' + moveButton(c.name,shown?.key === c.key) + '</div>').join('');
    else if (nearRoot.querySelector('[data-chest]')) nearRoot.textContent = 'No nearby storage connected.';
    const groupButton = bagRoot.querySelector('[data-a="bagGroup"]'); groupButton.classList.toggle('on', st.bagGrouped); groupButton.setAttribute('aria-pressed', String(st.bagGrouped)); groupButton.textContent = st.bagGrouped ? 'Grouped' : 'Flat';
    const cells = [...bagRoot.querySelectorAll('.sl section:not([hidden]) [data-item]:not(.dim)')];
    const selected = cells.find(c => c.dataset.item === st.bagPick && c.dataset.at === st.bagPickAt) ||
      cells.find(c => c.dataset.item === st.bagPick) || cells[0];
    st.bagPick = selected?.dataset.item || '';
    st.bagPickAt = selected?.dataset.at || '';
    for (const cell of cells) cell.classList.toggle('pick', cell === selected);
    bagRoot.querySelector('.bagSourceCards').innerHTML = (parts.length ? parts : groups).map(g => {
      const pct = Math.max(0, Math.min(100, g.used / Math.max(1, g.size) * 100));
      return '<div class="bagSourceCard' + (!shown && g.name === s.activePart ? ' on' : '') + '" data-part="'+esc(g.name)+'">'+containerIcon(g,'bagSourceIcon')+'<span><b>' + esc(g.name) + '</b><em>' + g.used + ' / ' + g.size + '</em><u style="--used:' + pct + '%"></u><small>' + esc(g.takes && g.takes !== 'General' ? g.takes + ' first' : 'General') + '</small></span>' + moveButton(g.name,!shown && g.name === s.activePart) + '</div>';
    }).join('');
    if (!selected) for (const button of bagRoot.querySelectorAll('[data-move-stack]')) button.disabled = true;
    const picked = st.bagPick && ctx.itemLook(st.bagPick), picture = picked && picked.icon ? ' style="background-image:url(' + esc(picked.icon) + ')"' : '';
    const pickedStats = picked && WEARABLES[st.bagPick] ? statsOf(st.bagPick) : null, statLines = pickedStats ? [['Health', pickedStats.health], ['Armour', pickedStats.armour], ['Warmth', pickedStats.warmth], ['Speed', pickedStats.speed]].filter(row => row[1]).slice(0, 4) : picked && ctx.itemFacts ? ctx.itemFacts(st.bagPick).slice(0, 4) : [];
    const pickedKind = WEARABLES[st.bagPick] ? 'Wearable' : ctx.itemKind ? ctx.itemKind(st.bagPick) || 'Item' : 'Item';
    bagRoot.querySelector('.bagPicked').innerHTML = picked ? '<strong>' + esc(picked.label).toUpperCase() + '</strong><div><i' + picture + '></i><span><b>' + esc(pickedKind) + '</b><small>' + esc('Stack × ' + selected.dataset.n) + '</small><small>' + esc('In ' + (shown?.name || s.activePart || 'Storage')) + '</small></span></div>' : '<strong>ITEM DETAILS</strong><p>Nothing selected</p>';
    const statArt = {Health:'max_health',Armour:'armour',Warmth:'warmth',Speed:'speed',Nourishment:'hunger'};
    bagRoot.querySelector('.bagFacts').hidden = !statLines.length;
    bagRoot.querySelector('.bagStats').innerHTML = statLines.map(([label,value]) => {
      const icon = statArt[label] ? atlasImg('gui/stats-condition',statArt[label]) : '';
      const bonus = statArt[label] && typeof value === 'number' && value > 0 ? '+' : '';
      return '<div><span>' + icon + esc(label) + '</span><b>' + bonus + esc(value) + (label === 'Speed' ? '%' : '') + '</b></div>';
    }).join('');
    const harvest = picked && ctx.itemHarvest?.(st.bagPick);
    const yields = bagRoot.querySelector('.bagHarvest');
    yields.hidden = !harvest;
    yields.innerHTML = harvest ? '<h3>'+esc(harvest.title)+'</h3>'+harvest.rows.map(({item,amount,chance})=>{
      const look=ctx.itemLook(item);
      return '<div><img alt="" src="'+esc(look.icon)+'"><span>'+esc(look.label)+'</span>'
        + '<b>'+esc(amount)+'</b>'+(chance?'<small>('+esc(chance)+')</small>':'')+'</div>';
    }).join('')+(harvest.clip?'<p>Use clippers to collect it whole.</p>':'') : '';
    const uses = picked ? ctx.itemUses(st.bagPick) : [];
    const usePanel = bagRoot.querySelector('.bagUses');
    usePanel.hidden = !uses.length;
    usePanel.querySelector('ul').innerHTML = uses.map(label => '<li>' + esc(label) + '</li>').join('');
    fitGroupRows();
    atlasFill(bagRoot);
  }

  // Open Storage on the player ('you') or another body; null closes Storage, Character and the editor.
  function open(who, tab, chestKey) {
    if (!root) build();
    if (chestKey) st.source = st.chest = chestKey;
    const was = !root.hidden || !charRoot.hidden || edShown();
    if (edShown()) edLeave(false);
    st.who = who; st.q = ''; st.yaw = Math.PI + 0.16; st.sel = null; st.compare = null; st.compareAt = -1; st.setName = ''; st.bagPick = ''; root.querySelector('[data-a="bagSearch"]').value = '';
    root.hidden = !who; charRoot.hidden = true; ctx.shown(who);
    root.querySelector('[data-a="character"]').textContent = 'Show character';
    root.querySelector('[data-tab="tames"]').hidden = who !== 'you';
    if (who) { if (window.lockLet) window.lockLet(); else if (document.pointerLockElement) document.exitPointerLock(); showTab(tab || (who === 'you' ? 'bag' : 'equipment')); }
    else if (was) ctx.released();
    return !!who;
  }

  // ---- the block editor on the figure ----
  const ed = { P: null, root: null, who: null, w: null, pick: null, kept: null, pose: 'T pose', holder: null, home: null, giz: null, gizOn: true, transform: 'move', swap: null, skinEdit: null, resetTimer: 0 };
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
      title: 'MODEL EDITOR',
      crumbs: '<button data-crumb="home" title="Home" aria-label="Home">' + atlasImg('gui/navigation', 'home') + '</button><i>&rsaquo;</i><span class="equipCrumbHere" title="Model editor" aria-label="Model editor">' + atlasImg('gui/navigation', 'model_editor') + '</span>',
      home: () => { edLeave(false); if (ctx.home) ctx.home(); open(null); },
      noUse: true,
      sidesMore: '<span class="pgap"></span>' + FIT_POSES.map(p => '<button data-pose="' + p + '">' + POSE_LABEL[p] + '</button>').join('')
        + '<label class="chk hide"><input type="checkbox" data-hide>Hide others</label><span class="hs"></span>',
      panelMore: '<div class="att partTree"><div class="ah"><b>PARTS</b></div><div data-parts></div></div>'
        + '<div class="att"><div class="ah"><b>ATTACH</b><span class="xform"><button data-xform="move">Move</button><button data-xform="resize">Resize</button></span></div><div class="row"><span class="lbl">Name</span><input data-an readonly></div>'
        + '<div class="row"><span class="lbl">Detail</span><input data-ar readonly></div>'
        + '<div class="row"><span class="lbl">Bone</span><select data-ab disabled></select></div>' + field('Place', 'p') + field('Turn', 't') + field('Size', 's') + '</div>'
        + '<div class="att grow"><div class="ah"><b>GROW</b></div><div class="row"><span class="lbl">Reach</span><input data-gr size="5" spellcheck="false">'
        + '<span class="lbl">Limit</span><input data-gc size="8" spellcheck="false"></div></div>',
      foot: '<div class="row end"><button data-a="resetPosition">Reset position</button><button data-a="reset">Reset all</button><span class="skinEditActions" hidden><button data-a="skinOverwrite">Overwrite</button><button data-a="skinNew">Save as new</button></span><button class="gold" data-a="confirm">Confirm</button></div>',
      close: () => edLeave(false, true),
      press: e => edPress(e),
      move: e => edHover(e),
      click: e => edClick(e),
      remeshed: () => edGrew(),
      blocked: (r, d) => edBlocked(r, d),
    });
    atlasFill(r.querySelector('.wt'));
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
       if (b.dataset.edkind) { edPick(b.dataset.edkind === 'part' ? edBodyPart(b.dataset.edpart) : { kind: 'worn', key: b.dataset.edkey, partId: b.dataset.edpart || 'root' }); }
       else if (b.dataset.xform) { ed.transform = b.dataset.xform === 'resize' ? 'resize' : 'move'; edDraw(); }
       else if (b.dataset.pose) { ed.pose = b.dataset.pose; placer.fitHold(ed.who, ed.pose); edDraw(); }
      else if (b.dataset.a === 'giz') edGizmo(!ed.gizOn);
      else if (b.dataset.a === 'trim') { edTrim(); histSettle(); }
      else if (b.dataset.a === 'resetPosition') { edResetPosition(); histSettle(); }
      else if (b.dataset.a === 'reset') resetAllClick();
      else if (b.dataset.a === 'skinOverwrite') saveEditedItemSkin(true);
      else if (b.dataset.a === 'skinNew') saveEditedItemSkin(false);
      else if (b.dataset.a === 'confirm') edConfirm();
    });
    r.addEventListener('change', e => {
      if (e.target.matches('[data-hide]')) { edHide(e.target.checked); return; }
      if (e.target.matches('[data-gr], [data-gc]')) { const v = parseFloat(String(e.target.value).replace(/[^0-9.]/g, '')); if (Number.isFinite(v)) growSet(e.target.matches('[data-gr]') ? v : null, e.target.matches('[data-gc]') ? v : null); edDraw(); return; }
      const p = e.target.dataset.p, t = e.target.dataset.t, s = e.target.dataset.s, v = parseFloat(e.target.value); if ((p == null && t == null && s == null) || !ed.pick || !Number.isFinite(v)) return;
      if (ed.pick.kind === 'worn') { const o = edWornTransform(ed.pick); if (!o) return; if (p != null) o.at[+p] = v; else if (t != null) o.turn[+t] = v; else o.scale[+s] = Math.max(0.01, v); edSetWornTransform(ed.pick, o); }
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
  // Held in a pose in the editor, the Storage and Character windows aside; a worn thing picked (key), or none.
  function edOpen(who, key) {
    if (!ed.P) edBuild();
    const w = ctx.wearer(who); if (!w) return false;
    ed.who = who; ed.w = w; ed.skinEdit = null; ed.transform = 'move'; resetAllArm(false);
    ed.kept = { own: new Map((placer.worn(who) || []).map(x => [x.key, x.own])), leans: new Map(w.body.leans()), tint: Object.fromEntries(KEYS.map(k => [k, w.body.colour(k)])), bits: new Map(), parts: new Map() };
    ed.pose = 'T pose'; placer.fitHold(who, ed.pose);
    const b = w.body.root; ed.home = { parent: b.parent, pos: b.position.clone(), rot: b.rotation.clone(), vis: b.visible };
    b.userData.held = true; ed.holder.add(b); b.position.set(0, 0, 0); b.rotation.set(0, 0, 0); b.visible = true;
    st.charBeforeEdit = !charRoot.hidden; root.hidden = true; charRoot.hidden = true; ed.root.hidden = false;
    if (window.lockLet) window.lockLet(); else if (document.pointerLockElement) document.exitPointerLock();
    ed.P.fit(); ed.P.home(); ed.P.turnTo('front');
    edPick(key ? { kind: 'worn', key: wornKeyOf(key) } : null);
    histOpen(who);
    return true;
  }
  const wornKeyOf = item => { const k = (placer.worn(ed.who) || []).map(x => x.key).find(x => x === item || itemOfKey(x) === item); return k || item; };
  function edWornPart(p) { return p && p.kind === 'worn' ? (placer.wearParts(ed.who, p.key) || []).find(x => x.id === (p.partId || 'root')) : null; }
  function edWornNode(p) { const part = edWornPart(p); return part ? part.root ? part.object.parent : part.object : null; }
  function edBodyPart(name) {
    const pv = ed.w && ed.w.body.parts.get(name), g = ed.w && ed.w.body.grown(name), mesh = g ? [...g.meshes.values()][0] : pv && pv.children.find(c => c.isMesh);
    return mesh ? partOf(mesh) : null;
  }
  function edWornTransform(p) {
    if (!p || p.kind !== 'worn') return null;
    return (p.partId || 'root') === 'root' ? placer.wearOffset(ed.who, p.key) : placer.wearPart(ed.who, p.key, p.partId);
  }
  function edSetWornTransform(p, o) {
    if (!p || !o) return null;
    return (p.partId || 'root') === 'root' ? placer.wearOffset(ed.who, p.key, o.at, o.turn, o.scale, o.parts) : placer.wearPart(ed.who, p.key, p.partId, o.at, o.turn, o.scale);
  }
  // Body and equipment share one selectable tree. A connected detail supplies userData.wearPart when its blueprint is
  // attached; its object parent becomes its tree parent, so a whole branch follows without merging any meshes.
  function edTreeDraw() {
    if (!ed.root || !ed.w) return;
    const body = ed.w.body, rev = new Map([...body.parts].map(([name, obj]) => [obj, name])), bodyRows = ['<strong>BODY</strong>'], gearRows = ['<strong>EQUIPMENT</strong>'], depthOf = obj => { let n = 0, p = obj.parent; while (p && !rev.has(p)) p = p.parent; while (p && rev.has(p)) { n++; p = p.parent; while (p && !rev.has(p)) p = p.parent; } return n; };
    for (const [name, obj] of body.parts) bodyRows.push('<button data-edkind="part" data-edpart="' + esc(name) + '" style="--depth:' + depthOf(obj) + '" class="' + (ed.pick && ed.pick.kind === 'part' && ed.pick.part === name ? 'on' : '') + '">' + esc(name.replace(/([a-z])([A-Z])/g, '$1 $2')) + '</button>');
    for (const worn of placer.worn(ed.who) || []) {
      const parts = placer.wearParts(ed.who, worn.key) || [], depths = new Map([['root', 0]]);
      for (const part of parts) { if (!part.root) depths.set(part.id, (depths.get(part.parent) || 0) + 1); const on = ed.pick && ed.pick.kind === 'worn' && ed.pick.key === worn.key && (ed.pick.partId || 'root') === part.id; gearRows.push('<button data-edkind="worn" data-edkey="' + esc(worn.key) + '" data-edpart="' + esc(part.id) + '" style="--depth:' + (depths.get(part.id) || 0) + '" class="' + (on ? 'on' : '') + '">' + esc(part.name) + '</button>'); }
    }
    const rows = ed.pick && ed.pick.kind === 'worn' ? gearRows.concat(bodyRows) : bodyRows.concat(gearRows);
    const tree = ed.root.querySelector('[data-parts]'); tree.innerHTML = rows.join('');
    const selected = tree.querySelector('button.on');
    if (selected) tree.scrollTop = Math.max(0, selected.offsetTop - tree.offsetTop - tree.clientHeight / 2);
  }
  // Done: the body back in the world; kept changes stay, else each is put back as it was.
  function edLeave(keep, back) {
    if (ed.hid) edHide(false);
    edUnpick();
    if (!keep && ed.kept) {
      for (const [k, o] of ed.kept.own) placer.wearOffset(ed.who, k, o.at, o.turn, o.scale, o.parts);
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
    ed.root.hidden = true; ed.kept = null; ed.skinEdit = null;
    if (back) { root.hidden = false; showTab(st.tab); showCharacter(st.charBeforeEdit); }
  }
  function edConfirm() { if (ctx.keepColours) ctx.keepColours(ed.who); edLeave(true); open(null); ctx.released(); }
  function edReset() {
    if (!ed.kept) return false;
    const p = ed.pick ? Object.assign({}, ed.pick) : null;
    if (ed.hid) edHide(false);
    edUnpick();
    for (const [key, o] of ed.kept.own) placer.wearOffset(ed.who, key, o.at, o.turn, o.scale, o.parts);
    for (const [item, bits] of ed.kept.bits) ctx.setWornBits(ed.who, item, bits);
    for (const [part, bits] of ed.kept.parts) edGrowBack(part, bits);
    for (const [name] of ed.w.body.leans()) if (!ed.kept.leans.has(name)) ed.w.body.lean(name, [0, 0, 0]);
    for (const [name, lean] of ed.kept.leans) ed.w.body.lean(name, lean);
    ed.w.body.tint(ed.kept.tint);
    ed.pose = 'T pose'; placer.fitHold(ed.who, ed.pose);
    if (p) edPick(p); else edDraw();
    return true;
  }
  function resetAllArm(on) {
    const b = ed.root && ed.root.querySelector('[data-a=reset]'); clearTimeout(ed.resetTimer); ed.resetTimer = 0;
    if (!b) return false;
    b.classList.toggle('armed', !!on); b.textContent = on ? 'Confirm reset all' : 'Reset all';
    if (on) ed.resetTimer = setTimeout(() => resetAllArm(false), 4000);
    return !!on;
  }
  function resetAllClick() {
    const b = ed.root.querySelector('[data-a=reset]');
    if (!b.classList.contains('armed')) return resetAllArm(true);
    resetAllArm(false); histReset(); return true;
  }
  // A wearable can be pulled away from the body for a clear edit. Reset position returns only its fit offset and turn
  // to stock; its painted/grown bits stay exactly as edited.
  function edResetPosition() {
    const p = ed.pick; if (!p || p.kind !== 'worn') return false;
    const o = edWornTransform(p); if (!o) return false;
    if ((p.partId || 'root') === 'root') placer.wearOffset(ed.who, p.key, [0, 0, 0], [0, 0, 0], o.scale, o.parts);
    else { const part = edWornPart(p), home = part && part.home; if (!home) return false; placer.wearPart(ed.who, p.key, p.partId, home.at, home.turn, o.scale); }
    edDraw(); return true;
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
      const part = edWornPart(p), obj = part && part.object, item = itemOfKey(p.key);
      if (!obj) { ed.pick = null; return edPick(null); }
      if (part.root) {
        const bits = ctx.wornBits(ed.who, item);
        if (!ed.kept.bits.has(item)) ed.kept.bits.set(item, ctx.wornBitsOwn(ed.who, item));
        P.load({ name: item, bits: Array.from(bits) });
        ed.swap = { obj, item, geo: obj.geometry, start: Uint32Array.from(P.bits) }; obj.geometry = EMPTY;
        obj.add(P.mesh); P.mesh.scale.setScalar(1 / 16); P.mesh.position.setScalar(-0.5); P.mesh.visible = true;
        size.textContent = sizeOf(P.bits);
      } else {
        P.mesh.visible = false; title.textContent = part.name;
        const box = new THREE.Box3().setFromObject(obj), d = box.getSize(new THREE.Vector3()).toArray().map(v => Math.max(0.01, v).toFixed(2)); size.textContent = d.join(' × ');
      }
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
    return b.isEmpty() ? '' : b.getSize(new THREE.Vector3()).multiplyScalar(g.res || 16).toArray().map(v => Math.max(1, Math.round(v))).join(' \u00d7 ');
  }
  // Another part or worn thing nearer than the bit hit: a press there never reaches the thing edited behind it.
  function edBlocked(r, d) {
    if (!ed.w) return false;
    const own = new Set(); ed.P.mesh.traverse(o => own.add(o)); ed.P.outline.traverse(o => own.add(o));
    if (ed.grew) for (const m of ed.grew.g.meshes.values()) own.add(m);
    const list = (placer.worn(ed.who) || []).map(x => ed.w.body.wornObject(x.key)).filter(o => o && o.visible).concat(ed.w.body.solids.filter(m => m.visible));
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
  // A click on the figure only selects the worn thing or body part. Painting begins on a later deliberate press, so the
  // click which selects a head can never recolour it.
  function edClick(e) {
    rayAt(e);
    const body = ed.w.body, worn = (placer.worn(ed.who) || []).map(x => [x.key, body.wornObject(x.key)]).filter(x => x[1]);
    const hit = ray.intersectObjects(worn.map(x => x[1]).concat(body.solids.filter(m => m.visible)), true)[0];
    if (!hit) { edPick(null); return; }
    let o = hit.object, key = null, root = null;
    while (o && !key) { const f = worn.find(x => x[1] === o); if (f) { key = f[0]; root = f[1]; } o = o.parent; }
    if (key) {
      const registered = placer.wearParts(ed.who, key) || []; let partId = 'root', n = hit.object;
      while (n && n !== root) { const part = registered.find(x => x.object === n); if (part) { partId = part.id; break; } n = n.parent; }
      if (!ed.pick || ed.pick.key !== key || (ed.pick.partId || 'root') !== partId) edPick({ kind: 'worn', key, partId }); return;
    }
    edPick(partOf(hit.object));
  }
  function edHover(e) {
    if (!ed.giz || !ed.giz.shown() || ed.giz.dragging()) return;
    if (!e) { ed.giz.hover(null); ed.P.draw(); return; }
    rayAt(e); ed.giz.hover(ed.giz.under(ray)); ed.P.draw();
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
      const p = ed.pick, selected = p.kind === 'worn' ? edWornPart(p) : null, obj = selected && selected.object, pv = obj ? null : ed.w.body.parts.get(p.part);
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
    if (p.kind === 'worn') { const part = edWornPart(p); return part ? b.setFromObject(part.object) : b; }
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
    const p = ed.pick, start = p.kind === 'worn' ? edWornTransform(p) : { turn: ed.w.body.lean(p.joint) };
    const node = p.kind === 'worn' ? edWornNode(p) : null, q0 = node ? node.quaternion.clone() : null;
    if (!start || (p.kind === 'worn' && !node)) { ed.giz.end(); return false; }
    const move = ev => { rayAt(ev); const d = ed.giz.drag(ray.ray, ev.altKey, ev.shiftKey); if (d) edApply(p, d, start, q0); };
    const up = () => { removeEventListener('mousemove', move); removeEventListener('mouseup', up); ed.giz.end(); };
    addEventListener('mousemove', move); addEventListener('mouseup', up);
    return true;
  }
  function edApply(p, d, start, q0) {
    if (p.kind === 'part') { if (d.axis == null) return; const a = start.turn.slice(); a[d.axis] += d.deg; ed.w.body.lean(p.joint, a.map(v => Math.round(v * 10) / 10)); edDraw(); return; }
    const at = start.at.slice(), scale = start.scale.slice(); let turn = start.turn.slice();
    const off = edWornNode(p); if (!off) return;
    if (d.move != null) {
      if (ed.transform === 'resize') {
        const localSize = edLocalSize(off), parentScale = off.parent ? off.parent.getWorldScale(new THREE.Vector3()) : new THREE.Vector3(1, 1, 1);
        const base = Math.max(0.001, localSize.getComponent(d.move) * Math.abs(parentScale.getComponent(d.move)));
        scale[d.move] = Math.max(0.01, Math.round((scale[d.move] + d.by / base) * 1000) / 1000);
      } else {
        const local = d.axisW.clone().multiplyScalar(d.by).applyQuaternion(off.parent.getWorldQuaternion(new THREE.Quaternion()).invert());
        at[0] += local.x; at[1] += local.y; at[2] += local.z;
      }
    } else {
      const q = q0.clone().multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(...AXES[d.axis]), d.deg * RAD)), eu = new THREE.Euler().setFromQuaternion(q, 'YXZ');
      turn = [eu.x * DEG, eu.y * DEG, eu.z * DEG];
    }
    edSetWornTransform(p, { at: at.map(v => Math.round(v * 1000) / 1000), turn: turn.map(v => Math.round(v * 10) / 10), scale, parts: start.parts });
    edDraw();
  }
  // Measure a selected branch in its own axes. A rotated cuff or buckle therefore resizes itself, not the world-axis
  // box which happens to surround it. Fractional fill and edge treatment remain geometry properties of this one part.
  function edLocalSize(node) {
    node.updateWorldMatrix(true, true);
    const box = new THREE.Box3(), inv = node.matrixWorld.clone().invert(), m = new THREE.Matrix4();
    node.traverse(o => {
      if (!o.isMesh || !o.geometry) return;
      if (!o.geometry.boundingBox) o.geometry.computeBoundingBox();
      if (o.geometry.boundingBox) box.union(o.geometry.boundingBox.clone().applyMatrix4(m.multiplyMatrices(inv, o.matrixWorld)));
    });
    return box.isEmpty() ? new THREE.Vector3(1, 1, 1) : box.getSize(new THREE.Vector3());
  }
  function edDraw() {
    if (!edShown()) return;
    const P = ed.P, p = ed.pick, body = ed.w.body; ed.P.cube.updateMatrixWorld(true);
    let at = null, an = '', ab = '', detail = '', place = null, turn = null, scale = null;
    if (ed.hid && p) { const c = edMine().getCenter(new THREE.Vector3()); P.cube.worldToLocal(c); ed.holder.position.sub(c); P.cube.updateMatrixWorld(true); }
    if (p && p.kind === 'worn') {
      const part = edWornPart(p), off = edWornNode(p), w = (placer.worn(ed.who) || []).find(x => x.key === p.key), o = edWornTransform(p);
      at = off; an = part && !part.root ? part.name : w ? w.point : '';
      ab = part && !part.root ? ((placer.wearParts(ed.who, p.key) || []).find(x => x.id === part.parent) || {}).name || part.parent : ((placer.points(ed.who) || []).find(x => x.name === an) || {}).bone || '';
      detail = part ? '1/' + (part.resolution || 16) + ' block \u00b7 ' + (part.shape || 'box') : '';
      place = o && o.at; turn = o && o.turn; scale = o && o.scale;
      P.root.querySelector('[data-id]').textContent = part && !part.root ? part.name : p.key;
    } else if (p) {
      const j = p.joint && body.joints.get(p.joint); at = j ? j.pivot : null; an = p.part; ab = p.joint || ''; turn = p.joint ? body.lean(p.joint) : null;
    }
    // The gimbal belongs to the selected object, including its current turn. Reading the pivot itself on every draw keeps
    // its local axes attached during a drag instead of leaving them in the parent's or camera's previous alignment.
    if (at && ed.gizOn) { if (!ed.giz.shown()) edHandles(); ed.giz.at(at.getWorldPosition(new THREE.Vector3()), at.getWorldQuaternion(new THREE.Quaternion())); } else ed.giz.hide();
    const r = P.root; r.querySelector('[data-an]').value = an;
    r.querySelector('[data-ab]').innerHTML = '<option>' + ab + '</option>';
    r.querySelector('[data-ar]').value = detail;
    r.querySelectorAll('[data-p]').forEach((inp, i) => { if (document.activeElement !== inp) inp.value = place ? place[i].toFixed(2) : p ? '0.00' : ''; inp.disabled = !place; });
    r.querySelectorAll('[data-t]').forEach((inp, i) => { if (document.activeElement !== inp) inp.value = turn ? Math.round(turn[i]) + '\u00b0' : ''; inp.disabled = !turn; });
    r.querySelectorAll('[data-s]').forEach((inp, i) => { if (document.activeElement !== inp) inp.value = scale ? Number(scale[i]).toFixed(2) : ''; inp.disabled = !scale; });
    for (const b of r.querySelectorAll('[data-xform]')) { b.classList.toggle('on', b.dataset.xform === ed.transform); b.disabled = !scale; }
    for (const b of r.querySelectorAll('[data-pose]')) b.classList.toggle('on', b.dataset.pose === ed.pose);
    const skinActions = r.querySelector('.skinEditActions'); skinActions.hidden = !ed.skinEdit;
    r.querySelector('[data-a=skinOverwrite]').disabled = !ed.skinEdit || !ed.skinEdit.name;
    r.querySelector('[data-a=confirm]').textContent = ed.skinEdit ? 'Keep without saving skin' : 'Confirm';
    r.querySelector('[data-a=reset]').disabled = !ed.kept; r.querySelector('[data-a=resetPosition]').disabled = !p || p.kind !== 'worn'; r.querySelector('[data-a=trim]').disabled = !ed.grew;
    // Grow only for a body part: a worn piece keeps its own block of bits.
    r.querySelector('.att.grow').style.display = ed.grew ? '' : 'none';
    for (const [k, v] of [['gr', GROW.reach], ['gc', GROW.cap]]) { const inp = r.querySelector('[data-' + k + ']'); if (document.activeElement !== inp) inp.value = String(v); }
    edTreeDraw();
    P.draw();
  }
  return {
    open, tick, render, draw, showTab, showCharacter, boxFromOld, tab: () => st.tab, shown: () => !!root && (!root.hidden || !charRoot.hidden || edShown()), who: () => st.who,
    // For the self-test: slots by key, the selected slot, Edit and Model editor, and the editor's own steps.
    put: (slot, item) => { const ok = put(slot, item); draw(); return ok; }, takeOff: slot => { const ok = takeOff(slot); draw(); return ok; },
    selected: () => st.sel,
    select: slot => { st.sel = slot; const s = slotList().find(x => x.key === slot), z = s && zonesNow().find(x => x.takes.includes(s.takes)); if (z) st.zone = z.name; draw(); return st.sel; }, edit: () => edOpen(st.who, st.sel ? st.slots.get(st.sel) : null), model: () => edOpen(st.who, null),
    compare: (item, index = 0) => { st.compare = WEARABLES[item] ? item : null; st.compareAt = st.compare ? Number(index) || 0 : -1; draw(); return st.compare; },
    swivel: deg => { st.yaw = deg * RAD; return st.yaw; },
    // Each filled slot's icon as drawn: its box inside the slot, the slot's size and the inset.
    iconBoxes: () => [...root.querySelectorAll('.eqSlot.full')].map(el => {
      const r = el.getBoundingClientRect(), cs = getComputedStyle(el), inset = parseFloat(cs.paddingLeft) + parseFloat(cs.borderLeftWidth);
      const iw = +el.dataset.iw, ih = +el.dataset.ih, aw = r.width - 2 * inset, ah = r.height - 2 * inset, k = iw && ih ? Math.min(aw / iw, ah / ih) : 0;
      return { slot: el.dataset.eqslot, w: r.width, h: r.height, inset, dw: iw * k, dh: ih * k, fit: cs.backgroundSize };
    }),
    slotsShown: () => slotList().map(s => s.key + '=' + (st.slots.get(s.key) || '')), sets: () => setsFor().map(set => set.name), saveSet, wearSet,
    ed: {
      shown: edShown, painter: () => ed.P,
      // The looks history: its steps and where it stands, a step taken now, Undo and Redo.
      history: () => ({ steps: hist.steps.length, at: hist.at, list: hist.steps, kept: histKept() }), settle: () => histSettle(), undo: () => histGo(-1), redo: () => histGo(1), pick: (key, partId = 'root') => { edPick(key ? { kind: 'worn', key: wornKeyOf(key), partId } : null); return ed.pick && ed.pick.key; },
      pickPart(name) {
        const p = edBodyPart(name); if (!p) return null; edPick(p); return ed.pick.part;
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
      paintPart(colour) { if (!ed.pick || ed.pick.kind !== 'part' || (ed.w.kind === 'body' && ed.pick.colour === 'skin')) return false; ed.w.body.tint({ [ed.pick.colour]: hexOf(colour) }); edDraw(); return true; },
      pose: p => { ed.pose = p; placer.fitHold(ed.who, p); edDraw(); return ed.pose; },
      resetPosition: () => edResetPosition(), reset: () => { histReset(); return true; }, confirm: () => { edConfirm(); return true; }, cancel: () => { edLeave(false, true); return true; },
      parts: key => (placer.wearParts(ed.who, key || (ed.pick && ed.pick.key)) || []).map(p => ({ id: p.id, name: p.name, parent: p.parent, resolution: p.resolution, shape: p.shape })),
      part: () => ed.pick && ed.pick.kind === 'worn' ? ed.pick.partId || 'root' : null,
      transform: mode => { if (mode != null) { ed.transform = mode === 'resize' ? 'resize' : 'move'; edDraw(); } return ed.transform; },
      wornTransform: () => ed.pick && ed.pick.kind === 'worn' ? edWornTransform(ed.pick) : null,
      gizmo: () => ed.giz.shown(), gimbal: on => on === undefined ? ed.gizOn : edGizmo(on),
      gimbalHighlight: under => ed.giz.hover(under), gimbalHot: () => ed.giz.hot(), gimbalFrame: () => ed.giz.group.quaternion.toArray(),
      boxes: () => { let n = 0; ed.P.scene.traverse(o => { if (o.type === 'BoxHelper' || o.type === 'Box3Helper') n++; }); return n; }, place: () => [...ed.root.querySelectorAll('[data-p]')].map(i => i.value), title: () => ed.root.querySelector('[data-id]').textContent,
      size: () => ed.root.querySelector('.size').textContent, detail: () => ed.root.querySelector('[data-ar]').value, draw: () => edDraw(),
      side: s => { ed.P.turnTo(s); edDraw(); const on = ed.root.querySelector('[data-side].on'); return on ? on.dataset.side : ''; },
    },
  };
}
