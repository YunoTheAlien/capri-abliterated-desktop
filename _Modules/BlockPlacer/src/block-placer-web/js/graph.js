// Blueprinting (chapter 60, pictured _Check/1846, 1847, 1850): the block placer's nodes on the shared Blueprints core
// (js/blueprints, kept from _Modules/_Shared/src/blueprints): its senses, actions, body, values and lists, its older
// forms, the sample graphs and the self-test.
import { NODES, TYPES, RUN_MOST, CAPTURE_SECONDS, X, num, text, yes, pick, lenText, lenRead, placeOf, dist, flat, shown, addNode,
  addUpgrade, makeBrain, newId, pinsOf, setsOf } from './blueprints/core.js';
export * from './blueprints/core.js';

const LIMBS = ['Head', 'Spine', 'Left arm', 'Right arm', 'Left leg', 'Right leg'];
// The joints each limb switch covers, by name pattern.
const LIMB_OF = { Head: /neck|head/i, Spine: /spine|waist|torso/i, 'Left arm': /^left(shoulder|elbow|wrist)/i, 'Right arm': /^right(shoulder|elbow|wrist)/i,
  'Left leg': /^(left(hip|knee|ankle))|^L[FH]?(hip|knee)/, 'Right leg': /^(right(hip|knee|ankle))|^R[FH]?(hip|knee)/ };

// Each added before the built-in it lists above.
const N = (type, def, before) => addNode(type, def, before);

// Events.
N('near', { group: 'Events', title: 'Player near', kind: 'event', outs: [X, ['player', 'creature'], ['distance', 'number']], input: ['distance'],
  set: [num('range', 4, 'c', { min: 0 })], event: 'near',
  sense: c => { const d = flat(c.host.pos('player'), c.me); c.edge('player', d <= c.s('range'), { player: 'player', distance: d }); } }, 'custom');
N('touched', { group: 'Events', title: 'Touched', kind: 'event', outs: [X, ['by', 'creature']], input: ['by'], event: 'touched',
  sense: c => { for (const o of [{ id: 'player', at: c.host.pos('player') }].concat(c.host.creatures())) if (o.id !== c.self) c.edge(o.id, dist(o.at, c.me) < 0.9, { by: o.id }); } }, 'custom');
N('reached', { group: 'Events', title: 'Reached goal', kind: 'event', outs: [X, ['place', 'place']], input: ['place'], event: 'reached', takes: d => ({ place: d.place }) }, 'custom');
N('detect', { group: 'Events', title: 'Detect', kind: 'event', outs: [X, ['who', 'creature'], ['spot', 'place'], ['distance', 'number']], input: ['who', 'spot', 'distance'],
  set: [pick('sees', ['player', 'enemy', 'living'], 'player'), num('range', 12, 'c', { min: 0 }), num('view', 120, 'degrees', { min: 0, max: 360 }), text('enemies', ''), yes('needs sight', true)], event: 'detect',
  sense(c) {
    const s = c.s, who = s('sees'), foes = String(s('enemies') || '').split(',').map(x => x.trim()).filter(Boolean);
    const them = [{ id: 'player', at: c.host.pos('player'), kind: 'player' }].concat(c.host.creatures().filter(o => o.id !== c.self));
    for (const o of them) {
      const fits = who === 'living' || (who === 'player' ? o.id === 'player' : foes.includes(o.kind) || (o.id === 'player' && foes.includes('player')));
      const d = dist(o.at, c.me);
      c.edge(o.id, fits && d <= s('range') && c.host.sees(c.self, o.at, s('view'), s('range'), s('needs sight')), { who: o.id, spot: o.at, distance: d });
    }
  } }, 'custom');
N('hear', { group: 'Events', title: 'Hear noise', kind: 'event', outs: [X, ['spot', 'place'], ['loudness', 'number'], ['by', 'creature']], input: ['spot', 'loudness', 'by'],
  set: [num('range', 12, 'c', { min: 0 }), num('louder than', 0.2, null, { min: 0, max: 1 })], event: 'noise',
  takes: (d, s, c) => (d.by === c.self || dist(d.spot, c.host.pos(c.self)) > s('range') || d.loudness < s('louder than') ? null : d) }, 'custom');
N('light', { group: 'Events', title: 'See light', kind: 'event', outs: [X, ['spot', 'place']], input: ['spot'], set: [num('range', 20, 'c', { min: 0 }), num('view', 140, 'degrees', { min: 0, max: 360 })], event: 'light',
  sense: c => { for (const l of c.host.lights()) c.edge(l.join(), dist(l, c.me) <= c.s('range') && c.host.sees(c.self, l, c.s('view'), c.s('range'), true), { spot: l }); } }, 'custom');
N('call', { group: 'Events', title: 'Get call', kind: 'event', outs: [X, ['by', 'creature'], ['spot', 'place']], input: ['by', 'spot'],
  set: [pick('event', 'events', ''), num('range', 16, 'c', { min: 0 })], event: 'call',
  takes: (d, s, c) => (d.name !== s('event') || dist(c.host.pos(d.by), c.host.pos(c.self)) > s('range') ? null : { by: d.by, spot: c.host.pos(d.by) }) }, 'custom');
// A piece's events: used by the player, her or a creature; an item put on one of its place zones.
N('interact', { group: 'Events', title: 'Interact', kind: 'event', outs: [X, ['by', 'creature']], input: ['by'], event: 'interact' }, 'custom');
N('died', { group: 'Events', title: 'Died', kind: 'event', outs: [X, ['by', 'creature']], input: ['by'], event: 'died' }, 'custom');
// Damaged (owner on 1973): only when it is hit; the part or joint hit, how hard, by whom, its lock's health left and
// whether this hit broke it. A graph made with the old Lock broken card is turned into this and a Branch on load.
N('damaged', { group: 'Events', title: 'Damaged', kind: 'event', outs: [X, ['part', 'text'], ['amount', 'number'], ['by', 'creature'], ['lock left', 'number'], ['lock broken', 'true/false']],
  input: ['part', 'amount', 'by', 'lock left', 'lock broken'], event: 'damaged' }, 'custom');
N('blocked', { group: 'Events', title: 'Part blocked', kind: 'event', outs: [X, ['clip', 'text'], ['spot', 'place']], input: ['clip', 'spot'], event: 'blocked' }, 'custom');
N('itemplaced', { group: 'Events', title: 'Item placed', kind: 'event', outs: [X, ['item', 'item'], ['zone', 'text'], ['by', 'creature']], input: ['item', 'zone', 'by'], event: 'item placed' }, 'custom');
// A piece's Press zone pressed (right clicked): which, by whom, and on or off for a toggle (on for any other press).
N('pressed', { group: 'Events', title: 'Pressed', kind: 'event', outs: [X, ['zone', 'text'], ['on', 'true/false'], ['by', 'creature']], input: ['zone', 'on', 'by'], set: [pick('zone', 'presses', '')], event: 'pressed',
  takes: (d, s) => (s('zone') && d.zone !== s('zone') ? null : d) }, 'custom');
// A message from a piece connected to this one (chapter 60): its text and who sent it.
N('message', { group: 'Events', title: 'Message received', kind: 'event', outs: [X, ['text', 'text'], ['from name', 'text'], ['kind', 'text'], ['refID', 'number']],
  input: ['text', 'from name', 'kind', 'refID'], event: 'message' }, 'custom');

// Actions: moving.
const speedOf = c => { const s = c.set('speed'), cl = c.node.set['speed clamp'] || [0.2, 3]; return Math.max(cl[0], Math.min(cl[1], s == null ? 1 : s)); };
N('walk', { group: 'Actions', title: 'Walk to', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['arrived', 'exec'], ['gave up', 'exec']], input: ['place', 'distance left', 'speed now'],
  set: [num('speed', 1, null, { clamp: [0.4, 1.6] }), num('velocity push', 0.2, null, { min: 0, max: 2 }), num('arrive within', 0.6, 'c', { min: 0.1 }), num('gives up after', 10, 's', { min: 0 })],
  run(c) {
    const to = placeOf(c, c.in('place')); if (!to) return 'gave up';
    const start = c.brain.time, give = c.set('gives up after'), near = c.set('arrive within'), push = c.set('velocity push') || 0, speed = speedOf(c);
    return { spawn: [''], wait: () => {
      const d = flat(c.host.pos(c.self), to), t = c.brain.time - start, now = speed * (1 + push * Math.exp(-3 * t));
      c.seen('distance left', d); c.seen('speed now', now);
      if (d <= near) { c.host.halt(c.self); c.brain.event('reached', { place: to }); return 'arrived'; }
      if (give > 0 && t >= give) { c.host.halt(c.self); return 'gave up'; }
      c.host.go(c.self, to, now); return false;
    } };
  } });
N('wander', { group: 'Actions', title: 'Wander', kind: 'action', ins: [X], outs: [X, ['arrived', 'exec']], input: ['to', 'distance left'],
  set: [num('radius', 6, 'c', { min: 1 }), num('speed', 0.8, null, { clamp: [0.3, 1.4] }), num('gives up after', 8, 's', { min: 0 })],
  run(c) {
    // A spot its body fits with a clear way there when the host can tell, none found and it waits a second; a host
    // that can't tell, anywhere in the circle.
    const home = c.brain.home, r = c.set('radius'), fit = c.host.spot ? c.host.spot(c.self, home, r, c.brain.rand) : undefined, a = c.brain.rand() * Math.PI * 2, rr = r * Math.sqrt(c.brain.rand());
    const start = c.brain.time, speed = speedOf(c), give = c.set('gives up after');
    if (fit === null) { c.host.halt(c.self); return { spawn: [''], wait: () => (c.brain.time - start >= 1 ? 'arrived' : false) }; }
    const to = fit || [home[0] + Math.cos(a) * rr, home[1], home[2] + Math.sin(a) * rr];
    c.seen('to', to);
    return { spawn: [''], wait: () => {
      const d = flat(c.host.pos(c.self), to); c.seen('distance left', d);
      // Its way shut for two seconds, it stops here and the next wander picks another spot.
      if (d <= 0.7 || (give > 0 && c.brain.time - start >= give) || (c.host.blocked && c.host.blocked(c.self) > 2)) { c.host.halt(c.self); return 'arrived'; }
      c.host.go(c.self, to, speed); return false;
    } };
  } });
N('follow', { group: 'Actions', title: 'Follow', kind: 'action', ins: [X, ['target', 'creature']], outs: [X, ['lost', 'exec']], input: ['target', 'distance'],
  set: [num('keep', 2, 'c', { min: 0.5 }), num('speed', 1.2, null, { clamp: [0.4, 2] }), num('lost past', 24, 'c', { min: 1 })],
  run(c) {
    const who = c.in('target'), keep = c.set('keep'), lost = c.set('lost past'), speed = speedOf(c);
    return { spawn: [''], wait: () => {
      const at = c.host.pos(who), d = flat(c.host.pos(c.self), at); c.seen('target', who); c.seen('distance', d);
      // Past its reach, or its way shut for three seconds, the one it chases is lost.
      if (!at || d > lost || (c.host.blocked && c.host.blocked(c.self) > 3)) { c.host.halt(c.self); return 'lost'; }
      if (d > keep) c.host.go(c.self, at, speed, who); else c.host.halt(c.self);
      return false;
    } };
  } });
N('flee', { group: 'Actions', title: 'Flee', kind: 'action', ins: [X, ['from', 'any']], outs: [X, ['safe', 'exec']], input: ['from', 'distance'],
  set: [num('to', 10, 'c', { min: 1 }), num('speed', 1.4, null, { clamp: [0.6, 2] })],
  run(c) {
    const from = c.in('from'), far = c.set('to'), speed = speedOf(c);
    return { spawn: [''], wait: () => {
      const me = c.host.pos(c.self), at = placeOf(c, from), d = flat(me, at); c.seen('from', from); c.seen('distance', d);
      if (!at || d >= far) { c.host.halt(c.self); return 'safe'; }
      const away = [me[0] + (me[0] - at[0]) / Math.max(d, 0.01) * 4, me[1], me[2] + (me[2] - at[2]) / Math.max(d, 0.01) * 4];
      c.host.go(c.self, away, speed); return false;
    } };
  } });
N('halt', { group: 'Actions', title: 'Stop moving', kind: 'action', ins: [X], outs: [X], run(c) { c.host.halt(c.self); return ''; } });
N('turn', { group: 'Actions', title: 'Turn', kind: 'action', ins: [X, ['toward', 'any']], outs: [X], input: ['toward'], set: [num('by', 90, 'degrees')],
  run(c) { const t = c.in('toward'); c.host.face(c.self, t != null && t !== '' ? placeOf(c, t) : null, c.set('by')); return ''; } });
N('say', { group: 'Actions', title: 'Say', kind: 'action', ins: [X, ['text', 'text']], outs: [X], input: ['text'], set: [text('text', 'Hello'), num('for', 3, 's', { min: 0.5 })],
  run(c) { c.host.say(c.self, String(c.in('text') == null ? '' : c.in('text')).slice(0, 200), c.set('for')); return ''; } });
N('placeblock', { group: 'Actions', title: 'Place block', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['done', 'true/false']], input: ['place', 'done'], set: [pick('block', 'blocks', 'planks')],
  run(c) { const p = placeOf(c, c.in('place')), ok = !!p && c.host.place(p, c.set('block'), c.self); c.out({ done: ok }); c.seen('done', ok); return ''; } });
N('breakblock', { group: 'Actions', title: 'Break block', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['done', 'true/false']], input: ['place', 'done'],
  run(c) { const p = placeOf(c, c.in('place')), ok = !!p && c.host.clear(p, c.self); c.out({ done: ok }); c.seen('done', ok); return ''; } });
N('use', { group: 'Actions', title: 'Interact with', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['done', 'true/false']], input: ['place', 'done'],
  run(c) { const p = placeOf(c, c.in('place')), ok = !!p && !!c.host.interact && !!c.host.interact(p, c.self); c.out({ done: ok }); c.seen('done', ok); return ''; } });
// Seated by action word: Sit on takes the nearest free sit or lie zone (to the place, else to itself) and a clip
// for its words; Act on only a zone listing the word asked; either may force a clip by name. Get up stands it.
const seat = word => (c) => { const p = c.in('place'), r = c.host.sitOn ? c.host.sitOn(c.self, p != null && p !== '' ? placeOf(c, p) : null, word ? c.set('action') : '', c.set('animation'), c.set('within'), c.brain.rand) : null;
  c.out({ done: !!r }); c.seen('animation', r || 'none'); c.seen('done', !!r); return ''; };
N('siton', { group: 'Actions', title: 'Sit on', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['done', 'true/false']], input: ['place', 'animation', 'done'],
  set: [text('animation', ''), num('within', 16, 'c', { min: 1 })], run: seat(false) });
N('acton', { group: 'Actions', title: 'Act on', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['done', 'true/false']], input: ['place', 'animation', 'done'],
  set: [text('action', 'sleep'), text('animation', ''), num('within', 16, 'c', { min: 1 })], run: seat(true) });
N('getup', { group: 'Actions', title: 'Get up', kind: 'action', ins: [X], outs: [X, ['done', 'true/false']], input: ['done'],
  run(c) { const ok = !!c.host.getUp && !!c.host.getUp(c.self); c.out({ done: ok }); c.seen('done', ok); return ''; } });
// A piece's slots, its place zones shown or hidden, by name: an item put in one, taken out (out of the world), read.
N('slotput', { group: 'Actions', title: 'Put in slot', kind: 'action', ins: [X, ['item', 'item']], outs: [X, ['done', 'true/false']], input: ['item', 'done'], set: [pick('slot', 'slots', ''), text('item', '')],
  run(c) { const it = c.in('item'), ok = !!c.host.slotPut && !!it && !!c.host.slotPut(c.self, c.set('slot'), String(it)); c.out({ done: ok }); c.seen('done', ok); return ''; } });
// A piece's named states and amounts (771 A): to a state at once; a joint of a piece named in the world (its own when
// none is) turned that share of the way from its Min to its Max.
N('gostate', { group: 'Actions', title: 'Go to state', kind: 'action', ins: [X], outs: [X, ['done', 'true/false']], input: ['done'], set: [pick('piece', 'pieces', ''), pick('state', 'piecestates', '')],
  run(c) { const ok = !!c.host.goState && !!c.host.goState(c.self, c.set('piece'), c.set('state')); c.out({ done: ok }); c.seen('done', ok); return ''; } });
N('setamount', { group: 'Actions', title: 'Set amount', kind: 'action', ins: [X], outs: [X, ['done', 'true/false']], input: ['done'],
  set: [pick('piece', 'pieces', ''), pick('joint', 'piecejoints', ''), num('amount', 50, '%', { min: 0, max: 100, whole: true, slider: true })],
  run(c) { const ok = !!c.host.setAmount && !!c.host.setAmount(c.self, c.set('piece'), c.set('joint'), c.set('amount')); c.out({ done: ok }); c.seen('done', ok); return ''; } });
// Send message: to the network (every piece connected, of the kind and type asked when asked), the chat or the
// Blueprinting console; how many it reached.
N('sendmsg', { group: 'Actions', title: 'Send message', kind: 'action', ins: [X, ['message', 'text']], outs: [X, ['sent', 'number']], input: ['message', 'sent'],
  set: [pick('target', ['Network', 'Chat', 'Console'], 'Network'), text('message', ''), text('kind', ''), text('type', '')],
  run(c) {
    const m = c.in('message'), n = c.host.sendMessage ? c.host.sendMessage(c.self, c.set('target'), m == null ? '' : String(m), c.set('kind'), c.set('type')) : 0;
    c.out({ sent: n }); c.seen('sent', n); return '';
  } });
N('slottake', { group: 'Actions', title: 'Take from slot', kind: 'action', ins: [X], outs: [X, ['item', 'item']], input: ['item'], set: [pick('slot', 'slots', '')],
  run(c) { const item = (c.host.slotTake && c.host.slotTake(c.self, c.set('slot'))) || ''; c.out({ item }); c.seen('item', item); return ''; } });
N('noise', { group: 'Actions', title: 'Make noise', kind: 'action', ins: [X], outs: [X], set: [num('loudness', 1, null, { min: 0, max: 1 })],
  run(c) { c.host.noise(c.host.pos(c.self), c.set('loudness'), c.self); return ''; } });
N('callout', { group: 'Actions', title: 'Call event', kind: 'action', ins: [X, ['to', 'creature'], ['value', 'any']], outs: [X, ['reached', 'number']], input: ['reached'],
  set: [pick('event', 'events', ''), pick('send to', ['allies in range', 'all in range', 'self', 'the one wired'], 'allies in range'), num('range', 16, 'c', { min: 0 })],
  run(c) { const n = c.brain.callOut(c.set('event'), c.set('send to'), c.set('range'), c.in('to'), c.in('value')); c.out({ reached: n }); c.seen('reached', n); return ''; } });

// Actions: the body (clips on layers, look-at, joint overrides).
N('play', { group: 'Body', title: 'Play animation', kind: 'action', ins: [X], outs: [X], input: ['layer'], set: [pick('clip', 'clips', 'walk'), num('layer', 0, null, { min: 0, whole: true }), { key: 'parts', type: 'parts', def: [] }],
  more: 'layer', run(c) { const off = c.host.partsOff(c.self, c.set('parts') || []); c.host.play(c.self, c.set('clip'), Math.round(c.set('layer') || 0), off); c.seen('layer', Math.round(c.set('layer') || 0)); return ''; } });
N('stoplayer', { group: 'Body', title: 'Stop layer', kind: 'action', ins: [X], outs: [X], set: [num('layer', 1, null, { min: 0, whole: true })], run(c) { c.host.stopLayer(c.self, Math.round(c.set('layer'))); return ''; } });
N('look', { group: 'Body', title: 'Look at', kind: 'action', ins: [X, ['target', 'any']], outs: [X], input: ['target'],
  set: [num('layer', 2, null, { min: 0, whole: true }), num('weight', 1, null, { min: 0, max: 1 }), num('fade', 0.3, 's', { min: 0 })],
  run(c) { const t = c.in('target'); c.host.lookAt(c.self, t == null || t === '' ? 'player' : t, Math.round(c.set('layer')), c.set('fade'), c.set('weight')); return ''; } });
N('lookoff', { group: 'Body', title: 'Stop looking', kind: 'action', ins: [X], outs: [X], set: [num('fade', 0.3, 's', { min: 0 })], run(c) { c.host.lookAt(c.self, null, 0, c.set('fade'), 0); return ''; } });
N('setjoint', { group: 'Body', title: 'Set joint', kind: 'action', ins: [X], outs: [X], input: ['joints'],
  set: [pick('joint', 'joints', ''), pick('mode', ['animated', 'limp', 'held', 'hidden'], 'limp'), num('strength', 0.2, null, { min: 0, max: 1 }), yes('below', true), num('fade', 0.3, 's', { min: 0 }), num('layer', -1, 'top', { whole: true })],
  run(c) { const l = Math.round(c.set('layer')); const js = c.host.setJoint(c.self, c.set('joint'), c.set('mode'), { strength: c.set('strength'), below: c.set('below'), fade: c.set('fade'), layer: l >= 0 ? l : undefined }); c.seen('joints', (js || []).join(', ') || 'none'); return ''; } });
// A joint's clamp on this one (or every one of its kind): its turn held to a min and a max on each axis, and how fast
// its end may move on each axis in blocks a second (0 free), a hit's push held to it as well.
N('clampjoint', { group: 'Body', title: 'Clamp joint', kind: 'action', ins: [X], outs: [X], input: ['clamped'],
  set: [pick('joint', 'joints', ''), num('x min', -180, 'degrees'), num('x max', 180, 'degrees'), num('y min', -180, 'degrees'), num('y max', 180, 'degrees'),
    num('z min', -180, 'degrees'), num('z max', 180, 'degrees'), num('x speed', 0, 'blocks/s', { min: 0 }), num('y speed', 0, 'blocks/s', { min: 0 }), num('z speed', 0, 'blocks/s', { min: 0 }),
    pick('on', ['this one', 'all of its kind'], 'this one')],
  run(c) {
    const r = a => [c.set(a + ' min'), c.set(a + ' max')], ok = c.host.clampJoint(c.self, c.set('joint'), { limits: [r('x'), r('y'), r('z')], speed: ['x', 'y', 'z'].map(a => c.set(a + ' speed')) }, c.set('on') === 'all of its kind');
    c.seen('clamped', !!ok); return '';
  } });
// A joint turned to x, y and z and pushed out along its length by out, over what the clips give it.
N('setangle', { group: 'Body', title: 'Set joint angle', kind: 'action', ins: [X, ['x', 'number'], ['y', 'number'], ['z', 'number'], ['out', 'number']], outs: [X], input: ['x', 'y', 'z', 'out'],
  set: [pick('joint', 'joints', ''), num('x', 0, 'degrees'), num('y', 0, 'degrees'), num('z', 0, 'degrees'), num('out', 0, 'c'), num('fade', 0.2, 's', { min: 0 }), num('layer', -1, 'top', { whole: true })],
  run(c) { const l = Math.round(c.set('layer')); c.host.setJoint(c.self, c.set('joint'), 'set', { angles: [c.in('x'), c.in('y'), c.in('z')].map(v => +v || 0), out: +c.in('out') || 0, fade: c.set('fade'), layer: l >= 0 ? l : undefined }); return ''; } });
// This one (or who) a ragdoll for so long (0 until turned off), or off to get back up.
N('ragdoll', { group: 'Body', title: 'Ragdoll', kind: 'action', ins: [X, ['who', 'creature']], outs: [X], input: ['done'],
  set: [pick('mode', ['on', 'off'], 'on'), num('for', 2, 's', { min: 0 })],
  run(c) { const who = c.in('who'), ok = c.host.ragdoll(who == null || who === '' ? c.self : who, c.set('mode') === 'off' ? false : c.set('for')); c.seen('done', !!ok); return ''; } });
// A lock on a joint of this one: health it takes to break (0 takes it off), worn slower the tougher its material.
// Broken, the joint swings free.
N('lockjoint', { group: 'Body', title: 'Lock joint', kind: 'action', ins: [X], outs: [X], input: ['locked'],
  set: [pick('joint', 'joints', ''), num('health', 3, null, { min: 0 })],
  run(c) { const h = c.set('health'), ok = c.host.lockJoint(c.self, c.set('joint'), h > 0 ? h : null); c.seen('locked', !!ok && h > 0); return ''; } });
// A hit on a joint of who (this one if none) from a spot (where this one is if none), so hard.
N('hitjoint', { group: 'Body', title: 'Hit joint', kind: 'action', ins: [X, ['who', 'creature'], ['from', 'place']], outs: [X], input: ['did'],
  set: [pick('joint', 'joints', ''), num('force', 1, null, { min: 0 })],
  run(c) {
    const who = c.in('who'), at = c.in('from'), r = c.host.hitJoint(who == null || who === '' ? c.self : who, c.set('joint'), Array.isArray(at) ? at : c.host.pos(c.self), c.set('force'));
    c.seen('did', r ? r.did : 'nothing'); return '';
  } });
// A broken or worn lock mended by an amount; matter will pay for it.
N('repairlock', { group: 'Body', title: 'Repair lock', kind: 'action', ins: [X], outs: [X], input: ['health'],
  set: [pick('joint', 'joints', ''), num('amount', 1, null, { min: 0 })],
  run(c) { const h = c.host.repairLock(c.self, c.set('joint'), c.set('amount')); c.seen('health', h == null ? 'no lock' : h); return ''; } });
N('override', { group: 'Body', title: 'Override weight', kind: 'action', ins: [X, ['weight', 'number']], outs: [X], input: ['weight'],
  set: [pick('joint', 'joints', ''), yes('below', true), pick('kind', ['limp', 'held', 'look'], 'limp'), num('weight', 1, null, { min: 0, max: 1 })],
  run(c) { c.host.override(c.self, c.set('joint'), c.set('below'), c.set('kind'), Math.max(0, Math.min(1, c.in('weight')))); return ''; } });

// Values.
N('self', { group: 'Values', title: 'Self', kind: 'value', outs: [['', 'creature'], ['place', 'place']], value: (c, pin) => (pin === 'place' ? c.host.pos(c.self) : c.self) }, 'maths');
N('player', { group: 'Values', title: 'Player', kind: 'value', outs: [['', 'creature'], ['place', 'place']], value: (c, pin) => (pin === 'place' ? c.host.pos('player') : 'player') }, 'maths');
N('placeof', { group: 'Values', title: 'Place of', kind: 'value', ins: [['creature', 'creature']], outs: [['', 'place']], input: ['creature'], value: c => c.host.pos(c.in('creature')) }, 'maths');
N('offset', { group: 'Values', title: 'Offset place', kind: 'value', ins: [['place', 'place']], outs: [['', 'place']], input: ['place'], set: [num('x', 0), num('y', 0), num('z', 0)],
  value: c => { const p = placeOf(c, c.in('place')); return p ? [p[0] + c.set('x'), p[1] + c.set('y'), p[2] + c.set('z')] : null; } }, 'maths');
N('distance', { group: 'Values', title: 'Distance', kind: 'value', ins: [['from', 'any'], ['to', 'any']], outs: [['', 'number']], input: ['from', 'to', 'distance'],
  value(c) { const a = c.in('from'), d = dist(placeOf(c, a == null || a === '' ? c.self : a), placeOf(c, c.in('to'))); c.seen('distance', d); return d; } }, 'maths');
N('inwater', { group: 'Values', title: 'In water', kind: 'value', ins: [['creature', 'creature']], outs: [['', 'true/false']], input: ['in water'],
  value(c) { const w = c.host.inWater(c.in('creature') == null ? c.self : c.in('creature')); c.seen('in water', w); return w; } }, 'maths');
N('slotitem', { group: 'Values', title: 'In slot', kind: 'value', outs: [['', 'item']], input: ['item'], set: [pick('slot', 'slots', '')],
  value(c) { const v = (c.host.slotOf && c.host.slotOf(c.self, c.set('slot'))) || ''; c.seen('item', v); return v; } }, 'textval');
// A slot's kind (plain, burn, cook, smelt, fill), set on its Place zone; what each kind does is for the graph to say.
N('slotkind', { group: 'Values', title: 'Slot kind', kind: 'value', outs: [['', 'text']], input: ['kind'], set: [pick('slot', 'slots', '')],
  value(c) { const v = (c.host.slotKind && c.host.slotKind(c.self, c.set('slot'))) || ''; c.seen('kind', v); return v; } }, 'textval');

// Lists.
N('nearest', { group: 'Lists', title: 'Pick nearest', kind: 'value', ins: [['list', 'list'], ['to', 'any']], outs: [['', 'any'], ['distance', 'number']], input: ['list', 'to', 'picked'],
  value(c, pin) {
    const to = placeOf(c, c.in('to') == null ? c.self : c.in('to')); let best = null, bd = Infinity;
    for (const v of c.in('list') || []) { const d = dist(placeOf(c, v), to); if (d < bd) { bd = d; best = v; } }
    c.seen('picked', best); return pin === 'distance' ? bd : best;
  } }, 'count');
N('nearby', { group: 'Lists', title: 'Creatures near', kind: 'value', outs: [['', 'list']], input: ['found'], set: [num('range', 10, 'c', { min: 0 }), text('kind', '')],
  value(c) { const me = c.host.pos(c.self), k = c.set('kind'); const l = c.host.creatures().filter(o => o.id !== c.self && (!k || o.kind === k) && dist(o.at, me) <= c.set('range')).map(o => o.id); c.seen('found', l); return l; } });

// Older forms. A Play animation's old list of limbs left out becomes the parts it plays on, so it plays as before; a
// piece's old list never left anything out. Not counted as a change: the file changes only on Save.
addUpgrade(g => {
  for (const p of (g && g.pages) || []) for (const n of p.nodes) if (n.type === 'play' && n.set && Array.isArray(n.set.limbs)) {
    const off = n.set.limbs; delete n.set.limbs;
    if (off.length && !/^piece_/.test(g.kind || '')) n.set.parts = LIMBS.filter(l => !off.includes(l)).concat([OTHER_PART]);
  }
  return false;
});
// Each Lock broken card becomes Damaged into a Branch on its lock broken, what it led to now going out the Branch's
// true, its joint read as the part.
addUpgrade(g => {
  let changed = false;
  for (const p of (g && g.pages) || []) for (const n of p.nodes.slice()) {
    if (n.type !== 'lockbroken') continue;
    const id = newId(g), br = { id, type: 'branch', x: n.x + 260, y: n.y, set: {} };
    n.type = 'damaged'; p.nodes.push(br); changed = true;
    for (const w of p.wires) if (w.from[0] === n.id) { if (w.from[1] === '') w.from = [id, 'true']; else if (w.from[1] === 'joint') w.from = [n.id, 'part']; }
    p.wires.push({ from: [n.id, ''], to: [id, ''] }, { from: [n.id, 'lock broken'], to: [id, 'if'] });
  }
  return changed;
});
export const limbsOf = LIMBS, limbPattern = LIMB_OF;
// The parts a Play animation plays on, none listed the whole clip: a creature's limb groups and Other (its joints in no
// group), a piece's own joints.
export const OTHER_PART = 'Other';

// ---- checks for the self-test, on a stand-in world: positions that move toward where they are sent ----
function standIn() {
  const at = new Map([['player', [0, 0, 0]]]), goals = new Map(), brains = new Map(), said = [];
  const host = {
    pos: who => at.get(who) || null, go(id, to, speed) { goals.set(id, [to, speed]); }, halt(id) { goals.delete(id); }, face() { w.faced++; }, say(id, t) { said.push(t); },
    place: () => true, clear: () => true, noise(spot, loudness, by) { for (const b of brains.values()) b.event('noise', { spot, loudness, by }); },
    creatures: () => [...at.keys()].filter(k => k !== 'player').map(id => ({ id, kind: 'fox', at: at.get(id) })), kindOf: () => 'fox', brainOf: id => brains.get(id) || null,
    inWater: () => false, sees: () => true, lights: () => [], play() {}, stopLayer() {}, lookAt() {}, setJoint: () => [], clampJoint: () => false, ragdoll: () => false, lockJoint: () => false, hitJoint: () => null, repairLock: () => null, override() {}, limbJoints: () => [],
  };
  const run = (secs, dt = 0.1) => { for (let t = 0; t < secs - 1e-9; t += dt) { for (const b of brains.values()) b.tick(dt); for (const [id, [to, sp]] of goals) { const p = at.get(id), d = Math.hypot(to[0] - p[0], to[2] - p[2]), s = Math.min(d, 1.5 * sp * dt); if (d > 1e-6) at.set(id, [p[0] + (to[0] - p[0]) / d * s, p[1], p[2] + (to[2] - p[2]) / d * s]); } } };
  const w = { faced: 0 };
  return Object.assign(w, { at, goals, brains, said, host, run, add(id, place, graph) { at.set(id, place); const b = makeBrain(graph, host, id); brains.set(id, b); return b; } });
}
// The guard (pictured _Check/1846): Patrol waits; a noise heard keeps its spot and enters Investigate, which walks there,
// says so, looks around (a function: two turns with a wait between) and clears its flag.
export function guardGraph(name, kind) {
  return made({ name, kind, vars: [{ name: 'alerted', type: 'true/false', value: false }, { name: 'lastNoise', type: 'place', value: null }], pages: [
    { name: 'Investigate', nodes: [[1, 'state', { loop: true, timer: 0, flag: 'alerted' }, 30, 30], [2, 'get', { var: 'lastNoise' }, 30, 290], [3, 'walk', { 'arrive within': 0.5 }, 290, 30],
      [4, 'say', { text: 'Who is there' }, 650, 30], [6, 'callfn', { fn: 'Look around' }, 650, 260], [5, 'set', { var: 'alerted', value: false }, 650, 400]],
      wires: [[1, '', 3, ''], [2, '', 3, 'place'], [3, 'arrived', 4, ''], [4, '', 6, ''], [6, '', 5, '']] },
    { name: 'Patrol', nodes: [[10, 'state', { loop: true }, 30, 30], [11, 'wait', { for: 0.5 }, 290, 30], [12, 'hear', { range: 12, 'louder than': 0.2 }, 30, 260], [13, 'set', { var: 'lastNoise' }, 330, 260],
      [14, 'set', { var: 'alerted', value: true }, 590, 260], [16, 'enter', { state: 'Investigate' }, 590, 440]],
      wires: [[10, '', 11, ''], [12, '', 13, ''], [12, 'spot', 13, 'value'], [13, '', 14, ''], [14, '', 16, '']] },
    { kind: 'function', name: 'Look around', io: { ins: [], outs: [] }, nodes: [[20, 'fnin', {}, 30, 30], [21, 'turn', { by: 90 }, 230, 30], [22, 'wait', { for: 0.3 }, 580, 30], [23, 'turn', { by: -180 }, 230, 260],
      [24, 'fnout', {}, 580, 260]], wires: [[20, '', 21, ''], [21, '', 22, ''], [22, '', 23, ''], [23, '', 24, '']] },
  ] });
}
// Interact toggles the oven door. A connected Open signal opens it, and a pot on top starts cooking.
export function ovenGraph(name, kind) {
  return made({ name, kind, vars: [{ name: 'open', type: 'true/false', value: false }, { name: 'cooking', type: 'true/false', value: false }], pages: [
    { name: 'Main', nodes: [[2, 'interact', {}, 30, 30], [3, 'get', { var: 'open' }, 30, 230], [4, 'branch', {}, 340, 30], [5, 'play', { clip: 'close', layer: 0 }, 650, 30],
      [6, 'set', { var: 'open', value: false }, 960, 30], [7, 'play', { clip: 'open', layer: 0 }, 650, 470], [8, 'set', { var: 'open', value: true }, 960, 470], [13, 'pressed', { zone: 'Door' }, 30, 380],
      [9, 'itemplaced', {}, 30, 940], [10, 'compare', { op: '=', b: 'pot' }, 340, 1100], [11, 'branch', {}, 650, 940], [12, 'set', { var: 'cooking', value: true }, 960, 940],
      [14, 'message', {}, 30, 1400], [15, 'branch', { kind: 'Selection', options: 1, opt1: 'Open' }, 340, 1400], [16, 'gostate', { piece: '', state: 'Open' }, 650, 1400], [17, 'set', { var: 'open', value: true }, 960, 1400]],
      wires: [[2, '', 4, ''], [3, '', 4, 'if'], [4, 'true', 5, ''], [5, '', 6, ''], [4, 'false', 7, ''], [7, '', 8, ''], [9, '', 11, ''], [9, 'item', 10, 'a'], [10, '', 11, 'if'], [11, 'true', 12, ''], [13, '', 4, ''],
        [14, '', 15, ''], [14, 'text', 15, 'value'], [15, 'opt1', 16, ''], [16, '', 17, '']] },
  ] });
}
// A panel's: its button (Interact) setting the door it names to 40 percent open.
export function panelGraph(name, kind, target) {
  return made({ name, kind, pages: [{ name: 'Main', nodes: [[2, 'interact', {}, 30, 30], [3, 'setamount', { piece: target, joint: 'door', amount: 40 }, 300, 30]], wires: [[2, '', 3, '']] }] });
}
// A console's: one Pressed into one Branch Selection on the zone, an option per button, each wired to what it works on
// the pieces it names: the curtains' states, the door's amount, the gate's toggle opening and closing it.
export const CONSOLE_ZONES = ['Curtains open', 'Curtains half', 'Curtains closed', 'Door 40', 'Door closed', 'Gate'];
export function consoleGraph(name, kind, t) {
  const go = (id, piece, state, x, y) => [id, 'gostate', { piece, state }, x, y], opts = Object.fromEntries(CONSOLE_ZONES.map((z, i) => ['opt' + (i + 1), z]));
  return made({ name, kind, pages: [{ name: 'Main', nodes: [
    [2, 'pressed', { zone: '' }, 30, 30], [3, 'branch', Object.assign({ kind: 'Selection', options: CONSOLE_ZONES.length }, opts), 300, 30],
    go(4, t.curtains, 'Open', 600, 30), go(5, t.curtains, 'Half', 600, 280), go(6, t.curtains, 'Closed', 600, 530),
    [7, 'setamount', { piece: t.door, joint: 'door', amount: 40 }, 600, 780], [8, 'setamount', { piece: t.door, joint: 'door', amount: 0 }, 600, 1050],
    [9, 'branch', {}, 600, 1320], go(10, t.gate, 'Open', 900, 1320), go(11, t.gate, 'Closed', 900, 1570)],
    wires: [[2, '', 3, ''], [2, 'zone', 3, 'value'], [3, 'opt1', 4, ''], [3, 'opt2', 5, ''], [3, 'opt3', 6, ''], [3, 'opt4', 7, ''], [3, 'opt5', 8, ''], [3, 'opt6', 9, ''],
      [2, 'on', 9, 'if'], [9, 'true', 10, ''], [9, 'false', 11, '']] }] });
}
// A controller's (_Check/1975): its button's Pressed into a Branch Selection on the zone, the button named sending Open
// to every Cooking Oven on its network.
export function controllerGraph(name, kind, zone) {
  return made({ name, kind, pages: [{ name: 'Main', nodes: [[2, 'pressed', { zone: '' }, 30, 30], [3, 'branch', { kind: 'Selection', options: 1, opt1: zone }, 300, 30],
    [4, 'sendmsg', { target: 'Network', message: 'Open', kind: 'Cooking', type: 'Oven' }, 600, 30]], wires: [[2, '', 3, ''], [2, 'zone', 3, 'value'], [3, 'opt1', 4, '']] }] });
}
// A graph from a short list: pages of [state or function name, nodes as [id, type, settings], wires as [from, pin, to, pin]].
function made(spec) {
  const g = { name: spec.name || 'Check', kind: spec.kind != null ? spec.kind : 'fox', vars: spec.vars || [], events: spec.events || [], pages: [] };
  for (const p of spec.pages) g.pages.push(Object.assign({ kind: p.kind || 'state', name: p.name, nodes: p.nodes.map(([id, type, set, x, y]) => ({ id, type, x: x || 0, y: y || 0, set: set || {} })),
    wires: (p.wires || []).map(([a, ap, b, bp]) => ({ from: [a, ap], to: [b, bp] })) }, p.io || {}));
  return g;
}
export function graphChecks() {
  const wrong = [];
  // States: a noise heard sets the flags and enters Investigate, which walks to the spot, looks around (a function) and
  // clears the flag, which sends it back to Patrol; a lower state is refused; a state's timer ends it too.
  const guard = guardGraph('Check', 'fox');
  const w = standIn(), b = w.add(1, [0, 0, 0], guard);
  w.run(0.3);
  if (b.state !== 'Patrol') wrong.push('the normal state not running first: ' + b.state);
  w.host.noise([4, 0, 3], 0.1, 'player'); w.run(0.2);
  if (b.state !== 'Patrol') wrong.push('a noise under its loudness heard');
  w.host.noise([4, 0, 3], 1, 'player'); w.run(0.2);
  if (b.state !== 'Investigate' || b.vars.get('alerted') !== true || String(b.vars.get('lastNoise')) !== '4,0,3') wrong.push('a noise did not set the flags and enter Investigate: ' + b.state + ' ' + JSON.stringify(b.flags()));
  if (b.enter('Patrol') !== false) wrong.push('a lower state took over a higher one');
  w.run(6);
  if (!w.said.includes('Who is there') || w.faced < 2) wrong.push('Investigate did not walk to the spot, arrive and look around: ' + w.faced);
  if (b.state !== 'Patrol') wrong.push('the flag cleared did not send it back to Patrol: ' + b.state);
  guard.pages[0].nodes[0].set.timer = 1; guard.pages[0].nodes[0].set.flag = '';
  b.enter('Investigate'); w.run(1.3);
  if (b.state !== 'Patrol') wrong.push('a state timer did not end it');
  // Damaged: a hit breaking the lock goes out the Branch's true, one it holds out false; an old Lock broken graph turned
  // over the same; a loop with no Wait stopped and logged; a 33rd run dropped.
  const dmg = made({ vars: [{ name: 'went', type: 'text', value: '' }], pages: [{ name: 'Main', nodes: [[1, 'damaged', {}], [2, 'branch', {}], [3, 'set', { var: 'went', value: 'broke' }], [4, 'set', { var: 'went', value: 'held' }]],
    wires: [[1, '', 2, ''], [1, 'lock broken', 2, 'if'], [2, 'true', 3, ''], [2, 'false', 4, '']] }] });
  const hit = (br, broke) => { br.vars.set('went', ''); br.event('damaged', { part: 'door', amount: 1, by: 'player', 'lock left': broke ? 0 : 2, 'lock broken': broke }); w.run(0.1); return br.vars.get('went'); };
  const db = w.add(6, [0, 0, 0], dmg), hits = [hit(db, false), hit(db, true)].join(' ');
  if (hits !== 'held broke') wrong.push('Damaged into a Branch on lock broken: ' + hits);
  const old = made({ vars: [{ name: 'went', type: 'text', value: '' }], pages: [{ name: 'Main', nodes: [[1, 'lockbroken', {}], [2, 'set', { var: 'went', value: 'broke' }]], wires: [[1, '', 2, '']] }] });
  const ob = w.add(7, [0, 0, 0], old), types = old.pages[0].nodes.map(n => n.type).join(' '), olds = [hit(ob, false), hit(ob, true)].join(' ');
  if (types !== 'damaged set branch' || olds !== ' broke') wrong.push('an old Lock broken graph turned over: ' + types + ' / ' + olds);
  const loop = made({ vars: [{ name: 'n', type: 'number', value: 0 }], pages: [{ name: 'Main', nodes: [[1, 'start', {}], [2, 'set', { var: 'n', value: 1 }]], wires: [[1, '', 2, ''], [2, '', 2, '']] }] });
  const lb = w.add(8, [0, 0, 0], loop); w.run(0.2);
  if (!lb.log.some(l => l.startsWith('stopped: looping')) || !lb.looped.has(2) || lb.threads.length) wrong.push('an endless loop stopped and logged: ' + lb.log.join(' | ') + ' ' + lb.threads.length);
  const many = made({ events: ['go'], pages: [{ name: 'Main', nodes: [[1, 'custom', { event: 'go' }], [2, 'wait', { for: 5 }]], wires: [[1, '', 2, '']] }] });
  const mb = w.add(9, [0, 0, 0], many); for (let i = 0; i < RUN_MOST + 1; i++) mb.event('custom', { name: 'go', by: 'player' }); w.run(0.1);
  if (mb.threads.length !== RUN_MOST || !mb.log.includes('dropped: ' + RUN_MOST + ' runs going')) wrong.push('run ' + (RUN_MOST + 1) + ' dropped: ' + mb.threads.length + ' ' + mb.log.join(' | '));
  // True / false: the type and a Branch's ways by those names; an old graph's yes / no turned over on
  // load, its wires kept and run the same.
  const names = [TYPES.includes('true/false') && !TYPES.includes('yes/no'), NODES.branch.outs.map(p => p[0]).join() === 'true,false', NODES.compare.outs[0][1] === 'true/false', shown(true) === 'true'];
  if (names.includes(false)) wrong.push('true / false names: ' + names.join(' '));
  const yn = { name: 'Old', kind: 'fox', vars: [{ name: 'on', type: 'yes/no', value: true }, { name: 'went', type: 'text', value: '' }], events: [], pages: [{ kind: 'state', name: 'Main',
    nodes: [{ id: 1, type: 'start', x: 0, y: 0, set: {} }, { id: 2, type: 'get', x: 0, y: 0, set: { var: 'on' } }, { id: 3, type: 'branch', x: 0, y: 0, set: {} }, { id: 4, type: 'set', x: 0, y: 0, set: { var: 'went', value: 'yes way' } }, { id: 5, type: 'set', x: 0, y: 0, set: { var: 'went', value: 'no way' } }],
    wires: [{ from: [1, ''], to: [3, ''] }, { from: [2, ''], to: [3, 'if'] }, { from: [3, 'yes'], to: [4, ''] }, { from: [3, 'no'], to: [5, ''] }] }] };
  const yb = w.add(4, [0, 0, 0], yn); w.run(0.1);
  const turned = yn.vars[0].type === 'true/false' && yn.pages[0].wires.map(x => x.from[1]).join() === ',,true,false' && yn.pages[0].wires.length === 4;
  if (!turned || yb.vars.get('went') !== 'yes way') wrong.push('an old yes / no graph turned over on load: ' + JSON.stringify(yn.pages[0].wires) + ' ' + yb.vars.get('went'));
  // Lengths: shown in mc under 1c, else c; typed with mc, c or bare in the field's unit; Blueprinting ranges in c.
  const lens = [lenText(0.5, 'c'), lenText(1.5, 'c'), lenText(4, 'c'), lenText(2, 'mc'), lenText(16, 'mc'), lenRead('8mc', 'c'), lenRead('2c', 'mc'), lenRead('3', 'c'), lenRead('3', 'mc'), lenRead('1.5c', 'c'), String(lenRead('far', 'c'))].join(' ');
  if (lens !== '8mc 1.5c 4c 2mc 1c 0.5 32 3 3 1.5 NaN' || NODES.near.set[0].unit !== 'c') wrong.push('lengths in mc and c: ' + lens);
  // Branch Conditions: opt1 an If, opt2 an And of two, opt3 an Or of two; the first that holds goes out, none out Else.
  const cnd = made({ vars: [{ name: 'went', type: 'text', value: '' }, { name: 'a', type: 'true/false', value: false }, { name: 'b', type: 'true/false', value: false }, { name: 'c', type: 'true/false', value: false }],
    pages: [{ name: 'Main', nodes: [[1, 'pressed', {}], [2, 'branch', { kind: 'Conditions', options: 3, 'opt2 joins': 'And', 'opt3 joins': 'Or', 'opt3 inputs': 2 }],
      [3, 'get', { var: 'a' }], [4, 'get', { var: 'b' }], [5, 'get', { var: 'c' }], [6, 'set', { var: 'went', value: 'one' }], [7, 'set', { var: 'went', value: 'two' }], [8, 'set', { var: 'went', value: 'three' }], [9, 'set', { var: 'went', value: 'else' }]],
    wires: [[1, '', 2, ''], [3, '', 2, 'opt1'], [4, '', 2, 'opt2 a'], [5, '', 2, 'opt2 b'], [4, '', 2, 'opt3 a'], [5, '', 2, 'opt3 b'], [2, 'opt1', 6, ''], [2, 'opt2', 7, ''], [2, 'opt3', 8, ''], [2, 'else', 9, '']] }] });
  const cb = w.add(6, [0, 0, 0], cnd), test = (a, b, c) => { cb.vars.set('a', a); cb.vars.set('b', b); cb.vars.set('c', c); cb.vars.set('went', ''); cb.event('pressed', { zone: '', by: 'player', on: true }); w.run(0.1); return cb.vars.get('went'); };
  const chose = [test(true, true, true), test(false, true, true), test(false, true, false), test(false, false, false)].join(' ');
  const ins = pinsOf(cnd.pages[0].nodes[1]).ins.map(p => p[0]).join(' '), rows = setsOf(cnd.pages[0].nodes[1]).map(s => s.key).join(',');
  if (chose !== 'one two three else' || ins !== ' opt1 opt2 a opt2 b opt3 a opt3 b' || rows !== 'kind,opt1 joins,opt2 joins,opt2 inputs,opt3 joins,opt3 inputs') wrong.push('Branch Conditions: ' + chose + ' | ' + ins + ' | ' + rows);
  // Branch Selection: a press's zone goes out the option it matches, any case, and out Else when none does; If as before.
  const sel = made({ vars: [{ name: 'went', type: 'text', value: '' }], pages: [{ name: 'Main', nodes: [[1, 'pressed', {}], [2, 'branch', { kind: 'Selection', options: 3, opt1: 'Red', opt2: 'Green', opt3: 'Blue' }],
    [3, 'set', { var: 'went', value: 'one' }], [4, 'set', { var: 'went', value: 'two' }], [5, 'set', { var: 'went', value: 'three' }], [6, 'set', { var: 'went', value: 'else' }], [7, 'branch', {}], [8, 'set', { var: 'went', value: 'yes' }]],
    wires: [[1, '', 2, ''], [1, 'zone', 2, 'value'], [2, 'opt1', 3, ''], [2, 'opt2', 4, ''], [2, 'opt3', 5, ''], [2, 'else', 7, ''], [1, 'on', 7, 'if'], [7, 'true', 8, ''], [7, 'false', 6, '']] }] });
  const sb = w.add(5, [0, 0, 0], sel), went = (zone, on) => { sb.vars.set('went', ''); sb.event('pressed', { zone, by: 'player', on }); w.run(0.1); return sb.vars.get('went'); };
  const got = [went('Red', true), went('green', true), went('Blue', true), went('Grey', false), went('Grey', true)].join(' ');
  if (got !== 'one two three else yes') wrong.push('Branch Selection and If: ' + got);
  const pins = pinsOf(sel.pages[0].nodes[1]).outs.map(p => p[0]).join(' ');
  if (pins !== 'opt1 opt2 opt3 else' || setsOf(sel.pages[0].nodes[1]).length !== 4) wrong.push('Branch Selection pins and rows: ' + pins);
  // A function called with an input comes back with its output; lists: for each sums, pick nearest picks.
  const fx = made({ vars: [{ name: 'got', type: 'number', value: 0 }, { name: 'sum', type: 'number', value: 0 }, { name: 'nums', type: 'list', value: [1, 2, 3, 4] },
    { name: 'spots', type: 'list', value: [[9, 0, 9], [2, 0, 1], [5, 0, 5]] }, { name: 'near', type: 'place', value: null }], pages: [
    { name: 'Main', nodes: [[1, 'state', { loop: false }], [2, 'callfn', { fn: 'Double' }], [3, 'numval', { value: 21 }], [4, 'set', { var: 'got' }], [5, 'foreach', {}], [6, 'get', { var: 'nums' }],
      [7, 'maths', { op: '+' }], [8, 'get', { var: 'sum' }], [9, 'set', { var: 'sum' }], [10, 'get', { var: 'spots' }], [11, 'nearest', {}], [12, 'set', { var: 'near' }]],
      wires: [[1, '', 2, ''], [3, '', 2, 'n'], [2, '', 4, ''], [2, 'twice', 4, 'value'], [4, '', 5, ''], [6, '', 5, 'list'], [5, 'body', 9, ''], [8, '', 7, 'a'], [5, 'item', 7, 'b'], [7, '', 9, 'value'],
        [5, 'done', 12, ''], [10, '', 11, 'list'], [11, '', 12, 'value']] },
    { kind: 'function', name: 'Double', io: { ins: [['n', 'number']], outs: [['twice', 'number']] }, nodes: [[20, 'fnin', {}], [21, 'fnout', {}], [22, 'maths', { op: 'x', b: 2 }]],
      wires: [[20, '', 21, ''], [20, 'n', 22, 'a'], [22, '', 21, 'twice']] },
  ] });
  const f = w.add(2, [0, 0, 0], fx); w.run(0.2);
  if (f.vars.get('got') !== 42) wrong.push('a function call did not come back with its output: ' + f.vars.get('got'));
  if (f.vars.get('sum') !== 10) wrong.push('for each did not run its body for each item: ' + f.vars.get('sum'));
  if (String(f.vars.get('near')) !== '2,0,1') wrong.push('pick nearest: ' + f.vars.get('near'));
  // Stepping: one node a step while paused, and a tick while paused moves nothing.
  const st = makeBrain(fx, w.host, 4); st.paused = true; st.tick(1);
  const ran = [];
  for (let i = 0; i < 4; i++) { st.step(); ran.push((st.nowNode() || {}).type); }
  if (ran.join() !== 'callfn,fnout,set,foreach' || st.vars.get('got') !== 42 || st.vars.get('sum') !== 0 || st.time !== 0) wrong.push('stepping: ' + ran.join() + ' at ' + st.time);
  // A backup call reaches another creature's graph in range, and not one out of range.
  const caller = made({ name: 'Caller', events: ['Backup call'], pages: [{ name: 'Main', nodes: [[1, 'state', { loop: false }], [2, 'callout', { event: 'Backup call', 'send to': 'allies in range', range: 10 }]], wires: [[1, '', 2, '']] }] });
  const helper = made({ name: 'Helper', events: ['Backup call'], vars: [{ name: 'calledBy', type: 'creature', value: null }], pages: [{ name: 'Main', nodes: [[1, 'state', { loop: false }], [2, 'call', { event: 'Backup call', range: 16 }], [3, 'set', { var: 'calledBy' }]],
    wires: [[2, '', 3, ''], [2, 'by', 3, 'value']] }] });
  const w2 = standIn(), near = w2.add(2, [3, 0, 0], helper), far = w2.add(3, [40, 0, 0], helper);
  w2.add(1, [0, 0, 0], caller); w2.run(0.2);
  if (near.vars.get('calledBy') !== 1 || far.vars.get('calledBy') != null) wrong.push('a backup call: near ' + near.vars.get('calledBy') + ', far ' + far.vars.get('calledBy'));
  // Capture: 12 foxes on one graph with 2 picked, only those 2 log; the last five minutes only; nothing with it off.
  const cg = made({ name: 'Capture', vars: [{ name: 'n', type: 'number', value: 0 }], pages: [{ name: 'Main', nodes: [[1, 'state', { loop: false }], [2, 'timer', { every: 10 }], [3, 'rand', { min: 0, max: 100 }], [4, 'set', { var: 'n' }]],
    wires: [[2, '', 4, ''], [3, '', 4, 'value']] }] });
  const box = cg.pages[0].nodes.find(n => n.id === 4); box.capture = true;
  const w3 = standIn(), all = Array.from({ length: 12 }, (_, i) => w3.add(10 + i, [i, 0, 0], cg));
  all[3].captured = all[7].captured = true;
  w3.run(360, 1);
  const logged = all.filter(x => x.logOf(box).length).length, log = all[3].logOf(box), oldest = log.length ? all[3].time - log[log.length - 1].t : 0;
  if (logged !== 2) wrong.push(logged + ' creatures logged with 2 picked');
  if (log.length < 20 || oldest > CAPTURE_SECONDS || oldest < CAPTURE_SECONDS - 20 || log[0].t < log[log.length - 1].t) wrong.push('the capture log not the last five minutes, newest first: ' + log.length + ' rows, oldest ' + oldest + ' s');
  const off = made({ name: 'Off', vars: cg.vars, pages: [] });
  off.pages = JSON.parse(JSON.stringify(cg.pages)); off.pages[0].nodes.find(n => n.id === 4).capture = false;
  const quiet = w3.add(30, [0, 0, 1], off); quiet.captured = true;
  box.capture = false; w3.run(20, 1);
  if (all[7].logs.size || quiet.logs.size || all[3].logOf(box).length) wrong.push('values kept with capture off');
  return wrong;
}
