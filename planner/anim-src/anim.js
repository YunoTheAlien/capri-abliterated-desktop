// The animation editor's page (chapter 49, Part B). Her C# keeps the skin's format, its checks, the draft and the
// playback; this page draws the strips and moves and edits them through /api/anim/ on her planner server.
(function () {
  "use strict";

  var $ = function (id) { return document.getElementById(id); };
  var skin = null, rev = 0, style = null;
  var picked = { kind: "strip", name: "idle" }, lastMove = null;
  var art = {};            // name -> { image, frames, cell: {w, h} }
  var frame = 0, playing = false, speed = 1, timer = 0, onion = false, facingLeft = false;
  var undone = [], redone = [];
  var audio = {};          // per move or strip: [[{name, at, frames}]] audio layers, kept in this browser
  var media = [];
  var tab = "strips";

  // ---------- Her server ----------

  function call(method, path, args, body, type) {
    var query = Object.keys(args || {}).map(function (k) { return encodeURIComponent(k) + "=" + encodeURIComponent(args[k]); }).join("&");
    var options = { method: method, credentials: "same-origin", headers: {} };
    if (body !== undefined) { options.body = body; options.headers["Content-Type"] = type || "application/json"; }
    return fetch(path + (query ? "?" + query : ""), options).then(function (reply) {
      if (reply.status === 409) return reply.json().then(function (said) { rev = said.rev; throw new Error("Changed elsewhere, so it was read again"); });
      var image = (reply.headers.get("Content-Type") || "").indexOf("image/") === 0;
      return (image ? reply.blob() : reply.json()).then(function (got) {
        if (!reply.ok) throw new Error(got && got.error ? got.error : "Her server said " + reply.status);
        if (got && typeof got.rev === "number") rev = got.rev;
        return got;
      });
    });
  }

  function change(method, path, args, body, type) {
    say("Saving...");
    args = args || {};
    args.rev = rev;
    return call(method, path, args, body, type).then(function (got) { say("All changes saved"); return got; }).catch(function (error) {
      say(error.message, true);
      return load().then(function () { throw error; });
    });
  }

  function say(words, trouble) {
    $("status").textContent = words;
    $("status").classList.toggle("trouble", !!trouble);
  }

  // ---------- Her look ----------

  function restyle() {
    return call("GET", "/api/anim/style").then(function (got) {
      style = got;
      var root = document.documentElement.style;
      Object.keys(got.palette || {}).forEach(function (name) { root.setProperty("--her-" + name.replace(/ /g, "-"), got.palette[name]); });
      var key = got.key || {};
      if (key.height) root.setProperty("--key-h", key.height + "px");
      if (key.cut) root.setProperty("--key-cut", key.cut + "px");
      if (key.rim) root.setProperty("--key-rim", key.rim + "px");
      if (key.pt) root.setProperty("--key-pt", key.pt + "pt");
      if (key.gap) root.setProperty("--key-gap", key.gap + "px");
      if (got.zoom && Math.abs(got.zoom - 1) > 0.01) document.body.style.zoom = got.zoom;
    }).catch(function () { });
  }

  // ---------- The skin ----------

  function load() {
    return call("GET", "/api/anim/skin").then(function (got) {
      skin = got;
      rev = got.rev;
      art = {};
      if (!find(picked.kind, picked.name)) picked = { kind: "strip", name: skin.strips.length ? skin.strips[0].name : "" };
      if ($("skin-field").value === "") $("skin-field").value = skin.name === "Her own" ? "My skin" : skin.name;
      draw();
      return pick(picked.kind, picked.name, true);
    }).catch(function (error) { say(error.message, true); });
  }

  function find(kind, name) {
    if (!skin) return null;
    var list = kind === "move" ? skin.moves : skin.strips;
    for (var i = 0; i < list.length; i++) if (list[i].name === name) return list[i];
    return null;
  }

  function strip(name) {
    if (art[name]) return Promise.resolve(art[name]);
    return call("GET", "/api/anim/strip", { name: name }).then(function (blob) { return createImageBitmap(blob); }).then(function (image) {
      var known = find("strip", name) || find("move", name) || partOf(name) || { frames: 1 };
      var frames = Math.max(1, known.frames || 1);
      art[name] = { image: image, frames: frames, cell: { w: Math.floor(image.width / frames), h: image.height } };
      return art[name];
    });
  }

  // A move's part (wave/in, wave/2) by its name, with its frames.
  function partOf(name) {
    if (!skin) return null;
    for (var i = 0; i < skin.moves.length; i++) {
      var parts = skin.moves[i].parts || {};
      if (typeof parts[name] === "number") return { name: name, frames: parts[name], fps: skin.moves[i].fps };
    }
    return null;
  }

  // The strips a move plays in turn: its step in, its works (one picked at random as it plays), its step out.
  function partsOf(move) {
    var parts = [];
    if (move["in"]) parts.push({ kind: "in", name: move["in"] });
    (move.works || [move.name]).forEach(function (one, i, all) { if (i === 0) parts.push({ kind: "work", name: one, of: all.length }); });
    if (move.out) parts.push({ kind: "out", name: move.out });
    return parts;
  }

  function pick(kind, name, keepFrame) {
    // Read again, a move's picked part stays picked while it is still one of the move's.
    var part = keepFrame && picked.kind === kind && picked.name === name && picked.part && partOf(picked.part) ? picked.part : null;
    picked = { kind: kind, name: name };
    if (part) picked.part = part;
    if (kind === "move") lastMove = name;
    if (!keepFrame) frame = 0;
    var shown = shownStrip();
    return strip(shown).then(function (got) {
      frame = Math.min(frame, got.frames - 1);
      draw();
    }).catch(function (error) {
      // A new move has no frames until a strip is loaded for it.
      var known = find(kind, name);
      if (!(known && known.frames === 0)) say(error.message, true);
      draw();
    });
  }

  // The strip the preview and the frame keys work on: the picked strip, or a move's first work.
  function shownStrip() {
    if (picked.kind === "strip") return picked.name;
    if (picked.part) return picked.part;
    var move = find("move", picked.name);
    return move ? (move.works && move.works[0]) || move.name : picked.name;
  }

  function fpsOf(name) {
    var one = find("strip", name) || find("move", name) || partOf(name);
    return one && one.fps ? one.fps : 12;
  }

  // ---------- Drawing ----------

  function draw() {
    if (!skin) return;
    $("skin-name").textContent = skin.name;
    $("crumb").textContent = picked.name;
    drawLists();
    drawPreview();
    drawFlow();
    drawTimeline();
    drawInspector();
    $("undo").disabled = undone.length === 0;
    $("redo").disabled = redone.length === 0;
  }

  function row(text, note, on, click) {
    var button = document.createElement("button");
    button.className = "row-item" + (on ? " on" : "");
    var name = document.createElement("span");
    name.textContent = text;
    button.appendChild(name);
    var small = document.createElement("span");
    small.className = "note";
    small.textContent = note;
    button.appendChild(small);
    button.title = text;
    button.addEventListener("click", click);
    return button;
  }

  function drawLists() {
    var words = $("search").value.trim().toLowerCase();
    var strips = $("strip-rows"), moves = $("move-rows"), files = $("media-rows");
    strips.innerHTML = ""; moves.innerHTML = ""; files.innerHTML = "";
    var shownStrips = skin.strips.filter(function (s) { return !words || s.name.toLowerCase().indexOf(words) >= 0; });
    var shownMoves = skin.moves.filter(function (m) { return !words || m.name.toLowerCase().indexOf(words) >= 0; });
    shownStrips.forEach(function (s) {
      strips.appendChild(row(s.name, s.frames + " · " + s.fps + " fps", picked.kind === "strip" && picked.name === s.name, function () { pick("strip", s.name); }));
    });
    shownMoves.forEach(function (m) {
      var parts = (m["in"] ? "in, " : "") + (m.works && m.works.length > 1 ? m.works.length + " works" : m.frames + "") + (m.out ? ", out" : "") + (m.loop ? ", loops" : "");
      moves.appendChild(row(m.name, parts, picked.kind === "move" && picked.name === m.name, function () { pick("move", m.name); }));
    });
    $("strips-count").textContent = skin.strips.length;
    $("moves-count").textContent = skin.moves.length;
    strips.hidden = $("fold-strips").getAttribute("aria-expanded") === "false";
    moves.hidden = $("fold-moves").getAttribute("aria-expanded") === "false";
    media.filter(function (f) { return !words || f.toLowerCase().indexOf(words) >= 0; }).forEach(function (f) {
      var item = row(f.split("/").pop(), "audio", false, function () { });
      item.draggable = true;
      item.addEventListener("dragstart", function (e) { e.dataTransfer.setData("text/capri-media", f); });
      files.appendChild(item);
    });
  }

  function drawPreview() {
    var canvas = $("preview"), g = canvas.getContext("2d");
    g.clearRect(0, 0, canvas.width, canvas.height);
    var name = shownStrip(), got = art[name];
    $("preview-name").textContent = name;
    $("preview-fps").textContent = Math.round(fpsOf(name) * speed) + " fps";
    if (!got) { $("preview-frame").textContent = ""; return; }
    $("preview-frame").textContent = (frame + 1) + " / " + got.frames;
    var scale = Math.min(canvas.width / got.cell.w, canvas.height / got.cell.h);
    var w = got.cell.w * scale, h = got.cell.h * scale, x = (canvas.width - w) / 2, y = (canvas.height - h) / 2;
    g.save();
    g.imageSmoothingEnabled = false;
    if (facingLeft) { g.translate(canvas.width, 0); g.scale(-1, 1); }
    // Onion skin: the frame before, tinted and faded (350).
    if (onion && got.frames > 1) {
      var before = (frame + got.frames - 1) % got.frames;
      var tint = document.createElement("canvas");
      tint.width = got.cell.w; tint.height = got.cell.h;
      var t = tint.getContext("2d");
      t.drawImage(got.image, before * got.cell.w, 0, got.cell.w, got.cell.h, 0, 0, got.cell.w, got.cell.h);
      t.globalCompositeOperation = "source-atop";
      t.fillStyle = getComputedStyle(document.documentElement).getPropertyValue("--her-cyan") || "#5ef0f6";
      t.fillRect(0, 0, tint.width, tint.height);
      g.globalAlpha = 0.35;
      g.drawImage(tint, x, y, w, h);
      g.globalAlpha = 1;
    }
    g.drawImage(got.image, frame * got.cell.w, 0, got.cell.w, got.cell.h, x, y, w, h);
    g.restore();
  }

  function el(tag, cls, text) {
    var made = document.createElement(tag);
    if (cls) made.className = cls;
    if (text !== undefined) made.textContent = text;
    return made;
  }

  // Her seven states a move can play in, as skin.json names them.
  var STATES = ["sitting", "lying down", "sleeping", "music", "walking", "idle", "bored"];
  var MOST_WORKS = 8;

  function chip(text, on, title, click) {
    var key = el("button", "key chip" + (on ? " on" : ""), text);
    key.setAttribute("aria-pressed", on ? "true" : "false");
    key.title = title;
    key.addEventListener("click", click);
    return key;
  }

  // A change to the picked move: only what is named changes, the rest is kept by her side.
  function moveSays(move, changed) {
    var body = { name: move.name, fps: move.fps || 12 };
    Object.keys(changed).forEach(function (k) { body[k] = changed[k]; });
    return change("PUT", "/api/anim/move", {}, JSON.stringify(body)).then(load).catch(function () { });
  }

  // A work taken out of the middle: each work after it moves down one, then the last is let go.
  function dropWork(move, at) {
    var works = move.works || [move.name];
    var moving = Promise.resolve();
    for (var i = at; i < works.length - 1; i++) {
      (function (into, from) {
        moving = moving.then(function () {
          return call("GET", "/api/anim/strip", { name: from }).then(function (blob) {
            return change("PUT", "/api/anim/strip", { name: into, fps: move.fps || 12 }, blob, "image/png");
          }).catch(function () { });
        }).then(function () { delete art[into]; delete art[from]; });
      })(works[i], works[i + 1]);
    }
    return moving.then(function () { return moveSays(move, { works: works.length - 1 }); });
  }

  function drawFlow() {
    var flow = $("flow");
    flow.innerHTML = "";
    var move = lastMove ? find("move", lastMove) : null;
    $("flow-title").textContent = move ? move.name.toUpperCase() : "MOVE";
    if (!move) { flow.appendChild(el("div", "empty", "No move picked")); return; }
    var when = move.when || [], mode = move.mode || "override";
    flow.appendChild(el("h4", "", "WHEN IT PLAYS"));
    var states = el("div", "chips");
    STATES.forEach(function (state) {
      var on = when.indexOf(state) >= 0;
      states.appendChild(chip(state, on, on ? "Plays when she is " + state : "Not when she is " + state, function () {
        var next = when.filter(function (one) { return one !== state; });
        if (!on) next.push(state);
        moveSays(move, { when: next });
      }));
    });
    flow.appendChild(states);
    var modes = el("div", "chips modes");
    [["override", "Override", "Plays in place of her own in those states"], ["rotation", "Rotation", "Takes turns at random with her own in those states"]].forEach(function (one) {
      modes.appendChild(chip(one[1], mode === one[0], one[2], function () { if (mode !== one[0]) moveSays(move, { mode: one[0] }); }));
    });
    flow.appendChild(modes);
    flow.appendChild(el("h4", "", "THE CHAIN"));
    var chain = el("div", "chain");
    var works = move.works || [move.name];
    function link(role, name, drop, dropTitle) {
      var line = el("div", "link" + (picked.kind === "move" && picked.part === name ? " on" : ""));
      line.appendChild(el("span", "role", role));
      var named = el("button", "part", name);
      named.title = name;
      named.addEventListener("click", function () { pickPart(move.name, name); });
      line.appendChild(named);
      var frames = move.parts && typeof move.parts[name] === "number" ? move.parts[name] : 0;
      line.appendChild(el("span", "frames", frames + (frames === 1 ? " frame" : " frames")));
      var x = el("button", "key drop", "×");
      x.title = dropTitle;
      x.disabled = !drop;
      if (drop) x.addEventListener("click", drop);
      line.appendChild(x);
      chain.appendChild(line);
    }
    if (move["in"]) link("step in", move["in"], function () { moveSays(move, { "in": false }); }, "Take the step in out");
    works.forEach(function (one, i) {
      link("work", one, works.length > 1 ? function () { dropWork(move, i); } : null, works.length > 1 ? "Take this work out" : "A move keeps at least one work");
    });
    if (move.out) link("step out", move.out, function () { moveSays(move, { out: false }); }, "Take the step out out");
    flow.appendChild(chain);
    var adds = el("div", "keys adds");
    var addIn = el("button", "key", "+ Step in"), addWork = el("button", "key", "+ Work"), addOut = el("button", "key", "+ Step out");
    addIn.disabled = !!move["in"]; addIn.title = "A part played once before the works";
    addWork.disabled = works.length >= MOST_WORKS; addWork.title = "Another work; one is picked at random each time (up to " + MOST_WORKS + ")";
    addOut.disabled = !!move.out; addOut.title = "A part played once as it ends";
    addIn.addEventListener("click", function () { moveSays(move, { "in": true }); });
    addWork.addEventListener("click", function () { moveSays(move, { works: works.length + 1 }); });
    addOut.addEventListener("click", function () { moveSays(move, { out: true }); });
    adds.appendChild(addIn); adds.appendChild(addWork); adds.appendChild(addOut);
    flow.appendChild(adds);
  }

  // A part of a move picked to work on: the preview and the frame keys work on it.
  function pickPart(moveName, part) {
    picked = { kind: "move", name: moveName, part: part };
    lastMove = moveName;
    frame = 0;
    return strip(part).then(function () { draw(); }).catch(function () { draw(); });
  }

  // The timeline: the animation track's parts (before, step in, work, step out, after for a move; the strip alone
  // otherwise), its frames as ticks on the ruler, and the audio layers.
  function track() {
    var parts = [];
    if (picked.kind === "move") {
      var move = find("move", picked.name);
      if (move) {
        parts.push({ kind: "before", label: "before", what: "idle", frames: 8 });
        partsOf(move).forEach(function (p) {
          var known = find("strip", p.name) || find("move", p.name) || { frames: move.frames || 8 };
          parts.push({ kind: p.kind, label: p.kind === "in" ? "step in" : p.kind === "out" ? "step out" : "work", what: p.name + (p.of > 1 ? " (1 of " + p.of + ")" : ""), frames: known.frames || 8, strip: p.name });
        });
        parts.push({ kind: "after", label: "after", what: "idle", frames: 8 });
      }
    } else {
      var s = find("strip", picked.name);
      if (s) parts.push({ kind: "work", label: s.name, what: s.frames + " frames", frames: s.frames, strip: s.name });
    }
    return parts;
  }

  function drawTimeline() {
    var parts = track(), total = parts.reduce(function (n, p) { return n + p.frames; }, 0) || 1;
    var lane = $("anim-lane");
    lane.innerHTML = "";
    var at = 0, offset = 0;
    parts.forEach(function (p) {
      var seg = el("div", "seg " + p.kind);
      seg.style.left = (at / total * 100) + "%";
      seg.style.width = (p.frames / total * 100) + "%";
      seg.appendChild(el("b", "", p.label));
      seg.appendChild(el("span", "", p.what));
      seg.title = p.label + ": " + p.what + ", " + p.frames + " frames";
      if (p.strip === shownStrip() && offset === 0 && p.kind !== "before") offset = at;
      lane.appendChild(seg);
      at += p.frames;
    });
    var ruler = $("ruler"), g = ruler.getContext("2d");
    ruler.width = ruler.clientWidth || 600;
    g.clearRect(0, 0, ruler.width, ruler.height);
    var ink = getComputedStyle(document.documentElement).getPropertyValue("--ink-3") || "#74695f";
    g.strokeStyle = ink; g.fillStyle = ink; g.font = "10px Segoe UI";
    var every = total > 120 ? 16 : total > 48 ? 8 : 4;
    for (var f = 0; f <= total; f++) {
      var x = Math.round(f / total * (ruler.width - 1)) + 0.5;
      g.beginPath(); g.moveTo(x, f % every === 0 ? 4 : 11); g.lineTo(x, 18); g.stroke();
      if (f % every === 0 && f < total) g.fillText(String(f), x + 2, 10);
    }
    $("playhead").style.left = ((offset + frame + 0.5) / total * 100) + "%";
    // Audio layers, kept in this browser per strip or move.
    var layers = audio[key()] || [[]];
    var holder = $("audio-tracks");
    holder.innerHTML = "";
    layers.forEach(function (clips, n) {
      var t = el("div", "track");
      t.appendChild(el("span", "track-name", "AUDIO " + (n + 1)));
      var l = el("div", "lane");
      clips.forEach(function (c) {
        var clip = el("div", "clip", c.name.split("/").pop());
        clip.style.left = (c.at / total * 100) + "%";
        clip.style.width = (Math.max(2, c.frames) / total * 100) + "%";
        clip.title = c.name;
        l.appendChild(clip);
      });
      l.addEventListener("dragover", function (e) { e.preventDefault(); l.classList.add("drop"); });
      l.addEventListener("dragleave", function () { l.classList.remove("drop"); });
      l.addEventListener("drop", function (e) {
        e.preventDefault(); l.classList.remove("drop");
        var file = e.dataTransfer.getData("text/capri-media");
        if (!file) return;
        var x = (e.clientX - l.getBoundingClientRect().left) / l.clientWidth;
        clips.push({ name: file, at: Math.max(0, Math.round(x * total)), frames: 6 });
        audio[key()] = layers;
        keepAudio();
        drawTimeline();
      });
      t.appendChild(l);
      holder.appendChild(t);
    });
  }

  function key() { return (skin ? skin.name : "") + "|" + picked.kind + "|" + picked.name; }

  function keepAudio() { try { localStorage.setItem("capri-anim-audio", JSON.stringify(audio)); } catch (e) { } }

  function drawInspector() {
    var name = shownStrip(), got = art[name], known = find("strip", name) || find("move", name) || partOf(name) || {};
    $("ins-frames").textContent = got ? got.frames : known.frames || 0;
    $("ins-name").value = name;
    var move = picked.kind === "move" ? find("move", picked.name) : null;
    $("loops").checked = !!(move && move.loop);
    $("loops").disabled = !move;
    var hers = !!find("strip", name);
    $("her-own").disabled = !hers;
    $("undo-strip").disabled = !hers;
    drawHold();
  }

  // ---------- Playing ----------

  function step(by) {
    var got = art[shownStrip()];
    if (!got) return;
    frame = (frame + by + got.frames) % got.frames;
    drawPreview();
    drawTimeline();
    drawHold();
  }

  // Her strips whose frames are fixed take no holds, as they take no speed of their own.
  var FIXED = ["mouth", "idle_mouth", "form", "click"];

  // How many ticks a frame of a strip shows: its hold, 1 when it has none.
  function holdOf(name, at) {
    var known = find("strip", name);
    return (known && known.holds && known.holds[at]) || 1;
  }

  function drawHold() {
    var name = shownStrip(), hers = !!find("strip", name) && FIXED.indexOf(name) < 0;
    $("hold").disabled = !hers;
    $("hold").title = hers ? "Ticks this frame shows for, at the strip's speed" : "Only her strips with a speed of their own hold frames";
    $("hold").value = holdOf(name, frame);
  }

  function play(on) {
    playing = on;
    $("play").innerHTML = on ? "&#x23F8; Pause" : "&#x25B6; Play";
    clearTimeout(timer);
    if (!on) return;
    var held = 0;
    (function tick() {
      // A held frame stays for its ticks before the next.
      if (++held >= holdOf(shownStrip(), frame)) { held = 0; step(1); }
      timer = setTimeout(tick, 1000 / Math.max(1, fpsOf(shownStrip()) * speed));
    })();
  }

  // ---------- Editing a strip's frames, sent back whole ----------

  function framesOf(got) {
    var out = [];
    for (var i = 0; i < got.frames; i++) {
      var c = document.createElement("canvas");
      c.width = got.cell.w; c.height = got.cell.h;
      c.getContext("2d").drawImage(got.image, i * got.cell.w, 0, got.cell.w, got.cell.h, 0, 0, got.cell.w, got.cell.h);
      out.push(c);
    }
    return out;
  }

  function stripOf(frames, cell) {
    var c = document.createElement("canvas");
    c.width = cell.w * frames.length; c.height = cell.h;
    var g = c.getContext("2d");
    frames.forEach(function (f, i) { g.drawImage(f, i * cell.w, 0, cell.w, cell.h); });
    return new Promise(function (done) { c.toBlob(done, "image/png"); });
  }

  function sendStrip(name, blob, remember) {
    var was = art[name];
    var before = was ? stripOf(framesOf(was), was.cell) : Promise.resolve(null);
    return before.then(function (old) {
      return change("PUT", "/api/anim/strip", { name: name, fps: fpsOf(name) }, blob, "image/png").then(function () {
        if (remember !== false && old) { undone.push({ name: name, png: old }); redone = []; }
        delete art[name];
        return load();
      });
    });
  }

  function edit(how) {
    var name = shownStrip(), got = art[name];
    if (!got) return;
    var frames = framesOf(got);
    var kept = how(frames, got);
    Promise.resolve(kept).then(function (list) {
      if (!list) return;
      frame = Math.min(frame, list.length - 1);
      return stripOf(list, got.cell).then(function (blob) { return sendStrip(name, blob); });
    }).catch(function (error) { say(error.message, true); });
  }

  function pickFiles(many) {
    return new Promise(function (done) {
      var input = $(many ? "pick-many" : "pick-one");
      input.value = "";
      input.onchange = function () { done(Array.prototype.slice.call(input.files)); };
      input.click();
    });
  }

  function cellFrom(file, cell) {
    return createImageBitmap(file).then(function (image) {
      var c = document.createElement("canvas");
      c.width = cell.w; c.height = cell.h;
      c.getContext("2d").drawImage(image, 0, 0, cell.w, cell.h);
      return c;
    });
  }

  function download(blob, name) {
    var a = document.createElement("a");
    a.href = URL.createObjectURL(blob);
    a.download = name;
    document.body.appendChild(a);
    a.click();
    setTimeout(function () { URL.revokeObjectURL(a.href); a.remove(); }, 1000);
  }

  // ---------- Wiring ----------

  function wire() {
    $("tab-strips").addEventListener("click", function () { tab = "strips"; tabs(); });
    $("tab-media").addEventListener("click", function () { tab = "media"; tabs(); });
    $("search").addEventListener("input", drawLists);
    ["fold-strips", "fold-moves"].forEach(function (id) {
      $(id).addEventListener("click", function () { $(id).setAttribute("aria-expanded", $(id).getAttribute("aria-expanded") === "false" ? "true" : "false"); drawLists(); });
    });
    $("new-move").addEventListener("click", function () { $("new-move-row").hidden = false; $("new-move-name").focus(); });
    $("new-move-name").addEventListener("keydown", function (e) {
      if (e.key === "Escape") { $("new-move-row").hidden = true; return; }
      if (e.key !== "Enter") return;
      var name = $("new-move-name").value.trim().toLowerCase().replace(/\s+/g, "_");
      if (!name) return;
      change("PUT", "/api/anim/move", {}, JSON.stringify({ name: name, fps: 12, loop: false })).then(function () {
        $("new-move-row").hidden = true;
        $("new-move-name").value = "";
        return load();
      }).catch(function () { });
    });
    $("onion").addEventListener("click", function () { onion = !onion; $("onion").setAttribute("aria-pressed", onion); drawPreview(); });
    $("facing").addEventListener("click", function () { facingLeft = !facingLeft; $("facing").setAttribute("aria-pressed", facingLeft); drawPreview(); });
    $("prev").addEventListener("click", function () { play(false); step(-1); });
    $("next").addEventListener("click", function () { play(false); step(1); });
    $("play").addEventListener("click", function () { play(!playing); });
    $("slower").addEventListener("click", function () { speed = Math.max(0.125, speed / 2); drawPreview(); });
    $("faster").addEventListener("click", function () { speed = Math.min(4, speed * 2); drawPreview(); });
    $("ruler").addEventListener("click", function (e) {
      var parts = track(), total = parts.reduce(function (n, p) { return n + p.frames; }, 0) || 1;
      var at = Math.floor((e.clientX - $("ruler").getBoundingClientRect().left) / $("ruler").clientWidth * total), start = 0;
      for (var i = 0; i < parts.length; i++) {
        if (at < start + parts[i].frames) {
          if (parts[i].strip) { var s = parts[i].strip, f = at - start; strip(s).then(function (got) { frame = Math.min(f, got.frames - 1); draw(); }); }
          return;
        }
        start += parts[i].frames;
      }
    });
    $("add-layer").addEventListener("click", function () { var layers = audio[key()] || [[]]; layers.push([]); audio[key()] = layers; keepAudio(); drawTimeline(); });

    $("dup").addEventListener("click", function () { edit(function (frames) { var c = document.createElement("canvas"); c.width = frames[frame].width; c.height = frames[frame].height; c.getContext("2d").drawImage(frames[frame], 0, 0); frames.splice(frame + 1, 0, c); frame++; return frames; }); });
    $("del").addEventListener("click", function () { edit(function (frames) { if (frames.length < 2) { say("A strip keeps at least one frame", true); return null; } frames.splice(frame, 1); return frames; }); });
    $("replace").addEventListener("click", function () { pickFiles(false).then(function (files) { if (files.length) edit(function (frames, got) { return cellFrom(files[0], got.cell).then(function (c) { frames[frame] = c; return frames; }); }); }); });
    $("add-after").addEventListener("click", function () { pickFiles(false).then(function (files) { if (files.length) edit(function (frames, got) { return cellFrom(files[0], got.cell).then(function (c) { frames.splice(frame + 1, 0, c); frame++; return frames; }); }); }); });
    $("save-frames").addEventListener("click", function () {
      var name = shownStrip(), got = art[name];
      if (!got) return;
      framesOf(got).forEach(function (c, i) { c.toBlob(function (blob) { download(blob, name + "_" + String(i + 1).padStart(3, "0") + ".png"); }, "image/png"); });
    });
    $("save-png").addEventListener("click", function () { var name = shownStrip(), got = art[name]; if (got) stripOf(framesOf(got), got.cell).then(function (blob) { download(blob, name + ".png"); }); });
    $("load-png").addEventListener("click", function () { pickFiles(false).then(function (files) { if (files.length) sendStrip(shownStrip(), files[0]).catch(function () { }); }); });
    $("load-frames").addEventListener("click", function () {
      var name = shownStrip(), got = art[name];
      if (!got) return;
      pickFiles(true).then(function (files) {
        if (!files.length) return;
        files.sort(function (a, b) { return a.name.localeCompare(b.name, undefined, { numeric: true }); });
        Promise.all(files.map(function (f) { return cellFrom(f, got.cell); })).then(function (frames) { return stripOf(frames, got.cell); }).then(function (blob) { frame = 0; return sendStrip(name, blob); }).catch(function () { });
      });
    });
    $("undo-strip").addEventListener("click", function () { var name = shownStrip(); change("POST", "/api/anim/undo", { name: name }).then(function () { delete art[name]; return load(); }).catch(function () { }); });
    $("her-own").addEventListener("click", function () { var name = shownStrip(); change("POST", "/api/anim/own", { name: name }).then(function () { delete art[name]; return load(); }).catch(function () { }); });
    // Edit in: her side opens it in their picture app and takes a save there back; the page reads it again on focus.
    $("edit-frame").addEventListener("click", function () { change("POST", "/api/anim/edit-in", { name: shownStrip(), frame: frame }).then(function () { say("Opened in your picture app"); }).catch(function () { }); });
    $("edit-strip").addEventListener("click", function () { change("POST", "/api/anim/edit-in", { name: shownStrip(), whole: 1 }).then(function () { say("Opened in your picture app"); }).catch(function () { }); });
    $("hold").addEventListener("change", function () {
      var name = shownStrip(), got = art[name], known = find("strip", name);
      if (!got || !known) return;
      var holds = [];
      for (var i = 0; i < got.frames; i++) holds.push((known.holds && known.holds[i]) || 1);
      holds[frame] = Math.max(1, Math.min(60, parseInt($("hold").value, 10) || 1));
      change("PUT", "/api/anim/strip", { name: name, holds: holds.join(",") }, null).then(load).catch(function () { });
    });
    $("loops").addEventListener("change", function () {
      var move = picked.kind === "move" ? find("move", picked.name) : null;
      if (!move) return;
      change("PUT", "/api/anim/move", {}, JSON.stringify({ name: move.name, fps: move.fps, loop: $("loops").checked })).then(load).catch(function () { });
    });
    $("save-skin").addEventListener("click", function () {
      change("POST", "/api/anim/save", {}, JSON.stringify({ skinName: $("skin-field").value })).then(function (got) { say("Saved" + (got && got.path ? ": " + got.path.split(/[\\/]/).pop() : "")); }).catch(function () { });
    });
    $("wear").addEventListener("click", function () {
      change("POST", "/api/anim/wear", {}, JSON.stringify({ skinName: $("skin-field").value })).then(function () { say("She has it on"); undone = []; redone = []; return load(); }).catch(function () { });
    });
    $("undo").addEventListener("click", function () { history(undone, redone); });
    $("redo").addEventListener("click", function () { history(redone, undone); });
    document.addEventListener("keydown", function (e) {
      if (e.target && e.target.tagName === "INPUT") return;
      if (e.key === " ") { e.preventDefault(); play(!playing); }
      else if (e.key === "ArrowLeft") { play(false); step(-1); }
      else if (e.key === "ArrowRight") { play(false); step(1); }
      else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "z") { e.preventDefault(); history(e.shiftKey ? redone : undone, e.shiftKey ? undone : redone); }
    });
    window.addEventListener("focus", restyle);
    // Back from editing elsewhere: read again when her side has moved on.
    window.addEventListener("focus", function () { call("GET", "/api/anim/skin").then(function (got) { if (got.rev !== rev) return load(); }).catch(function () { }); });
    window.addEventListener("resize", drawTimeline);
  }

  // Undo and redo of the page's strip edits: the strip as it was, sent back whole.
  function history(from, to) {
    var last = from.pop();
    if (!last) return;
    var got = art[last.name];
    var now = got ? stripOf(framesOf(got), got.cell) : Promise.resolve(null);
    now.then(function (current) {
      return sendStrip(last.name, last.png, false).then(function () { if (current) to.push({ name: last.name, png: current }); draw(); });
    }).catch(function () { from.push(last); draw(); });
  }

  function tabs() {
    $("tab-strips").classList.toggle("on", tab === "strips");
    $("tab-media").classList.toggle("on", tab === "media");
    $("tab-strips").setAttribute("aria-selected", tab === "strips");
    $("tab-media").setAttribute("aria-selected", tab === "media");
    $("strips-pane").hidden = tab !== "strips";
    $("media-pane").hidden = tab !== "media";
    $("new-move").hidden = tab !== "strips";
  }

  // Media: the sounds in her Planner folder, dragged onto an audio layer.
  function loadMedia() {
    return call("GET", "/api/browse", { dir: "" }).then(function (got) {
      var found = [];
      (got.files || got.entries || []).forEach(function (f) {
        var name = typeof f === "string" ? f : f.path || f.name || "";
        if (/\.(mp3|ogg|wav|m4a|flac)$/i.test(name)) found.push(name);
      });
      media = found;
      drawLists();
    }).catch(function () { });
  }

  // The skin mark: her palette's rose and cyan, so it follows her look.
  function mark() {
    var g = $("skin-mark").getContext("2d");
    var css = getComputedStyle(document.documentElement);
    g.clearRect(0, 0, 24, 24);
    g.fillStyle = css.getPropertyValue("--her-rose"); g.fillRect(3, 3, 12, 16);
    g.fillStyle = css.getPropertyValue("--her-cyan"); g.fillRect(9, 7, 12, 14);
  }

  try { audio = JSON.parse(localStorage.getItem("capri-anim-audio") || "{}") || {}; } catch (e) { audio = {}; }
  wire();
  tabs();
  restyle().then(function () { mark(); return load(); }).then(loadMedia);
  window.capriAnim = { picked: function () { return picked; }, frame: function () { return frame; }, rev: function () { return rev; } };
})();
