// Portable items share their blank part's casting. Only the removable cartridge
// or the routed face changes. The cached blank is also used by other machines.
import {DETAIL,detailedGrid} from './bench-art.js';

export function mediaGrid(entry,pattern) {
  const grid=detailedGrid(pattern?'circuit_board':'storage_drive').slice();
  const dot=(x,y,z,c)=>{grid[(y*DETAIL+z)*DETAIL+x]=0xff000000|c;};
  if(!pattern) {
    // Ribbed brass caddy with a recessed window. Each lens covers four stacks.
    for(let x=5;x<=19;x++)for(let z=12;z<=22;z++){
      const rim=x===5 || x===19 || z===12 || z===22;
      dot(x,9,z,rim?0xb97c3e:0x243035);
      if(z<19 && x%2===0)dot(x,10,z,x%4?0x885b35:0xf0b467);
      if(z===20 && x%2===1 && x>=7 && x<=17)dot(x,10,z,(x-7)*2<entry.used?0x53ffcf:0x425955);
    }
    for(let x=6;x<16;x++)dot(x,6,25,x<10?0x6affc6:0x25766c);
    return grid;
  }
  // Use the same ordered sites as the programmer. Follow each right-angle
  // copper route before mounting the chips so a new trace can't cover a chip.
  let px=16,py=5;
  for(const [col,row,d] of pattern.traces){
    const x=5+3*col,y=23-3*row;
    const copper=d%2?0xffc760:0xe68a39;
    for(let i=Math.min(px,x);i<=Math.max(px,x);i++)dot(i,py,18,copper);
    for(let j=Math.min(py,y);j<=Math.max(py,y);j++)dot(x,j,18,copper);
    px=x;py=y;
  }
  for(const [col,row,d,k] of pattern.traces){
    const x=5+3*col,y=23-3*row;
    for(let i=-1;i<=1;i++)for(let j=-1;j<=1;j++){
      dot(x+i,y+j,19,i===0 || j===0?0xffd577:0x975328);
      if(i!==-1 && j!==1)dot(x+i,y+j,20,k===1?0x294663:0x24212e);
    }
    dot(x+(d&1),y-(d>>1),21,[0x58ffee,0x9decff,0xe9c25f][k]);
  }
  return grid;
}
