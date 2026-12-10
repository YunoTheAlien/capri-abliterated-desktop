// The animation editor's Anchors and Layers tabs: a body's pins per strip and frame (anchors.json), dragged on the
// preview, keyed, copied and tweened; and what is worn on them (wear.json), each part's layer and pin, shown on her
// through her composer. Her C# keeps both files in the editor's draft and checks them (AnimWear.cs).
(function () {
  "use strict";

  var $ = function (id) { return document.getElementById(id); };
  var anim = window.capriAnim;
  var pane = "strip", anchors = { format: 1, strips: [] }, wear = { format: 1, items: [] };
  var pin = null, itemAt = 0, worn = {}, dragging = null, dragFrom = null, saving = null, guiding = null;

  function strip() { return anim.shownStrip(); }

  function entry(make) {
    var name = strip();
    for (var i = 0; i < anchors.strips.length; i++) if (anchors.strips[i].strip === name) return anchors.strips[i];
    if (!make) return null;
    var made = { strip: name, points: [] };
    anchors.strips.push(made);
    return made;
  }

  function points() { var e = entry(false); return e ? e.points : []; }

  function point(name) {
    var all = points();
    for (var i = 0; i < all.length; i++) if (all[i].name === name) return all[i];
    return null;
  }

  // A frame's x, y, angle and size; the last entry stands for the frames after it.
  function at(p, frame) {
    var list = p.at || [];
    var one = list[Math.min(Math.max(0, frame), list.length - 1)] || [];
    return [one[0] || 0, one[1] || 0, one[2] || 0, one[3] > 0 ? one[3] : 1];
  }

  function framesNow() { var got = anim.art(strip()); return got ? got.frames : 1; }

  // Every frame its own entry, so one can change alone.
  function spread(p) {
    var frames = framesNow(), list = [];
    for (var i = 0; i < frames; i++) list.push(at(p, i));
    p.at = list;
  }

  function keyed(p, frame) {
    p.keys = p.keys || [];
    if (p.keys.indexOf(frame) < 0) { p.keys.push(frame); p.keys.sort(function (a, b) { return a - b; }); }
  }

  // ---------- Her server ----------

  function read() {
    return Promise.all([anim.call("GET", "/api/anim/anchors"), anim.call("GET", "/api/anim/wear")]).then(function (got) {
      anchors = got[0] && got[0].strips ? got[0] : { format: 1, strips: [] };
      wear = got[1] && got[1].items ? got[1] : { format: 1, items: [] };
      worn = {};
      if (pin && !point(pin)) pin = null;
      if (!pin && points().length) pin = points()[0].name;
      anim.draw();
    }).catch(function () { });
  }

  function sendPins() {
    var e = entry(true), body = JSON.stringify({ strip: e.strip, points: e.points });
    return anim.change("PUT", "/api/anim/anchors", {}, body).then(function () { worn = {}; return read(); }).catch(function () { return read(); });
  }

  function sendWear() {
    return anim.change("PUT", "/api/anim/wear", {}, JSON.stringify(wear)).then(function () { worn = {}; return read(); }).catch(function () { return read(); });
  }

  function op(name, extra, on) {
    var which = on || pin, p = point(which);
    if (!p) return Promise.resolve();
    var asked = { strip: strip(), pin: which, op: name, frame: anim.frame(), frames: framesNow() };
    Object.keys(extra || {}).forEach(function (k) { asked[k] = extra[k]; });
    return anim.change("POST", "/api/anim/anchor-op", {}, JSON.stringify(asked)).then(function () { worn = {}; return read(); }).catch(function () { return read(); });
  }

  // The strip with what she wears on it, read once per change, for the preview; items whose layer is off left off.
  function image(name) {
    if (!wear.items.length || !entry(false)) return null;
    var off = window.capriKeys ? window.capriKeys.hiddenSlots() : [], asked = name + "|" + off.join(",");
    if (off.length >= wear.items.length) return null;
    if (worn[asked] && worn[asked] !== "asked") return worn[asked];
    if (worn[asked] !== "asked") {
      worn[asked] = "asked";
      var args = { name: name };
      if (off.length) args.hide = off.join(",");
      anim.call("GET", "/api/anim/worn", args).then(function (blob) { return createImageBitmap(blob); }).then(function (made) { worn[asked] = made; anim.preview(); }).catch(function () { delete worn[asked]; });
    }
    return null;
  }

  // ---------- Drawing ----------

  function tabs() {
    ["strip", "anchors", "layers"].forEach(function (one) {
      $("ins-tab-" + one).classList.toggle("on", pane === one);
      $("ins-tab-" + one).setAttribute("aria-selected", pane === one);
      $("pane-" + one).hidden = pane !== one;
    });
    anim.draw();
  }

  function draw() {
    var all = points();
    $("pins-count").textContent = all.length;
    var rows = $("pin-rows");
    rows.innerHTML = "";
    var frame = anim.frame();
    all.forEach(function (p) {
      var row = document.createElement("button");
      row.className = "row-item" + (p.name === pin ? " on" : "");
      var name = document.createElement("span"); name.textContent = p.name; row.appendChild(name);
      var note = document.createElement("span"); note.className = "note";
      note.textContent = ((p.keys || []).indexOf(frame) >= 0 ? "key, " : "") + "frame " + (frame + 1);
      row.appendChild(note);
      row.addEventListener("click", function () { pin = p.name; anim.draw(); });
      rows.appendChild(row);
    });
    var p = point(pin), now = p ? at(p, frame) : null;
    ["pin-name", "pin-x", "pin-y", "pin-angle", "pin-scale", "pin-del", "pin-key", "pin-unkey", "pin-copy", "pin-tween", "pin-same"].forEach(function (id) { $(id).disabled = !p; });
    if (document.activeElement && document.activeElement.closest && document.activeElement.closest(".field2, #pin-name")) { } else {
      $("pin-name").value = p ? p.name : "";
      $("pin-x").value = now ? now[0] : "";
      $("pin-y").value = now ? now[1] : "";
      $("pin-angle").value = now ? now[2] : "";
      $("pin-scale").value = now ? now[3] : "";
    }
    if (p) { $("pin-key").disabled = (p.keys || []).indexOf(frame) >= 0; $("pin-unkey").disabled = (p.keys || []).indexOf(frame) < 0; }
    drawCards();
  }

  function chip(text, on, click) {
    var b = document.createElement("button");
    b.className = "key chip" + (on ? " on" : "");
    b.textContent = text;
    b.addEventListener("click", click);
    return b;
  }

  // Each worn part as a card: its picture, name and slot; behind or front; its pin; swap; all strips or this one.
  function drawCards() {
    var cards = $("part-cards"), name = strip(), count = 0;
    cards.innerHTML = "";
    wear.items.forEach(function (item, n) {
      (item.parts || []).forEach(function (part) {
        if (part.strips && part.strips.length && part.strips.indexOf(name) < 0) return;
        count++;
        var card = document.createElement("div");
        card.className = "part" + (n === itemAt ? " on" : "");
        card.addEventListener("click", function () { if (itemAt !== n) { itemAt = n; drawCards(); } });
        var img = document.createElement("img");
        img.alt = "";
        img.src = "/api/anim/wear-picture?name=" + encodeURIComponent(part.picture) + "&r=" + anim.rev();
        card.appendChild(img);
        var head = document.createElement("div"); head.className = "pname"; head.textContent = item.name;
        var slot = document.createElement("span"); slot.className = "slot"; slot.textContent = (item.slots && item.slots.length ? item.slots.join(", ") : item.slot) + (item.order ? ", order " + item.order : "");
        head.appendChild(slot); card.appendChild(head);
        var layer = document.createElement("div"); layer.className = "chips";
        layer.appendChild(chip("Behind", part.layer === "behind", function () { part.layer = "behind"; sendWear(); }));
        layer.appendChild(chip("Front", part.layer !== "behind", function () { part.layer = "front"; sendWear(); }));
        card.appendChild(layer);
        var line = document.createElement("div"); line.className = "line";
        var lab = document.createElement("span"); lab.className = "lab"; lab.textContent = "Pin"; line.appendChild(lab);
        var pick = document.createElement("select");
        pick.setAttribute("aria-label", item.name + " pin");
        var names = points().map(function (p) { return p.name; });
        if (names.indexOf(part.anchor) < 0) names.unshift(part.anchor);
        names.forEach(function (one) { var o = document.createElement("option"); o.textContent = one; o.selected = one === part.anchor; pick.appendChild(o); });
        pick.addEventListener("change", function () { part.anchor = pick.value; sendWear(); });
        line.appendChild(pick);
        var swap = document.createElement("label"); swap.className = "check"; swap.style.marginLeft = "auto";
        var box = document.createElement("input"); box.type = "checkbox"; box.checked = !!part.swap;
        box.addEventListener("change", function () { part.swap = box.checked; sendWear(); });
        swap.appendChild(box); swap.appendChild(document.createTextNode(" Swap"));
        line.appendChild(swap);
        card.appendChild(line);
        var strips = document.createElement("div"); strips.className = "line";
        var lab2 = document.createElement("span"); lab2.className = "lab"; lab2.textContent = "Strips"; strips.appendChild(lab2);
        var which = document.createElement("div"); which.className = "chips";
        var all = !part.strips || !part.strips.length;
        which.appendChild(chip("All", all, function () { part.strips = []; sendWear(); }));
        which.appendChild(chip("This one", !all, function () { part.strips = [name]; sendWear(); }));
        strips.appendChild(which);
        card.appendChild(strips);
        cards.appendChild(card);
      });
    });
    $("parts-count").textContent = count;
    ["item-del", "item-png", "item-edit"].forEach(function (id) { $(id).disabled = !wear.items[itemAt]; });
  }

  // Pins on the preview, while Anchors or Layers is open: a ring with an arm for its angle and its name; the picked one rose.
  function preview(g, place) {
    if (pane === "strip") return;
    var css = getComputedStyle(document.documentElement), frame = anim.frame(), keys = window.capriKeys;
    points().forEach(function (p) {
      var path = p.guide || [];
      if (!path.length || (keys && !keys.state("guide:" + p.name).show && guiding !== p.name)) return;
      g.save();
      g.strokeStyle = css.getPropertyValue("--her-cyan"); g.fillStyle = g.strokeStyle; g.lineWidth = 1.5;
      g.setLineDash([5, 4]);
      g.beginPath();
      path.forEach(function (one, i) {
        var x = place.x + one[0] * place.scale, y = place.y + one[1] * place.scale;
        if (place.flipped) x = place.width - x;
        if (i === 0) g.moveTo(x, y); else g.lineTo(x, y);
      });
      g.stroke();
      g.setLineDash([]);
      path.forEach(function (one) { var x = place.x + one[0] * place.scale, y = place.y + one[1] * place.scale; if (place.flipped) x = place.width - x; g.fillRect(x - 2, y - 2, 4, 4); });
      g.restore();
    });
    points().forEach(function (p) {
      var look = keys ? keys.pinLook(p.name) : { show: true, line: false };
      if (!look.show) return;
      var now = at(p, frame), x = place.x + now[0] * place.scale, y = place.y + now[1] * place.scale, angle = now[2];
      if (place.flipped) { x = place.width - x; angle = -angle; }
      var colour = p.name === pin ? css.getPropertyValue("--her-rose") : css.getPropertyValue("--her-cyan");
      g.save();
      g.strokeStyle = colour; g.fillStyle = colour; g.lineWidth = 2;
      g.beginPath(); g.arc(x, y, 6, 0, Math.PI * 2); g.stroke();
      if (!look.line) { g.globalAlpha = 0.18; g.fill(); g.globalAlpha = 1; }
      g.translate(x, y); g.rotate(angle * Math.PI / 180);
      g.beginPath(); g.moveTo(5, 0); g.lineTo(18, 0); g.stroke();
      g.restore();
      g.save();
      g.fillStyle = colour; g.font = "11px " + (css.getPropertyValue("--head") || "sans-serif");
      g.fillText(p.name, x - 8 - g.measureText(p.name).width, y - 8);
      g.restore();
    });
    $("preview").dataset.place = JSON.stringify(place);
  }

  // ---------- Editing ----------

  function setNow(index, value) {
    var p = point(pin);
    if (!p || isNaN(value)) return;
    spread(p);
    p.at[anim.frame()][index] = value;
    keyed(p, anim.frame());
    sendPins();
  }

  function where(e) {
    var canvas = $("preview"), place = JSON.parse(canvas.dataset.place || "null");
    if (!place) return null;
    var r = canvas.getBoundingClientRect(), x = (e.clientX - r.left) * canvas.width / r.width, y = (e.clientY - r.top) * canvas.height / r.height;
    if (place.flipped) x = place.width - x;
    return { x: (x - place.x) / place.scale, y: (y - place.y) / place.scale, place: place };
  }

  function wire() {
    ["strip", "anchors", "layers"].forEach(function (one) { $("ins-tab-" + one).addEventListener("click", function () { pane = one; tabs(); }); });
    $("pin-add").addEventListener("click", function () { $("new-pin-row").hidden = false; $("new-pin-name").focus(); });
    $("new-pin-name").addEventListener("keydown", function (e) {
      if (e.key === "Escape") { $("new-pin-row").hidden = true; return; }
      if (e.key !== "Enter") return;
      var name = $("new-pin-name").value.trim().toLowerCase();
      if (!name || point(name)) return;
      var got = anim.art(strip()), w = got ? got.cell.w : 100, h = got ? got.cell.h : 100;
      entry(true).points.push({ name: name, at: [[Math.round(w / 2), Math.round(h / 2), 0, 1]], keys: [0] });
      pin = name;
      $("new-pin-name").value = ""; $("new-pin-row").hidden = true;
      sendPins();
    });
    $("pin-del").addEventListener("click", function () {
      var e = entry(false);
      if (!e) return;
      e.points = e.points.filter(function (p) { return p.name !== pin; });
      pin = e.points.length ? e.points[0].name : null;
      sendPins();
    });
    $("pin-name").addEventListener("change", function () {
      var p = point(pin), name = $("pin-name").value.trim().toLowerCase();
      if (!p || !name || point(name)) { anim.draw(); return; }
      wear.items.forEach(function (item) { (item.parts || []).forEach(function (part) { if (part.anchor === p.name) part.anchor = name; }); });
      p.name = name; pin = name;
      sendPins().then(function () { if (wear.items.length) return sendWear(); });
    });
    $("pin-x").addEventListener("change", function () { setNow(0, parseFloat($("pin-x").value)); });
    $("pin-y").addEventListener("change", function () { setNow(1, parseFloat($("pin-y").value)); });
    $("pin-angle").addEventListener("change", function () { setNow(2, parseFloat($("pin-angle").value)); });
    $("pin-scale").addEventListener("change", function () { setNow(3, Math.max(0, parseFloat($("pin-scale").value))); });
    $("pin-key").addEventListener("click", function () { var p = point(pin); if (!p) return; spread(p); keyed(p, anim.frame()); sendPins(); });
    $("pin-unkey").addEventListener("click", function () { var p = point(pin); if (!p) return; p.keys = (p.keys || []).filter(function (k) { return k !== anim.frame(); }); sendPins(); });
    $("pin-copy").addEventListener("click", function () { op("copy", { count: Math.max(1, parseInt($("pin-copy-count").value, 10) || 1) }); });
    $("pin-tween").addEventListener("click", function () { op("tween"); });
    $("pin-same").addEventListener("click", function () { op("same"); });
    // Dragging a pin on the preview: the nearest within reach, moved for this frame, kept as a key on letting go.
    var canvas = $("preview");
    canvas.addEventListener("pointerdown", function (e) {
      if (pane === "strip") return;
      var spot = where(e);
      if (!spot) return;
      if (guiding) {
        var guided = point(guiding);
        if (guided) { guided.guide = guided.guide || []; guided.guide.push([Math.round(spot.x * 2) / 2, Math.round(spot.y * 2) / 2]); anim.preview(); }
        return;
      }
      var best = null, far = 14 / spot.place.scale;
      var keys = window.capriKeys;
      points().forEach(function (p) {
        if (keys && (keys.pinLocked(p.name) || !keys.pinLook(p.name).show)) return;
        var now = at(p, anim.frame()), d = Math.hypot(now[0] - spot.x, now[1] - spot.y);
        if (d < far) { far = d; best = p; }
      });
      if (!best) return;
      pin = best.name;
      spread(best);
      dragging = best;
      dragFrom = best.at[anim.frame()].slice();
      canvas.setPointerCapture(e.pointerId);
      anim.draw();
    });
    canvas.addEventListener("pointermove", function (e) {
      if (!dragging) return;
      var spot = where(e);
      if (!spot) return;
      var row = dragging.at[anim.frame()];
      row[0] = Math.round(spot.x * 2) / 2; row[1] = Math.round(spot.y * 2) / 2;
      anim.preview();
    });
    canvas.addEventListener("pointerup", function () {
      if (!dragging) return;
      // Edit several frames: the same move on every key of this pin between the onion markers.
      var keys = window.capriKeys, now = anim.frame();
      if (keys && keys.several() && dragFrom) {
        var range = keys.onion(), moved = dragging.at[now], dx = moved[0] - dragFrom[0], dy = moved[1] - dragFrom[1];
        (dragging.keys || []).forEach(function (k) {
          if (k === now || k < now - range.before || k > now + range.after || !dragging.at[k]) return;
          dragging.at[k][0] += dx; dragging.at[k][1] += dy;
        });
      }
      keyed(dragging, now);
      dragging = null;
      sendPins();
    });
    // Worn items: a PNG made into a wear picture and an item on the picked pin.
    $("item-add").addEventListener("click", function () {
      anim.pickFiles(false).then(function (files) {
        if (!files.length) return;
        var file = files[0], base = file.name.replace(/\.png$/i, ""), id = base.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "").slice(0, 40) || "item";
        var picture = "wear-" + id + ".png";
        return createImageBitmap(file).then(function (made) {
          return anim.change("PUT", "/api/anim/wear-picture", { name: picture }, file, "image/png").then(function () {
            var anchor = pin || (points()[0] && points()[0].name) || "hips";
            wear.items.push({ slot: id, name: base, parts: [{ picture: picture, anchor: anchor, layer: "front", pivot: [made.width / 2, 0], angle: 0, scale: 1, sway: 0, swap: false, cells: 1 }] });
            itemAt = wear.items.length - 1;
            return sendWear();
          });
        });
      }).catch(function () { });
    });
    $("item-del").addEventListener("click", function () { if (!wear.items[itemAt]) return; wear.items.splice(itemAt, 1); itemAt = 0; sendWear(); });
    $("item-png").addEventListener("click", function () {
      var item = wear.items[itemAt], part = item && item.parts && item.parts[0];
      if (!part) return;
      anim.pickFiles(false).then(function (files) {
        if (!files.length) return;
        return anim.change("PUT", "/api/anim/wear-picture", { name: part.picture }, files[0], "image/png").then(function () { worn = {}; anim.draw(); });
      }).catch(function () { });
    });
    $("item-edit").addEventListener("click", function () {
      var item = wear.items[itemAt], part = item && item.parts && item.parts[0];
      if (part) anim.change("POST", "/api/anim/edit-in", { wear: part.picture }).then(function () { anim.say("Opened in your picture app"); }).catch(function () { });
    });
    canvas.addEventListener("dblclick", function () { if (guiding) endGuide(); });
    document.addEventListener("keydown", function (e) { if (guiding && (e.key === "Enter" || e.key === "Escape")) { e.preventDefault(); endGuide(); } });
    window.addEventListener("focus", function () { worn = {}; read(); });
  }

  // A guide for a pin: drawn on the preview a corner a click, kept with the pin, its tweens made again along it.
  function startGuide(name) {
    var p = point(name);
    if (!p) return;
    pin = name;
    p.guide = [];
    guiding = name;
    if (pane === "strip") { pane = "anchors"; tabs(); }
    anim.say("Drawing " + name + "'s guide");
    anim.draw();
  }

  function endGuide() {
    var name = guiding, p = point(name);
    guiding = null;
    if (!p) return;
    // A double click's second corner lands on the first's spot; one corner alone is no path.
    if (p.guide && p.guide.length > 1) {
      var last = p.guide[p.guide.length - 1], before = p.guide[p.guide.length - 2];
      if (last[0] === before[0] && last[1] === before[1]) p.guide.pop();
    }
    if (!p.guide || p.guide.length < 2) delete p.guide;
    sendPins().then(function () { return op("tween", null, name); }).then(anim.draw);
  }

  function clearGuide(name) {
    var p = point(name);
    if (!p || !p.guide) return Promise.resolve();
    delete p.guide;
    return sendPins().then(function () { return op("tween", null, name); }).then(anim.draw);
  }

  // For anim-keys.js: each pin's keys and places on the shown strip, what is worn on them, and keying them.
  function keyAt(name, frame) { var p = point(name); if (!p) return Promise.resolve(); spread(p); keyed(p, frame); return sendPins(); }
  function unkeyAt(name, frame) { var p = point(name); if (!p) return Promise.resolve(); spread(p); p.keys = (p.keys || []).filter(function (k) { return k !== frame; }); return sendPins(); }

  window.capriWear = {
    draw: draw, image: image, preview: preview, read: read, pane: function () { return pane; },
    points: points, at: at, items: function () { return wear.items; }, keyAt: keyAt, unkeyAt: unkeyAt,
    tween: function (name) { return op("tween", null, name); }, op: op, pick: function (name) { pin = name; },
    startGuide: startGuide, clearGuide: clearGuide, guiding: function () { return guiding; }
  };
  wire();
  read();
})();
