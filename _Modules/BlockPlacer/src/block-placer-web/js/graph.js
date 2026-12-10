// Blueprinting (chapter 60, pictured _Check/1846, 1847, 1850): a creature's behaviour as a graph. Pages are states (by
// priority, the last the normal one) and functions; it has typed variables and its own events. Each node is one
// definition here: pins, Input rows, Settings rows, what it does.

export const TYPES = ['number', 'yes/no', 'text', 'place', 'creature', 'item', 'list'];
export const CAPTURE_SECONDS = 300;
const BLANK = { number: 0, 'yes/no': false, text: '', place: null, creature: null, item: '', list: [] };
export const blankOf = t => (t === 'list' ? [] : BLANK[t] != null ? BLANK[t] : null);
const X = ['', 'exec'];
const LIMBS = ['Head', 'Spine', 'Left arm', 'Right arm', 'Left leg', 'Right leg'];
// The joints each limb switch covers, by name pattern.
const LIMB_OF = { Head: /neck|head/i, Spine: /spine|waist|torso/i, 'Left arm': /^left(shoulder|elbow|wrist)/i, 'Right arm': /^right(shoulder|elbow|wrist)/i,
  'Left leg': /^(left(hip|knee|ankle))|^L[FH]?(hip|knee)/, 'Right leg': /^(right(hip|knee|ankle))|^R[FH]?(hip|knee)/ };

// Settings rows: num (a number, its unit, a clamp pair when asked), text, yes (yes or no), pick (one of a list, or of
// what the graph or world offers: states, variables, functions, events, clips, joints, blocks), limbs (switches).
const num = (key, def, unit, more) => Object.assign({ key, type: 'number', def, unit }, more || {});
const text = (key, def) => ({ key, type: 'text', def });
const yes = (key, def) => ({ key, type: 'yes/no', def });
const pick = (key, from, def) => ({ key, type: 'pick', from, def });

// ---- what places and creatures read as ----
const isPlace = v => Array.isArray(v) && v.length === 3 && v.every(Number.isFinite);
const placeOf = (c, v) => (isPlace(v) ? v : v != null && v !== '' ? c.host.pos(v) : null);
const dist = (a, b) => (a && b ? Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]) : Infinity);
const flat = (a, b) => (a && b ? Math.hypot(a[0] - b[0], a[2] - b[2]) : Infinity);
export const shown = v => (v == null ? 'none' : isPlace(v) ? v.map(n => Math.round(n * 10) / 10).join(', ') : Array.isArray(v) ? v.length + (v.length === 1 ? ' item' : ' items')
  : typeof v === 'boolean' ? (v ? 'yes' : 'no') : typeof v === 'number' ? String(Math.round(v * 100) / 100) : String(v));

// ---- the node definitions ----
export const NODES = {};
const N = (type, def) => { NODES[type] = Object.assign({ type, ins: [], outs: [], input: [], set: [] }, def); };

// Events: each starts a run at its out when its sense fires. edge: fires once as a thing comes in, again only after it
// has gone.
N('start', { group: 'Events', title: 'On start', kind: 'event', outs: [X], event: 'start' });
N('tick', { group: 'Events', title: 'Every tick', kind: 'event', outs: [X, ['seconds', 'number']], event: 'tick' });
N('timer', { group: 'Events', title: 'Timer', kind: 'event', outs: [X], set: [num('every', 2, 's', { min: 0.1 })], event: 'timer' });
N('near', { group: 'Events', title: 'Player near', kind: 'event', outs: [X, ['player', 'creature'], ['distance', 'number']], input: ['distance'],
  set: [num('range', 4, 'blocks', { min: 0 })], event: 'near' });
N('touched', { group: 'Events', title: 'Touched', kind: 'event', outs: [X, ['by', 'creature']], input: ['by'], event: 'touched' });
N('reached', { group: 'Events', title: 'Reached goal', kind: 'event', outs: [X, ['place', 'place']], input: ['place'], event: 'reached' });
N('detect', { group: 'Events', title: 'Detect', kind: 'event', outs: [X, ['who', 'creature'], ['spot', 'place'], ['distance', 'number']], input: ['who', 'spot', 'distance'],
  set: [pick('sees', ['player', 'enemy', 'living'], 'player'), num('range', 12, 'blocks', { min: 0 }), num('view', 120, 'degrees', { min: 0, max: 360 }), text('enemies', ''), yes('needs sight', true)], event: 'detect' });
N('hear', { group: 'Events', title: 'Hear noise', kind: 'event', outs: [X, ['spot', 'place'], ['loudness', 'number'], ['by', 'creature']], input: ['spot', 'loudness', 'by'],
  set: [num('range', 12, 'blocks', { min: 0 }), num('louder than', 0.2, null, { min: 0, max: 1 })], event: 'noise' });
N('light', { group: 'Events', title: 'See light', kind: 'event', outs: [X, ['spot', 'place']], input: ['spot'], set: [num('range', 20, 'blocks', { min: 0 }), num('view', 140, 'degrees', { min: 0, max: 360 })], event: 'light' });
N('call', { group: 'Events', title: 'Get call', kind: 'event', outs: [X, ['by', 'creature'], ['spot', 'place']], input: ['by', 'spot'],
  set: [pick('event', 'events', ''), num('range', 16, 'blocks', { min: 0 })], event: 'call' });
N('custom', { group: 'Events', title: 'Custom event', kind: 'event', outs: [X, ['by', 'creature'], ['value', 'any']], input: ['by', 'value'], set: [pick('event', 'events', '')], event: 'custom' });

// States: a state page starts at its State node, runs its loop while it holds, and goes back to the normal (last)
// state when its timer runs out or its flag clears.
N('state', { group: 'States', title: 'State', kind: 'state', outs: [X, ['time in', 'number']], input: ['time in'],
  set: [yes('loop', true), num('timer', 0, 's', { min: 0 }), pick('flag', 'vars', '')], fixed: true });
N('enter', { group: 'States', title: 'Enter state', kind: 'state', ins: [X], outs: [X, ['entered', 'yes/no']], input: ['entered'],
  set: [pick('state', 'states', ''), num('timer', 0, 's', { min: 0 })],
  run(c) { const ok = c.brain.enter(c.set('state'), c.set('timer')); c.out({ entered: ok }); c.seen('entered', ok); return ''; } });

// Flow.
N('branch', { group: 'Flow', title: 'Branch', kind: 'flow', ins: [X, ['if', 'yes/no']], outs: [['yes', 'exec'], ['no', 'exec']], run: c => (c.in('if') ? 'yes' : 'no') });
N('sequence', { group: 'Flow', title: 'Sequence', kind: 'flow', ins: [X], set: [num('steps', 2, null, { min: 1, max: 8, whole: true })],
  pins: n => ({ outs: Array.from({ length: Math.max(1, Math.min(8, Math.round(n.set.steps || 2))) }, (_, i) => ['then ' + (i + 1), 'exec']) }),
  run(c) { return { loop: { n: c.pins().outs.length, at: i => 'then ' + (i + 1) } }; } });
N('loop', { group: 'Flow', title: 'Loop', kind: 'flow', ins: [X, ['times', 'number']], outs: [['body', 'exec'], ['index', 'number'], ['done', 'exec']], input: ['times'],
  set: [num('times', 3, null, { min: 0, whole: true })], run(c) { const n = Math.max(0, Math.floor(c.in('times') || 0)); return { loop: { n, at: i => (c.out({ index: i }), 'body'), done: 'done' } }; } });
N('foreach', { group: 'Flow', title: 'For each', kind: 'flow', ins: [X, ['list', 'list']], outs: [['body', 'exec'], ['item', 'any'], ['index', 'number'], ['done', 'exec']], input: ['list'],
  run(c) { const l = (c.in('list') || []).slice(); return { loop: { n: l.length, at: i => (c.out({ item: l[i], index: i }), 'body'), done: 'done' } }; } });
N('random', { group: 'Flow', title: 'Random', kind: 'flow', ins: [X], set: [num('ways', 2, null, { min: 1, max: 8, whole: true })],
  pins: n => ({ outs: Array.from({ length: Math.max(1, Math.min(8, Math.round(n.set.ways || 2))) }, (_, i) => ['way ' + (i + 1), 'exec']) }),
  run(c) { const n = c.pins().outs.length, i = Math.floor(c.brain.rand() * n); c.seen('picked', 'way ' + (i + 1)); return 'way ' + (i + 1); }, input: ['picked'] });
N('wait', { group: 'Flow', title: 'Wait', kind: 'flow', ins: [X], outs: [X], input: ['left'], set: [num('for', 1, 's', { min: 0 })],
  run(c) { const until = c.brain.time + (c.set('for') || 0); return { until, wait: () => { c.seen('left', Math.max(0, until - c.brain.time)); return c.brain.time >= until ? '' : false; } }; } });

// Actions: moving.
const speedOf = c => { const s = c.set('speed'), cl = c.node.set['speed clamp'] || [0.2, 3]; return Math.max(cl[0], Math.min(cl[1], s == null ? 1 : s)); };
N('walk', { group: 'Actions', title: 'Walk to', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['arrived', 'exec'], ['gave up', 'exec']], input: ['place', 'distance left', 'speed now'],
  set: [num('speed', 1, null, { clamp: [0.4, 1.6] }), num('velocity push', 0.2, null, { min: 0, max: 2 }), num('arrive within', 0.6, 'blocks', { min: 0.1 }), num('gives up after', 10, 's', { min: 0 })],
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
  set: [num('radius', 6, 'blocks', { min: 1 }), num('speed', 0.8, null, { clamp: [0.3, 1.4] }), num('gives up after', 8, 's', { min: 0 })],
  run(c) {
    const home = c.brain.home, r = c.set('radius'), a = c.brain.rand() * Math.PI * 2, rr = r * Math.sqrt(c.brain.rand());
    const to = [home[0] + Math.cos(a) * rr, home[1], home[2] + Math.sin(a) * rr], start = c.brain.time, speed = speedOf(c), give = c.set('gives up after');
    c.seen('to', to);
    return { spawn: [''], wait: () => {
      const d = flat(c.host.pos(c.self), to); c.seen('distance left', d);
      if (d <= 0.7 || (give > 0 && c.brain.time - start >= give)) { c.host.halt(c.self); return 'arrived'; }
      c.host.go(c.self, to, speed); return false;
    } };
  } });
N('follow', { group: 'Actions', title: 'Follow', kind: 'action', ins: [X, ['target', 'creature']], outs: [X, ['lost', 'exec']], input: ['target', 'distance'],
  set: [num('keep', 2, 'blocks', { min: 0.5 }), num('speed', 1.2, null, { clamp: [0.4, 2] }), num('lost past', 24, 'blocks', { min: 1 })],
  run(c) {
    const who = c.in('target'), keep = c.set('keep'), lost = c.set('lost past'), speed = speedOf(c);
    return { spawn: [''], wait: () => {
      const at = c.host.pos(who), d = flat(c.host.pos(c.self), at); c.seen('target', who); c.seen('distance', d);
      if (!at || d > lost) { c.host.halt(c.self); return 'lost'; }
      if (d > keep) c.host.go(c.self, at, speed); else c.host.halt(c.self);
      return false;
    } };
  } });
N('flee', { group: 'Actions', title: 'Flee', kind: 'action', ins: [X, ['from', 'any']], outs: [X, ['safe', 'exec']], input: ['from', 'distance'],
  set: [num('to', 10, 'blocks', { min: 1 }), num('speed', 1.4, null, { clamp: [0.6, 2] })],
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
N('placeblock', { group: 'Actions', title: 'Place block', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['done', 'yes/no']], input: ['place', 'done'], set: [pick('block', 'blocks', 'planks')],
  run(c) { const p = placeOf(c, c.in('place')), ok = !!p && c.host.place(p, c.set('block'), c.self); c.out({ done: ok }); c.seen('done', ok); return ''; } });
N('breakblock', { group: 'Actions', title: 'Break block', kind: 'action', ins: [X, ['place', 'place']], outs: [X, ['done', 'yes/no']], input: ['place', 'done'],
  run(c) { const p = placeOf(c, c.in('place')), ok = !!p && c.host.clear(p, c.self); c.out({ done: ok }); c.seen('done', ok); return ''; } });
N('noise', { group: 'Actions', title: 'Make noise', kind: 'action', ins: [X], outs: [X], set: [num('loudness', 1, null, { min: 0, max: 1 })],
  run(c) { c.host.noise(c.host.pos(c.self), c.set('loudness'), c.self); return ''; } });
N('callout', { group: 'Actions', title: 'Call event', kind: 'action', ins: [X, ['to', 'creature'], ['value', 'any']], outs: [X, ['reached', 'number']], input: ['reached'],
  set: [pick('event', 'events', ''), pick('send to', ['allies in range', 'all in range', 'self', 'the one wired'], 'allies in range'), num('range', 16, 'blocks', { min: 0 })],
  run(c) { const n = c.brain.callOut(c.set('event'), c.set('send to'), c.set('range'), c.in('to'), c.in('value')); c.out({ reached: n }); c.seen('reached', n); return ''; } });

// Actions: the body (clips on layers, look-at, joint overrides).
N('play', { group: 'Body', title: 'Play animation', kind: 'action', ins: [X], outs: [X], input: ['layer'], set: [pick('clip', 'clips', 'walk'), num('layer', 0, null, { min: 0, whole: true }), { key: 'limbs', type: 'limbs', def: [] }],
  more: 'layer', run(c) { const off = c.host.limbJoints(c.self, c.set('limbs') || []); c.host.play(c.self, c.set('clip'), Math.round(c.set('layer') || 0), off); c.seen('layer', Math.round(c.set('layer') || 0)); return ''; } });
N('stoplayer', { group: 'Body', title: 'Stop layer', kind: 'action', ins: [X], outs: [X], set: [num('layer', 1, null, { min: 0, whole: true })], run(c) { c.host.stopLayer(c.self, Math.round(c.set('layer'))); return ''; } });
N('look', { group: 'Body', title: 'Look at', kind: 'action', ins: [X, ['target', 'any']], outs: [X], input: ['target'],
  set: [num('layer', 2, null, { min: 0, whole: true }), num('weight', 1, null, { min: 0, max: 1 }), num('fade', 0.3, 's', { min: 0 })],
  run(c) { const t = c.in('target'); c.host.lookAt(c.self, t == null || t === '' ? 'player' : t, Math.round(c.set('layer')), c.set('fade'), c.set('weight')); return ''; } });
N('lookoff', { group: 'Body', title: 'Stop looking', kind: 'action', ins: [X], outs: [X], set: [num('fade', 0.3, 's', { min: 0 })], run(c) { c.host.lookAt(c.self, null, 0, c.set('fade'), 0); return ''; } });
N('setjoint', { group: 'Body', title: 'Set joint', kind: 'action', ins: [X], outs: [X], input: ['joints'],
  set: [pick('joint', 'joints', ''), pick('mode', ['animated', 'limp', 'held', 'hidden'], 'limp'), num('strength', 0.2, null, { min: 0, max: 1 }), yes('below', true), num('fade', 0.3, 's', { min: 0 }), num('layer', -1, 'top', { whole: true })],
  run(c) { const l = Math.round(c.set('layer')); const js = c.host.setJoint(c.self, c.set('joint'), c.set('mode'), { strength: c.set('strength'), below: c.set('below'), fade: c.set('fade'), layer: l >= 0 ? l : undefined }); c.seen('joints', (js || []).join(', ') || 'none'); return ''; } });
N('override', { group: 'Body', title: 'Override weight', kind: 'action', ins: [X, ['weight', 'number']], outs: [X], input: ['weight'],
  set: [pick('joint', 'joints', ''), yes('below', true), pick('kind', ['limp', 'held', 'look'], 'limp'), num('weight', 1, null, { min: 0, max: 1 })],
  run(c) { c.host.override(c.self, c.set('joint'), c.set('below'), c.set('kind'), Math.max(0, Math.min(1, c.in('weight')))); return ''; } });

// Values.
N('self', { group: 'Values', title: 'Self', kind: 'value', outs: [['', 'creature'], ['place', 'place']], value: (c, pin) => (pin === 'place' ? c.host.pos(c.self) : c.self) });
N('player', { group: 'Values', title: 'Player', kind: 'value', outs: [['', 'creature'], ['place', 'place']], value: (c, pin) => (pin === 'place' ? c.host.pos('player') : 'player') });
N('placeof', { group: 'Values', title: 'Place of', kind: 'value', ins: [['creature', 'creature']], outs: [['', 'place']], input: ['creature'], value: c => c.host.pos(c.in('creature')) });
N('offset', { group: 'Values', title: 'Offset place', kind: 'value', ins: [['place', 'place']], outs: [['', 'place']], input: ['place'], set: [num('x', 0), num('y', 0), num('z', 0)],
  value: c => { const p = placeOf(c, c.in('place')); return p ? [p[0] + c.set('x'), p[1] + c.set('y'), p[2] + c.set('z')] : null; } });
N('distance', { group: 'Values', title: 'Distance', kind: 'value', ins: [['from', 'any'], ['to', 'any']], outs: [['', 'number']], input: ['from', 'to', 'distance'],
  value(c) { const a = c.in('from'), d = dist(placeOf(c, a == null || a === '' ? c.self : a), placeOf(c, c.in('to'))); c.seen('distance', d); return d; } });
N('inwater', { group: 'Values', title: 'In water', kind: 'value', ins: [['creature', 'creature']], outs: [['', 'yes/no']], input: ['in water'],
  value(c) { const w = c.host.inWater(c.in('creature') == null ? c.self : c.in('creature')); c.seen('in water', w); return w; } });
N('maths', { group: 'Values', title: 'Maths', kind: 'value', ins: [['a', 'number'], ['b', 'number']], outs: [['', 'number']], input: ['a', 'b'],
  set: [pick('op', ['+', '-', 'x', '/', 'min', 'max'], '+'), num('a', 0), num('b', 0)],
  value(c) { const a = +c.in('a') || 0, b = +c.in('b') || 0; return { '+': a + b, '-': a - b, x: a * b, '/': b ? a / b : 0, min: Math.min(a, b), max: Math.max(a, b) }[c.set('op')] || 0; } });
N('compare', { group: 'Values', title: 'Compare', kind: 'value', ins: [['a', 'any'], ['b', 'any']], outs: [['', 'yes/no']], input: ['a', 'b'],
  set: [pick('op', ['<', '>', '=', 'not =', '<=', '>='], '<'), num('b', 0)],
  value(c) { const a = c.in('a'), b = c.in('b'), op = c.set('op'); return op === '=' ? shown(a) === shown(b) : op === 'not =' ? shown(a) !== shown(b) : op === '<' ? a < b : op === '>' ? a > b : op === '<=' ? a <= b : a >= b; } });
N('and', { group: 'Values', title: 'and', kind: 'value', ins: [['a', 'yes/no'], ['b', 'yes/no']], outs: [['', 'yes/no']], value: c => !!c.in('a') && !!c.in('b') });
N('or', { group: 'Values', title: 'or', kind: 'value', ins: [['a', 'yes/no'], ['b', 'yes/no']], outs: [['', 'yes/no']], value: c => !!c.in('a') || !!c.in('b') });
N('not', { group: 'Values', title: 'not', kind: 'value', ins: [['a', 'yes/no']], outs: [['', 'yes/no']], value: c => !c.in('a') });
N('rand', { group: 'Values', title: 'Random in range', kind: 'value', ins: [['min', 'number'], ['max', 'number']], outs: [['', 'number']], input: ['got'],
  set: [num('min', 0), num('max', 1), yes('whole', false)],
  value(c) { const lo = +c.in('min') || 0, hi = +c.in('max') || 0, v = c.set('whole') ? Math.floor(lo + c.brain.rand() * (hi - lo + 1)) : lo + c.brain.rand() * (hi - lo); c.seen('got', v); return v; } });
N('textval', { group: 'Values', title: 'Text', kind: 'value', outs: [['', 'text']], set: [text('text', '')], value: c => c.set('text') });
N('numval', { group: 'Values', title: 'Number', kind: 'value', outs: [['', 'number']], set: [num('value', 0)], value: c => c.set('value') });

// Variables: get and set, typed by the variable picked.
const varType = (n, g) => { const v = (g.vars || []).find(x => x.name === n.set.var); return v ? v.type : 'any'; };
N('get', { group: 'Variables', title: 'Get', kind: 'var', set: [pick('var', 'vars', '')], pins: (n, g) => ({ outs: [['', varType(n, g)]] }), titleOf: n => n.set.var || 'Get',
  value: c => c.brain.vars.get(c.set('var')) });
N('set', { group: 'Variables', title: 'Set', kind: 'var', set: [pick('var', 'vars', '')], input: ['value'], titleOf: n => 'Set ' + (n.set.var || ''),
  pins: (n, g) => ({ ins: [X, ['value', varType(n, g)]], outs: [X, ['', varType(n, g)]] }),
  run(c) { const v = c.in('value'); c.brain.setVar(c.set('var'), v); c.out({ '': v }); c.seen('value', v); return ''; } });

// Lists.
N('listadd', { group: 'Lists', title: 'Add', kind: 'value', ins: [X, ['list', 'list'], ['item', 'any']], outs: [X, ['list', 'list']], input: ['list', 'item'],
  run(c) { const l = (c.in('list') || []).concat([c.in('item')]); c.out({ list: l }); return ''; } });
N('listremove', { group: 'Lists', title: 'Remove', kind: 'value', ins: [X, ['list', 'list'], ['item', 'any']], outs: [X, ['list', 'list']], input: ['list', 'item'],
  run(c) { const it = shown(c.in('item')), l = (c.in('list') || []).filter(v => shown(v) !== it); c.out({ list: l }); return ''; } });
N('nearest', { group: 'Lists', title: 'Pick nearest', kind: 'value', ins: [['list', 'list'], ['to', 'any']], outs: [['', 'any'], ['distance', 'number']], input: ['list', 'to', 'picked'],
  value(c, pin) {
    const to = placeOf(c, c.in('to') == null ? c.self : c.in('to')); let best = null, bd = Infinity;
    for (const v of c.in('list') || []) { const d = dist(placeOf(c, v), to); if (d < bd) { bd = d; best = v; } }
    c.seen('picked', best); return pin === 'distance' ? bd : best;
  } });
N('count', { group: 'Lists', title: 'Count', kind: 'value', ins: [['list', 'list']], outs: [['', 'number']], value: c => (c.in('list') || []).length });
N('itemat', { group: 'Lists', title: 'Item at', kind: 'value', ins: [['list', 'list'], ['index', 'number']], outs: [['', 'any']], set: [num('index', 0, null, { whole: true })],
  value: c => (c.in('list') || [])[Math.floor(c.in('index') || 0)] });
N('nearby', { group: 'Lists', title: 'Creatures near', kind: 'value', outs: [['', 'list']], input: ['found'], set: [num('range', 10, 'blocks', { min: 0 }), text('kind', '')],
  value(c) { const me = c.host.pos(c.self), k = c.set('kind'); const l = c.host.creatures().filter(o => o.id !== c.self && (!k || o.kind === k) && dist(o.at, me) <= c.set('range')).map(o => o.id); c.seen('found', l); return l; } });

// Functions: a page of its own with Inputs and Outputs; a Call runs it and comes back with its outputs.
N('fnin', { group: 'Functions', title: 'Inputs', kind: 'function', fixed: true, pins: (n, g, page) => ({ outs: [X].concat((page && page.ins) || []) }) });
N('fnout', { group: 'Functions', title: 'Outputs', kind: 'function', fixed: true, pins: (n, g, page) => ({ ins: [X].concat((page && page.outs) || []) }),
  run(c) { return { back: true }; } });
const fnPage = (n, g) => (g.pages || []).find(p => p.kind === 'function' && p.name === n.set.fn);
N('callfn', { group: 'Functions', title: 'Call', kind: 'function', set: [pick('fn', 'functions', '')], titleOf: n => n.set.fn || 'Call',
  pins: (n, g) => { const p = fnPage(n, g); return { ins: [X].concat((p && p.ins) || []), outs: [X].concat((p && p.outs) || []) }; },
  run(c) { return { call: c.set('fn') }; } });

// ---- running a graph on a creature ----
// host: pos, go, halt, face, say, place, clear, noise, creatures, inWater, sees(id, place, view, range, needSight),
// lights, play, stopLayer, lookAt, setJoint, override, limbJoints(id, limbs), brainOf, kindOf.
export function makeBrain(graph, host, self) {
  const b = {
    graph, self, time: 0, vars: new Map(), state: null, stateAt: 0, stateTimer: 0, threads: [], seen: new Map(), lastOut: new Map(),
    paused: false, steps: 0, home: (host.pos(self) || [0, 0, 0]).slice(), edges: new Map(), timers: new Map(), started: false, said: null, seed: 1 + (self * 7919 || 1),
    running: new Set(), log: [],
  };
  for (const v of graph.vars || []) b.vars.set(v.name, v.value != null ? JSON.parse(JSON.stringify(v.value)) : blankOf(v.type));
  const pages = () => graph.pages || [];
  const states = () => pages().filter(p => p.kind === 'state');
  const nodeOf = (page, id) => page.nodes.find(n => n.id === id);
  const defOf = n => NODES[n.type];
  const byId = id => { for (const p of pages()) { const n = nodeOf(p, id); if (n) return n; } return null; };
  b.rand = () => { b.seed = (b.seed * 16807) % 2147483647; return (b.seed - 1) / 2147483646; };
  b.setVar = (name, v) => { if (b.vars.has(name)) b.vars.set(name, v); };
  b.pinsOf = (n, page) => pinsOf(n, graph, page);
  // What a node took in, shown live on its box. With the box's capture switch on and this creature picked for capture
  // (at most ten at once, kept by the host), each new value is also kept with its time, newest first, for the last five
  // minutes only; nothing is kept otherwise.
  b.logs = new Map(); b.captured = false;
  function see(n, k, v) {
    const m = b.seen.get(n.id) || {}; m[k] = v; b.seen.set(n.id, m);
    if (!n.capture || !b.captured) return;
    const log = b.logs.get(n.id) || [], s = shown(v);
    if (!log.some(e => e.k === k) || log.find(e => e.k === k).v !== s) log.unshift({ t: b.time, k, v: s });
    b.logs.set(n.id, trim(log));
  }
  const trim = log => { while (log.length && (b.time - log[log.length - 1].t > CAPTURE_SECONDS || log.length > 2000)) log.pop(); return log; };
  b.logOf = n => { if (!n.capture || !b.captured) { b.logs.delete(n.id); return []; } return trim(b.logs.get(n.id) || []); };

  // A context for one node in one run: its inputs (wired, or its setting of the same name), settings, outputs.
  function ctx(t, page, n, depth = 0) {
    const c = {
      brain: b, host, self, node: n, page,
      set: k => { const v = n.set[k]; if (v != null) return v; const s = defOf(n).set.find(x => x.key === k); return s ? s.def : null; },
      seen: (k, v) => see(n, k, v),
      out: o => { const m = Object.assign({}, (t && t.out.get(n.id)) || {}, o); if (t) t.out.set(n.id, m); b.lastOut.set(n.id, m); },
      pins: () => b.pinsOf(n, page),
      in(k) {
        const w = page.wires.find(w => w.to[0] === n.id && w.to[1] === k);
        const v = w ? valueOf(t, page, w.from[0], w.from[1], depth + 1) : c.set(k);
        if (defOf(n).input.includes(k)) c.seen(k, v);
        return v;
      },
    };
    return c;
  }
  function valueOf(t, page, id, pin, depth) {
    if (depth > 64) return null;
    const n = nodeOf(page, id); if (!n) return null;
    const def = defOf(n);
    if (def.value) { try { return def.value(ctx(t, page, n, depth), pin); } catch (e) { return null; } }
    const o = (t && t.out.get(id)) || b.lastOut.get(id) || {};
    return o[pin];
  }
  const next = (page, id, pin) => { const w = page.wires.find(w => w.from[0] === id && w.from[1] === pin); return w ? w.to[0] : null; };

  // A run: where it is, the values its nodes gave, the loops it is inside, the calls it is in.
  function start(page, id, pin, out, state) {
    const t = { page, at: next(page, id, pin), out: new Map(out || []), loops: [], calls: [], wait: null, state: state || null };
    if (t.at != null) b.threads.push(t);
    return t;
  }
  // One node of a run; false when the run has stopped (ended, or waiting).
  function stepRun(t) {
    if (t.wait) {
      const r = t.wait(); if (r === false) return false;
      t.wait = null; t.until = null; return follow(t, r);
    }
    if (t.at == null) return ended(t);
    const n = nodeOf(t.page, t.at); if (!n) { t.at = null; return ended(t); }
    const def = defOf(n);
    b.running.add(n.id);
    let r = '';
    try { r = def.run ? def.run(ctx(t, t.page, n)) : ''; } catch (e) { b.log.push(def.title + ': ' + e.message); r = null; }
    if (r && typeof r === 'object') {
      if (r.spawn) for (const p of r.spawn) { const s = start(t.page, n.id, p, t.out, t.state); s.calls = t.calls.slice(); }
      if (r.wait) { t.cur = n.id; t.wait = r.wait; t.until = r.until; return false; }
      if (r.loop) { t.loops.push({ id: n.id, i: 0, page: t.page, l: r.loop }); return loopOn(t); }
      if (r.call) return callIn(t, n, r.call);
      if (r.back) return callBack(t, n);
    }
    t.cur = n.id;
    return follow(t, r);
  }
  function follow(t, pin) {
    if (pin == null) { t.at = null; return ended(t); }
    t.at = next(t.page, t.cur, pin);
    return t.at == null ? ended(t) : true;
  }
  // The end of a chain: back into the loop it is inside, or the run is over.
  function ended(t) {
    const top = t.loops[t.loops.length - 1];
    if (top && top.page === t.page) { top.i++; return loopOn(t); }
    t.done = true; return false;
  }
  function loopOn(t) {
    const top = t.loops[t.loops.length - 1];
    t.cur = top.id;
    if (top.i < top.l.n) { const pin = top.l.at(top.i); t.at = next(t.page, top.id, pin); return t.at == null ? ended(t) : true; }
    t.loops.pop();
    return top.l.done ? follow(t, top.l.done) : ended(t);
  }
  function callIn(t, n, name) {
    const page = pages().find(p => p.kind === 'function' && p.name === name);
    const fin = page && page.nodes.find(x => x.type === 'fnin');
    if (!fin) { t.cur = n.id; return follow(t, ''); }
    const c = ctx(t, t.page, n), vals = {};
    for (const [k] of page.ins || []) vals[k] = c.in(k);
    t.calls.push({ page: t.page, id: n.id, out: t.out, loops: t.loops });
    t.page = page; t.out = new Map([[fin.id, vals]]); t.loops = []; t.cur = fin.id;
    b.lastOut.set(fin.id, vals);
    return follow(t, '');
  }
  function callBack(t, n) {
    const c = ctx(t, t.page, n), vals = {};
    for (const [k] of t.page.outs || []) vals[k] = c.in(k);
    const back = t.calls.pop();
    if (!back) { t.done = true; return false; }
    t.page = back.page; t.out = back.out; t.loops = back.loops;
    t.out.set(back.id, vals); b.lastOut.set(back.id, vals); t.cur = back.id;
    return follow(t, '');
  }

  // States: a higher one (earlier in the list) or the same takes over; back to the normal (last) one when its timer
  // runs out or its flag clears.
  b.enter = (name, timer) => {
    const list = states(), i = list.findIndex(p => p.name === name), cur = list.findIndex(p => p.name === b.state);
    if (i < 0 || (cur >= 0 && i > cur)) return false;
    switchTo(list[i], timer);
    return true;
  };
  function switchTo(page, timer) {
    for (const t of b.threads) if (t.state) t.done = true;
    b.threads = b.threads.filter(t => !t.state);
    b.state = page ? page.name : null; b.stateAt = b.time;
    const head = page && page.nodes.find(n => n.type === 'state');
    b.stateTimer = timer > 0 ? timer : head ? +head.set.timer || 0 : 0;
    if (head) { const t = start(page, head.id, '', [[head.id, { 'time in': 0 }]], page.name); t.cur = head.id; }
    b.restarted = b.time;
  }
  function stateTick() {
    const list = states(); if (!list.length) return;
    const page = list.find(p => p.name === b.state), normal = list[list.length - 1];
    if (!page) { switchTo(normal); return; }
    const head = page.nodes.find(n => n.type === 'state');
    if (head) { b.lastOut.set(head.id, { 'time in': b.time - b.stateAt }); see(head, 'time in', b.time - b.stateAt); }
    if (page !== normal) {
      const flag = head && head.set.flag;
      if ((b.stateTimer > 0 && b.time - b.stateAt >= b.stateTimer) || (flag && !truthy(b.vars.get(flag)))) { switchTo(normal); return; }
    }
    // A loop starts again once its run has ended, at most once a tick.
    if (!b.threads.some(t => t.state === page.name) && head && head.set.loop !== false && b.restarted !== b.time) {
      const t = start(page, head.id, '', [], page.name); t.cur = head.id; b.restarted = b.time;
    }
  }
  const truthy = v => !(v == null || v === false || v === 0 || v === '' || (Array.isArray(v) && !v.length));

  // Events: every event node whose sense fires starts a run with what it sensed.
  function fire(page, n, out) { if (b.woke) b.woke(); b.lastOut.set(n.id, out); for (const k of Object.keys(out)) see(n, k, out[k]); const t = start(page, n.id, '', [[n.id, out]]); t.cur = n.id; return t; }
  const eventNodes = kind => { const out = []; for (const p of pages()) for (const n of p.nodes) if (defOf(n) && defOf(n).event === kind) out.push([p, n]); return out; };
  const setOf = n => k => { const v = n.set[k]; if (v != null) return v; const s = defOf(n).set.find(x => x.key === k); return s ? s.def : null; };
  b.event = (kind, data) => {
    for (const [p, n] of eventNodes(kind)) {
      const s = setOf(n), d = data || {};
      if (kind === 'noise') { const r = dist(d.spot, host.pos(self)); if (d.by === self || r > s('range') || d.loudness < s('louder than')) continue; }
      if (kind === 'call') { if (d.name !== s('event') || dist(host.pos(d.by), host.pos(self)) > s('range')) continue; }
      if (kind === 'custom' && d.name !== s('event')) continue;
      fire(p, n, kind === 'reached' ? { place: d.place } : kind === 'call' ? { by: d.by, spot: host.pos(d.by) } : kind === 'custom' ? { by: d.by, value: d.value } : d);
    }
  };
  // Sent from this creature: to itself, to the ones in range (allies: the same kind), or to the one wired.
  b.callOut = (name, to, range, one, value) => {
    if (!name) return 0;
    const me = host.pos(self); let n = 0;
    const send = id => { const o = host.brainOf(id); if (!o) return; o.event('call', { name, by: self }); o.event('custom', { name, by: self, value }); n++; };
    if (to === 'self') { b.event('custom', { name, by: self, value }); return 1; }
    if (to === 'the one wired') { if (one != null) send(one); return n; }
    for (const o of host.creatures()) if (o.id !== self && dist(o.at, me) <= range && (to === 'all in range' || o.kind === host.kindOf(self))) send(o.id);
    return n;
  };
  function senses() {
    const me = host.pos(self); if (!me) return;
    const edge = (n, key, on, out) => {
      const was = b.edges.get(n.id) || new Set(), now = new Set(was);
      if (on && !was.has(key)) { now.add(key); fire(...out); } else if (!on) now.delete(key);
      b.edges.set(n.id, now);
    };
    for (const [p, n] of eventNodes('near')) { const d = flat(host.pos('player'), me); edge(n, 'player', d <= setOf(n)('range'), [p, n, { player: 'player', distance: d }]); }
    for (const [p, n] of eventNodes('touched')) for (const o of [{ id: 'player', at: host.pos('player') }].concat(host.creatures())) if (o.id !== self) edge(n, o.id, dist(o.at, me) < 0.9, [p, n, { by: o.id }]);
    for (const [p, n] of eventNodes('detect')) {
      const s = setOf(n), who = s('sees'), foes = String(s('enemies') || '').split(',').map(x => x.trim()).filter(Boolean);
      const them = [{ id: 'player', at: host.pos('player'), kind: 'player' }].concat(host.creatures().filter(o => o.id !== self));
      for (const o of them) {
        const fits = who === 'living' || (who === 'player' ? o.id === 'player' : foes.includes(o.kind) || (o.id === 'player' && foes.includes('player')));
        const d = dist(o.at, me);
        edge(n, o.id, fits && d <= s('range') && host.sees(self, o.at, s('view'), s('range'), s('needs sight')), [p, n, { who: o.id, spot: o.at, distance: d }]);
      }
    }
    for (const [p, n] of eventNodes('light')) { const s = setOf(n); for (const l of host.lights()) edge(n, l.join(), dist(l, me) <= s('range') && host.sees(self, l, s('view'), s('range'), true), [p, n, { spot: l }]); }
    for (const [p, n] of eventNodes('timer')) { const every = Math.max(0.1, setOf(n)('every')), at = b.timers.get(n.id) || 0; if (b.time - at >= every) { b.timers.set(n.id, b.time); fire(p, n, {}); } }
  }

  // A tick: senses, the state, then every run until it waits (at most a few hundred nodes a run, so a loop with no wait
  // cannot hang the game); paused, nothing moves until Step.
  b.tick = dt => {
    if (b.paused) return;
    b.time += dt; b.running.clear();
    for (const [id, log] of b.logs) if (!b.captured || !(byId(id) || {}).capture || !trim(log).length) b.logs.delete(id);
    if (!b.started) { b.started = true; for (const [p, n] of eventNodes('start')) fire(p, n, {}); }
    for (const [p, n] of eventNodes('tick')) fire(p, n, { seconds: dt });
    senses(); stateTick();
    for (const t of b.threads.slice()) { let k = 0; while (!t.done && k++ < 400 && stepRun(t)); if (t.wait && t.cur != null) b.running.add(t.cur); }
    b.threads = b.threads.filter(t => !t.done);
  };
  // One node on the first run that can go, the clock moved a sixtieth of a second when every run is waiting.
  b.step = () => {
    b.running.clear();
    if (!b.started) { b.started = true; for (const [p, n] of eventNodes('start')) fire(p, n, {}); }
    if (!b.state) stateTick();
    const t = b.threads.find(t => !t.done && !t.wait) || b.threads.find(t => !t.done);
    if (!t) { b.time += 1 / 60; senses(); stateTick(); return null; }
    if (t.wait) b.time += 1 / 60;
    stepRun(t); if (t.cur != null) b.running.add(t.cur);
    b.threads = b.threads.filter(t => !t.done);
    return t.cur;
  };
  // How long it can go untouched, by its own clock: none while a run goes, a tick or a sense listens, or a loop is to
  // start again; else until its next wait ends, timer is due or state runs out. An event wakes it sooner (woke).
  const SENSES = ['tick', 'near', 'touched', 'detect', 'light'];
  b.idleFor = () => {
    if (b.paused || !b.started || SENSES.some(k => eventNodes(k).length)) return 0;
    let soon = Infinity;
    for (const t of b.threads) { if (t.done) continue; if (!t.wait || t.until == null) return 0; soon = Math.min(soon, t.until - b.time); }
    const list = states();
    if (list.length) {
      const page = list.find(p => p.name === b.state), head = page && page.nodes.find(n => n.type === 'state');
      if (!page || head && head.set.loop !== false && !b.threads.some(t => t.state === page.name)) return 0;
      if (page !== list[list.length - 1] && b.stateTimer > 0) soon = Math.min(soon, b.stateAt + b.stateTimer - b.time);
    }
    for (const [, n] of eventNodes('timer')) soon = Math.min(soon, Math.max(0.1, setOf(n)('every')) - (b.time - (b.timers.get(n.id) || 0)));
    return Math.max(0, soon);
  };
  b.flags = () => Object.fromEntries([...b.vars].map(([k, v]) => [k, shown(v)]));
  b.nowNode = () => { for (const id of b.running) { const n = byId(id); if (n) return n; } return null; };
  return b;
}

// A node's pins: its own, or the ones its settings and graph give it (a variable's type, a function's inputs).
export function pinsOf(n, graph, page) {
  const def = NODES[n.type]; if (!def) return { ins: [], outs: [] };
  const more = def.pins ? def.pins(n, graph, page) : {};
  return { ins: more.ins || def.ins, outs: more.outs || def.outs };
}
// Whether a wire may join an out of one type to an in of another.
export const fits = (a, b) => (a === 'exec') === (b === 'exec') && (a === b || a === 'any' || b === 'any');

// A new graph: Patrol as its one state with its State node, ready for nodes.
let nextId = 1;
export const newId = g => { let m = 0; for (const p of g.pages || []) for (const n of p.nodes) m = Math.max(m, n.id); return Math.max(m + 1, nextId++); };
export function newGraph(name, kind) {
  return { name, kind: kind || '', vars: [], events: [], pages: [{ kind: 'state', name: 'Patrol', nodes: [{ id: 1, type: 'state', x: 40, y: 60, set: { loop: true, timer: 0, flag: '' } }], wires: [] }] };
}
export function newPage(g, kind, name) {
  const id = newId(g);
  const page = kind === 'state' ? { kind, name, nodes: [{ id, type: 'state', x: 40, y: 60, set: { loop: true, timer: 0, flag: '' } }], wires: [] }
    : { kind, name, ins: [], outs: [], nodes: [{ id, type: 'fnin', x: 40, y: 60, set: {} }, { id: id + 1, type: 'fnout', x: 520, y: 60, set: {} }], wires: [] };
  // A new state goes in above the normal (last) one.
  if (kind === 'state') { const i = g.pages.map(p => p.kind).lastIndexOf('state'); g.pages.splice(Math.max(0, i), 0, page); } else g.pages.push(page);
  return page;
}
export const limbsOf = LIMBS, limbPattern = LIMB_OF;

// ---- checks for the self-test, on a stand-in world: positions that move toward where they are sent ----
function standIn() {
  const at = new Map([['player', [0, 0, 0]]]), goals = new Map(), brains = new Map(), said = [];
  const host = {
    pos: who => at.get(who) || null, go(id, to, speed) { goals.set(id, [to, speed]); }, halt(id) { goals.delete(id); }, face() { w.faced++; }, say(id, t) { said.push(t); },
    place: () => true, clear: () => true, noise(spot, loudness, by) { for (const b of brains.values()) b.event('noise', { spot, loudness, by }); },
    creatures: () => [...at.keys()].filter(k => k !== 'player').map(id => ({ id, kind: 'fox', at: at.get(id) })), kindOf: () => 'fox', brainOf: id => brains.get(id) || null,
    inWater: () => false, sees: () => true, lights: () => [], play() {}, stopLayer() {}, lookAt() {}, setJoint: () => [], override() {}, limbJoints: () => [],
  };
  const run = (secs, dt = 0.1) => { for (let t = 0; t < secs - 1e-9; t += dt) { for (const b of brains.values()) b.tick(dt); for (const [id, [to, sp]] of goals) { const p = at.get(id), d = Math.hypot(to[0] - p[0], to[2] - p[2]), s = Math.min(d, 1.5 * sp * dt); if (d > 1e-6) at.set(id, [p[0] + (to[0] - p[0]) / d * s, p[1], p[2] + (to[2] - p[2]) / d * s]); } } };
  const w = { faced: 0 };
  return Object.assign(w, { at, goals, brains, said, host, run, add(id, place, graph) { at.set(id, place); const b = makeBrain(graph, host, id); brains.set(id, b); return b; } });
}
// The guard (pictured _Check/1846): Patrol waits; a noise heard keeps its spot and enters Investigate, which walks there,
// says so, looks around (a function: two turns with a wait between) and clears its flag.
export function guardGraph(name, kind) {
  return made({ name, kind, vars: [{ name: 'alerted', type: 'yes/no', value: false }, { name: 'lastNoise', type: 'place', value: null }], pages: [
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
