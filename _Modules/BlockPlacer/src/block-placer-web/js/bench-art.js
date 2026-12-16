// Workshop fixtures occupy one cell. The drawing grid is twice the editable world's resolution.
import {computerModels,hardware} from './computer-art.js';
export const DETAIL = 32;
export const furniture = name => name==='table' || name==='oven';
const black=0x251e1b, coal=0x2c2b31, shadow=0x373339, iron=0x53525b, pewter=0x89878a, edge=0xbebbb1,
      shine=0xe8ddbd, brass=0xd08e3e, gold=0xffcb6c, bronze=0x915328, copper=0xcb6635,
      walnut=0x54311d, dark=0x382119, oak=0x925128, pine=0xb47639, honey=0xe2a65a, leather=0x714023;
const shade=(c,n)=>[16,8,0].reduce((v,s)=>v|(Math.max(0,Math.min(255,((c>>s)&255)+n))<<s),0);
const index=(x,y,z)=>(y*DETAIL+z)*DETAIL+x;
function drawing(grid) {
  const dot=(x,y,z,c)=>{
    if(x>=0 && x<32 && y>=0 && y<32 && z>=0 && z<32) grid[index(x,y,z)]=c ? c|0xff000000 : 0;
  };
  const box=(x,y,z,w,h,d,c)=>{
    for(let j=0;j<h;j++)for(let k=0;k<d;k++)for(let i=0;i<w;i++)dot(x+i,y+j,z+k,c);
  };
  // Long streaks go with the grain. Repeated colours let the chunk mesher merge the broad faces.
  function wood(x,y,z,w,h,d,c) {
    const upright=h>w && h>d, depth=d>w && !upright;
    for(let j=0;j<h;j++)for(let k=0;k<d;k++)for(let i=0;i<w;i++) {
      const along=upright?j:depth?k:i, cross=upright?i+k:j+(depth?i:k);
      const a=cross*17+x*7+y*3+z*11, b=Math.floor((along+a%7)/7);
      const streak=((a*71+b*13)%29);
      const t=streak<3?-16:streak<6?15:(a%3-1)*5;
      dot(x+i,y+j,z+k,shade(c,t+(j===0?-12:j===h-1?9:0)));
    }
  }
  function bar(x,y,z,w,h,d,c=iron) {
    box(x,y,z,w,h,d,c);
    if(h>=3) {box(x,y,z,w,1,d,shade(c,-25));box(x,y+h-1,z,w,1,d,shade(c,32));}
    // Short pairs of darker scale and rubbed highlights on large cast surfaces.
    for(let k=1;k<d-1;k+=2)for(let i=1;i<w-2;i+=3){
      const seed=17*i+37*k+23*x+7*y+13*z;
      if(seed%5<2)box(x+i,y+h-1,z+k,2,1,1,shade(c,(h>=3?32:0)+(seed%2?12:-13)));
      if(h>3 && seed%7===0)box(x+i,y+1+seed%(h-2),z+d-1,2,1,1,shade(c,12));
    }
    if(w>=4 && h>=2)box(x,y+h-1,z+d-1,w,1,1,shade(c,56));
  }
  function bolt(x,y,z,c=brass) {
    box(x,y,z,2,2,1,c);dot(x,y+1,z,shade(c,47));dot(x+1,y,z,shade(c,-36));
  }
  // A circular band or plate, viewed either from the front or above.
  function ring(x,y,z,r,inner,thick,c,flat=false) {
    for(let i=-r;i<r;i++)for(let j=-r;j<r;j++){
      const rr=Math.hypot(i+.5,j+.5);
      if(rr>=r || rr<inner)continue;
      const tone=shade(c,rr>r-.8?20:rr<inner+.8?-24:0);
      if(flat) box(x+i,y,z+j,1,thick,1,tone);
      else box(x+i,y+j,z,1,1,thick,tone);
    }
  }
  function board(x,y,z,w,h,d) {
    const ink=0x17526a, line=0x8ec8c6;
    box(x,y,z,w,h,d,ink);
    for(let i=2;i<w-1;i+=3)box(x+i,y+h-1,z+1,1,1,d-2,0x33768c);
    for(let i=1;i<d-1;i+=3)box(x+1,y+h-1,z+i,w-2,1,1,0x407e92);
    box(x+2,y+h-1,z+2,w-4,1,1,line);box(x+2,y+h-1,z+d-3,w-4,1,1,line);
    box(x+2,y+h-1,z+3,1,1,d-6,line);box(x+w-3,y+h-1,z+3,1,1,d-6,line);
    for(const a of [x,x+w-1]) {box(a,y,z,1,h+1,d,0xe2c78b);dot(a,y+h,z+d-1,bronze);}
  }
  return {dot,box,wood,bar,bolt,ring,board};
}

function bench({dot,box,wood,bar,bolt,board}) {
  // Trestles, pegged joints, stretchers and a low rack of stock.
  for(const x of [2,25]) {
    for(const z of [6,21]){
      wood(x,0,z,5,22,5,oak);
      bar(x-1,1,z-1,7,3,7,shadow);
      box(x,0,z,5,1,5,dark);
      bolt(x+1,2,z+6,pewter);
      for(let s=0;s<5;s++)wood(x+(x<10?4+s:-1-s),14+s,z+1,2,4,3,leather);
    }
    wood(x,5,10,5,3,12,walnut);
    wood(x-1,18,5,7,4,22,walnut);
  }
  for(const z of [7,22]) {
    wood(5,5,z,22,3,3,leather);
    wood(2,18,z,28,4,3,oak);
  }
  for(let i=0;i<4;i++)wood(5,8,8+i*4,22,1,3,i%2?pine:oak);
  for(let i=0;i<3;i++) {
    wood(8+i*4,9,11-i,3,2,12+i,shade(pine,i*10));
    box(8+i*4,10,22,3,1,1,honey);
  }
  // A dark line below the slab and four boards with alternating cut ends.
  box(0,21,4,32,2,24,walnut);
  for(let i=0;i<4;i++){
    const z=4+i*6;
    wood(0,22,z,32,4,6,[oak,pine,0xa96130,0xc58040][i]);
    if(i)box(0,25,z,32,1,1,0x7d4426);
    box(0,22,z,1,3,1,walnut);
    box(31,22,z,1,3,1,walnut);
    for(const x of [2,29])dot(x,25,z+3,shadow);
  }
  box(1,25,27,30,1,1,honey);
  for(const x of [1,27]){
    bar(x,18,25,4,5,2,iron);box(x,22,27,4,4,1,shadow);box(x,25,23,4,1,5,iron);
    bolt(x+1,23,28,pewter);bolt(x+1,19,27,brass);
  }
  // A drawer, iron pull and tools hung from the apron.
  wood(8,17,22,10,5,5,walnut);wood(9,18,27,8,3,1,oak);
  box(11,19,28,4,1,1,brass);dot(11,19,28,gold);
  for(const [x,len] of [[5,8],[7,6]]) {
    box(x,20-len,27,1,len,1,edge);box(x,17,27,1,4,1,bronze);dot(x,20,27,honey);
    dot(x,16,27,brass);
  }
  // Screw vice over the front edge. The sliding handle extends below the slab.
  bar(20,23,24,7,4,5,shadow);bar(19,26,22,9,4,2,iron);bar(19,26,27,9,4,3,iron);
  box(19,29,23,9,1,1,edge);box(19,29,27,9,1,1,edge);
  bar(21,20,28,5,7,2,iron);bar(22,21,30,3,3,1,brass);
  box(23,16,31,1,10,1,edge);box(22,16,31,3,1,1,shadow);box(22,25,31,3,1,1,shadow);
  // A partly unrolled design, try square, tool caddy and wooden mallet.
  board(3,26,12,13,1,11);
  box(17,26,15,1,1,7,edge);box(17,26,15,6,1,1,iron);
  wood(2,26,5,13,2,5,leather);box(3,27,6,11,1,3,dark);
  for(const [x,h] of [[4,4],[7,3],[11,4]]){
    box(x,28,7,2,h,1,x===7?brass:pewter);dot(x,27+h,7,shine);
  }
  wood(18,26,8,11,2,2,oak);bar(24,26,6,4,4,7,walnut);
  box(24,29,7,4,1,1,honey);box(24,29,11,4,1,1,brass);
}

// A pegged board chest, bound with bark or fibre. The latch and grips
// can be made in the first workshop before any metal has been smelted.
function woodChest({box,wood,bolt}){
  for(const x of [3,24])for(const z of [5,22])wood(x,0,z,5,3,5,dark);
  wood(2,2,4,28,3,24,walnut);
  box(3,5,5,26,13,22,dark);
  for(let i=0;i<3;i++){
    const c=[oak,0xa9612b,0x995327][i],y=5+4*i;
    for(const z of [4,26])wood(3,y,z,26,4,2,c);
    for(const x of [2,28])wood(x,y,6,2,4,20,c);
  }
  // Layer the lid over its dark seam. A raised centre follows the grain.
  wood(2,18,4,28,3,24,leather);
  for(let i=0;i<6;i++){
    const h=[1,2,3,3,2,1][i];
    wood(3,21,4+i*4,26,h,4,i%2?pine:0xbb7134);
  }
  for(const x of [5,24]){
    for(const z of [3,28]){
      wood(x,3,z,3,14,1,dark);
      wood(x,18,z,3,4,1,walnut);
      for(const y of [5,13,19])bolt(x,y,z===28?29:2,honey);
    }
    for(let i=0;i<6;i++)wood(x,21,4+i*4,3,[2,3,4,4,3,2][i],4,walnut);
  }
  for(const x of [1,30]){
    wood(x,8,11,1,6,10,walnut);
    for(const z of [11,19])wood(x===1?0:30,9,z,2,4,2,pine);
    wood(x===1?0:31,9,12,1,2,8,honey);
  }
  wood(12,13,28,8,4,1,walnut);
  wood(14,12,29,4,9,1,pine);
  box(15,14,30,2,3,1,black);
  wood(13,14,30,6,2,1,honey);
  bolt(15,18,30,honey);
}

function stove({dot,box,bar,bolt,ring}) {
  // Recess the firebox and lay the masonry around it.
  const slate=[0x635950,0x71675e,0x776c60,0x645b55,0x827767];
  box(1,0,2,30,27,26,0x433936);
  for(let row=0;row<5;row++){
    const y=1+row*5;
    for(let i=-1;i<4;i++) {
      const left=i*8+(row%2)*4,x=Math.max(0,left),w=Math.min(left+8,32)-x;
      if(w>0)bar(x,y,1,w,5,28,slate[(row+5+i)%5]);
    }
    for(let i=0;i<4;i++)for(const x of [0,31])
      bar(x,y,2+i*7,1,5,6,slate[(row+i+2)%5]);
  }
  bar(0,0,0,32,3,31,shadow);
  for(let j=0;j<14;j++){
    const inset=Math.max(0,j-8),x=7+inset;
    box(x,j+6,18,32-2*x,1,14,0);box(x,j+6,17,32-2*x,1,1,black);
    for(const a of [x-2,32-x])box(a,j+6,28,2,1,2,0x9e8262);
  }
  for(let x=8;x<24;x++){
    const h=2+((x*13)%5);
    box(x,6,20,1,h,3,0xa33317);box(x,6,23,1,h-1,1,0xf57821);
    dot(x,6+(x%2),24,0xffd76a);
  }
  for(let x=8;x<=23;x+=3)bar(x,5,28,1,6,2,shadow);
  bar(5,4,29,22,2,2,shadow);bar(6,10,29,20,1,1,iron);
  bar(1,26,1,30,2,29,iron);bar(2,28,2,28,1,26,coal);
  for(const x of [9,23]){ring(x,29,15,6,0,1,shadow,true);ring(x,30,15,5,4,1,pewter,true);}
  bar(4,20,29,24,5,1,shadow);
  for(let x=7;x<26;x+=3)box(x,21,30,1,3,1,black);
  for(const x of [2,28])bolt(x,21,30,brass);
}

function hearth({box,ring,bar,bolt,dot}) {
  // Fire bricks, four legs, a terracotta pot and a lipped rim.
  ring(16,0,16,14,0,2,0x5c4741,true);ring(16,2,16,13,10,3,0x8e5740,true);
  ring(16,2,16,10,0,1,0xd2471c,true);
  for(let x=7;x<25;x+=3)box(x,3,10,2,1,12,x%2?0xf38225:coal);
  for(const x of [6,23])for(const z of [7,22])bar(x,2,z,3,9,3,shadow);
  for(let y=7;y<28;y++) {
    const r=y<12?8+Math.floor((y-7)/2):y<18?11:y<25?12:13;
    const band=y===12 || y===13 || y===22 || y===23;
    const c=band?shadow:y===27?0xe69c67:y>=25?0xc07349:shade(0xa34d30,(y%5-2)*6);
    ring(16,y,16,band?r+1:r,y<10?0:r-2,1,c,true);
  }
  ring(16,21,16,10,0,1,0xf06326,true);
  for(const [x,z] of [[14,14],[20,17],[9,19],[16,22]])box(x,21,z,3,1,1,0xffca5f);
  for(const x of [0,27]) {
    bar(x,19,11,5,4,10,iron);box(x+1,18,13,2,6,6,0);
    bolt(x+1,20,21);
  }
  for(const x of [12,18])bolt(x,22,28);
  for(let z=27;z<32;z++)box(14,25,z,4,1,1,0xdf8653);
  for(const x of [13,18])box(x,26,27,1,2,5,0xc07349);
  dot(14,25,31,0xffbb7a);
}
// The 16 by 14 working face stops before the square hole. The horn is outside this rectangle.
export const ANVIL_FACE=Object.freeze({x:10,z:9,width:16,depth:14});
function forge(p,trip,layer) {
  const {box,wood,bar,bolt,dot}=p;
  const height=trip?0:4;
  if(layer!=='rotor'){
    const y=8+height;
    for(let i=0;i<4;i++)wood(4,0,6+i*5,24,y,5,i%2?oak:leather);
    for(const h of [1,y-3]){
      bar(3,h,5,26,2,22,shadow);
      for(const x of [5,12,18,25])bolt(x,h,27,pewter);
    }
    // Four feet, a waisted web, tapered horn and an open square hole in the heel.
    bar(7,y,8,20,2,16,iron);
    for(const x of [6,22])for(const z of [6,19])bar(x,y,z,6,2,7,iron);
    for(let i=0;i<3;i++)bar(8+i*2,y+2+i,9+i,18-4*i,1,14-2*i,shade(iron,14-9*i));
    bar(13,y+4,12,9,4,8,iron);
    for(let i=0;i<3;i++)bar(12-i,y+7+i,11-i,11+3*i,1,10+i*2,shade(iron,i*5-8));
    bar(10,y+10,9,21,3,14,iron);
    bar(ANVIL_FACE.x,y+13,ANVIL_FACE.z,22,1,ANVIL_FACE.depth,pewter);
    box(10,y+13,22,22,1,1,edge);box(10,y+13,9,22,1,1,edge);
    box(26,y+9,14,3,5,3,0);
    for(let i=0;i<10;i++) {
      const a=Math.floor(i*.51),h=1+Math.floor(i*.55);
      bar(i,y+14-h,15-a,1,h,2+2*a,shade(pewter,-i*4));
      box(i,y+13,15-a,1,1,2+2*a,i<4?edge:pewter);
    }
    for(const x of [7,23]) {bar(x,y-1,23,4,4,3,shadow);bolt(x+1,y,26);}
    for(const [x,z] of [[12,11],[14,12],[19,19],[16,16],[20,13],[23,12],[23,20]])box(x,y+13,z,2,1,1,x%2?0xa3a0a0:0x77767b);
    for(const x of [15,19])dot(x,y+11,22,pewter);
    if(trip){
      for(const x of [4,23]){
        wood(x,0,1,5,31,5,oak);
        for(const h of [1,16,27])bar(x-1,h,0,7,3,7,shadow);
        bolt(x+1,28,7);bolt(x+1,17,7);
      }
      wood(3,27,1,26,4,5,pine);bar(12,24,0,8,8,7,iron);
      bar(14,25,7,4,4,1,brass);bolt(15,26,8,shine);
    }
  }
  if(trip && layer!=='base') {
    wood(13,27,8,6,4,13,oak);bar(12,26,9,8,6,2,shadow);
    bar(11,23,13,10,9,9,iron);bar(11,24,13,10,2,9,bronze);bar(12,22,14,8,2,7,edge);
    bolt(15,27,22);
  }
}

function gear(p,r,z,metal=false) {
  const {box,bar,bolt}=p;
  const rim=metal?pewter:pine, spoke=metal?iron:oak, teeth=r>11?14:10;
  for(let x=0;x<32;x++)for(let y=0;y<32;y++) {
    const dx=x-15.5,dy=y-15.5,d=Math.hypot(dx,dy),a=Math.atan2(dy,dx);
    if(d>r-(Math.cos(a*teeth)>0?0:2.5))continue;
    const inner=d<r-5;
    if(inner && d>4 && Math.abs(Math.sin(a*3))*d>3.1)continue;
    box(x,y,z,1,1,inner?3:5,inner?spoke:d<r-4?walnut:rim);
    if(!inner)box(x,y,z+5,1,1,1,d>r-2?shade(rim,26):d<r-3?spoke:rim);
  }
  bar(12,12,z+1,8,8,6,shadow);bar(13,13,z+7,6,6,2,metal?bronze:iron);
  bolt(15,15,z+9,metal?gold:edge);
}

function mill(p,water,layer) {
  const {box,wood,bar,bolt,ring}=p;
  if(layer!=='rotor'){
    wood(1,0,1,30,3,14,oak);wood(3,3,3,26,3,10,walnut);
    for(const x of [7,20]) {
      wood(x,4,5,5,16,7,oak);
      for(const y of [4,13,18])bar(x-1,y,4,7,2,9,shadow);
      for(let i=0;i<7;i++)wood((x===7?1+i:27-i),3+i,6,4,3,4,pine);
      bolt(x+1,5,13);bolt(x+1,18,13);
    }
    bar(8,13,5,16,6,8,iron);bar(13,13,12,6,6,10,shadow);
  }
  if(layer==='base')return;
  if(water) {
    for(const z of [15,25]){
      ring(16,16,z,15,11,2,oak);ring(16,16,z+2,15,14,1,iron);
      ring(16,16,z+2,12,11,1,pine);
    }
    for(let x=0;x<32;x++)for(let y=0;y<32;y++){
      const dx=x-15.5,dy=y-15.5,d=Math.hypot(dx,dy),a=Math.atan2(dy,dx);
      if(d<=12 && Math.abs(Math.sin(a*4)*d)<4.4)box(x,y,20,1,1,6,leather);
      if(d>11 && d<=15.8 && Math.sin(a*8)**2<.27)box(x,y,16,1,1,11,pine);
    }
    for(let i=0;i<8;i++)bolt(15+Math.round(13*Math.cos(i*Math.PI/4)),15+Math.round(13*Math.sin(i*Math.PI/4)),28);
  } else {
    // Linen sails taper toward a square mortise. The four arms turn as a single part.
    for(let a=0;a<4;a++) for(let i=0;i<15;i++)for(let j=-1;j<=5;j++) {
      const x=[i,j,-i-1,-j-1][a]+16,y=[j,-i-1,-j-1,i][a]+16;
      if(j<=0)box(x,y,22,1,1,4,i>12?bronze:oak);
      else if(i>=4 && j<=Math.min(i-2,5)) {
        const seam=j===5 || i===4 || i===14;
        box(x,y,22,1,1,seam?3:2,seam?pine:i===9?0xc49a61:shade(0xe9cb91,j%2?7:-3));
      }
    }
  }
  ring(16,16,21,5,0,7,shadow);ring(16,16,28,4,0,2,bronze);
  ring(16,16,30,3,0,1,brass);bolt(15,15,31,edge);
}

function shaft({box,bar,wood,ring,bolt},clutch=false,open=false){
  wood(1,0,2,30,4,28,leather);
  for(const x of [2,22]) {
    wood(x,3,3,8,13,6,oak);bar(x-1,8,2,10,3,8,shadow);
    ring(x+4,16,7,6,0,13,iron);ring(x+4,16,20,6,4,2,pewter);
    ring(x+4,16,20,4,0,3,shadow);ring(x+4,16,23,3,0,2,bronze);bolt(x+3,15,25,edge);
    bar(x-1,3,20,10,3,8,iron);bolt(x+3,4,28);
    for(let i=0;i<3;i++)wood(x+i,6+i*2,20,8-2*i,2,4,i===2?walnut:oak);
    bar(x+1,11,19,6,2,5,shadow);bolt(x+3,9,24,pewter);
  }
  if(!clutch){
    for(let h of [9,21]) {
      box(5,h,10,22,2,9,black);box(5,h+1,10,22,1,1,leather);box(5,h+1,18,22,1,1,leather);
      bar(13,h-1,10,3,4,9,bronze);bolt(13,h,19,gold);
    }
    for(const x of [3,29])box(x,11,10,1,10,9,black);
  } else {
    bar(8,13,10,16,6,7,iron);
    for(const x of open?[8,20]:[12,16])bar(x,10,8,4,12,11,brass);
    bar(13,5,20,6,5,7,shadow);
    bar(15,9,23,2,open?4:14,2,edge);
    bar(13,open?12:22,21,6,5,6,open?0xb64326:0x41704c);
  }
}

function programmer({dot,box,wood,bar,bolt}){
  const green=0x51f9c7, screen=0x0d3534, teal=0x1e7a71, enamel=0x30515a;
  // Pinned iron casting on a timber base. Case wraps around the glass on all four sides.
  wood(3,0,2,28,3,29,walnut);bar(3,3,2,28,3,29,shadow);
  bar(5,6,2,24,21,15,enamel);bar(6,27,3,22,2,13,shadow);
  for(const x of [4,27]){
    bar(x,6,1,3,22,17,iron);
    for(const h of [6,24]){
      bar(x-1,h,1,5,4,17,bronze);bolt(x,h+1,18,brass);
    }
    for(let j=0;j<4;j++)bar(x,12+j*3,4,3,1,9,coal);
  }
  for(let x=10;x<26;x+=3)bar(x,28,5,1,2,8,iron);
  bar(8,12,16,18,13,2,black);bar(7,24,17,20,2,3,pewter);
  box(9,13,17,16,10,1,screen);
  for(const x of [8,25])box(x,12,18,1,12,1,brass);
  for(let i=14;i<=22;i+=2)box(10,i,17,14,1,1,0x154345);
  for(const [x,y,w,h] of [[10,18,4,1],[13,18,1,3],[13,20,4,1],[16,15,1,6],[16,15,4,1],[19,15,1,4],[19,18,5,1]]){
    box(x,y,17,w,h,1,green);dot(x,y,17,0xe3fff0);
  }
  box(10,14,17,4,1,1,teal);box(20,21,17,3,1,1,teal);
  bar(7,6,16,20,6,4,iron);bar(7,11,16,20,2,4,bronze);
  box(9,8,19,12,2,1,black);box(10,8,20,10,1,2,brass);bolt(23,8,20,green);
  bar(4,5,20,26,2,10,enamel);bar(5,6,21,24,1,8,black);
  for(let i=0;i<3;i++)for(let j=0;j<7;j++)
    box(6+j*3,7,21+i*3,2,1,2,j===6?brass:(i+j)%4?pewter:edge);
  bar(10,7,27,12,1,2,edge);
  for(const x of [3,27]){
    bolt(x+1,3,31);wood(x,6,20,2,2,10,leather);
  }
  // Side crank, rear inspection hatch and exhaust with a copper return line.
  box(1,13,7,4,4,4,brass);bar(1,14,8,2,10,2,pewter);bar(0,22,6,4,3,6,leather);
  bar(9,9,1,15,16,2,iron);
  for(let i=0;i<5;i++)box(11,12+i*2,0,11,1,2,coal);
  for(const z of [5,13])bar(30,9,z,2,14,2,copper);
  box(30,22,5,2,2,10,bronze);box(29,9,5,2,2,10,bronze);
}

function smallPart(p,name){
  const {box,bar,bolt,wood,ring,dot}=p;
  switch(name){
    case 'cross_peen_hammer':
      wood(14,1,14,4,26,4,pine);
      for(let h=3;h<12;h+=2)bar(13,h,13,6,2,6,h===3?brass:shade(leather,h*2));
      bar(13,18,13,6,4,6,bronze);bar(5,22,12,17,8,8,iron);
      bar(3,21,11,4,10,10,pewter);bar(13,21,11,6,10,10,shadow);
      bolt(15,25,21);box(14,30,14,4,1,4,oak);
      for(let i=0;i<7;i++)bar(22+i,22+(i>>1),12,1,8-2*(i>>1),8,i===6?edge:iron);
      break;
    case 'steel_ingot':
      for(let i=0;i<5;i++)bar(2+i,10+2*i,8+i,28-2*i,2,16-2*i,shade(pewter,i*13));
      box(8,19,12,14,1,1,shine);box(13,19,14,6,1,4,iron);box(14,19,15,4,1,2,edge);
      break;
    case 'metal_wire':
      for(let z=10;z<23;z+=2)ring(16,16,z,12-Math.floor(Math.abs(z-16)/6),7,2,z%4?copper:bronze);
      for(let x=13;x<=18;x+=4)bar(x,3,9,2,7,15,oak);
      box(4,11,19,2,2,10,copper);box(4,11,28,8,2,2,brass);
      break;
    case 'circuit_board': case 'magi_chip': {
      const chip=name==='magi_chip', a=chip?8:2, side=32-2*a;
      bar(a,a+2,12,side,side-4,5,chip?shadow:0x215746);
      for(let x=a+2;x<30-a;x+=3){
        box(x,a,13,2,4,3,brass);box(x,28-a,13,2,4,3,brass);
        if(!chip)box(x,a+3,17,1,22,1,0x438069);
      }
      if(chip){
        bar(10,11,17,12,10,2,bronze);bar(11,12,19,10,8,1,coal);
        for(let j=-3;j<=3;j++)box(13+Math.abs(j),16+j,20,7-2*Math.abs(j),1,1,j>0?0x96fffe:0x38cccc);
      } else for(const x of [3,27])for(const y of [5,25])bolt(x,y,18);
      break;
    }
    case 'bone_fragments':
      for(const [x,y,z,l] of [[8,8,8,15],[14,11,14,12],[20,7,19,8]]){
        bar(x,y,z,3,l,4,0xd3ba93);
        for(const h of [y,y+l-3])bar(x-1,h,z-1,5,3,6,shine);
      }
      break;
    default: {
      const base=name==='calcite_chip'?0xe3ce9d:0x39363d;
      for(const [x,y,z,w,h,d] of [[3,6,6,18,9,11],[13,8,14,15,9,12],[7,12,9,11,10,12]]){
        for(let i=0;i<h;i+=2){
          const b=Math.max(0,(i>>1)-2);
          bar(x+b,y+i,z+b,w-b*2,2,d-b*2,shade(base,(i*17+x*5)%25-12));
        }
        box(x+3,y+h,z+3,4,1,3,shade(base,28));
      }
      break;
    }
  }
}
// Same 32-cell material palette and drawing tools as the crank and press.
// A fixed nozzle and two guide posts flank the compressible leather.
export function drawBlower(layer) {
  const grid=new Uint32Array(DETAIL**3);
  const {wood,box,bar,bolt,ring,dot}=drawing(grid);
  if(layer==='all' || layer==='base'){
    for(const x of [3,20]) {
      wood(x,0,4,5,6,24,oak);
      bar(x-1,1,3,7,2,26,iron);bolt(x+1,1,29);
    }
    wood(2,5,3,24,3,26,pine);
    for(const z of [4,25]){
      bar(2,6,z,3,23,3,iron);bar(2,27,z,3,3,3,brass);
      bolt(2,7,z+3);bolt(2,25,z+3);
    }
    bar(21,6,10,5,7,12,bronze);bar(26,7,12,4,5,8,copper);
    bar(30,7,13,2,5,6,brass);
    for(let x=6;x<23;x+=4)bolt(x,5,29,brass);
  }
  if(layer==='all' || layer==='folds'){
    for(let y=8;y<23;y++){
      const fold=[0,1,2,1,0][(y-8)%5];
      for(let x=5;x<24;x++){
        const width=9+fold-Math.max(0,Math.floor((x-16)/2));
        const tone=[0x40211a,0x76402a,0xab5e32,0x854229,0x532b1e][(y-8)%5];
        box(x,y,16-width,1,1,2*width,tone);
        if(fold===2 && x%3===0)dot(x,y,15+width,0xe9ad65);
      }
    }
  }
  if(layer==='all' || layer==='cap'){
    wood(5,23,4,20,3,24,honey);
    for(const x of [7,20]){
      bar(x,23,3,3,4,26,shadow);bolt(x,24,29,brass);
    }
    bar(10,26,11,9,2,10,iron);ring(14,28,16,4,1,1,brass,true);
    for(let z=5;z<28;z+=4)bolt(8,26,z,pewter);
  }
  return grid;
}

const drawings={
  ...computerModels,
  table:bench,wood_chest:woodChest,oven:stove,crucible:hearth,anvil:p=>forge(p,false),
  waterwheel_trip_hammer:(p,layer)=>forge(p,true,layer),
  watermill:(p,layer)=>mill(p,true,layer),windmill:(p,layer)=>mill(p,false,layer),
  small_gear:p=>gear(p,10,12),large_gear:p=>gear(p,15,12),gear:p=>gear(p,13,12,true),
  drive_belt:p=>shaft(p),drive_clutch:(p,layer)=>shaft(p,true,layer==='open'),magi_terminal:programmer
};
for(const name of ['calcite_chip','cross_peen_hammer','metal_wire','steel_ingot','charcoal','bone_fragments','magi_chip','circuit_board'])
  drawings[name]=p=>smallPart(p,name);

const models=new Map();
export function detailedGrid(name,layer='all'){
  if(name!=='double_bellows' && !Object.hasOwn(drawings,name))return null;
  const key=name+'/'+layer;
  if(!models.has(key)){
    if(name==='double_bellows'){
      models.set(key,drawBlower(layer));return models.get(key);
    }
    const grid=new Uint32Array(DETAIL**3);
    const draw = (name==='computer_case' || name==='rack_server') && Object.hasOwn(hardware,layer)
      ? hardware[layer] : drawings[name];
    draw(drawing(grid),layer);
    models.set(key,grid);
  }
  return models.get(key);
}

// Keep world saves, the bit editor and material masks on their existing 16-wide grid.
// Sample occupied subcells only, so even thin handles survive conversion.
export function coarseGrid(name,layer='all'){
  const src=detailedGrid(name,layer), out=new Uint32Array(16**3);
  for(let y=0;y<32;y++)for(let z=0;z<32;z++)for(let x=0;x<32;x++){
    const c=src[index(x,y,z)];
    if(c)out[((y>>1)*16+(z>>1))*16+(x>>1)]=c;
  }
  return out;
}
