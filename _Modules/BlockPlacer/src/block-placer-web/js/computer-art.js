// One model per socket. Installed parts and loose cards share the same drawing.
// Positive Z faces the operator. The case is open so cards can be read in place.
const dark=0x201f21, steel=0x585761, grey=0x97948e, bone=0xd7c49c, ivory=0xfce5b4,
      brass=0xcea453, copper=0xaf6938, board=0x205245, green=0x5ba76c, mint=0x84ffc2,
      ink=0x10262b, rubber=0x30282a, red=0xbc4b27, blue=0x357588;

function fan({ring,box,bolt},x,y,z,r) {
  ring(x,y,z,r,0,1,dark);
  ring(x,y,z+1,r,r-1,1,grey);
  for(let i=1;i<r-1;i++){
    const d=i>>1;
    for(const [a,b] of [[i,d],[-1-d,i],[-1-i,-1-d],[d,-1-i]])box(x+a,y+b,z+1,1,1,1,steel);
  }
  bolt(x-1,y-1,z+2,brass);
}
function chassis(p,rack) {
  const {bar,box,bolt,dot}=p, paint=rack?steel:bone;
  // Backplane and card guides are recessed, even with every card removed.
  bar(1,1,4,30,30,4,steel);
  box(3,3,8,26,26,1,board);
  for(let x=5;x<=26;x+=4)box(x,4,8,1,23,1,0x326754);
  for(let y=6;y<28;y+=5)box(4,y,8,23,1,1,0x427758);
  for(const y of [1,29])bar(1,y,4,30,2,22,paint);
  for(const x of [1,29]) {
    bar(x,2,4,2,28,22,paint);bar(x,2,25,2,28,2,rack?rubber:grey);
    for(const y of [3,27])bolt(x,y,27,brass);
    for(let j=0;j<6;j++)box(x,14+j*2,8,2,1,12,dark);
  }
  box(4,18,9,11,10,1,grey);box(5,19,10,9,8,1,dark);
  for(const x of [16,19])bar(x,18,9,2,10,2,rubber);
  for(const x of [16,19])box(x,19,11,1,8,1,brass);
  for(const y of [5,12]){
    bar(4,y,9,18,3,2,rubber);
    box(5,y+1,11,16,1,1,brass);
  }
  bar(22,4,9,6,12,10,steel);box(23,5,19,4,10,1,dark);
  for(let i=0;i<4;i++)box(23+i,6,20,1,1,1,brass);
  for(const x of [3,24])for(const z of [6,20])box(x,0,z,5,1,5,rack?steel:rubber);
  // An inset power supply, cooling slits, copper cable and metal braces.
  bar(22,17,9,6,11,9,grey);bar(22,18,18,6,9,1,rubber);
  fan(p,25,23,19,3);box(23,18,19,4,1,2,red);
  for(const z of [12,14,16])box(21,15,z,1,6,1,z===14?brass:red);
  for(let x=5;x<18;x+=2)box(x,30,8,1,1,11,steel);
  for(const x of [4,26])for(const z of [6,23])dot(x,30,z,grey);
  for(const x of [4,9,14,19])box(x,1,26,3,1,1,rubber);
  box(25,1,26,3,1,1,copper);
  if(rack) {
    for(const x of [0,28]){
      bar(x,0,26,4,32,2,steel);
      for(const y of [4,24])bar(x, y,28,4,3,3,grey);
      bar(x+1,6,29,2,18,2,rubber);
      bolt(x+1,1,28,grey);bolt(x+1,29,28,grey);
    }
    bar(4,29,26,24,3,2,rubber);
    for(let x=6;x<26;x+=3)box(x,30,28,1,1,1,brass);
    bar(4,0,26,24,3,2,rubber);
    for(let x=5;x<24;x+=2)box(x,1,28,1,1,1,grey);
  } else {
    for(const x of [4,25])box(x,31,8,3,1,10,grey);
  }
}
function cpu(p){
  const {bar,box}=p;
  bar(4,18,11,11,10,2,brass);bar(5,18,13,9,10,2,steel);
  for(let x=5;x<=13;x+=2)box(x,18,15,1,10,3,grey);
  fan(p,10,23,18,5);
}
function ram({box,bar}){
  for(const x of [16,19]){
    bar(x,18,12,2,10,5,green);box(x,19,12,2,8,1,brass);
    for(const h of [19,22,25])box(x,h,16,2,2,2,dark);
    for(const h of [18,27])box(x,h,16,2,1,2,ivory);
  }
}
function video(p){
  const {bar,box}=p;
  bar(4,10,11,17,7,5,blue);bar(4,10,16,17,7,3,rubber);
  for(const x of [8,15])fan(p,x,14,19,3);
  bar(4,10,19,17,1,2,red);bar(19,12,19,2,4,2,brass);
  for(let x=5;x<20;x+=2)box(x,16,13,1,1,4,grey);
}
function disk({bar,box,bolt}){
  bar(4,4,11,17,5,11,grey);bar(4,4,22,17,5,2,bone);
  box(5,6,24,12,2,1,rubber);box(7,6,25,7,1,1,steel);box(6,4,24,2,1,1,green);
  box(18,5,24,2,2,1,steel);bolt(18,5,25,grey);
}
function logic({box,bar}){
  bar(23,5,20,4,10,2,green);
  for(let j=6;j<15;j+=2)box(23,j,22,4,1,1,brass);
  bar(23,8,22,4,4,2,blue);box(24,9,24,2,2,1,mint);
}
function monitor(p,layer){
  const {box,bar,bolt,dot}=p;
  if(layer==='on'){
    // A phosphor status display showing the card bus and two memory banks.
    for(let i=0;i<4;i++){
      box(6,22-i*2,19,4,1,1,mint);
      box(12,22-i*2,19,5+i*2,1,1,i%2?green:mint);
    }
    box(6,13,19,2,1,1,mint);box(8,12,19,2,1,1,mint);
    box(24,7,21,2,1,1,mint);
    return;
  }
  bar(6,1,4,20,3,15,grey);bar(10,4,5,12,3,12,steel);
  bar(5,7,0,22,20,12,grey);bar(3,5,5,26,24,12,bone);
  for(const x of [3,28])for(let j=0;j<6;j++)box(x,13+j*2,7,1,1,7,rubber);
  bar(2,5,15,28,24,4,bone);
  for(const x of [2,28])bar(x,6,18,2,22,3,ivory);
  bar(4,26,18,24,3,3,bone);bar(4,5,18,24,5,3,bone);
  box(4,10,18,24,16,1,rubber);box(5,11,18,22,14,1,ink);
  box(6,24,18,18,1,1,0x275054);box(5,21,18,1,3,1,0x204046);
  for(let x=5;x<15;x+=2)box(x,6,21,1,3,1,steel);
  for(const x of [17,21])bolt(x,6,21,grey);
  box(24,7,20,2,1,1,dark);
  for(let x=8;x<=24;x+=2)box(x,28,7,1,1,6,steel);
  bar(3,0,21,26,2,11,bone);box(4,1,22,24,1,9,grey);
  for(let row=0;row<3;row++)for(let k=0;k<8;k++)
    box(4+3*k,2,22+3*row,2,1,2,k===7?(row===1?red:steel):ivory);
  box(10,2,28,11,1,2,bone);
  dot(27,2,23,brass);
}
export const hardware={cpu_card:cpu,ram_card:ram,gpu_card:video,storage_drive:disk,circuit_board:logic};
export const computerModels={
  computer_case:p=>chassis(p,false), rack_server:p=>chassis(p,true), crt_display:monitor,
  cpu_card:cpu,ram_card:ram,gpu_card:video,storage_drive:disk
};
