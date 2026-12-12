// Actions by animation name: a clip named word_numOrWord (lay_1, sleep_big) answers the word before its first
// underscore, case-blind; a zone's name lists its words ("Lay, Sleep" takes either).

// A clip's or a name's action word: before the first underscore or space, in lower case.
export const actionWord = name => String(name == null ? '' : name).trim().split(/[_\s]/)[0].toLowerCase();

// A zone's words, from its name split at commas ("Lay, Sleep" is lay and sleep; "Sit 1" is sit).
export const zoneWords = name => String(name == null ? '' : name).split(',').map(actionWord).filter(Boolean);

// The clips answering any of the words.
export const clipsOfWords = (clips, words) => clips.filter(c => c && words.includes(actionWord(c.name)));

// A clip fits a body when every joint it keys is one of the body's (its anchor always fits).
export const clipFits = (clip, joints) => !!clip && Object.keys(clip.keys || {}).every(j => j === 'anchor' || joints.has(j));

// The clip a character plays: one forced by name when it fits its body, else its own of that word; else the one
// picked; else one of its own answering the words, at random.
export function actionClip(own, words, o) {
  const fits = c => clipFits(c, o.joints), same = n => c => c && String(c.name).toLowerCase() === String(n).toLowerCase();
  const one = list => (list.length ? list[Math.min(list.length - 1, Math.floor((o.rand || Math.random)() * list.length))] : null);
  if (o.force) {
    const c = own.find(same(o.force)) || (o.others || []).find(same(o.force));
    if (fits(c)) return c;
    const mine = one(clipsOfWords(own, [actionWord(o.force)]).filter(fits)); if (mine) return mine;
  }
  if (o.pick) { const c = own.find(same(o.pick)); if (fits(c)) return c; }
  return one(clipsOfWords(own, words).filter(fits));
}
