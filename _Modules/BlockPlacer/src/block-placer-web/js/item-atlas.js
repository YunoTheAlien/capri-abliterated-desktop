// One shared loader for the item atlases (tools/pack-item-atlases.py): a sheet loads on its first request, each cell
// is cut once into a small picture and reused, nothing runs per frame or per redraw.
import { ATLAS, RESOURCE_IDS } from './item-atlas-index.js';
export { ATLAS, RESOURCE_IDS };
const sheets = new Map(), cells = new Map(), ready = new Map();
const urlOf = path => (window.placerFaces ? window.placerFaces[path] : 'textures/' + path);
function sheet(path) {
  if (!sheets.has(path)) sheets.set(path, new Promise((ok, no) => { const im = new Image(); im.onload = () => ok(im); im.onerror = no; im.src = urlOf(path); }));
  return sheets.get(path);
}
// A cell's picture as a data URL, by sheet name (as 'tools/iron') and cell name; null when either is unknown.
export function atlasIcon(name, cell) {
  const key = name + '#' + cell;
  if (cells.has(key)) return cells.get(key);
  const spec = ATLAS[name], i = spec ? spec[1].indexOf(cell) : -1, path = 'items/' + name + '.png', size = spec && spec[0];
  const made = i < 0 || !urlOf(path) ? Promise.resolve(null) : sheet(path).then(im => {
    const c = document.createElement('canvas'); c.width = c.height = size;
    c.getContext('2d').drawImage(im, (i % 3) * size, Math.floor(i / 3) * size, size, size, 0, 0, size, size);
    const url = c.toDataURL(); ready.set(key, url); return url;
  }).catch(() => null);
  cells.set(key, made);
  return made;
}
// The sheet holding a food, resource or utility item by its stable id, as 'food/vegetables', or null.
export function atlasSheetOf(id) {
  for (const name in ATLAS) if ((name.startsWith('food/') || name.startsWith('resources/') || name.startsWith('tools/')) && ATLAS[name][1].includes(id)) return name;
  return null;
}
// An interface picture as an img tag: drawn at once when its cell is already cut, otherwise filled by atlasFill.
export function atlasImg(name, cell, cls) {
  const url = ready.get(name + '#' + cell);
  return '<img class="gi' + (cls ? ' ' + cls : '') + '" alt="" data-atlas="' + name + '#' + cell + '"' + (url ? ' src="' + url + '"' : '') + '>';
}
// Fills every [data-atlas] picture under root still waiting for its cell: an img's source, anything else's background.
export function atlasFill(root) {
  for (const el of root.querySelectorAll('[data-atlas]')) {
    if (el.tagName === 'IMG' && el.getAttribute('src')) continue;
    const [name, cell] = el.dataset.atlas.split('#');
    atlasIcon(name, cell).then(url => { if (!url) return; if (el.tagName === 'IMG') el.src = url; else el.style.backgroundImage = 'url(' + url + ')'; });
  }
}
// A cell's picture now when it is already cut, else null; the first ask starts its sheet and calls then once it is.
export function atlasNow(name, cell, then) {
  const url = ready.get(name + '#' + cell); if (url) return url;
  atlasIcon(name, cell).then(u => { if (u && then) then(u); });
  return null;
}
