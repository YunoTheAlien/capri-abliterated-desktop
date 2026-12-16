// A drive is stored once on its host. Nearby Storage sees a reference to that same
// container while the host is online, including through links between computers.
export const sockets=['cpu_card','ram_card','gpu_card','storage_drive'];
export const computer=rec=>['computer_case','rack_server'].includes(rec?.shop?.item);
export const driveLimit=rec=>rec.shop.item==='rack_server'?24:8;
export const online=rec=>!!(computer(rec) && rec.shop.board && rec.shop.cards?.cpu_card && rec.shop.cards.ram_card);
export const cardsOf=rec=>computer(rec)?sockets.filter(id=>rec.shop.cards?.[id]).concat(rec.shop.board?['circuit_board']:[]):[];
const sides=[[1,0,0],[-1,0,0],[0,0,1],[0,0,-1],[0,1,0],[0,-1,0]];
const screen=rec=>rec?.shop?.item==='crt_display';

export function makeComputers(ctx) {
  const devices=new Map();
  const local=rec=>sides.map(d=>ctx.local(rec.origin.map((v,i)=>v+d[i])));
  const screenSource=rec=>local(rec).find(r=>online(r) && r.shop.cards.gpu_card && devices.has(r.refId));
  function repaint(rec){
    ctx.repaint(rec);
    for(const r of local(rec))if(screen(r))ctx.repaint(r);
  }
  function register(rec) {
    if(!computer(rec))return;
    devices.set(rec.refId,rec);
    if(rec.shop.drive)rec.shop.drive.name='Drive '+rec.refId;
  }
  function forget(rec) {
    if(computer(rec)) {
      devices.delete(rec.refId);
      for(const r of local(rec))if(screen(r))ctx.repaint(r);
    }
  }
  function change(rec,item) {
    if(!computer(rec) || !sockets.includes(item) || !ctx.reach(...rec.origin))return false;
    const s=rec.shop, cards=s.cards ||= {};
    if(cards[item]) {
      if(item==='storage_drive' && s.drive?.items.length){ctx.tip('Use Eject loaded drive to keep the contents');return false;}
      if(!ctx.receive([item]))return false;
      if(item==='storage_drive')delete s.drive;
      delete cards[item];
    } else {
      if(!ctx.take(item)){ctx.tip('Bring '+ctx.label(item));return false;}
      cards[item]=true;
      if(item==='storage_drive')s.drive={name:'Drive '+rec.refId,size:driveLimit(rec),items:[]};
    }
    ctx.brain(rec);repaint(rec);ctx.changed();return true;
  }
  // Traverse only on a Storage request. A loop or a second console cannot copy a drive.
  function drives(root=null) {
    const found=[], seen=new Set();
    if(root) {
      if(!ctx.reach(...root.origin))return found;
      const host=screen(root)?screenSource(root):root;
      if(!online(host) || devices.get(host.refId)!==host)return found;
      seen.add(host);
    } else for(const rec of devices.values()) {
      if(online(rec) && ctx.inStorageRange(...rec.origin))seen.add(rec);
    }
    for(const rec of seen) {
      if(rec.shop.drive && rec.shop.cards.storage_drive)found.push({key:'drive-'+rec.refId,ch:rec.shop.drive,digital:true});
      for(const id of rec.links) {
        const other=devices.get(id);
        if(online(other))seen.add(other);
      }
    }
    return found;
  }
  const open=rec=>[['Magi-storage',()=>ctx.network(rec),'storage_drive'],['Open Storage',ctx.openStorage]];
  function controls(rec){
    if(screen(rec)) {
      const source=screenSource(rec);
      return source?open(rec):[['Display offline',()=>ctx.tip('Place beside a computer with a CPU, RAM, magi-circuit and graphics card')]];
    }
    if(!computer(rec))return [];
    const rows=sockets.filter(id=>id!=='storage_drive' || !rec.shop.drive?.items.length).map(id=>{
      const label=rec.shop.cards?.[id]?'Remove '+ctx.label(id):
        id==='storage_drive'?'Install empty magi-drive':'Install '+ctx.label(id);
      return [label,()=>change(rec,id),id];
    });
    if(online(rec))rows.unshift(...open(rec));
    for(const r of devices.values()) if(r!==rec && ctx.reach(...r.origin))rows.push([
      (rec.links.includes(r.refId)?'Unlink ':'Link ')+r.name+' '+r.refId,()=>ctx.reach(...r.origin) && ctx.link(rec,r)
    ]);
    return rows;
  }
  function status(rec){
    if(!computer(rec))return '';
    if(!online(rec))return 'Needs '+[!rec.shop.cards?.cpu_card?'CPU':'',!rec.shop.cards?.ram_card?'RAM':'',!rec.shop.board?'magi-circuit':''].filter(Boolean).join(', ');
    return 'Online'+(rec.shop.drive?' · '+rec.shop.drive.size+' storage slots':'')+(rec.shop.cards.gpu_card?' · Video':'');
  }
  return {register,forget,change,drives,controls,screenSource,repaint,status};
}
