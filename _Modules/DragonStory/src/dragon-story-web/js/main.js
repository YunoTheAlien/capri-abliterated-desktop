// DragonStory's page. The game is the mod's: this draws her area, her story, the rolls and choices, and the party's
// sheets, and sends what the player says, picks, rolls and writes. What the mod sends back is what is shown.
(function () {
  'use strict';
  var bridge = window.chrome && window.chrome.webview;
  var state = null, picked = null, tab = 'Main', pics = {}, waiting = false;
  var GROUNDS = { f: 'flagstone', c: 'cobblestone', w: 'wood-planks' };
  var PROPS = {
    campfire: [1, 1], column: [1, 1], 'dining-chair': [1, 1], door: [1, 1], grave: [1, 2],
    'ornate-door': [2, 1], sarcophagus: [1, 2], 'spike-trap': [1, 1], 'table-1x2': [1, 2]
  };
  var PIECES = ['wall-torch-lamp-1', 'wall-torch-lamp-2', 'wall-torch-lamp-3', 'wall-torch-lamp-4', 'shelf-1-wall', 'bookcase-1-wall'].concat(Object.keys(PROPS));
  var COLOURS = ['#e5a93a', '#4f9dd9', '#5fae6a', '#a77fd6', '#d9844f', '#4fc1c9'], FOE = '#e5645a';
  var ABILITIES = ['STR', 'DEX', 'CON', 'INT', 'WIS', 'CHA'];

  function $(id) { return document.getElementById(id); }
  function el(tag, cls, text) { var e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; }
  function send(what) { if (bridge) bridge.postMessage(what); }
  function clear(e) { while (e.firstChild) e.removeChild(e.firstChild); return e; }

  // ---------- pictures ----------

  function load(done) {
    var names = [], left;
    Object.keys(GROUNDS).forEach(function (k) { names.push('grounds/' + GROUNDS[k]); });
    PIECES.forEach(function (p) { names.push('pieces/' + p); });
    left = names.length;
    names.forEach(function (n) {
      var img = new Image();
      img.onload = img.onerror = function () { pics[n] = img.naturalWidth ? img : null; if (--left === 0) done(); };
      img.src = 'library/' + n + '.png';
    });
  }

  // ---------- the party ----------

  function party() { return state && state.party ? state.party : []; }
  function member(name) { var all = party(); for (var i = 0; i < all.length; i++) if (all[i].name.toLowerCase() === (name || '').toLowerCase()) return all[i]; return null; }
  function colour(name) {
    var all = party();
    for (var i = 0; i < all.length; i++) if (all[i].name.toLowerCase() === name.toLowerCase()) return COLOURS[i % COLOURS.length];
    return FOE;
  }
  function token(name, small) { var t = el('div', 'ptok' + (small ? ' sm' : ''), (name || '?').charAt(0).toUpperCase()); t.style.setProperty('--tc', colour(name || '')); return t; }

  // ---------- the map ----------

  function draw() {
    var can = $('map'), board = $('board'), area = state && state.area;
    var ctx = can.getContext('2d');
    if (!area) { can.width = can.height = 0; can.style.display = 'none'; return; }
    can.style.display = 'block';
    var W = area.width, H = area.height;
    var C = Math.max(8, Math.floor(Math.min((board.clientWidth - 2) / W, (board.clientHeight - 2) / H)));
    var ratio = window.devicePixelRatio || 1;
    can.style.width = W * C + 'px'; can.style.height = H * C + 'px';
    can.width = Math.round(W * C * ratio); can.height = Math.round(H * C * ratio);
    ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
    ctx.imageSmoothingQuality = 'high';
    ctx.fillStyle = '#0d0c0b'; ctx.fillRect(0, 0, W * C, H * C);
    var at = function (x, y) { return x < 0 || y < 0 || x >= W || y >= H ? '.' : area.grounds.charAt(y * W + x); };
    var shown = function (x, y) { return area.shown.charAt(y * W + x) === '1'; };
    // Grounds: each cell one third of its ground's picture, by where it is.
    for (var y = 0; y < H; y++) for (var x = 0; x < W; x++) {
      var g = at(x, y); if (g === '.') continue;
      var p = pics['grounds/' + GROUNDS[g]];
      if (p) { var s = p.naturalWidth / 3; ctx.drawImage(p, (x % 3) * s, (y % 3) * s, s, s, x * C, y * C, C, C); }
      else { ctx.fillStyle = '#5e5f5c'; ctx.fillRect(x * C, y * C, C, C); }
    }
    // Walls: a stone lip on every floor edge that meets the void.
    var lip = Math.max(2, Math.round(C * 9 / 64));
    for (y = 0; y < H; y++) for (x = 0; x < W; x++) {
      if (at(x, y) === '.') continue;
      [[0, -1], [0, 1], [-1, 0], [1, 0]].forEach(function (d) {
        if (at(x + d[0], y + d[1]) !== '.') return;
        var bx = x * C + (d[0] === 1 ? C - lip : 0), by = y * C + (d[1] === 1 ? C - lip : 0), bw = d[0] ? lip : C, bh = d[1] ? lip : C;
        ctx.fillStyle = '#2e2a26'; ctx.fillRect(bx, by, bw, bh);
        ctx.fillStyle = '#4e4840'; if (d[1]) ctx.fillRect(bx, by, bw, 2); else ctx.fillRect(bx, by, 2, bh);
      });
    }
    // Top-down room props from MapMaker's canonical package.
    (area.props || []).forEach(function (prop) {
      var name = prop.name || prop[0], x = prop.x == null ? prop[1] : prop.x, y = prop.y == null ? prop[2] : prop.y;
      var turn = prop.turn == null ? (+prop[3] || 0) : +prop.turn, size = PROPS[name], p = pics['pieces/' + name];
      if (!p || !size) return;
      var w = size[0] * C, h = size[1] * C;
      ctx.save();
      ctx.translate(x * C + w / 2, y * C + h / 2);
      ctx.rotate(turn * Math.PI / 180);
      ctx.drawImage(p, -w / 2, -h / 2, w, h);
      ctx.restore();
    });
    // Lamps on north walls, shelves on a south wall; a warm pool of light under each lamp.
    (area.lamps || []).forEach(function (l) { var p = pics['pieces/wall-torch-lamp-' + Math.max(1, Math.min(4, l[2]))]; if (p) ctx.drawImage(p, l[0] * C, l[1] * C - C / 16, C, C); });
    (area.shelves || []).forEach(function (s) {
      var p = pics['pieces/' + (s[2] ? 'bookcase-1-wall' : 'shelf-1-wall')]; if (!p) return;
      ctx.save(); ctx.translate(s[0] * C + C, s[1] * C + C / 2 + C / 16); ctx.rotate(Math.PI); ctx.drawImage(p, -C, -C / 2, 2 * C, C); ctx.restore();
    });
    ctx.save();
    ctx.beginPath();
    for (y = 0; y < H; y++) for (x = 0; x < W; x++) if (at(x, y) !== '.') ctx.rect(x * C, y * C, C, C);
    ctx.clip();
    ctx.globalCompositeOperation = 'screen';
    (area.lamps || []).forEach(function (l) {
      var cx = l[0] * C + C / 2, cy = l[1] * C + C * 0.8, r = C * 2.6;
      var glow = ctx.createRadialGradient(cx, cy, 0, cx, cy, r);
      glow.addColorStop(0, 'rgba(255,170,80,0.34)'); glow.addColorStop(1, 'rgba(255,170,80,0)');
      ctx.fillStyle = glow; ctx.fillRect(cx - r, cy - r, 2 * r, 2 * r);
    });
    ctx.restore();
    // The grid.
    ctx.strokeStyle = 'rgba(0,0,0,0.3)'; ctx.lineWidth = 1; ctx.beginPath();
    for (x = 0; x <= W; x++) { ctx.moveTo(x * C + .5, 0); ctx.lineTo(x * C + .5, H * C); }
    for (y = 0; y <= H; y++) { ctx.moveTo(0, y * C + .5); ctx.lineTo(W * C, y * C + .5); }
    ctx.stroke();
    // Traps found or sprung: a dashed red square, a sprung one opened.
    var tags = [];
    (area.traps || []).forEach(function (t) {
      if (!t.found && !t.sprung) return;
      var m = C * 0.1;
      var spike = pics['pieces/spike-trap'];
      if (spike) { ctx.save(); ctx.globalAlpha = t.sprung ? 0.45 : 0.9; ctx.drawImage(spike, t.x * C, t.y * C, C, C); ctx.restore(); }
      if (t.sprung) { ctx.fillStyle = 'rgba(0,0,0,0.6)'; ctx.fillRect(t.x * C + m * 1.5, t.y * C + m * 1.5, C - 3 * m, C - 3 * m); }
      ctx.setLineDash([C / 10, C / 14]); ctx.strokeStyle = 'rgba(229,100,90,0.9)'; ctx.lineWidth = Math.max(2, C / 22);
      ctx.strokeRect(t.x * C + m, t.y * C + m, C - 2 * m, C - 2 * m); ctx.setLineDash([]);
      tags.push({ x: t.x * C - C * 0.4, y: (t.y + 1) * C + 4, text: (t.kind || 'Trap').toUpperCase() + (t.sprung ? ', SPRUNG' : ' · DC ' + t.dc), dim: t.sprung });
    });
    // Fog over what the party hasn't seen.
    ctx.fillStyle = 'rgba(10,9,8,0.84)';
    for (y = 0; y < H; y++) for (x = 0; x < W; x++) if (at(x, y) !== '.' && !shown(x, y)) ctx.fillRect(x * C, y * C, C, C);
    var rooms = area.rooms || [];
    for (var i = Math.max(0, rooms.length - area.bosses); i < rooms.length; i++) tags.push({ x: rooms[i][0] * C + C / 3, y: rooms[i][1] * C + C / 3, text: 'BOSS ROOM', fog: true });
    // Tokens: the party's colours, foes red; one down crossed out; foes in the fog stay hidden.
    (area.tokens || []).forEach(function (t) {
      if (!t.party && !shown(t.x, t.y)) return;
      var cx = t.x * C + C / 2, cy = t.y * C + C / 2, r = C * 0.4, tc = t.party ? colour(t.name) : FOE;
      ctx.save();
      if (t.down) ctx.globalAlpha = 0.55;
      ctx.shadowColor = '#000'; ctx.shadowBlur = C / 8; ctx.shadowOffsetY = C / 32;
      var fill = ctx.createRadialGradient(cx - r * .25, cy - r * .3, r * .1, cx, cy, r);
      fill.addColorStop(0, '#fff'); fill.addColorStop(0.25, tc); fill.addColorStop(1, tc);
      ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.fillStyle = fill; ctx.fill();
      ctx.shadowColor = 'transparent';
      ctx.lineWidth = Math.max(1.5, C / 24); ctx.strokeStyle = '#111'; ctx.stroke();
      if (picked && t.name.toLowerCase() === picked.toLowerCase()) { ctx.beginPath(); ctx.arc(cx, cy, r + C / 14, 0, Math.PI * 2); ctx.strokeStyle = '#e5a93a'; ctx.lineWidth = Math.max(2, C / 18); ctx.stroke(); }
      ctx.fillStyle = '#141210'; ctx.font = '700 ' + Math.round(C * 0.42) + 'px Bahnschrift, "Arial Narrow", sans-serif';
      ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(t.name.charAt(0).toUpperCase(), cx, cy + 1);
      if (t.down) { ctx.globalAlpha = 1; ctx.fillStyle = '#fff'; ctx.font = Math.round(C * 0.55) + 'px sans-serif'; ctx.fillText('✕', cx, cy); }
      ctx.restore();
    });
    // Tags.
    ctx.font = '600 ' + Math.max(9, Math.round(C * 0.3)) + 'px Bahnschrift, "Arial Narrow", sans-serif';
    ctx.textAlign = 'left'; ctx.textBaseline = 'middle';
    tags.forEach(function (t) {
      var w = ctx.measureText(t.text).width + 14, h = Math.max(15, C * 0.5);
      var x = Math.max(2, Math.min(W * C - w - 2, t.x)), y = Math.max(2, Math.min(H * C - h - 2, t.y));
      ctx.fillStyle = t.fog ? 'rgba(14,13,12,0.7)' : 'rgba(20,18,16,0.9)'; ctx.fillRect(x, y, w, h);
      ctx.setLineDash(t.fog ? [4, 3] : []); ctx.strokeStyle = t.fog ? '#5a5045' : t.dim ? '#403833' : '#8a6526'; ctx.lineWidth = 1;
      ctx.strokeRect(x + .5, y + .5, w - 1, h - 1); ctx.setLineDash([]);
      ctx.fillStyle = t.fog ? '#b9ada0' : t.dim ? '#74695f' : '#e5a93a'; ctx.fillText(t.text, x + 7, y + h / 2 + 1);
    });
    draw.cell = C;
  }

  $('map').addEventListener('click', function (e) {
    var area = state && state.area, C = draw.cell; if (!area || !C) return;
    var r = $('map').getBoundingClientRect(), x = Math.floor((e.clientX - r.left) / C), y = Math.floor((e.clientY - r.top) / C);
    (area.tokens || []).forEach(function (t) { if (t.party && t.x === x && t.y === y) { picked = t.name; render(); } });
  });

  // ---------- the area panel ----------

  function lib() {
    var area = state && state.area;
    $('seed').textContent = area ? area.seed : '–';
    var used = {}, sw = clear($('grounds'));
    if (area) for (var i = 0; i < area.grounds.length; i++) used[area.grounds.charAt(i)] = 1;
    Object.keys(GROUNDS).forEach(function (k) {
      if (!used[k]) return;
      var d = el('div'); d.title = GROUNDS[k].replace('-', ' ');
      d.style.backgroundImage = 'url(library/grounds/' + GROUNDS[k] + '.png)'; sw.appendChild(d);
    });
    var ord = clear($('order'));
    (state && state.order || []).forEach(function (o) {
      var row = el('div', o.down ? 'dn' : '');
      row.appendChild(token(o.name, true));
      row.appendChild(el('span', '', o.name));
      var bar = el('span', 'hpb'), fill = el('i', o.party ? '' : 'foe');
      fill.style.width = Math.max(0, Math.min(100, o.maxHp ? 100 * o.hp / o.maxHp : 0)) + '%';
      bar.appendChild(fill); row.appendChild(bar); ord.appendChild(row);
    });
    $('credit').textContent = state ? state.credit : '';
  }

  // ---------- her story ----------

  function story() {
    var s = state || {}, who = member(picked);
    $('scene').textContent = s.scene || '';
    $('her').className = 'her' + (s.asking || waiting ? ' thinking' : '');
    $('her-words').textContent = 'She is the game master' + (s.order && s.order.length ? ': round ' + s.round : '');
    $('story-head').textContent = s.order && s.order.length ? 'ROUND ' + s.round : (s.scene || '').toUpperCase();
    var chips = clear($('chips'));
    (s.order || []).forEach(function (o) { if (!o.party && !o.down) chips.appendChild(el('span', 'chip', o.name + ' HP ' + o.hp)); });
    var area = s.area;
    if (area) (area.traps || []).forEach(function (t) { if (t.found && !t.sprung) chips.appendChild(el('span', 'chip', (t.kind || 'Trap') + ' found')); });
    $('tell').textContent = s.story || '';
    var rolls = clear($('rolls'));
    (s.rolls || []).forEach(function (r) { rolls.appendChild(rollLine(r)); });
    var chs = clear($('choices'));
    (s.choices || []).forEach(function (c, i) {
      var b = el('button', 'ch'); b.appendChild(el('span', '', String(i + 1))); b.appendChild(document.createTextNode(c));
      b.addEventListener('click', function () { pick(i + 1); }); chs.appendChild(b);
    });
    $('say-who').textContent = who ? who.name : '';
    document.querySelector('.say').className = 'say' + (s.asking || waiting ? ' off' : '');
  }

  // A roll's words with its dice in gold and a hit or a pass in green, a miss or a fail in red.
  function rollLine(text) {
    var d = el('div', 'roll'), re = /(\(([\d, ]+)\))|(a hit|passed|succeeds|a critical hit)|(a miss|failed|fails|a natural 1, a miss)/g, last = 0, m;
    while ((m = re.exec(text))) {
      d.appendChild(document.createTextNode(text.slice(last, m.index)));
      if (m[1]) { d.appendChild(document.createTextNode('(')); d.appendChild(el('b', '', m[2])); d.appendChild(document.createTextNode(')')); }
      else d.appendChild(el('em', m[4] ? 'no' : '', m[0]));
      last = re.lastIndex;
    }
    d.appendChild(document.createTextNode(text.slice(last)));
    return d;
  }

  function pick(n) { if (state && !state.asking && !waiting && state.choices && n <= state.choices.length) { waiting = true; send({ choice: n }); story(); } }

  $('say').addEventListener('keydown', function (e) {
    if (e.key !== 'Enter') return;
    var words = this.value.trim(); if (!words || (state && state.asking) || waiting) return;
    var who = member(picked);
    waiting = true;
    send({ say: who ? who.name + ': ' + words : words });
    this.value = '';
    story();
  });

  function roll() { var what = $('roll-what').value.trim(); if (what) send({ roll: what }); }
  $('btn-roll').addEventListener('click', roll);
  $('rail-roll').addEventListener('click', function () { $('roll-what').focus(); $('roll-what').select(); });
  $('roll-what').addEventListener('keydown', function (e) { if (e.key === 'Enter') roll(); });
  function newArea() { send({ area: 1, rooms: +$('ask-rooms').value || 6, bosses: +$('ask-bosses').value || 0, traps: +$('ask-traps').value || 0 }); }
  $('btn-area').addEventListener('click', newArea);
  $('rail-area').addEventListener('click', newArea);
  document.addEventListener('keydown', function (e) {
    var t = e.target; if (t && (t.tagName === 'INPUT' || t.tagName === 'SELECT' || t.isContentEditable)) return;
    if (e.key >= '1' && e.key <= '3') pick(+e.key);
  });

  // ---------- the sheet ----------

  function write(field, value) { if (picked) send({ sheet: picked, field: field, value: String(value) }); }

  // A field written in place: one line (Enter ends it) or a block; sent when it's left changed.
  function ed(field, value, block) {
    var e = el('div', 'ed' + (block ? ' block' : ''), value || '');
    e.contentEditable = 'plaintext-only'; e.spellcheck = true;
    e.addEventListener('keydown', function (k) { if (k.key === 'Enter' && !block) { k.preventDefault(); e.blur(); } if (k.key === 'Escape') { e.textContent = value || ''; e.blur(); } });
    e.addEventListener('blur', function () { var now = e.textContent.trim(); if (now !== (value || '')) { value = now; write(field, now); } settle(); });
    return e;
  }
  function num(field, value) {
    var e = el('input', 'num'); e.type = 'number'; e.value = value;
    e.addEventListener('change', function () { write(field, e.value); });
    e.addEventListener('keydown', function (k) { if (k.key === 'Enter') e.blur(); });
    e.addEventListener('blur', settle);
    return e;
  }
  function labelled(cls, label, body) { var d = el('div', cls); d.appendChild(el('span', '', label)); d.appendChild(body); return d; }
  function head(text, extra) { var h = el('div', 'h', text); if (extra) h.appendChild(extra); return h; }
  function words(sheet, field) { return sheet.words && sheet.words[field] || ''; }

  function picks() {
    var row = clear($('picks'));
    party().forEach(function (p) {
      var b = el('button', 'pk' + (picked && p.name.toLowerCase() === picked.toLowerCase() ? ' on' : ''));
      b.appendChild(token(p.name, true)); b.appendChild(el('span', '', p.name));
      b.addEventListener('click', function () { picked = p.name; render(); });
      row.appendChild(b);
    });
    var add = el('div', 'pk add'), name = el('input'), plus = el('button', '', '+');
    name.maxLength = 40; name.setAttribute('aria-label', 'Name');
    var made = function () { var n = name.value.trim(); if (n) { picked = n; send({ add: n }); name.value = ''; } };
    name.addEventListener('keydown', function (k) { if (k.key === 'Enter') made(); });
    plus.addEventListener('click', made);
    add.appendChild(name); add.appendChild(plus); row.appendChild(add);
  }

  function sheet() {
    var box = clear($('sheet')), s = member(picked);
    if (!s) return;
    var all = party(), at = all.indexOf(s);
    var ih = el('div', 'ih'); ih.appendChild(el('span', 'kind', 'CHARACTER')); ih.appendChild(el('span', 'code', 'PC' + (at + 1)));
    var x = el('button', 'x', '✕'); x.title = 'Remove ' + s.name;
    x.addEventListener('click', function () { if (x.dataset.sure) { send({ remove: s.name }); picked = null; } else { x.dataset.sure = 1; x.style.color = '#e5645a'; } });
    ih.appendChild(x); box.appendChild(ih);
    box.appendChild(el('div', 'big', s.name));
    var who = el('div', 'who');
    who.appendChild(ed('class', words(s, 'class'))); who.appendChild(el('span', '', 'Level')); who.appendChild(num('level', s.level));
    ['background', 'species', 'alignment'].forEach(function (f) { who.appendChild(el('span', 'dot', '·')); who.appendChild(ed(f, words(s, f))); });
    who.appendChild(el('span', 'dot', '·')); who.appendChild(el('span', '', 'XP')); who.appendChild(ed('xp', words(s, 'xp')));
    box.appendChild(who);
    var tabs = el('div', 'tabs');
    ['Main', 'Details', 'Spells'].forEach(function (t) {
      var b = el('button', t === tab ? 'on' : '', t); b.addEventListener('click', function () { tab = t; sheet(); }); tabs.appendChild(b);
    });
    box.appendChild(tabs);
    if (tab === 'Main') main(box, s); else if (tab === 'Details') details(box, s); else spells(box, s);
  }

  function main(box, s) {
    var ab = el('div', 'ab');
    s.abilities.forEach(function (a) {
      var d = el('div'); d.appendChild(el('span', '', a.name)); d.appendChild(el('b', '', a.mod));
      var score = el('input'); score.type = 'number'; score.value = a.score;
      score.addEventListener('change', function () { write(a.name.toLowerCase(), score.value); });
      score.addEventListener('blur', settle);
      d.appendChild(score); ab.appendChild(d);
    });
    box.appendChild(ab);
    var bxs = el('div', 'bxs');
    bxs.appendChild(labelled('bx', 'Armour class', num('ac', s.ac)));
    bxs.appendChild(labelled('bx', 'Initiative', el('b', '', s.initiative)));
    bxs.appendChild(labelled('bx', 'Speed', ed('speed', words(s, 'speed'))));
    bxs.appendChild(labelled('bx', 'Proficiency', el('b', '', s.proficiency)));
    bxs.appendChild(labelled('bx', 'Inspiration', ed('inspiration', words(s, 'inspiration'))));
    box.appendChild(bxs);
    var hp = el('div', 'hp'), top = el('div', 'hpt');
    top.appendChild(el('span', '', 'HIT POINTS')); top.appendChild(num('hp', s.hp)); top.appendChild(el('i', '', 'of')); top.appendChild(num('maxHp', s.maxHp));
    if (s.state) top.appendChild(el('span', 'st', s.state.toUpperCase()));
    var tmp = el('span', 'tmp'); tmp.appendChild(el('span', '', 'TEMP ')); tmp.appendChild(num('tempHp', s.tempHp)); top.appendChild(tmp);
    hp.appendChild(top);
    var bar = el('div', 'bar'), fill = el('div'); fill.style.width = Math.max(0, Math.min(100, s.maxHp ? 100 * s.hp / s.maxHp : 0)) + '%'; bar.appendChild(fill); hp.appendChild(bar);
    var hpr = el('div', 'hpr'), dice = el('span', '', 'Hit dice '), die = el('select');
    ['d6', 'd8', 'd10', 'd12'].forEach(function (d) { var o = el('option', '', d); o.value = d; if (d === s.hitDie) o.selected = true; die.appendChild(o); });
    die.addEventListener('change', function () { write('hitDie', die.value); });
    dice.appendChild(el('b', '', s.hitDiceLeft + ' of ' + s.level)); dice.appendChild(document.createTextNode(' ')); dice.appendChild(die);
    var deaths = el('span', '', 'Death saves ');
    var mark = function (n, cls) { var b = el('b', 'ds' + cls, ''); for (var i = 0; i < 3; i++) b.textContent += i < n ? '●' : '○'; return b; };
    deaths.appendChild(mark(s.deathOks, '')); deaths.appendChild(document.createTextNode(' ')); deaths.appendChild(mark(s.deathFails, ' f'));
    hpr.appendChild(dice); hpr.appendChild(deaths); hp.appendChild(hpr); box.appendChild(hp);

    box.appendChild(head('SAVING THROWS'));
    var saves = el('div', 'g2');
    s.saves.forEach(function (v) { saves.appendChild(markRow(v.name, v.bonus, v.on, 'save:' + v.name)); });
    box.appendChild(saves);
    box.appendChild(head('SKILLS', el('span', 'pp', 'Passive Perception ' + s.passive)));
    var skills = el('div', 'g2');
    s.skills.forEach(function (v) { var r = markRow(v.name, v.bonus, v.on, 'skill:' + v.name); r.querySelector('span').appendChild(el('u', '', ' ' + v.ability)); skills.appendChild(r); });
    box.appendChild(skills);

    box.appendChild(head('ATTACKS AND SPELLCASTING'));
    box.appendChild(attacks(s));
    box.appendChild(head('OTHER PROFICIENCIES AND LANGUAGES')); box.appendChild(ed('proficiencies', words(s, 'proficiencies'), true));
    box.appendChild(head('EQUIPMENT')); box.appendChild(ed('equipment', words(s, 'equipment'), true));
    var coins = el('div', 'coins');
    ['cp', 'sp', 'ep', 'gp', 'pp'].forEach(function (c) { coins.appendChild(labelled('', c.toUpperCase(), ed(c, words(s, c)))); });
    box.appendChild(coins);
    [['traits', 'PERSONALITY TRAITS'], ['ideals', 'IDEALS'], ['bonds', 'BONDS'], ['flaws', 'FLAWS'], ['features', 'FEATURES AND TRAITS']].forEach(function (f) {
      box.appendChild(head(f[1])); box.appendChild(ed(f[0], words(s, f[0]), true));
    });
  }

  function markRow(name, bonus, on, field) {
    var r = el('div', 'mk'); r.appendChild(el('em', on ? 'on' : '')); r.appendChild(el('span', '', name)); r.appendChild(el('b', '', bonus));
    r.addEventListener('click', function () { write(field, on ? '0' : '1'); });
    return r;
  }

  // The attacks as rows of name, damage, type and ability; the bonus and damage the rules make shown beside them.
  function attacks(s) {
    var t = el('table', 'at'), hr = el('tr');
    ['Name', 'Atk', 'Damage', 'Type', ''].forEach(function (h) { hr.appendChild(el('th', '', h)); });
    t.appendChild(hr);
    var lines = (s.attackLines || []).map(function (a) { return { name: a.name, damage: a.damage, type: a.type, ability: a.ability }; });
    var save = function () { write('attacks', lines.filter(function (a) { return a.name.trim(); }).map(function (a) { return [a.name, a.damage, a.type, a.ability].join(' | '); }).join('; ')); };
    lines.forEach(function (a, i) {
      var tr = el('tr'), shown = s.attacks[i] || {};
      var cell = function (key, w) {
        var td = el('td'), input = el('input'); input.value = a[key] || ''; if (w) td.style.width = w;
        input.addEventListener('change', function () { a[key] = input.value.replace(/[|;]/g, ' ').trim(); save(); });
        input.addEventListener('blur', settle);
        td.appendChild(input); return td;
      };
      tr.appendChild(cell('name'));
      var b = el('td', 'b', shown.bonus || ''); b.title = shown.damage || ''; tr.appendChild(b);
      tr.appendChild(cell('damage', '62px'));
      tr.appendChild(cell('type', '86px'));
      var abil = el('select'); ABILITIES.forEach(function (n) { var o = el('option', '', n); if (n === a.ability) o.selected = true; abil.appendChild(o); });
      abil.addEventListener('change', function () { a.ability = abil.value; save(); });
      var tdx = el('td'), x = el('button', 'x', '✕');
      x.addEventListener('click', function () { lines.splice(i, 1); save(); });
      tdx.appendChild(abil); tdx.appendChild(x); tr.appendChild(tdx);
      t.appendChild(tr);
    });
    var tr = el('tr'), td = el('td'), plus = el('button', 'plus', '+');
    td.colSpan = 5;
    plus.addEventListener('click', function () { lines.push({ name: 'Unarmed strike', damage: '1', type: 'Bludgeoning', ability: 'STR' }); save(); });
    td.appendChild(plus); tr.appendChild(td); t.appendChild(tr);
    return t;
  }

  function details(box, s) {
    var det = el('div', 'det'), por = el('div', 'por'), por2 = token(s.name);
    por.appendChild(por2); det.appendChild(por);
    var dg = el('div', 'dg');
    [['age', 'Age'], ['height', 'Height'], ['weight', 'Weight'], ['eyes', 'Eyes'], ['skin', 'Skin'], ['hair', 'Hair']].forEach(function (f) { dg.appendChild(labelled('', f[1], ed(f[0], words(s, f[0])))); });
    det.appendChild(dg); box.appendChild(det);
    box.appendChild(head('ALLIES AND ORGANISATIONS'));
    var org = el('div', 'org'), right = el('div');
    org.appendChild(el('div', 'sym', '◆'));
    right.appendChild(ed('faction', words(s, 'faction'))); right.appendChild(ed('allies', words(s, 'allies'), true));
    org.appendChild(right); box.appendChild(org);
    [['more features', 'MORE FEATURES AND TRAITS'], ['backstory', 'BACKSTORY'], ['treasure', 'TREASURE']].forEach(function (f) { box.appendChild(head(f[1])); box.appendChild(ed(f[0], words(s, f[0]), true)); });
    box.appendChild(head('PLAYER')); box.appendChild(ed('player', words(s, 'player')));
  }

  // A list of spells shown as marks (a '*' after one prepared), written as plain text when clicked.
  function spellList(field, value) {
    var list = el('div', 'sl');
    (value || '').split(';').map(function (n) { return n.trim(); }).filter(Boolean).forEach(function (n) {
      var on = /\*$/.test(n), d = el('div'); d.appendChild(el('em', on ? 'on' : '')); d.appendChild(document.createTextNode(n.replace(/\*$/, '').trim())); list.appendChild(d);
    });
    list.addEventListener('click', function () { var e = ed(field, value, true); list.parentNode.replaceChild(e, list); e.focus(); });
    return list;
  }

  function spells(box, s) {
    var bxs = el('div', 'bxs'), abil = el('select');
    abil.appendChild(el('option', '', ''));
    ABILITIES.forEach(function (n) { var o = el('option', '', n); if (n === (words(s, 'spell ability') || '').toUpperCase().slice(0, 3)) o.selected = true; abil.appendChild(o); });
    abil.addEventListener('change', function () { write('spell ability', abil.value); });
    bxs.appendChild(labelled('bx', 'Spellcasting class', ed('spell class', words(s, 'spell class'))));
    bxs.appendChild(labelled('bx', 'Ability', abil));
    bxs.appendChild(labelled('bx', 'Save DC', el('b', '', s.spellDc || '–')));
    bxs.appendChild(labelled('bx', 'Attack', el('b', '', s.spellAttack || '–')));
    box.appendChild(bxs);
    box.appendChild(head('CANTRIPS')); box.appendChild(spellList('cantrips', words(s, 'cantrips')));
    for (var L = 1; L <= 9; L++) (function (L) {
      var parts = (words(s, 'slots' + L) || '0/0').split('/'), total = Math.max(0, Math.min(9, parseInt(parts[0], 10) || 0)), used = Math.max(0, Math.min(total, parseInt(parts[1], 10) || 0));
      var slots = el('span', 'slots');
      for (var i = 0; i < total; i++) (function (i) {
        var b = el('span', 'slot' + (i < used ? ' used' : ''));
        b.addEventListener('click', function () { write('slots' + L, total + '/' + (i < used ? i : i + 1)); });
        slots.appendChild(b);
      })(i);
      var count = el('input', 'num'); count.type = 'number'; count.min = 0; count.max = 9; count.value = total;
      count.addEventListener('change', function () { var n = Math.max(0, Math.min(9, parseInt(count.value, 10) || 0)); write('slots' + L, n + '/' + Math.min(used, n)); });
      count.addEventListener('blur', settle);
      slots.appendChild(count);
      box.appendChild(head('LEVEL ' + L, slots));
      box.appendChild(spellList('spells' + L, words(s, 'spells' + L)));
    })(L);
  }

  // A complete, deterministic page state for numbered visual checks. It is used only for an explicit
  // ?review=1 file/page load; an installed DragonStory page still waits for the mod's real state.
  function reviewState() {
    function person(name, level, scores, colourIndex) {
      var abilityNames = ['STR', 'DEX', 'CON', 'INT', 'WIS', 'CHA'];
      var abilities = scores.map(function (score, i) { var mod = Math.floor((score - 10) / 2); return { name: abilityNames[i], score: score, mod: (mod >= 0 ? '+' : '') + mod }; });
      var skillNames = [['Acrobatics', 'DEX'], ['Animal handling', 'WIS'], ['Arcana', 'INT'], ['Athletics', 'STR'], ['Deception', 'CHA'], ['History', 'INT'], ['Insight', 'WIS'], ['Intimidation', 'CHA'], ['Investigation', 'INT'], ['Medicine', 'WIS'], ['Nature', 'INT'], ['Perception', 'WIS'], ['Performance', 'CHA'], ['Persuasion', 'CHA'], ['Religion', 'INT'], ['Sleight of hand', 'DEX'], ['Stealth', 'DEX'], ['Survival', 'WIS']];
      var words = {
        'class': colourIndex ? 'Wizard' : 'Ranger', background: colourIndex ? 'Sage' : 'Wayfinder', species: colourIndex ? 'Human' : 'Elf', alignment: 'Neutral good', xp: '14,000', player: 'Player', speed: '30 ft', inspiration: '1',
        proficiencies: colourIndex ? 'Arcana, history, calligrapher tools; Common and Draconic.' : 'Light armour, medium armour, shields, martial weapons; Common and Elvish.',
        equipment: colourIndex ? 'Spellbook; ink; travelling cloak; component pouch.' : 'Longbow; two shortswords; explorer pack; rope; bedroll.', cp: '6', sp: '18', ep: '0', gp: colourIndex ? '74' : '96', pp: '0',
        traits: colourIndex ? 'Always takes notes when a mystery appears.' : 'Quietly checks every doorway before entering.', ideals: 'Knowledge should protect people.', bonds: 'The party brought me home once.', flaws: 'I keep going when I should rest.', features: colourIndex ? 'Arcane recovery; ritual casting; school training.' : 'Favoured terrain; fighting style; field medicine.',
        age: colourIndex ? '28' : '112', height: colourIndex ? '5 ft 8 in' : '5 ft 7 in', weight: colourIndex ? '150 lb' : '126 lb', eyes: colourIndex ? 'Grey' : 'Hazel', skin: 'Warm cream', hair: colourIndex ? 'Black' : 'Chestnut',
        allies: 'Lantern Wardens; the River Archive.', faction: 'Lantern Wardens', 'more features': 'Keeps a field journal and a map of every safe route.', backstory: 'The road into Embervault began with a missing survey crew and a lantern found burning underground.', treasure: 'Carved moonstone; brass key; sealed letter.',
        'spell class': colourIndex ? 'Wizard' : 'Ranger', 'spell ability': colourIndex ? 'INT' : 'WIS', cantrips: colourIndex ? 'Light*; Mage Hand*; Ray of Frost' : 'Guidance*',
        slots1: '4/1', spells1: colourIndex ? 'Detect Magic*; Shield*; Sleep; Magic Missile*' : 'Cure Wounds*; Hunter Mark*; Goodberry', slots2: '3/1', spells2: colourIndex ? 'Misty Step*; Web*; Darkvision' : 'Pass without Trace*; Lesser Restoration', slots3: '2/0', spells3: colourIndex ? 'Counterspell*; Fireball' : 'Plant Growth*', slots4: '0/0', spells4: '', slots5: '0/0', spells5: '', slots6: '0/0', spells6: '', slots7: '0/0', spells7: '', slots8: '0/0', spells8: '', slots9: '0/0', spells9: ''
      };
      return {
        name: name, level: level, words: words, abilities: abilities,
        saves: abilities.map(function (a, i) { return { name: a.name, on: i === 1 || i === 4, bonus: i === 1 ? '+7' : i === 4 ? '+6' : a.mod }; }),
        skills: skillNames.map(function (s, i) { return { name: s[0], ability: s[1], on: [0, 6, 11, 16, 17].indexOf(i) >= 0, bonus: [0, 11, 16].indexOf(i) >= 0 ? '+7' : '+3' }; }),
        attackLines: colourIndex ? [{ name: 'Quarterstaff', damage: '1d6', type: 'Bludgeoning', ability: 'STR' }] : [{ name: 'Longbow', damage: '1d8', type: 'Piercing', ability: 'DEX' }, { name: 'Shortsword', damage: '1d6', type: 'Piercing', ability: 'DEX' }],
        attacks: colourIndex ? [{ name: 'Quarterstaff', bonus: '+3', damage: '1d6+1 bludgeoning' }] : [{ name: 'Longbow', bonus: '+7', damage: '1d8+4 piercing' }, { name: 'Shortsword', bonus: '+7', damage: '1d6+4 piercing' }],
        ac: colourIndex ? 13 : 16, initiative: colourIndex ? '+2' : '+4', proficiency: '+3', passive: colourIndex ? 14 : 16,
        hp: colourIndex ? 31 : 44, maxHp: colourIndex ? 38 : 52, tempHp: 0, hitDie: colourIndex ? 'd6' : 'd10', hitDiceLeft: colourIndex ? 4 : 5, deathOks: 0, deathFails: 0, state: '', spellDc: colourIndex ? '15' : '14', spellAttack: colourIndex ? '+7' : '+6'
      };
    }
    var width = 25, height = 17, cells = new Array(width * height).fill('.'), shown = new Array(width * height).fill('0');
    var rooms = [[1, 1, 6, 5], [10, 1, 6, 5], [18, 2, 6, 5], [17, 10, 7, 6]];
    function floor(x, y, w, h, kind) { for (var cy = y; cy < y + h; cy++) for (var cx = x; cx < x + w; cx++) { cells[cy * width + cx] = kind; shown[cy * width + cx] = '1'; } }
    rooms.forEach(function (room, i) { floor(room[0], room[1], room[2], room[3], i === rooms.length - 1 ? 'w' : 'f'); });
    floor(7, 3, 3, 1, 'c'); floor(13, 6, 1, 5, 'c'); floor(14, 10, 3, 1, 'c'); floor(21, 7, 1, 3, 'c');
    return {
      scene: 'Embervault · The lantern below', round: 3, asking: false,
      credit: 'Compatible with fifth edition. Rules base: SRD 5.2.1, CC BY 4.0.',
      party: [person('Aria', 6, [12, 18, 14, 11, 16, 10], 0), person('Bram', 6, [10, 14, 13, 18, 15, 12], 1)],
      order: [{ name: 'Aria', party: true, hp: 44, maxHp: 52 }, { name: 'Ash hound', party: false, hp: 11, maxHp: 22 }, { name: 'Bram', party: true, hp: 31, maxHp: 38 }, { name: 'Vault keeper', party: false, hp: 58, maxHp: 71 }],
      story: 'The brass door settles behind you. Warm light moves across the old flagstones, but the nearest flame has no smoke. Beyond the carved columns, something drags a chain through the archive.',
      rolls: ['Aria Perception check: (17) + 6 = 23, passed', 'Ash hound attacks Aria: (8) + 4 = 12 against AC 16, a miss'],
      choices: ['Follow the chain into the archive', 'Inspect the smoke-free campfire', 'Ask Bram to read the sealed door'],
      area: { seed: 48213, width: width, height: height, bosses: 1, room: 2, grounds: cells.join(''), shown: shown.join(''), rooms: rooms,
        traps: [{ x: 13, y: 8, room: 2, dc: 15, kind: 'Spike trap', found: true, sprung: false }],
        tokens: [{ name: 'Aria', x: 19, y: 4, party: true }, { name: 'Bram', x: 20, y: 5, party: true }, { name: 'Ash hound', x: 22, y: 4, party: false }, { name: 'Vault keeper', x: 20, y: 12, party: false }],
        lamps: [[2, 1, 1], [5, 1, 2], [11, 1, 3], [14, 1, 4], [19, 2, 1], [22, 2, 3], [18, 10, 2], [22, 10, 4]],
        shelves: [[11, 5, 0], [13, 5, 1]],
        props: [{ name: 'campfire', x: 3, y: 3, turn: 0 }, { name: 'table-1x2', x: 11, y: 2, turn: 90 }, { name: 'dining-chair', x: 14, y: 3, turn: 180 }, { name: 'column', x: 19, y: 3, turn: 0 }, { name: 'column', x: 22, y: 5, turn: 0 }, { name: 'door', x: 9, y: 3, turn: 90 }, { name: 'ornate-door', x: 20, y: 9, turn: 0 }, { name: 'grave', x: 18, y: 12, turn: 0 }, { name: 'sarcophagus', x: 21, y: 12, turn: 0 }]
      }
    };
  }

  // ---------- from the mod ----------

  // The sheet isn't drawn again while a field in it is being written; it is once that field is left.
  var held = false;
  function editing() { var a = document.activeElement; return a && $('ins').contains(a) && (a.tagName === 'INPUT' || a.tagName === 'SELECT' || a.isContentEditable); }
  function settle() { setTimeout(function () { if (held && !editing()) { held = false; picks(); sheet(); } }, 0); }

  function render() {
    if (picked && !member(picked)) picked = null;
    if (!picked && party().length) picked = party()[0].name;
    lib(); story(); draw();
    if (editing()) held = true; else { picks(); sheet(); }
  }

  if (bridge) bridge.addEventListener('message', function (e) {
    var said = e.data;
    if (typeof said === 'string') try { said = JSON.parse(said); } catch (x) { return; }
    if (!said || typeof said !== 'object') return;
    state = said;
    if (!said.asking) waiting = false;
    render();
  });
  window.addEventListener('resize', function () { if (state) draw(); });

  load(function () {
    var query = new URLSearchParams(window.location.search), reviewing = query.get('review') === '1';
    if (reviewing) {
      var panel = (query.get('panel') || 'campaign').toLowerCase();
      tab = panel === 'details' ? 'Details' : panel === 'spells' ? 'Spells' : 'Main';
      document.body.setAttribute('data-review-panel', panel);
      state = reviewState(); picked = 'Aria'; render();
    } else send({ ready: 1 });
    if (state) draw();
  });
})();
