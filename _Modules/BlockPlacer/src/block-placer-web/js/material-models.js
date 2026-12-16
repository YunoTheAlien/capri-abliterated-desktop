// Small cuboids in a 16 x 16 x 16 grid. Lighten pigments by channel to preserve edge highlights.
function tint(colour,factor) {
  let rgb=0;
  for (const shift of [0,8,16]) {
    const c=(colour>>shift)&255;
    const v=factor<=1?c*factor:c+(255-c)*(factor-1);
    rgb|=Math.round(v)<<shift;
  }
  return rgb;
}

// Place the deposits at different heights and widths so the silhouette also identifies the ore.
const inclusions = {
  raw_gold:[[4,6,7,4],[8,9,6,3],[9,6,10,3],[7,3,11,2],[3,3,11,2],[12,3,7,2]],
  raw_copper:[[3,5,6,4],[6,7,7,5],[10,5,8,3],[8,4,11,3],[3,2,11,3]],
  raw_iron:[[3,6,6,5],[8,6,6,5],[5,4,10,4],[10,3,11,3]],
  raw_silver:[[5,6,6,4],[8,8,6,5],[7,4,10,3],[4,3,11,3]],
  raw_tin:[[4,6,7,4],[9,5,8,3],[6,4,10,3],[10,2,9,3]],
  raw_hematite:[[4,5,6,5],[8,7,6,4],[7,3,10,5],[3,3,10,3]],
  raw_galena:[[4,6,6,6],[9,4,9,5],[4,3,10,3]],
  raw_pyrite:[[3,5,7,5],[8,7,6,6],[6,3,10,4],[11,3,9,3]]
};
export function drawMaterial({id,shape,colour:c},put,lump) {
  const dark=tint(c,.58), mid=tint(c,.8), light=tint(c,1.36), edge=tint(c,1.74);
  const box=(x,y,z,w,h,d,col)=>{
    for(let i=x;i<x+w;i++) for(let j=y;j<y+h;j++) for(let k=z;k<z+d;k++) put(i,j,k,col);
  };
  const crystal=(x,y,z,r,h,tone)=>{
    for(let dy=0;dy<h;dy++) {
      const w=Math.min(r,h-dy-1);
      for(let a=-w;a<=w;a++) for(let b=-w;b<=w;b++) {
        if(Math.abs(a)+Math.abs(b)>w+Math.floor(w*.5)) continue;
        const lit=dy===h-1?1.85:dy>=h-r-1?(a<=0?1.5:1.18):
          b===w && a===-1?1.45:a>0?.73:b>0?1:.58;
        put(x+a,y+dy,z+b,tint(tone,lit));
      }
    }
  };
  switch (shape) {
    case 'crystal':
      crystal(8,1,6,3,14,c);
      crystal(4,1,9,2,9,mid);
      crystal(11,1,9,2,10,c);
      crystal(7,1,11,2,6,c);
      break;
    case 'gem':
      for(let y=1;y<=11;y++) {
        const r=Math.min(y,6,14-y);
        for(let x=-r;x<=r;x++) for(let z=-r;z<=r;z++) {
          if(Math.abs(x)+Math.abs(z)>r+Math.floor(r*.45)) continue;
          const col=y>=9?(x<-1?edge:light):y===8?c:y===7?mid:
            x<0 && z>1?c:x>1?dark:mid;
          put(x+8,y,z+8,col);
        }
      }
      box(6,9,12,2,2,1,edge);
      break;
    case 'ore':
    case 'coal': {
      const coal=shape==='coal';
      const base=coal?c:id==='raw_gold'?0x514d50:id==='raw_copper'?0x527565:0x726965;
      lump(8,5,7,6,4.6,5,base,.045);
      lump(5,4,10,3.4,3.2,3.5,tint(base,.8),.035);
      lump(11.5,3,9,3.2,2.8,3.7,tint(base,.74),.04);
      const nodes=inclusions[id] || [[5,7,6,5],[8,5,9,4],[3,4,9,3],[10,3,7,4],[5,2,11,3]];
      for(const [x,y,z,w] of nodes) {
        box(x,y,z,w,w-1,3,mid);
        box(x,y+1,z+1,w-1,w-1,3,c);
        box(x,y+w-1,z+1,w-1,1,2,coal?0x555b6b:light);
        put(x,y+w-1,z+3,coal?0x737b8d:edge);
      }
      break;
    }
    case 'ingot':
    case 'brick':
      box(1,2,4,14,5,8,mid);
      box(1,3,4,13,4,8,c);
      box(2,7,5,12,1,6,light);
      if(shape==='ingot') {
        box(2,6,11,12,1,1,edge);
        box(1,3,11,13,1,1,dark);
        box(4,4,11,2,2,1,light);
      } else {
        box(3,7,7,3,1,2,dark); box(8,7,7,3,1,2,dark);
        box(11,4,11,2,1,1,mid);
      }
      break;
    case 'nugget':
      lump(8,5,8,5,3.5,4.5,c,.045);
      box(5,7,7,4,2,3,light); box(6,7,10,2,1,1,edge);
      break;
    case 'shard':
      for(let i=0;i<12;i++) {
        const x=4+Math.floor(i/3),w=Math.min(5,12-i);
        box(x,i+1,6,w,1,3,i>9?light:mid);
        box(x,i+1,9,w,1,1,c);
        put(x,i+1,9,edge);
      }
      for(let i=0;i<6;i++) box(7+i,1+i,10,Math.min(3,6-i),1,2,i===5?edge:mid);
      break;
    case 'ball':
      lump(8,7,8,6.6,6.6,6.6,c,.015);
      lump(10,5,11,3.5,3,2.6,0xb4d6f2,.016);
      break;
    case 'pebbles':
    case 'moss':
      for(const [x,y,z] of [[5,2,5],[10,2,5],[3,2,9],[8,2,9],[13,2,9],[10,2,13],[5,2,13],[6,5,8],[10,5,8],[8,5,11],[8,7,8]]) {
        if(shape==='moss') box(x-2,y-1,z-2,4,2,4,0x56452a);
        lump(x,y,z,2.3,1.6,2.2,y>3?c:mid,.065);
      }
      break;
    case 'flower':
      box(7,0,7,2,10,2,0x548435); box(4,4,7,4,2,2,0x85ab3b); box(9,6,7,3,2,2,0x72a138);
      for(const [x,y] of [[4,9],[9,9],[7,12],[7,7]])box(x,y,7,3,3,2,0xfff2d2);
      box(7,10,8,3,3,2,c);
      break;
    case 'wheat':
      for(const [x,z,h,lean] of [[7,6,15,0],[5,8,13,-1],[10,8,14,1],[8,10,12,0]]) {
        for(let y=1;y<h;y++) {
          const a=x+lean*Math.floor(y/5);
          box(a,y,z,1,1,2,y===h-1?edge:c);
          if(y>h-8 && y<h-1) box(a+(y%2?-1:0),y,z,2,1,2,y%2?light:mid);
        }
      }
      box(4,3,6,8,2,6,0x8a542b);box(7,3,12,2,2,1,0xc4853e);
      break;
    case 'fruit':
      lump(8,6,8,4.5,5.5,4,c,.04);
      box(7,11,7,2,2,2,0x6f832b);
      box(9,11,7,3,1,2,0x9dab32);box(5,7,11,2,2,1,light);
      break;
    case 'shell':
      lump(8,3,8,6,3,5,c,.035);
      for(let i=0;i<5;i++) box(3+i*2,3,5+i%2,1,3,6,light);
      box(6,2,11,4,2,3,mid);
      break;
    case 'worm':
      for(let i=0;i<12;i++) {
        const y=2+Math.round(2*Math.sin(i*.7)), z=7+Math.round(2*Math.cos(i*.7));
        box(i+2,y,z,2,3,3,i===8||i===9?dark:c); box(i+2,y+2,z,1,1,2,light);
      }
      break;
    case 'coral':
      box(6,1,6,4,10,4,c);
      for (const [x,y,z] of [[3,4,7],[10,6,6],[6,3,10]]) {
        box(x,y,z,4,2,3,mid);box(x,y+2,z,3,4,3,c);box(x,y+6,z,3,1,3,light);
      }
      break;
    default: throw Error('Unknown harvest shape '+shape);
  }
}
