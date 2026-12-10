// The animation editor's keyframe timeline: layers down the left (her body, each pin or what is worn on it, the audio
// layers) with show, lock and outline switches; frames across with keys, held frames and tweens; the playhead and the
// onion markers on the ruler; under it the frame, frame rate and time, and the keys for frames and keys.
(function () {
  "use strict";

  var $ = function (id) { return document.getElementById(id); };
  var anim = window.capriAnim;
  var looks = {}, pickedLayer = "body", before = 1, after = 0, several = false, blanks = {};
  var shown = null, scrubbing = null;

  function wear() { return window.capriWear; }

  function el(tag, cls, text) {
    var made = document.createElement(tag);
    if (cls) made.className = cls;
    if (text !== undefined) made.textContent = text;
    return made;
  }

  // ---------- Each layer's switches, kept in this browser per skin ----------

  try { looks = JSON.parse(localStorage.getItem("capri-anim-layers") || "{}") || {}; } catch (e) { looks = {}; }

  function skinName() { var s = anim.skin(); return s ? s.name : ""; }

  function state(id) {
    var got = looks[skinName() + "|" + id] || {};
    return { show: got.show !== false, lock: !!got.lock, line: !!got.line };
  }

  function setState(id, what, on) {
    var k = skinName() + "|" + id, got = looks[k] || {};
    got[what] = on;
    looks[k] = got;
    try { localStorage.setItem("capri-anim-layers", JSON.stringify(looks)); } catch (e) { }
  }

  // ---------- The layers and the frames across ----------

  // What is worn on the shown strip, each item with the part that is.
  function wornOn(name) {
    var list = [];
    (wear() ? wear().items() : []).forEach(function (item) {
      var part = (item.parts || []).filter(function (p) { return !p.strips || !p.strips.length || p.strips.indexOf(name) >= 0; })[0];
      if (part) list.push({ item: item, part: part });
    });
    return list;
  }

  // Her body first, then each worn item (keyed on its pin) and each pin nothing is worn on, then the audio layers.
  function layers() {
    var name = anim.shownStrip(), list = [{ id: "body", name: "Body", kind: anim.picked().name, type: "body" }], used = {};
    var guided = {};
    function guide(pinName) {
      var p = pinOf(pinName);
      if (!p || !p.guide || p.guide.length < 2 || guided[pinName]) return;
      guided[pinName] = true;
      list.push({ id: "guide:" + pinName, name: pinName + " path", kind: "guide", type: "guide", pin: pinName });
    }
    wornOn(name).forEach(function (w) {
      used[w.part.anchor] = true;
      guide(w.part.anchor);
      list.push({ id: "wear:" + w.item.slot, name: w.item.name || w.item.slot, kind: "wearable", type: "pin", pin: w.part.anchor, slot: w.item.slot });
    });
    (wear() ? wear().points() : []).forEach(function (p) {
      if (used[p.name]) return;
      guide(p.name);
      list.push({ id: "pin:" + p.name, name: p.name, kind: "pin", type: "pin", pin: p.name });
    });
    anim.audio().forEach(function (clips, n) { list.push({ id: "audio:" + n, name: "Audio " + (n + 1), kind: "sound", type: "audio", n: n }); });
    return list;
  }

  // The frames across: each part of the track in turn, a frame of a strip taking as many cells as it is held.
  function axis() {
    var cells = [], starts = [], offset = -1, name = anim.shownStrip();
    anim.track().forEach(function (part) {
      var from = cells.length;
      if (!part.strip || part.kind === "before" || part.kind === "after") {
        for (var i = 0; i < part.frames; i++) cells.push({ part: part, idle: true, at: i });
      } else {
        var map = [];
        for (var f = 0; f < part.frames; f++) {
          map.push(cells.length);
          var hold = anim.holdOf(part.strip, f);
          for (var h = 0; h < hold; h++) cells.push({ part: part, strip: part.strip, frame: f, held: h, hold: hold });
        }
        map.push(cells.length);
        if (part.strip === name && offset < 0) { offset = from; starts = map; }
      }
      part.from = from;
      part.to = cells.length;
    });
    return { cells: cells, starts: starts, offset: Math.max(0, offset), total: Math.max(1, cells.length) };
  }

  // Whether a frame of a strip is empty, read once for each picture of it.
  function isBlank(name, at) {
    var got = anim.art(name);
    if (!got) return false;
    var known = blanks[name];
    if (!known || known.image !== got.image) {
      known = { image: got.image, empty: [] };
      try {
        var c = document.createElement("canvas");
        c.width = got.image.width; c.height = got.image.height;
        var g = c.getContext("2d");
        g.drawImage(got.image, 0, 0);
        var px = g.getImageData(0, 0, c.width, c.height).data;
        for (var f = 0; f < got.frames; f++) {
          var empty = true;
          for (var y = 0; y < got.cell.h && empty; y++)
            for (var x = f * got.cell.w; x < (f + 1) * got.cell.w; x++) if (px[(y * c.width + x) * 4 + 3] > 0) { empty = false; break; }
          known.empty.push(empty);
        }
      } catch (e) { }
      blanks[name] = known;
    }
    return !!known.empty[at];
  }

  function blankKinds(ax) { var kinds = []; for (var i = 0; i < ax.total; i++) kinds.push(""); return kinds; }

  // Her body: a key on each frame (hollow when it is empty), its held frames after it, the last of them marked.
  function bodyCells(ax) {
    var kinds = blankKinds(ax), notes = [];
    ax.cells.forEach(function (c, i) {
      if (c.idle) kinds[i] = c.at === 0 ? "key" : c.at === c.part.frames - 1 ? "end" : "held";
      else if (c.held === 0) kinds[i] = isBlank(c.strip, c.frame) ? "blank" : "key";
      else kinds[i] = c.held === c.hold - 1 ? "end" : "held";
      if (anim.picked().kind === "move" && i === c.part.from) notes.push({ at: i, text: c.part.label });
    });
    return { kinds: kinds, spans: [], notes: notes };
  }

  function pinOf(name) {
    var all = wear() ? wear().points() : [];
    for (var i = 0; i < all.length; i++) if (all[i].name === name) return all[i];
    return null;
  }

  function keyList(p, frames) {
    var keys = (p.keys && p.keys.length ? p.keys : [0]).filter(function (k) { return k < frames; });
    return keys.sort(function (a, b) { return a - b; });
  }

  function same(a, b) { return Math.abs(a[0] - b[0]) < 0.01 && Math.abs(a[1] - b[1]) < 0.01 && Math.abs(a[2] - b[2]) < 0.01 && Math.abs(a[3] - b[3]) < 0.001; }

  // A pin: a key where it is keyed; between two keys a motion span when it moves, held frames when it stays; moving
  // after its last key, with no key to end on, a broken span.
  function pinCells(ax, layer) {
    var kinds = blankKinds(ax), spans = [], p = pinOf(layer.pin);
    if (!p || !ax.starts.length) return { kinds: kinds, spans: spans, notes: [] };
    var frames = ax.starts.length - 1, keys = keyList(p, frames);
    keys.forEach(function (k, i) {
      var next = i + 1 < keys.length ? keys[i + 1] : frames, from = ax.starts[k], to = ax.starts[next];
      kinds[from] = "key";
      if (to - from < 2) return;
      var moves = false;
      for (var f = k + 1; f < next && !moves; f++) if (!same(wear().at(p, f), wear().at(p, k))) moves = true;
      if (moves) {
        var kind = i + 1 < keys.length ? "motion" : "broken";
        for (var c = from + 1; c < to; c++) kinds[c] = kind;
        spans.push({ kind: kind, from: from + 1, to: to });
      } else {
        for (var d = from + 1; d < to; d++) kinds[d] = d === to - 1 ? "end" : "held";
      }
    });
    return { kinds: kinds, spans: spans, notes: [] };
  }

  // An audio layer: each sound a key where it starts and held for its length.
  function audioCells(ax, layer) {
    var kinds = blankKinds(ax), notes = [];
    (anim.audio()[layer.n] || []).forEach(function (clip) {
      var from = Math.min(ax.total - 1, Math.max(0, clip.at)), to = Math.min(ax.total, from + Math.max(1, clip.frames));
      kinds[from] = "key";
      for (var c = from + 1; c < to; c++) kinds[c] = c === to - 1 ? "end" : "held";
      notes.push({ at: from, text: clip.name.split("/").pop() });
    });
    return { kinds: kinds, spans: [], notes: notes };
  }

  // A guide spans the strip it was drawn on: a key at its start, held to the end.
  function guideCells(ax) {
    var kinds = blankKinds(ax);
    if (!ax.starts.length) return { kinds: kinds, spans: [], notes: [] };
    var from = ax.starts[0], to = ax.starts[ax.starts.length - 1];
    kinds[from] = "key";
    for (var c = from + 1; c < to; c++) kinds[c] = c === to - 1 ? "end" : "held";
    return { kinds: kinds, spans: [], notes: [] };
  }

  function cellsOf(ax, layer) {
    return layer.type === "body" ? bodyCells(ax) : layer.type === "pin" ? pinCells(ax, layer) : layer.type === "guide" ? guideCells(ax) : audioCells(ax, layer);
  }

  // The audio clip under a cell of a layer.
  function clipAt(n, cell) {
    var clips = anim.audio()[n] || [];
    for (var i = 0; i < clips.length; i++) if (cell >= clips[i].at && cell < clips[i].at + Math.max(1, clips[i].frames)) return clips[i];
    return null;
  }

  // ---------- Drawing ----------

  var TIPS = { show: "Shown", lock: "Locked", line: "As outlines" };

  function draw() {
    if (!anim.skin()) return;
    var ax = axis(), list = layers(), f = anim.frame(), now = ax.starts.length ? ax.starts[Math.min(f, ax.starts.length - 1)] : ax.offset;
    if (!list.some(function (l) { return l.id === pickedLayer; })) pickedLayer = "body";
    var made = [];

    // The ruler: 1 and every fifth frame numbered, the onion markers, the playhead's mark with its frame.
    var ruler = $("tl-ruler");
    ruler.innerHTML = "";
    for (var i = 0; i < ax.total; i++) ruler.appendChild(el("span", "num", i === 0 || (i + 1) % 5 === 0 ? String(i + 1) : ""));
    if (anim.onion() && ax.starts.length > 1) {
      var frames = ax.starts.length - 1, lo = ax.starts[Math.max(0, f - before)], hi = ax.starts[Math.min(frames, f + after + 1)];
      var onion = el("span", "onion");
      onion.style.left = "calc(var(--cell) * " + lo + ")";
      onion.style.width = "calc(var(--cell) * " + (hi - lo) + ")";
      onion.title = "Onion skin: " + before + " before, " + after + " after";
      ["l", "r"].forEach(function (side) {
        var grip = el("span", "grip " + side);
        grip.addEventListener("pointerdown", function (e) { e.stopPropagation(); scrubbing = side; ruler.setPointerCapture(e.pointerId); });
        onion.appendChild(grip);
      });
      ruler.appendChild(onion);
    }
    var mark = el("span", "marker", String(now + 1));
    mark.style.left = "calc(var(--cell) * " + now + ")";
    ruler.appendChild(mark);

    // The layers.
    var holder = $("tl-layers");
    holder.innerHTML = "";
    list.forEach(function (layer) {
      var look = state(layer.id), got = cellsOf(ax, layer);
      made.push({ layer: layer, cells: got });
      var row = el("div", "layer" + (layer.id === pickedLayer ? " picked" : "") + (look.show ? "" : " off"));
      row.dataset.layer = layer.id;
      var name = el("span", "lname", layer.name);
      name.appendChild(el("small", "", layer.kind));
      name.title = layer.name + ", " + layer.kind;
      name.addEventListener("click", function () { pickLayer(layer); });
      row.appendChild(name);
      var sws = el("span", "sws-row");
      ["show", "lock", "line"].forEach(function (what) {
        var b = el("button", "sw sw-" + what + (look[what] ? " on" : ""));
        b.title = TIPS[what];
        b.setAttribute("aria-pressed", look[what]);
        b.disabled = what === "line" && (layer.type === "audio" || layer.type === "guide");
        b.addEventListener("click", function (e) { e.stopPropagation(); setState(layer.id, what, !look[what]); anim.preview(); draw(); });
        sws.appendChild(b);
      });
      row.appendChild(sws);
      var cells = el("div", "cells");
      got.kinds.forEach(function (kind, at) {
        var cell = el("span", "cell" + (kind ? " c-" + kind : "") + ((at + 1) % 5 === 0 ? " fifth" : ""));
        if (kind === "key") cell.appendChild(el("i", "dot"));
        else if (kind === "blank") cell.appendChild(el("i", "ring"));
        else if (kind === "end") cell.appendChild(el("i", "stop"));
        cell.addEventListener("click", function () { pickLayer(layer, true); goToCell(at); });
        cells.appendChild(cell);
      });
      got.spans.forEach(function (s) {
        var span = el("span", "span-" + s.kind);
        span.style.left = "calc(var(--cell) * " + s.from + " - 4px)";
        span.style.width = "calc(var(--cell) * " + (s.to - s.from) + " + 4px)";
        cells.appendChild(span);
      });
      got.notes.forEach(function (n) {
        var note = el("span", "part-name", n.text);
        note.style.left = "calc(var(--cell) * " + n.at + " + 3px)";
        cells.appendChild(note);
      });
      if (layer.type === "audio") dropOn(cells, layer, ax);
      row.appendChild(cells);
      holder.appendChild(row);
    });
    var line = el("span");
    line.id = "tl-play";
    line.style.left = "calc(var(--lname) + var(--sw) * 3 + var(--cell) * " + now + " + var(--cell) / 2 - 1px)";
    holder.appendChild(line);
    shown = { ax: ax, layers: made, now: now };

    // Under the grid: the frame, the frame rate and the time to it.
    var fps = anim.fpsOf(anim.shownStrip());
    $("tl-frame").textContent = now + 1;
    $("tl-fps").textContent = fps;
    $("tl-time").textContent = (now / Math.max(1, fps)).toFixed(1);
    drawKeys();
  }

  // Sounds dragged from Media onto an audio layer, at the cell they land on.
  function dropOn(cells, layer, ax) {
    cells.addEventListener("dragover", function (e) { if (state(layer.id).lock) return; e.preventDefault(); cells.classList.add("drop"); });
    cells.addEventListener("dragleave", function () { cells.classList.remove("drop"); });
    cells.addEventListener("drop", function (e) {
      e.preventDefault();
      cells.classList.remove("drop");
      var file = e.dataTransfer.getData("text/capri-media");
      if (!file || state(layer.id).lock) return;
      var all = anim.audio(), at = cellUnder(cells, e.clientX);
      all[layer.n].push({ name: file, at: Math.max(0, Math.min(ax.total - 1, at)), frames: 6 });
      anim.setAudio(all);
      draw();
    });
  }

  function cellUnder(row, x) {
    var first = row.firstChild, width = first ? first.getBoundingClientRect().width : 17;
    return Math.floor((x - row.getBoundingClientRect().left) / Math.max(1, width));
  }

  function pickLayer(layer, quiet) {
    pickedLayer = layer.id;
    if (layer.pin && wear()) { wear().pick(layer.pin); if (!quiet) anim.draw(); }
    if (!quiet) draw();
  }

  // The playhead to a cell: the strip and frame there, a move's part picked when it is another.
  function goToCell(at) {
    if (!shown) return;
    var c = shown.ax.cells[Math.max(0, Math.min(at, shown.ax.cells.length - 1))];
    if (!c || c.idle || (c.strip === anim.shownStrip() && c.frame === anim.frame())) { anim.draw(); return; }
    anim.goTo(c.strip, c.frame);
  }

  // ---------- The keys under the grid ----------

  function layerNow() {
    if (!shown) return null;
    for (var i = 0; i < shown.layers.length; i++) if (shown.layers[i].layer.id === pickedLayer) return shown.layers[i];
    return shown.layers[0];
  }

  function drawKeys() {
    var got = layerNow(), off = { frame: true, key: true, blank: true, remove: true, clear: true, motion: true }, motionOn = false;
    if (got && !state(got.layer.id).lock) {
      var layer = got.layer, name = anim.shownStrip(), f = anim.frame(), art = anim.art(name);
      if (layer.type === "body") {
        var holds = !!anim.find("strip", name) && anim.fixed.indexOf(name) < 0;
        off.frame = !art || !holds;
        off.key = !art;
        off.blank = !art;
        off.remove = !art || (anim.holdOf(name, f) > 1 ? !holds : art.frames < 2);
        off.clear = !art || !holds || f === 0;
      } else if (layer.type === "pin") {
        var p = pinOf(layer.pin), keys = p && shown.ax.starts.length ? keyList(p, shown.ax.starts.length - 1) : [];
        off.key = !p || keys.indexOf(f) >= 0;
        off.clear = !p || keys.indexOf(f) < 0 || keys.length < 2;
        off.motion = !p || keys.length < 2;
        var kind = got.cells.kinds[shown.now], ahead = got.cells.kinds[shown.now + 1];
        motionOn = kind === "motion" || (kind === "key" && ahead === "motion");
      } else if (layer.type === "guide") {
        off.clear = false;
      } else {
        var clip = clipAt(layer.n, shown.now);
        off.frame = !clip;
        off.remove = !clip || clip.frames < 2;
        off.clear = !clip;
      }
    }
    $("kf-frame").disabled = off.frame;
    $("kf-key").disabled = off.key;
    $("kf-blank").disabled = off.blank;
    $("kf-remove").disabled = off.remove;
    $("kf-clear").disabled = off.clear;
    $("kf-motion").disabled = off.motion;
    // A guide is drawn for the picked pin; picking its layer and Clear keyframe takes it away.
    var guidable = got && got.layer.type === "pin" && !state(got.layer.id).lock && !!pinOf(got.layer.pin);
    $("add-guide").disabled = !guidable || (wear() && wear().guiding() !== null);
    $("kf-motion").classList.toggle("on", motionOn);
    $("kf-motion").setAttribute("aria-pressed", motionOn);
  }

  // A strip's holds as a list, one a frame.
  function holdsOf(name) {
    var got = anim.art(name), holds = [];
    for (var i = 0; i < (got ? got.frames : 0); i++) holds.push(anim.holdOf(name, i));
    return holds;
  }

  function plain(holds) { return holds.every(function (h) { return h === 1; }); }

  // A frame put in or taken out of her strip, its holds sent after it so each frame keeps its own.
  function frameEdit(how, holds) {
    var name = anim.shownStrip(), had = plain(holdsOf(name));
    return anim.edit(how).then(function (done) {
      if (done === false || (had && plain(holds))) return;
      return anim.setHolds(name, holds);
    });
  }

  function emptyLike(frames) {
    var c = document.createElement("canvas");
    c.width = frames[0].width; c.height = frames[0].height;
    return c;
  }

  function act(what) {
    var got = layerNow();
    if (!got || state(got.layer.id).lock) return;
    var layer = got.layer, name = anim.shownStrip(), f = anim.frame(), holds = holdsOf(name);
    if (layer.type === "body") {
      if (what === "frame") { holds[f] = Math.min(60, holds[f] + 1); anim.setHolds(name, holds); }
      else if (what === "key") $("dup").click();
      else if (what === "blank") {
        holds.splice(f + 1, 0, 1);
        frameEdit(function (frames) { frames.splice(f + 1, 0, emptyLike(frames)); anim.setFrame(f + 1); return frames; }, holds);
      } else if (what === "remove") {
        if (holds[f] > 1) { holds[f]--; anim.setHolds(name, holds); return; }
        holds.splice(f, 1);
        frameEdit(function (frames) { if (frames.length < 2) return null; frames.splice(f, 1); return frames; }, holds);
      } else if (what === "clear") {
        // The key taken out, the one before held over its frames.
        var had = holds[f];
        holds.splice(f, 1);
        holds[f - 1] = Math.min(60, holds[f - 1] + had);
        frameEdit(function (frames) { frames.splice(f, 1); anim.setFrame(f - 1); return frames; }, holds);
      }
    } else if (layer.type === "guide") {
      if (what === "clear") { pickedLayer = "pin:" + layer.pin; wear().clearGuide(layer.pin); }
    } else if (layer.type === "pin") {
      if (what === "key") wear().keyAt(layer.pin, f).then(anim.draw);
      else if (what === "clear") wear().unkeyAt(layer.pin, f).then(anim.draw);
      else if (what === "motion") motion(layer, got);
    } else {
      var all = anim.audio(), clip = clipAt(layer.n, shown.now);
      if (!clip) return;
      if (what === "frame") clip.frames = Math.max(1, clip.frames) + 1;
      else if (what === "remove") clip.frames = Math.max(1, clip.frames - 1);
      else if (what === "clear") all[layer.n].splice(all[layer.n].indexOf(clip), 1);
      anim.setAudio(all);
      draw();
    }
  }

  // Motion tween on: the pin moved smoothly between all its keys. Off, on the span at the playhead: the key before it
  // held until the next.
  function motion(layer, got) {
    var p = pinOf(layer.pin);
    if (!p) return;
    if (!$("kf-motion").classList.contains("on")) { wear().tween(layer.pin).then(anim.draw); return; }
    var frames = shown.ax.starts.length - 1, keys = keyList(p, frames), f = anim.frame(), from = 0, to = frames;
    keys.forEach(function (k) { if (k <= f) from = k; else if (to === frames && k > f) to = k; });
    if (to - from < 2) return;
    wear().op("copy", { frame: from, count: to - from - 1 }, layer.pin).then(anim.draw);
  }

  // ---------- Wiring ----------

  function wire() {
    var ruler = $("tl-ruler");
    ruler.addEventListener("pointerdown", function (e) {
      if (scrubbing) return;
      scrubbing = "head";
      ruler.setPointerCapture(e.pointerId);
      goToCell(cellUnder(ruler, e.clientX));
    });
    ruler.addEventListener("pointermove", function (e) {
      if (!scrubbing || !shown) return;
      var at = cellUnder(ruler, e.clientX);
      if (scrubbing === "head") { goToCell(at); return; }
      // An onion marker: how many frames before or after the playhead the onion shows.
      var c = shown.ax.cells[Math.max(0, Math.min(at, shown.ax.cells.length - 1))];
      if (!c || c.idle || c.strip !== anim.shownStrip()) return;
      var was = before + "," + after;
      if (scrubbing === "l") before = Math.max(0, anim.frame() - c.frame);
      else after = Math.max(0, c.frame - anim.frame());
      if (was !== before + "," + after) { anim.preview(); draw(); }
    });
    ["pointerup", "pointercancel"].forEach(function (one) { ruler.addEventListener(one, function () { scrubbing = null; }); });
    $("kf-frame").addEventListener("click", function () { act("frame"); });
    $("kf-key").addEventListener("click", function () { act("key"); });
    $("kf-blank").addEventListener("click", function () { act("blank"); });
    $("kf-remove").addEventListener("click", function () { act("remove"); });
    $("kf-clear").addEventListener("click", function () { act("clear"); });
    $("kf-motion").addEventListener("click", function () { act("motion"); });
    $("add-layer").addEventListener("click", function () { var all = anim.audio(); all.push([]); anim.setAudio(all); draw(); });
    $("add-guide").addEventListener("click", function () { var got = layerNow(); if (got && got.layer.type === "pin") wear().startGuide(got.layer.pin); });
    $("several").addEventListener("click", function () { several = !several; $("several").setAttribute("aria-pressed", several); });
    // Keys of their own: F5 a frame, F6 a key, F7 a blank key, Shift+F5 a frame out, Shift+F6 a key cleared.
    document.addEventListener("keydown", function (e) {
      if (e.target && e.target.tagName === "INPUT") return;
      var which = e.key === "F5" ? (e.shiftKey ? "remove" : "frame") : e.key === "F6" ? (e.shiftKey ? "clear" : "key") : e.key === "F7" ? "blank" : null;
      if (!which) return;
      e.preventDefault();
      var button = $("kf-" + which);
      if (!button.disabled) act(which);
    });
  }

  window.capriKeys = {
    draw: draw, state: state, several: function () { return several; },
    onion: function () { return { before: before, after: after }; },
    // A pin shows and is drawn as outlines as its layer is switched: its own layer, or the layer of what is worn on it.
    pinLook: function (name) {
      var list = layers().filter(function (l) { return l.pin === name; });
      if (!list.length) return { show: true, line: false };
      return { show: list.some(function (l) { return state(l.id).show; }), line: list.every(function (l) { return state(l.id).line; }) };
    },
    pinLocked: function (name) { return layers().some(function (l) { return l.pin === name && state(l.id).lock; }); },
    hiddenSlots: function () { return layers().filter(function (l) { return l.slot && !state(l.id).show; }).map(function (l) { return l.slot; }); }
  };
  wire();
  draw();
})();
