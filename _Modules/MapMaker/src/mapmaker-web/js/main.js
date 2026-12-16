// MapMaker's page. The map is the mod's: this draws it, takes the mouse and keys, and sends each change as an op. A
// change shows at once here, and the map the mod sends back after it is the one kept.
(function () {
  'use strict';
  var bridge = window.chrome && window.chrome.webview;
  var lib = { cell: 64, grounds: [], pieces: [], walls: [], doors: [] }, pics = {}, byName = {};
  var map = null, maps = [], can = { undo: false, redo: false };
  var C = 44;                      // a cell on screen, in px
  var tool = 'place', layer = 'things';
  var hand = null;                 // { kind: 'ground' | 'piece' | 'wall' | 'door', item, turn, mirror, flip }
  var moving = null;               // a placed piece picked up: { id, item, turn, mirror, flip, layer }
  var picked = null;               // the placed piece shown in the inspector, by id
  var hover = null, stroke = null, libTab = 'blocks', search = '';
  var LAYERS = [['above', 'Above', 'roofs, tree tops'], ['things', 'Things', 'pieces, blocks'], ['roads', 'Roads', 'paths, walls'], ['ground', 'Ground', 'grass, floors']];
  var TOOLS = [['place', '▣', 'Place'], ['clear', '✕', 'Clear'], ['turn', '↻', 'Rotate'], ['mirror', '⇆', 'Mirror'], ['flip', '⇅', 'Flip'],
    ['chisel', '▦', 'Chisel'], ['carve', '▧', 'Carve'], ['fill', '▩', 'Fill'], ['pick', '◉', 'Pick'], ['save', '⭳', 'Save']];
  var ACTS = { turn: 1, mirror: 1, flip: 1, save: 1 }, LATER = { chisel: 1, carve: 1 };

  function $(id) { return document.getElementById(id); }
  function el(tag, cls, text) { var e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; }
  function send(what) { if (bridge) bridge.postMessage(what); }
  function title(name) { return name.charAt(0).toUpperCase() + name.slice(1); }

  // ---------- the library ----------

  function loadLibrary(done) {
    fetch('library/library.json').then(function (r) { return r.json(); }).then(function (read) {
      lib = read;
      var files = [];
      lib.grounds.forEach(function (g) { byName[g.name] = { kind: 'ground', item: g }; files.push(g.file); });
      lib.pieces.forEach(function (p) { byName[p.name] = { kind: 'piece', item: p }; files.push(p.file); });
      lib.walls.forEach(function (w) {
        byName[w.name] = { kind: 'wall', item: w };
        w.masks.forEach(function (m) { files.push(w.folder + '/m_' + m + '.png'); });
        (w.caps || []).forEach(function (side) { files.push(w.folder + '/cap_' + side + '.png'); });
      });
      lib.doors = lib.doors || [];
      lib.doors.forEach(function (d) { byName[d.name] = { kind: 'door', item: d }; files.push(d.file); });
      var left = files.length;
      if (!left) done();
      files.forEach(function (f) {
        var img = new Image();
        img.onload = img.onerror = function () { if (--left === 0) done(); };
        img.src = 'library/' + f;
        pics[f] = img;
      });
    }).catch(function () { done(); });
  }

  function picOf(name) {
    var found = byName[name];
    if (!found) return null;
    if (found.kind === 'wall') return pics[found.item.folder + '/m_' + (found.item.masks.indexOf('EW') >= 0 ? 'EW' : found.item.masks[0]) + '.png'];
    return pics[found.item.file];
  }
  function urlOf(name) { var p = picOf(name); return p ? p.src : ''; }
  function sizeOf(name, turn) {
    var found = byName[name];
    var w = found && found.kind === 'piece' ? found.item.w : 1, h = found && found.kind === 'piece' ? found.item.h : 1;
    return (turn || 0) % 180 === 0 ? { w: w, h: h } : { w: h, h: w };
  }

  // ---------- drawing ----------

  var canvas = $('map'), g = canvas.getContext('2d');

  function draw() {
    if (!map) return;
    var wide = map.cols * C, tall = map.rows * C;
    if (canvas.width !== wide || canvas.height !== tall) { canvas.width = wide; canvas.height = tall; }
    g.imageSmoothingQuality = 'high';
    g.fillStyle = '#141312';
    g.fillRect(0, 0, wide, tall);
    for (var y = 0; y < map.rows; y++) for (var x = 0; x < map.cols; x++) {
      cellGround(map.ground[y * map.cols + x], x, y);
      if (map.roads[y * map.cols + x]) cellGround(map.roads[y * map.cols + x], x, y);
    }
    drawWalls();
    map.things.forEach(function (p) { if (!moving || moving.id !== p.id) drawPiece(p.item, p.x, p.y, p.turn, p.mirror, p.flip, 1); });
    map.above.forEach(function (p) { if (!moving || moving.id !== p.id) drawPiece(p.item, p.x, p.y, p.turn, p.mirror, p.flip, 1); });
    g.strokeStyle = 'rgba(0,0,0,.22)';
    g.lineWidth = 1;
    g.beginPath();
    for (var gx = 1; gx < map.cols; gx++) { g.moveTo(gx * C + .5, 0); g.lineTo(gx * C + .5, tall); }
    for (var gy = 1; gy < map.rows; gy++) { g.moveTo(0, gy * C + .5); g.lineTo(wide, gy * C + .5); }
    g.stroke();
    var shown = picked != null ? findPiece(picked) : null;
    if (shown && (!moving || moving.id !== shown.id)) outline(shown.x, shown.y, sizeOf(shown.item, shown.turn), 'rgba(229,169,58,.95)');
    drawHand();
  }

  // A ground drawn from its picture as one surface: each cell takes its part of a tile spanning several cells.
  function cellGround(name, x, y) {
    var found = byName[name];
    var img = found && found.kind === 'ground' ? pics[found.item.file] : null;
    if (!img || !img.naturalWidth) { g.fillStyle = found && found.item.colour || '#3a4a2a'; g.fillRect(x * C, y * C, C, C); return; }
    var span = found.item.span || 3, part = img.naturalWidth / span;
    g.drawImage(img, (x % span) * part, (y % span) * part, part, part, x * C, y * C, C, C);
  }

  // Each wall cell's family, made once a map comes from the mod; each cell's look, kept until it or a cell beside it
  // changes.
  var familyAt = {}, looks = {};
  function forget(at) {
    if (at == null) {
      looks = {}; familyAt = {};
      Object.keys(map.walls).forEach(function (set) { map.walls[set].forEach(function (one) { familyAt[one] = set; }); });
      return;
    }
    var x = at % map.cols;
    [at, at - map.cols, at + map.cols, x > 0 ? at - 1 : -1, x < map.cols - 1 ? at + 1 : -1].forEach(function (one) { delete looks[one]; });
  }
  function familyOf(at) { return familyAt[at]; }

  // A wall cell's look: its family's tile for the walls beside it and the map's edge, a cap where another family's
  // wall meets it, and on a straight run the opening or in-wall piece it holds, turned and mirrored along the run.
  var STEPS = [['N', 0, -1], ['E', 1, 0], ['S', 0, 1], ['W', -1, 0]];
  function lookOf(at) {
    if (looks[at]) return looks[at];
    var set = familyAt[at], found = set && byName[set];
    if (!found) return null;
    var x = at % map.cols, y = Math.floor(at / map.cols), key = '', caps = [];
    STEPS.forEach(function (s) {
      var nx = x + s[1], ny = y + s[2], off = nx < 0 || ny < 0 || nx >= map.cols || ny >= map.rows, other = off ? null : familyAt[ny * map.cols + nx];
      if (off || other === set) key += s[0];
      else if (other && byName[other]) { key += s[0]; caps.push(s[0]); }
    });
    key = key || 'none';
    var door = map.doors[at], held = door && byName[door.type];
    var look = { file: found.item.folder + '/m_' + key + '.png', key: key, caps: caps.map(function (side) { return found.item.folder + '/cap_' + side + '.png'; }) };
    if (held && (key === 'EW' || key === 'NS')) { look.door = held.item.file; look.upright = key === 'NS'; look.mirror = !!door.mirror; }
    return (looks[at] = look);
  }

  function drawWalls() {
    Object.keys(map.walls).forEach(function (set) {
      map.walls[set].forEach(function (at) {
        var look = lookOf(at);
        if (!look) return;
        var x = at % map.cols * C, y = Math.floor(at / map.cols) * C, img = pics[look.door || look.file];
        if (!img || !img.naturalWidth) return;
        if (!look.door) { g.drawImage(img, x, y, C, C); look.caps.forEach(function (cap) { var c = pics[cap]; if (c && c.naturalWidth) g.drawImage(c, x, y, C, C); }); return; }
        g.save();
        g.translate(x + C / 2, y + C / 2);
        if (look.upright) g.rotate(Math.PI / 2);
        if (look.mirror) g.scale(-1, 1);
        g.drawImage(img, -C / 2, -C / 2, C, C);
        g.restore();
      });
    });
  }

  // The sides of a cell another wall of any family lies on, in N, E, S, W order.
  function wallKey(cells, x, y) {
    var inside = function (cx, cy) { return cx >= 0 && cy >= 0 && cx < map.cols && cy < map.rows && cells[cy * map.cols + cx]; };
    var key = (inside(x, y - 1) ? 'N' : '') + (inside(x + 1, y) ? 'E' : '') + (inside(x, y + 1) ? 'S' : '') + (inside(x - 1, y) ? 'W' : '');
    return key || 'none';
  }

  // A piece fitted into its cells, keeping its shape, turned, mirrored and flipped about its middle.
  function drawPiece(name, x, y, turn, mirror, flip, alpha) {
    var img = picOf(name);
    if (!img || !img.naturalWidth) return;
    var size = sizeOf(name, turn), base = sizeOf(name, 0);
    var bw = base.w * C, bh = base.h * C, scale = Math.min(bw / img.naturalWidth, bh / img.naturalHeight);
    var dw = img.naturalWidth * scale, dh = img.naturalHeight * scale;
    g.save();
    g.globalAlpha = alpha;
    g.translate(x * C + size.w * C / 2, y * C + size.h * C / 2);
    g.rotate((turn || 0) * Math.PI / 180);
    g.scale(mirror ? -1 : 1, flip ? -1 : 1);
    g.drawImage(img, -dw / 2, -dh / 2, dw, dh);
    g.restore();
  }

  function outline(x, y, size, colour) {
    g.save();
    g.strokeStyle = colour;
    g.lineWidth = 2;
    g.strokeRect(x * C + 1, y * C + 1, size.w * C - 2, size.h * C - 2);
    g.restore();
  }

  // What is in hand where it would land, with the small set of keys under it while a piece is held.
  function drawHand() {
    var held = moving || (hand && hand.kind === 'piece' ? hand : null);
    var label = $('hold'), floatKeys = $('float');
    if (!hover || tool !== 'place') { label.hidden = true; floatKeys.hidden = !held || !hover; if (!held) return; }
    if (held && hover) {
      var at = anchor(held.item, held.turn, hover);
      drawPiece(held.item, at.x, at.y, held.turn, held.mirror, held.flip, .6);
      var size = sizeOf(held.item, held.turn);
      outline(at.x, at.y, size, '#e5a93a');
      label.textContent = held.item + ' ' + size.w + '×' + size.h + (held.turn ? '  ↻ ' + held.turn + '°' : '') + (held.mirror ? '  ⇆' : '') + (held.flip ? '  ⇅' : '');
      place(label, (at.x + size.w) * C + 6, at.y * C + 4);
      label.hidden = false;
      place(floatKeys, at.x * C + size.w * C / 2 - 41, (at.y + size.h) * C + 6);
      floatKeys.hidden = false;
      return;
    }
    floatKeys.hidden = true;
    label.hidden = true;
    if (hover && tool === 'place' && hand) outline(hover.x, hover.y, { w: 1, h: 1 }, 'rgba(229,169,58,.8)');
    else if (hover) outline(hover.x, hover.y, { w: 1, h: 1 }, 'rgba(255,255,255,.45)');
  }

  function place(node, x, y) {
    node.style.left = (canvas.offsetLeft + x) + 'px';
    node.style.top = (canvas.offsetTop + y) + 'px';
  }

  // A held piece sits with the pointer's cell at its middle, kept on the map.
  function anchor(item, turn, cell) {
    var size = sizeOf(item, turn);
    return { x: Math.max(0, Math.min(map.cols - size.w, cell.x - Math.floor((size.w - 1) / 2))), y: Math.max(0, Math.min(map.rows - size.h, cell.y - Math.floor((size.h - 1) / 2))) };
  }

  // ---------- the map's pieces ----------

  function findPiece(id) {
    var all = map.things.concat(map.above);
    for (var i = 0; i < all.length; i++) if (all[i].id === id) return all[i];
    return null;
  }

  function pieceAt(list, x, y) {
    for (var i = list.length - 1; i >= 0; i--) {
      var p = list[i], size = sizeOf(p.item, p.turn);
      if (x >= p.x && x < p.x + size.w && y >= p.y && y < p.y + size.h) return p;
    }
    return null;
  }

  // ---------- the mouse on the map ----------

  function cellOf(e) {
    var r = canvas.getBoundingClientRect();
    var x = Math.floor((e.clientX - r.left) / C), y = Math.floor((e.clientY - r.top) / C);
    return map && x >= 0 && y >= 0 && x < map.cols && y < map.rows ? { x: x, y: y, fx: (e.clientX - r.left) / C - x, fy: (e.clientY - r.top) / C - y } : null;
  }

  function paintLayer() { return layer === 'roads' ? 'roads' : 'ground'; }
  function pieceLayer() { return layer === 'above' ? 'above' : 'things'; }

  // A wall piece held beside a wall turns so its top edge, where it hangs, faces the nearest wall.
  var FACING = { N: 0, E: 90, S: 180, W: 270 };
  function faceWall(held, cell) {
    var found = held && byName[held.item];
    if (!found || !found.item.wall || !cell) return;
    if (found.item.corner) { faceCorner(held, cell); return; }
    var side = nearestWall(cell);
    if (side) held.turn = FACING[side];
  }

  // A corner piece sits top right: turned so its top and right lie on two walls beside the cell, or mirrored for top
  // and left.
  var SIDES = ['N', 'E', 'S', 'W'];
  function faceCorner(held, cell) {
    var key = wallsBeside(cell), near = nearestWall(cell);
    var fits = [];
    for (var t = 0; t < 4; t++) {
      var top = SIDES[t], right = SIDES[(t + 1) % 4], left = SIDES[(t + 3) % 4];
      if (key.indexOf(top) >= 0 && key.indexOf(right) >= 0) fits.push({ turn: t * 90, mirror: false, top: top });
      if (key.indexOf(top) >= 0 && key.indexOf(left) >= 0) fits.push({ turn: t * 90, mirror: true, top: top });
    }
    if (!fits.length) { if (near) { held.turn = FACING[near]; held.mirror = false; } return; }
    var pick = fits.filter(function (f) { return f.top === near; })[0] || fits[0];
    held.turn = pick.turn;
    held.mirror = pick.mirror;
  }

  canvas.addEventListener('pointermove', function (e) {
    var cell = cellOf(e);
    hover = cell;
    if (tool === 'place') faceWall(moving || (hand && hand.kind === 'piece' ? hand : null), cell);
    if (stroke && cell) addToStroke(cell);
    draw();
  });
  canvas.addEventListener('pointerleave', function () { if (!moving && !(hand && hand.kind === 'piece')) { hover = null; draw(); } });

  canvas.addEventListener('pointerdown', function (e) {
    if (e.button !== 0 || !map) return;
    var cell = cellOf(e);
    if (!cell) return;
    canvas.setPointerCapture(e.pointerId);
    if (tool === 'pick') { pickAt(cell); return; }
    if (tool === 'fill') {
      if (hand && hand.kind === 'ground') act([{ op: 'fill', layer: paintLayer(), item: hand.item, x: cell.x, y: cell.y }]);
      return;
    }
    if (tool === 'clear') { stroke = { kind: 'clear', cells: [], seen: {} }; addToStroke(cell); return; }
    if (moving) { drop(cell); return; }
    if (hand && hand.kind === 'piece') {
      var at = anchor(hand.item, hand.turn, cell);
      act([{ op: 'place', layer: pieceLayer(), item: hand.item, x: at.x, y: at.y, turn: hand.turn, mirror: hand.mirror, flip: hand.flip }]);
      return;
    }
    if (hand && hand.kind === 'door') { placeDoor(cell); return; }
    if (hand && (hand.kind === 'ground' || hand.kind === 'wall')) { stroke = { kind: hand.kind, cells: [], seen: {}, first: cell }; addToStroke(cell); return; }
    var p = pieceAt(layer === 'above' ? map.above : map.things, cell.x, cell.y) || pieceAt(map.above, cell.x, cell.y) || pieceAt(map.things, cell.x, cell.y);
    if (p) { picked = p.id; moving = { id: p.id, item: p.item, turn: p.turn, mirror: p.mirror, flip: p.flip }; inspect(); draw(); return; }
    picked = null;
    inspect();
    draw();
  });

  canvas.addEventListener('pointerup', function () {
    if (!stroke) return;
    var s = stroke;
    stroke = null;
    if (s.kind === 'clear') { act(s.cells.map(function (c) { return { op: 'clear', layer: layer, x: c[0], y: c[1] }; })); return; }
    if (s.kind === 'ground') { act([{ op: 'paint', layer: paintLayer(), item: hand.item, cells: s.cells }]); return; }
    if (s.kind === 'wall') {
      var first = s.first, at = first.y * map.cols + first.x, open = openingOf(hand.item);
      // One click on a cell of its own family: the family's open way through, or the opening taken away.
      if (s.cells.length === 1 && s.was) {
        if (open) act([{ op: 'door', x: first.x, y: first.y, type: map.doors[at] && map.doors[at].type === open ? '' : open }]);
        return;
      }
      act([{ op: 'wall', item: hand.item, cells: s.cells }]);
    }
  });

  function addToStroke(cell) {
    var key = cell.x + ',' + cell.y;
    if (stroke.seen[key]) return;
    stroke.seen[key] = 1;
    stroke.cells.push([cell.x, cell.y]);
    var at = cell.y * map.cols + cell.x;
    // Shown at once; the map the mod sends back replaces it.
    if (stroke.kind === 'ground') map[paintLayer()][at] = hand.item;
    else if (stroke.kind === 'wall') {
      var list = map.walls[hand.item] || (map.walls[hand.item] = []);
      if (stroke.cells.length === 1) stroke.was = list.indexOf(at) >= 0;
      if (list.indexOf(at) < 0) {
        var was = familyAt[at];
        if (was) map.walls[was].splice(map.walls[was].indexOf(at), 1);
        delete map.doors[at];
        list.push(at);
        familyAt[at] = hand.item;
        forget(at);
      }
    }
  }

  // An opening held over a straight cell of a family of its kind: set there, or taken away if it is already there.
  function placeDoor(cell) {
    var at = cell.y * map.cols + cell.x, was = map.doors[at], same = was && was.type === hand.item && !!was.mirror === !!hand.mirror;
    act([{ op: 'door', x: cell.x, y: cell.y, type: same ? '' : hand.item, mirror: !!hand.mirror }]);
  }

  // A family's first open way through, for a click on its own cell.
  function openingOf(set) {
    var found = byName[set], kind = found && found.item.doors;
    var open = lib.doors.filter(function (d) { return d.set === kind && d.open; })[0];
    return open ? open.name : '';
  }

  // The sides of a cell any wall lies beside, in N, E, S, W order.
  function wallsBeside(cell) {
    var key = wallKey(familyAt, cell.x, cell.y);
    return key === 'none' ? '' : key;
  }

  function nearestWall(cell) {
    var key = wallsBeside(cell);
    if (!key) return null;
    var near = [['N', cell.fy], ['E', 1 - cell.fx], ['S', 1 - cell.fy], ['W', cell.fx]].filter(function (s) { return key.indexOf(s[0]) >= 0; });
    near.sort(function (a, b) { return a[1] - b[1]; });
    return near.length ? near[0][0] : null;
  }

  function drop(cell) {
    var at = anchor(moving.item, moving.turn, cell);
    act([{ op: 'move', id: moving.id, x: at.x, y: at.y, turn: moving.turn, mirror: moving.mirror, flip: moving.flip }]);
    moving = null;
  }

  function pickAt(cell) {
    var at = cell.y * map.cols + cell.x, found = null;
    if (layer === 'things' || layer === 'above') {
      var p = pieceAt(layer === 'above' ? map.above : map.things, cell.x, cell.y);
      if (p) found = { kind: 'piece', item: p.item, turn: p.turn, mirror: p.mirror, flip: p.flip };
    } else if (layer === 'roads') {
      var set = familyOf(at);
      if (set && map.doors[at] && byName[map.doors[at].type]) found = { kind: 'door', item: map.doors[at].type, mirror: map.doors[at].mirror };
      else if (set) found = { kind: 'wall', item: set };
      else if (map.roads[at]) found = { kind: 'ground', item: map.roads[at] };
    } else found = { kind: 'ground', item: map.ground[at] };
    if (!found) return;
    take(found);
    setTool('place');
  }

  // ---------- turning what is held ----------

  function transform(what) {
    if (hand && hand.kind === 'door') { if (what === 'mirror') hand.mirror = !hand.mirror; draw(); inspect(); return; }
    var target = moving || (hand && hand.kind === 'piece' ? hand : null);
    if (target) {
      if (what === 'turn') target.turn = ((target.turn || 0) + 90) % 360;
      else if (what === 'mirror') target.mirror = !target.mirror;
      else target.flip = !target.flip;
      draw();
      inspect();
      return;
    }
    if (picked != null && findPiece(picked)) act([{ op: what, id: picked }]);
  }

  $('float').addEventListener('pointerdown', function (e) { e.stopPropagation(); });
  $('float').addEventListener('click', function (e) {
    var b = e.target.closest('button');
    if (b) transform(b.getAttribute('data-act'));
  });

  // ---------- sending changes ----------

  function act(ops) {
    ops = ops.filter(Boolean);
    if (!ops.length) return;
    send({ ops: ops });
    var s = $('save-state');
    s.textContent = 'Saving…';
    s.title = '';
    s.className = 'saveState dirty';
    draw();
  }

  // ---------- the rail ----------

  function rail() {
    var r = $('rail');
    r.innerHTML = '';
    TOOLS.forEach(function (t, n) {
      var b = el('button', 'railButton');
      b.appendChild(el('span', 'railIcon', t[1]));
      b.appendChild(el('span', 'railLabel', t[2]));
      b.setAttribute('data-tool', t[0]);
      if (LATER[t[0]]) b.disabled = true;
      if (t[0] === tool) b.classList.add('on');
      b.addEventListener('click', function () {
        if (t[0] === 'save') { send({ save: 1 }); return; }
        if (ACTS[t[0]]) { transform(t[0]); return; }
        setTool(t[0]);
      });
      r.appendChild(b);
      if (n === 4 || n === 8) r.appendChild(el('div', 'railLine'));
    });
  }

  function setTool(name) {
    tool = name;
    if (name !== 'place') moving = null;
    Array.prototype.forEach.call(document.querySelectorAll('.railButton'), function (b) { b.classList.toggle('on', b.getAttribute('data-tool') === tool); });
    draw();
  }

  // ---------- the library panel ----------

  function tileOf(name, size, kind) {
    var t = el('div', 'tile' + (hand && hand.item === name ? ' on' : ''));
    var pic = el('div', 'pic' + (kind === 'piece' ? ' cut' : ''));
    pic.style.width = pic.style.height = size + 'px';
    pic.style.backgroundImage = 'url("' + urlOf(name) + '")';
    t.appendChild(pic);
    t.title = title(name);
    t.addEventListener('click', function () { take({ kind: byName[name].kind, item: name }); setTool(tool === 'fill' && kind === 'ground' ? 'fill' : 'place'); });
    return t;
  }

  function labelled(name, size, kind) {
    var t = tileOf(name, size, kind);
    var label = el('div', 'label', title(name));
    label.style.maxWidth = (size + 6) + 'px';
    t.appendChild(label);
    return t;
  }

  function library() {
    var l = $('library');
    l.innerHTML = '';
    var tabs = el('div', 'tabs');
    [['blocks', 'Blocks'], ['media', 'Media']].forEach(function (t) {
      var b = el('button', 'tab' + (libTab === t[0] ? ' on' : ''), t[1]);
      b.addEventListener('click', function () { libTab = t[0]; library(); });
      tabs.appendChild(b);
    });
    l.appendChild(tabs);
    if (libTab === 'media') {
      var media = el('div', 'tiles media');
      media.style.padding = '10px';
      lib.grounds.concat(lib.pieces).forEach(function (one) { if (!one.hidden) media.appendChild(labelled(one.name, 70, byName[one.name].kind)); });
      lib.doors.forEach(function (one) { media.appendChild(labelled(one.name, 70, 'door')); });
      lib.walls.forEach(function (w) { w.masks.forEach(function (m) {
        var t = el('div', 'tile'), pic = el('div', 'pic');
        pic.style.width = pic.style.height = '70px';
        pic.style.backgroundImage = 'url("library/' + w.folder + '/m_' + m + '.png")';
        t.appendChild(pic);
        var label = el('div', 'label', m);
        label.style.maxWidth = '76px';
        t.appendChild(label);
        t.title = w.name + ' ' + m;
        media.appendChild(t);
      }); });
      l.appendChild(media);
      return;
    }
    l.appendChild(el('div', 'sub', 'Layers'));
    var layers = el('div', 'layers');
    LAYERS.forEach(function (one) {
      var row = el('div', 'layer' + (layer === one[0] ? ' on' : ''));
      row.appendChild(el('span', 'dot', '◉'));
      row.appendChild(el('span', 'name', one[1]));
      row.appendChild(el('span', 'what', one[2]));
      row.addEventListener('click', function () { layer = one[0]; library(); draw(); });
      layers.appendChild(row);
    });
    l.appendChild(layers);
    l.appendChild(el('div', 'sub', 'Grounds'));
    var grounds = el('div', 'tiles');
    lib.grounds.forEach(function (one) { grounds.appendChild(tileOf(one.name, 44, 'ground')); });
    l.appendChild(grounds);
    l.appendChild(el('div', 'sub', 'Walls'));
    var walls = el('div', 'tiles');
    lib.walls.forEach(function (one) { walls.appendChild(tileOf(one.name, 44, 'wall')); });
    l.appendChild(walls);
    l.appendChild(el('div', 'sub', 'Openings'));
    var openings = el('div', 'tiles');
    lib.doors.forEach(function (one) { openings.appendChild(tileOf(one.name, 44, 'door')); });
    l.appendChild(openings);
    l.appendChild(el('div', 'sub', 'Pieces'));
    var pieces = el('div', 'tiles');
    lib.pieces.forEach(function (one) { if (!one.hidden && !one.wall) pieces.appendChild(tileOf(one.name, 44, 'piece')); });
    l.appendChild(pieces);
    l.appendChild(el('div', 'sub', 'On walls'));
    var hung = el('div', 'tiles');
    hung.style.paddingBottom = '12px';
    lib.pieces.forEach(function (one) { if (!one.hidden && one.wall) hung.appendChild(tileOf(one.name, 44, 'piece')); });
    l.appendChild(hung);
  }

  // Taking a thing puts it in hand and on the layer it belongs to.
  function take(found) {
    moving = null;
    hand = { kind: found.kind, item: found.item, turn: found.turn || 0, mirror: !!found.mirror, flip: !!found.flip };
    if (found.kind === 'piece' && layer !== 'above') layer = 'things';
    else if (found.kind === 'wall' || found.kind === 'door') layer = 'roads';
    else if (found.kind === 'ground' && layer !== 'roads') layer = 'ground';
    picked = null;
    library();
    inspect();
    draw();
  }

  // ---------- Recents: three rows of nine, newest first ----------

  function recents() {
    var grid = $('recent-grid'), list = map ? map.recents : [];
    grid.innerHTML = '';
    var wide = $('recents').clientWidth - 20, slot = Math.max(30, Math.min(50, Math.floor((wide - 8 * 6) / 9)));
    grid.style.setProperty('--slot', slot + 'px');
    for (var i = 0; i < 27; i++) {
      var name = list[i], s = el('div', 'slot');
      if (!name || !byName[name]) { s.classList.add('empty'); grid.appendChild(s); continue; }
      if (byName[name].kind === 'piece') s.classList.add('cut');
      if (i === 0) s.classList.add('first');
      s.style.backgroundImage = 'url("' + urlOf(name) + '")';
      s.title = title(name);
      (function (n) { s.addEventListener('click', function () { take({ kind: byName[n].kind, item: n }); setTool('place'); }); })(name);
      grid.appendChild(s);
    }
  }

  // ---------- the inspector: what is in hand or picked, and every block by name ----------

  function inspect() {
    var ins = $('inspector');
    ins.innerHTML = '';
    var shown = picked != null ? findPiece(picked) : null;
    var what = moving || shown || hand;
    var kind = what ? (byName[what.item] || {}).kind : null;
    var head = el('div', 'head');
    head.appendChild(el('span', '', kind === 'ground' ? 'Ground' : kind === 'wall' ? 'Wall' : kind === 'door' ? 'Opening' : 'Piece'));
    if (shown) head.appendChild(el('span', 'chip', 'piece_' + shown.id));
    else if (what) head.appendChild(el('span', 'chip', what.item.replace(/ /g, '_')));
    ins.appendChild(head);
    var box = el('div', 'box');
    if (what) {
      box.appendChild(el('div', 'itemName', title(what.item)));
      var size = sizeOf(what.item, what.turn || 0);
      var pv = document.createElement('canvas'), cell = Math.floor(192 / Math.max(size.w, size.h, 1));
      pv.width = size.w * cell; pv.height = size.h * cell;
      pv.className = 'preview';
      var pg = pv.getContext('2d'), img = picOf(what.item);
      if (img && img.naturalWidth) {
        if (kind === 'piece') {
          var base = sizeOf(what.item, 0), sc = Math.min(base.w * cell / img.naturalWidth, base.h * cell / img.naturalHeight);
          pg.translate(pv.width / 2, pv.height / 2);
          pg.rotate((what.turn || 0) * Math.PI / 180);
          pg.scale(what.mirror ? -1 : 1, what.flip ? -1 : 1);
          pg.drawImage(img, -img.naturalWidth * sc / 2, -img.naturalHeight * sc / 2, img.naturalWidth * sc, img.naturalHeight * sc);
        } else pg.drawImage(img, 0, 0, pv.width, pv.height);
      }
      box.appendChild(pv);
      var facts = el('div', 'facts');
      var fact = function (k, v) { facts.appendChild(el('span', 'k', k)); facts.appendChild(el('span', 'v', v)); };
      if (kind === 'piece') {
        fact('Size', size.w + ' × ' + size.h);
        fact('Turned', (what.turn || 0) + '°');
        fact('Mirrored', what.mirror ? 'Yes' : 'No');
        fact('Flipped', what.flip ? 'Yes' : 'No');
        if (shown) fact('At', shown.x + ', ' + shown.y);
      } else if (kind === 'wall') {
        fact('Tiles', String((byName[what.item].item.masks || []).length));
      } else if (kind === 'door') {
        fact('Mirrored', what.mirror ? 'Yes' : 'No');
      }
      if (facts.childNodes.length) box.appendChild(facts);
      if (shown && !moving) {
        var row = el('div', 'row'), del = el('button', 'button small', 'Remove');
        del.addEventListener('click', function () { act([{ op: 'remove', id: shown.id }]); picked = null; inspect(); });
        row.appendChild(del);
        box.appendChild(row);
      }
    }
    ins.appendChild(box);
    var bh = el('div', 'head');
    bh.appendChild(el('span', '', 'Blocks'));
    ins.appendChild(bh);
    var find = el('div', 'find'), input = el('input', 'searchInput');
    input.id = 'block-search';
    input.placeholder = 'Search blocks...';
    input.value = search;
    input.addEventListener('input', function () { search = input.value; browse(); });
    find.appendChild(input);
    ins.appendChild(find);
    var grid = el('div', 'browse');
    grid.id = 'browse';
    ins.appendChild(grid);
    browse();
  }

  function browse() {
    var grid = $('browse');
    if (!grid) return;
    grid.innerHTML = '';
    var q = search.trim().toLowerCase();
    lib.grounds.concat(lib.walls, lib.doors, lib.pieces).forEach(function (one) {
      if (q && one.name.toLowerCase().indexOf(q) < 0) return;
      grid.appendChild(labelled(one.name, 54, byName[one.name].kind));
    });
  }

  // ---------- the top bar ----------

  function topbar() {
    var sel = $('maps');
    sel.innerHTML = '';
    maps.forEach(function (n) { var o = el('option', '', n); o.value = n; if (map && n === map.name) o.selected = true; sel.appendChild(o); });
    if (map && maps.indexOf(map.name) < 0) { var o = el('option', '', map.name); o.selected = true; sel.appendChild(o); }
    if (document.activeElement !== $('map-title')) $('map-title').value = map ? map.name : '';
    $('map-seed').hidden = !(map && map.seed);
    $('map-seed').textContent = map && map.seed ? 'seed ' + map.seed : '';
    $('btn-undo').disabled = !can.undo;
    $('btn-redo').disabled = !can.redo;
  }

  $('maps').addEventListener('change', function () { send({ open: $('maps').value }); });
  $('map-title').addEventListener('change', function () { var n = $('map-title').value.trim(); if (n && map && n !== map.name) send({ rename: n }); });
  $('map-title').addEventListener('keydown', function (e) { if (e.key === 'Enter') $('map-title').blur(); e.stopPropagation(); });
  // New map: blank at a size, or a town from a seed shown, kept and typed in; a town is 32 by 22 at least.
  function roll() { $('new-seed').value = String(1 + Math.floor(Math.random() * 999999)); }
  function sized() { var s = $('new-size').value.split('x'); return { cols: +s[0], rows: +s[1] }; }
  $('btn-new').addEventListener('click', function () { var pop = $('new-pop'); pop.hidden = !pop.hidden; if (!pop.hidden && !$('new-seed').value) roll(); });
  $('new-roll').addEventListener('click', roll);
  $('new-blank').addEventListener('click', function () { var s = sized(); $('new-pop').hidden = true; send({ 'new': 'New map', cols: s.cols, rows: s.rows }); });
  $('new-town').addEventListener('click', function () {
    var s = sized(), seed = parseInt($('new-seed').value, 10);
    if (!(seed > 0)) { roll(); seed = parseInt($('new-seed').value, 10); }
    $('new-pop').hidden = true;
    send({ 'new': 'Town ' + seed, cols: s.cols, rows: s.rows, seed: seed });
  });
  $('new-seed').addEventListener('input', function () { var v = $('new-seed').value.replace(/[^0-9]/g, ''); if (v !== $('new-seed').value) $('new-seed').value = v; });
  $('new-seed').addEventListener('keydown', function (e) { if (e.key === 'Enter') $('new-town').click(); e.stopPropagation(); });
  document.addEventListener('mousedown', function (e) { var pop = $('new-pop'); if (!pop.hidden && !pop.contains(e.target) && e.target !== $('btn-new')) pop.hidden = true; });
  $('btn-undo').addEventListener('click', function () { send({ undo: 1 }); });
  $('btn-redo').addEventListener('click', function () { send({ redo: 1 }); });
  $('btn-search').addEventListener('click', function () { var s = $('block-search'); if (s) s.focus(); });

  // ---------- keys ----------

  document.addEventListener('keydown', function (e) {
    if (e.target && e.target.tagName === 'INPUT') return;
    var k = e.key.toLowerCase();
    if (e.ctrlKey && k === 'z') { send({ undo: 1 }); e.preventDefault(); return; }
    if (e.ctrlKey && k === 'y') { send({ redo: 1 }); e.preventDefault(); return; }
    if (e.ctrlKey && k === 'f') { var s = $('block-search'); if (s) s.focus(); e.preventDefault(); return; }
    if (e.ctrlKey && k === 's') { send({ save: 1 }); e.preventDefault(); return; }
    if (k === 'r') transform('turn');
    else if (k === 'm') transform('mirror');
    else if (k === 'f') transform('flip');
    else if (k === 'escape') { moving = null; hand = null; library(); inspect(); draw(); }
    else if ((k === 'delete' || k === 'backspace') && picked != null) { act([{ op: 'remove', id: picked }]); picked = null; inspect(); }
  });

  // ---------- from the mod ----------

  if (bridge) bridge.addEventListener('message', function (e) {
    var said = e.data || {};
    if (said.map) {
      if (!map || map.name !== said.map.name || map.cols !== said.map.cols || map.rows !== said.map.rows) fitted = false;
      map = said.map;
      forget();
      if (!fitted) fit();
      if (picked != null && !findPiece(picked)) picked = null;
    }
    if (said.maps) maps = said.maps;
    if ('undo' in said) can.undo = !!said.undo;
    if ('redo' in said) can.redo = !!said.redo;
    // Saved, not saved, or a refusal said once: its reason cut to the bar, whole in the tip.
    if ('saved' in said) {
      var s = $('save-state');
      s.textContent = said.why || (said.saved ? 'All changes saved' : 'Not saved');
      s.title = said.why || '';
      s.className = 'saveState' + (said.why || !said.saved ? ' warn' : '');
    }
    topbar();
    recents();
    inspect();
    draw();
  });

  // Zoom with Ctrl and the wheel, about the pointer.
  $('viewport').addEventListener('wheel', function (e) {
    if (!e.ctrlKey || !map) return;
    e.preventDefault();
    var was = C;
    C = Math.max(16, Math.min(128, Math.round(C * (e.deltaY < 0 ? 1.15 : 1 / 1.15))));
    if (C !== was) draw();
  }, { passive: false });

  // A map opened is shown whole: its cells sized to fit the board, as big as 64 px.
  var fitted = false;
  function fit() {
    var vp = $('viewport');
    if (!map || !vp.clientWidth) return;
    C = Math.max(16, Math.min(64, Math.floor(Math.min((vp.clientWidth - 46) / map.cols, (vp.clientHeight - 46) / map.rows))));
    fitted = true;
  }

  window.addEventListener('resize', function () { recents(); fit(); draw(); });

  // For the checks: what the page shows, read without touching it.
  window.mapmaker = {
    state: function () { return { tool: tool, layer: layer, hand: hand, moving: moving, picked: picked, cell: C, map: map, floatShown: !$('float').hidden }; },
    take: take, setTool: setTool, transform: transform, act: act,
    wallTile: function (x, y) {
      var look = lookOf(y * map.cols + x);
      return !look ? '' : look.door ? look.door + (look.upright ? ' upright' : '') + (look.mirror ? ' mirrored' : '')
        : look.file + look.caps.map(function (c) { return ' cap ' + c.slice(-5, -4); }).join('');
    },
    hover: function (x, y, fx, fy) { hover = { x: x, y: y, fx: fx == null ? .5 : fx, fy: fy == null ? .5 : fy }; faceWall(moving || (hand && hand.kind === 'piece' ? hand : null), hover); draw(); }
  };

  rail();
  loadLibrary(function () { library(); inspect(); recents(); send({ ready: 1 }); });
})();
