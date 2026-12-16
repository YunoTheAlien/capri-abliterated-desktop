// One 16-cubed model supplies the inventory portrait, held object and loose drop.
import { materials } from './harvest-materials.js';
import { MILL_ITEMS, drawMill } from './mill-models.js';
import { drawMaterial } from './material-models.js';
const N = 16, idx = (x, y, z) => (y * N + z) * N + x, argb = c => (0xff000000 | c) >>> 0;
// A steady speckle so each bit of one colour differs a little, the same every time.
const speck = (x, y, z) => ((x * 73856093) ^ (y * 19349663) ^ (z * 83492791)) >>> 0;
function shade(c, x, y, z, by) {
  const k = 1 + ((speck(x, y, z) % 9) - 4) * by;
  return [16, 8, 0].reduce((v, s) => v | Math.max(0, Math.min(255, Math.round((c >> s & 255) * k))) << s, 0);
}
export const PART_ITEMS = {
  ...materials, ...MILL_ITEMS,
  rocks: {label:'Rocks'}, stick: {label:'Stick'}, seeds: {label:'Seeds'}, leaf_litter: {label:'Leaf litter'},
  bark: {label:'Bark'}, fibre: {label:'Fibre'}, flint: {label:'Flint'}, wool: {label:'Wool'},
  garden_shears: {label:'Clippers'}
};
export function partGrid(name,layer='all') {
  const g = new Uint32Array(N * N * N), put = (x, y, z, c) => { if (x >= 0 && y >= 0 && z >= 0 && x < N && y < N && z < N) g[idx(x, y, z)] = argb(c); };
  const lump = (cx, cy, cz, rx, ry, rz, c, by) => {
    for (let y = 0; y < N; y++) for (let z = 0; z < N; z++) for (let x = 0; x < N; x++)
      if (((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 + ((z + 0.5 - cz) / rz) ** 2 <= 1) put(x, y, z, shade(c, x, y, z, by));
  };
  if (MILL_ITEMS[name]) drawMill(name,put,layer);
  else if (materials[name]) drawMaterial(materials[name],put,lump);
  else if (name === 'rocks') {
    lump(5, 2.5, 8.5, 3.8, 2.6, 3.6, 0x8a8a8c, 0.05); lump(11, 2, 6, 3.2, 2.1, 3, 0x76777a, 0.05);
    lump(10, 2, 12, 2.9, 2, 2.8, 0x9a9890, 0.05); lump(7.5, 5, 8, 2.6, 2.1, 2.6, 0x828286, 0.05);
  } else if (name === 'stick') {
    for (let i=0;i<12;i++) for (let d=0;d<3;d++) for (let w=0;w<2;w++) {
      const x=2+Math.floor(i*.76)+d, z=7+w+Math.floor(i/6);
      put(x,1+i,z,shade(i===11?0xe3ad65:d===2?0x804328:0xb67139,x,i,z,.04));
    }
    for(let i=0;i<5;i++) for(let d=0;d<2;d++) put(7-i,6+d+Math.floor(i*.6),9,0x986033);
  } else if (name === 'bark') {
    for(let i=0;i<3;i++) for(let x=0;x<5;x++) for(let z=0;z<10-i;z++) {
      const y=i*2+(x===0 || x===4?1:0), u=x+2+i*3, v=z+2+i;
      put(u,y,v,shade(0xe19952,u,y,v,.04));
      put(u,y+1,v,shade([0x874423,0xad6232,0x643421,0x98512c,0x73391e][x],u,y,v,.05));
    }
  } else if (name === 'fibre') {
    for(let i=0;i<12;i++) for(let d=0;d<6;d++) for(let z=0;z<4;z++) {
      const band=i===5||i===6, x=3+d+Math.floor(i/3);
      if(i===11 && d%2) continue;
      put(x,i+1,6+z,band?0x925327:shade(d%2?0xd6bc70:0xb9994c,x,i,z,.04));
    }
  } else if (name === 'wool') {
    for (const [x,y,z] of [[5,3,6],[10,3,6],[6,3,10],[11,3,10],[8,6,8],[6,6,6]])
      lump(x,y,z,3.7,3.4,3.8,0xeadbc6,.025);
  } else if (name === 'flint') {
    for(let y=0;y<11;y++) for(let x=-4;x<=4;x++) for(let z=-2;z<=2;z++) {
      if(Math.abs(x)+Math.abs(z)*.8>5-y*.43) continue;
      put(8+x,y+1,8+z,shade(z===2?0x586278:x<0?0x98a5b0:0x424955,x,y,z,.04));
    }
  } else if (name === 'garden_shears') {
    // Crossed wooden grips, binding and two chipped stone edges.
    for(const side of [-1,1]) for(let i=0;i<14;i++) {
      const x=7+side*Math.round((i-6)*.54), z=side<0?8:7;
      for(let d=0;d<(i===13?1:3);d++) for(let j=0;j<2;j++)
        put(x+d,i+1,z+j,i<6?(d===1?0xce8042:0x874326):d===1-side?0xe2e6da:0x758396);
    }
    lump(8.5,7,8.5,2.5,2,2.5,0xc39754,.035);
  } else if (name === 'seeds') {
    const grains = [[4, 0, 5], [8, 0, 4], [11, 0, 7], [5, 0, 10], [9, 0, 11], [7, 0, 7], [6, 2, 6], [9, 2, 8], [7, 2, 9], [8, 4, 7]];
    grains.forEach(([x, y, z], i) => { const c = i % 3 ? 0xd8b86a : 0xb98d42; for (let dx = 0; dx < 3; dx++) for (let dy = 0; dy < 2; dy++) for (let dz = 0; dz < 2; dz++) put(x + dx, y + dy, z + dz, shade(c, x + dx, y + dy, z + dz, 0.04)); });
  } else if (name === 'leaf_litter') {
    // Offset ridges and raised tips separate the overlapping leaves at hotbar size.
    const fallen = [[5,0,5,.45,0x99501d],[10,0,5,-.7,0x969637],[11,0,10,1.2,0x963f1c],
      [6,0,11,-1,0xb77d22],[5,2,8,1.15,0xb4571c],[10,2,9,-.45,0x808830],[8,4,7,.65,0xe08e24]];
    for (const [cx, y, cz, a, c] of fallen) for (let z = 0; z < N; z++) for (let x = 0; x < N; x++) {
      const dx = x + 0.5 - cx, dz = z + 0.5 - cz, u = dx * Math.cos(a) + dz * Math.sin(a), v = dz * Math.cos(a) - dx * Math.sin(a);
      if (Math.abs(u)+1.55*Math.abs(v)>4.2) continue;
      const h=y+(Math.abs(u)>2.5?1:0);
      put(x,h,z,shade(c,x,h,z,.04));
      if (Math.abs(v)<.65) put(x,h+1,z,shade(c+0x150b03,x,h,z,.02));
    }
  } else return null;
  return g;
}

// A picture's colours are screen colours; a mesh's are the renderer's own linear ones, so each is turned back, or the
// drop draws lighter than the bits it came from.
const linear = c => (c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4));

// A picture made thick, the way block games make held items from flat pictures: each solid pixel a thin box, its
// front and back the pixel's colour, its sides only where the next pixel is clear. Positions, normals and colours to
// build a mesh from, size wide and depth deep, centred.
export function thickPicture(px, w, h, size, depth) {
  const pos = [], nor = [], col = [], s = size / Math.max(w, h), solid = (x, y) => x >= 0 && y >= 0 && x < w && y < h && px[(y * w + x) * 4 + 3] > 127;
  const quad = (a, b, c, d, n, rgb) => { for (const p of [a, b, c, a, c, d]) { pos.push(...p); nor.push(...n); col.push(...rgb); } };
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    if (!solid(x, y)) continue;
    const i = (y * w + x) * 4, rgb = [linear(px[i] / 255), linear(px[i + 1] / 255), linear(px[i + 2] / 255)];
    const x0 = (x - w / 2) * s, x1 = x0 + s, y1 = (h / 2 - y) * s, y0 = y1 - s, f = depth / 2, b = -depth / 2;
    quad([x0, y0, f], [x1, y0, f], [x1, y1, f], [x0, y1, f], [0, 0, 1], rgb);
    quad([x1, y0, b], [x0, y0, b], [x0, y1, b], [x1, y1, b], [0, 0, -1], rgb);
    const edge = rgb.map(v => v * 0.8);
    if (!solid(x - 1, y)) quad([x0, y0, b], [x0, y0, f], [x0, y1, f], [x0, y1, b], [-1, 0, 0], edge);
    if (!solid(x + 1, y)) quad([x1, y0, f], [x1, y0, b], [x1, y1, b], [x1, y1, f], [1, 0, 0], edge);
    if (!solid(x, y - 1)) quad([x0, y1, f], [x1, y1, f], [x1, y1, b], [x0, y1, b], [0, 1, 0], edge);
    if (!solid(x, y + 1)) quad([x0, y0, b], [x1, y0, b], [x1, y0, f], [x0, y0, f], [0, -1, 0], edge);
  }
  return { pos, nor, col };
}

// For the self-test: each part has bits; a picture made thick keeps its solid pixels and closes its edges.
export function partChecks() {
  const wrong = [];
  for (const name of Object.keys(PART_ITEMS)) { const g = partGrid(name); if (!g || !g.some(v => v)) wrong.push(name + ' has no bits'); }
  const px = new Uint8ClampedArray(3 * 2 * 4);
  for (const [x, y] of [[0, 0], [1, 0], [1, 1]]) px[(y * 3 + x) * 4 + 3] = 255;
  const t = thickPicture(px, 3, 2, 3, 0.5), quads = t.pos.length / 18;
  if (quads !== 3 * 2 + 8) wrong.push('a thick L of three pixels has ' + quads + ' faces, not 14');
  px[0] = 188; const mid = thickPicture(px, 3, 2, 3, 0.5).col[0];
  if (Math.abs(mid - 0.5) > 0.01) wrong.push('a thick picture keeps screen colours, ' + mid.toFixed(3) + ' for 188');
  return wrong;
}
