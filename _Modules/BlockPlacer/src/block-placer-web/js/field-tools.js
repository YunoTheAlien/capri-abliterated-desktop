// Original, faceted field tools. Coordinates are in thirty-seconds of a block, with the haft upright.
import * as THREE from './shared/three.module.min.js';

export const HAMMERS = new Set(['cross_peen_hammer','rounding_hammer','sledgehammer','wand']);
export const FIELD_TOOLS = new Set(['pickaxe', 'axe', 'shovel', 'stone_hatchet', 'stone_pick', ...HAMMERS]);
export const fieldAction = name => name === 'stone_hatchet' ? 'axe' : name === 'stone_pick' ? 'pickaxe' : name;
const stone = [0x7c7968,0x9c9986,0xbcb49a,0x8e897b,0x726f65,0x504e46,0x656159,0x8a8777];
const wood = [0x96552b, 0xb57540, 0xa76b38, 0x87502f, 0x8b522f, 0xa56033, 0xc78a52, 0xae7140];
const leather = [0x633b2b, 0x865434, 0x78492e, 0x533527, 0x603824, 0x815234, 0x93613c, 0x70452f];
const iron = [0x70747b, 0xb5b2ad, 0xd7d3c9, 0x9d9c9a, 0x74757a, 0x53545a, 0x67676c, 0x909093];
const edge = [0xb2b0a8, 0xe1e0d6, 0xeae6da, 0xbdbab5, 0x97969a, 0x767780, 0x98999a, 0xc8c6bf];
const socket = [0x646368, 0x929095, 0xbeb9ad, 0x848186, 0x676469, 0x4c4c53, 0x5d5b60, 0x878287];
const models = new Map();
let toolMaterial;
export function fieldToolMaterial() {
  if (toolMaterial) return toolMaterial;
  // Four original material swatches shared by the whole set. Long grain follows the handle.
  const size = 64, pixels = new Uint8Array(size*size*4*4);
  function hash(x,y) {
    const v = Math.imul(x+53,374761393) ^ Math.imul(y+89,668265263);
    return ((Math.imul(v ^ (v >>> 13),1274126177) >>> 16) & 255)/255;
  }
  for (let y=0;y<size;y++) for(let x=0;x<size*4;x++) {
    const kind=Math.floor(x/size), u=x%size, speck=hash(u,y);
    const grain=Math.floor(u+1.4*Math.sin(y*.14+u*.21));
    const flake=hash(Math.floor(u/3)+Math.floor(y/9),Math.floor(y/2));
    let shade;
    if (kind===0) shade=192+39*hash(grain,Math.floor(y/14))+16*speck+(grain%6===0 ? -22 : 0);
    else if(kind===1) shade=188+41*flake+19*speck;
    else if(kind===2) shade=194+43*flake+15*speck+(hash(Math.floor(u/5),y)>.96 ? 9 : 0);
    else shade=224+23*flake+8*speck;
    const i=(y*size*4+x)*4, c=Math.min(255,Math.round(shade));
    pixels[i]=pixels[i+1]=pixels[i+2]=c; pixels[i+3]=255;
  }
  const texture=new THREE.DataTexture(pixels,size*4,size,THREE.RGBAFormat);
  texture.magFilter=THREE.NearestFilter; texture.minFilter=THREE.LinearMipmapLinearFilter;
  texture.generateMipmaps=true; texture.colorSpace=THREE.SRGBColorSpace; texture.needsUpdate=true;
  toolMaterial=new THREE.MeshPhongMaterial({vertexColors:true,map:texture,specular:0x56524c,shininess:19});
  return toolMaterial;
}

// First-person poses pivot at the grip. Each key is [phase, pitch, roll, across, up, forward].
// The work simulation owns damage and drops. These keys only move the held geometry.
const strokes = {
  hammer: { seconds: 0.66, keys: [
    [0,0,0,0,0,0],[0.28,0.48,-0.6,0.016,0.065,-0.016],
    [0.40,0.24,-0.4,-0.02,0.08,0.02],[0.56,-0.68,0.76,-0.169,-0.003,0.13],
    [0.63,-0.53,0.58,-0.143,0.016,0.12],[0.72,-0.6,0.64,-0.131,0,0.1],[1,0,0,0,0,0]
  ] },
  pickaxe: { seconds: 0.62, keys: [[0,0,0,0,0,0],[0.32,0.85,-0.22,0.04,0.055,0],[0.49,-0.88,0.24,-0.105,-0.065,0.11],[0.62,-0.78,0.22,-0.09,-0.06,0.09],[1,0,0,0,0,0]] },
  axe: { seconds: 0.68, keys: [[0,0,0,0,0,0],[0.30,0.53,-0.57,0.055,0.05,0],[0.52,-0.62,0.72,-0.13,-0.035,0.09],[0.68,-0.54,0.64,-0.11,-0.03,0.075],[1,0,0,0,0,0]] },
  shovel: { seconds: 0.78, keys: [[0,0,0,0,0,0],[0.18,0.16,-0.12,0.015,0.02,0],[0.41,-0.76,0.06,-0.05,-0.085,0.13],[0.69,0.28,0.36,-0.075,0.065,0.05],[1,0,0,0,0,0]] }
};
export const strokeDuration = name => strokes[HAMMERS.has(name)?'hammer':fieldAction(name)].seconds;
export function poseFieldTool(grip, name, phase, aspect) {
  const keys = strokes[HAMMERS.has(name)?'hammer':fieldAction(name)].keys, next = keys.findIndex(k => k[0] >= phase);
  const b = keys[next < 0 ? keys.length-1 : next], a = keys[Math.max(0,next-1)];
  const f = a === b ? 0 : (phase-a[0])/(b[0]-a[0]), ease = f*f*(3-2*f);
  const v = i => a[i]+(b[i]-a[i])*ease;
  const digging = name === 'shovel';
  grip.rotation.set(digging ? 0.30-v(1) : -0.16+v(1), -0.35, -0.30+v(2));
  grip.position.set(Math.min(0.30,0.19*aspect)+v(3), (digging ? -0.12 : -0.29)+v(4), -0.65-v(5));
}

export function fieldToolGeometry(name) {
  if (!FIELD_TOOLS.has(name)) return null;
  if (models.has(name)) return models.get(name);
  const positions = [], colours = [], uvs = [], colour = new THREE.Color();
  let swatch = 0;
  function triangle(a, b, c, shade) {
    colour.setHex(shade);
    const ab=b.map((n,i)=>n-a[i]), ac=c.map((n,i)=>n-a[i]);
    const nx=Math.abs(ab[1]*ac[2]-ab[2]*ac[1]), ny=Math.abs(ab[2]*ac[0]-ab[0]*ac[2]), nz=Math.abs(ab[0]*ac[1]-ab[1]*ac[0]);
    for (const [x, y, z] of [a,b,c]) {
      positions.push(x / 32, (y - 16) / 32, z / 32); colours.push(colour.r, colour.g, colour.b);
      uvs.push((64*swatch+32+(nx>nz?z:x)*1.6)/256,(9+(ny>nx && ny>nz?z:y)*1.4)/64);
    }
  }
  // Each section gives its height, centre, half-width and half-depth. The clipped corners form real bevels.
  function loft(sections, palette, across = false) {
    swatch = palette===wood ? 0 : palette===leather ? 1 : palette===edge ? 3 : 2;
    let prev;
    for (const [h, mid, w, d] of sections) {
      const corner = Math.min(w, d) * 0.44;
      const ring = [[-w+corner,d],[w-corner,d],[w,d-corner],[w,-d+corner],[w-corner,-d],[-w+corner,-d],[-w,-d+corner],[-w,d-corner]]
        .map(([u,v]) => across ? [h,mid-u,v] : [mid+u,h,v]);
      if (!prev) for (let i=1;i<7;i++) triangle(ring[0], ring[i+1], ring[i], palette[5]);
      if (prev) for (let i=0;i<8;i++) {
        const j=(i+1)%8;
        triangle(prev[i],prev[j],ring[j],palette[i]); triangle(prev[i],ring[j],ring[i],palette[i]);
      }
      prev = ring;
    }
    for (let i=1;i<7;i++) triangle(prev[0],prev[i],prev[i+1],palette[2]);
  }
  if (name === 'stone_pick' || name === 'stone_hatchet') {
    loft([[1,0,1.3,1.3],[8,-0.4,1.45,1.4],[19,0.3,1.1,1.2],[26,0,1.4,1.3]],wood);
    if (name === 'stone_pick') {
      loft([[-9,20.8,.55,.45],[-6,23,1.4,1.2],[-2,24.7,2.3,2.1],[2,25,2.5,2.3],[5,24,1.9,1.65],[9,21.5,.6,.5]],stone,true);
    } else {
      loft([[-2,24,1.3,1.4],[1,24.4,2.2,2.2],[4.5,23,3.25,2.1],[7,22.5,3.8,1.55],[9,22.6,3.2,.45]],stone,true);
    }
    for (const y of [21.2,23.4,25.5]) loft([[y,0,2,2.3],[y+.8,0,2.15,2.35]],leather);
  } else if (name === 'shovel') {
    loft([[11.8,0,1.4,1.35],[15,0,1.5,1.35],[22,0,1.35,1.2],[24,0,1.35,1.15]], wood);
    // Forged D-grip with clear air through its centre.
    loft([[22,0,1.7,1.55],[24.5,0,1.65,1.4]],socket);
    for (const sign of [-1,1]) loft([[24,0.6*sign,0.7,0.9],[27,2.6*sign,0.66,0.8],[30.6,3*sign,0.65,0.9]],iron);
    loft([[29.7,0,3.5,1.05],[31,0,3.45,1.1]],wood);
    loft([[0,0,0.55,0.5],[1,0,2.5,0.65],[3.2,0,4.25,0.8],[8.5,0,4.8,1.12],[10.1,0,4.3,1.05]],edge);
    loft([[1.9,0,1.0,0.82],[3.9,0,3.35,1.1],[8.8,0,4.05,1.27],[9.7,0,3.8,1.25]],iron);
    loft([[4.2,0,0.5,1.3],[9.5,0,1.5,1.62],[13,0,1.6,1.52]],socket);
    loft([[13.8,0,1.54,1.43],[14.8,0,1.58,1.46]],leather);
    loft([[19,0,1.44,1.35],[20.1,0,1.49,1.4]],leather);
  } else {
    loft([[0,-0.65,1.15,1.2],[1,-0.65,1.7,1.5],[9,-0.35,1.55,1.42],[18,0.2,1.28,1.25],[25,0,1.55,1.45],[28.7,0,1.35,1.35]],wood);
    for (const y of [2.4,7,20.5]) {
      const mid = y < 10 ? -0.45 : 0;
      loft([[y,mid,1.62,1.5],[y+0.35,mid,1.8,1.62],[y+1.15,mid,1.78,1.63],[y+1.38,mid,1.57,1.45]],leather);
    }
    if (HAMMERS.has(name)) {
      const brass=[0xd79940,0xffda77,0xffed96,0xd69b3a,0x9f5621,0x7a3d19,0xa05c2a,0xe6ae4c];
      const metal=name==='wand'?brass:iron, width=name==='sledgehammer'?4:3;
      // The cheek tapers into a narrow peen or a second full striking face.
      const peen=name==='cross_peen_hammer'?0.6:name==='rounding_hammer'?1.75:width;
      loft([[-8,26.8,peen,2.45],[-7.5,26.8,peen+.32,2.7],[-3.8,26.8,2.75,2.55],
        [3.8,26.8,2.75,2.55],[5.8,26.8,2.32,2.3],[6.5,26.8,width,width],[8.3,26.8,width,width]],metal,true);
      loft([[8.3,26.8,width,width],[8.75,26.8,width-.45,width-.45]],edge,true);
      loft([[21.85,0,1.75,1.7],[22.55,0,1.96,1.9],[24.3,0,2.28,2.12]],brass);
      for(const x of [-2.9,2.9])loft([[x-.28,26.8,2.9,2.73],[x+.28,26.8,2.9,2.73]],name==='wand'?socket:brass,true);
    } else if (name === 'pickaxe') {
      for (const sign of [-1,1]) {
        const sections = [[1,26.9,2.1,2.03],[5,26.6,1.82,1.78],[8,25.5,1.5,1.38],[11.1,23.6,1.08,1],[13.8,20.75,0.3,0.36]];
        const side = sections.map(([x,...s])=>[x*sign,...s]); if(sign<0) side.reverse();
        loft(side,iron,true);
      }
    } else {
      loft([[-4.7,26.6,1.52,1.72],[-3.8,26.6,1.85,1.92],[1,26.6,1.68,1.94]],socket,true);
      // Descending beard and swept toe. The lower cutting bevel follows the whole curved edge.
      loft([[1.2,26.5,1.72,1.83],[3.6,26,2.75,1.94],[5,24.7,4.35,1.72],[7.5,24.2,4.9,1.38],[9.8,24.7,4.6,.98],[11.5,26,3.7,.64],[12.4,27.6,2.4,.26]],iron,true);
      loft([[3.8,22.8,.6,1.83],[5,20.1,.92,1.8],[7.5,19.0,1.05,1.45],[9.8,19.9,1.15,1.02],[11.5,22.1,1.05,.66],[12.4,25.1,.8,.31]],edge,true);
    }
    loft([[24.1,0,2.25,1.98],[24.7,0,2.72,2.35],[28.9,0,2.65,2.37],[29.6,0,2.16,2]],socket);
    loft([[29.58,0,1.34,1.16],[30,0,1.2,1.02]],wood);
  }
  const mesh = new THREE.BufferGeometry();
  mesh.setAttribute('position',new THREE.Float32BufferAttribute(positions,3));
  mesh.setAttribute('color',new THREE.Float32BufferAttribute(colours,3));
  mesh.setAttribute('uv',new THREE.Float32BufferAttribute(uvs,2));
  mesh.computeVertexNormals(); models.set(name,mesh); return mesh;
}
