// The bag, hotbar, loose piles and ordinary chests already use item names.
// A portable device is one unstackable item with one payload in the current world.
// Installed content lives on the host alone. No copy remains in this registry.
import {boardPattern} from './drives.js';
import {mediaGrid} from './media-art.js';
import {computer,driveLimit} from './computers.js';

const tag=/^magi_(drive|program)_([1-9][0-9]*)$/;
const programHost=rec=>computer(rec) || rec?.shop?.item==='magi_terminal';

export function makeMedia(render,forget){
  const detached=new Map(), icons=new Map();
  let next=1;
  function save(){
    return {next,items:structuredClone([...detached])};
  }
  function remove(id){
    detached.delete(id);
    if(!icons.has(id))return;
    icons.get(id).geometry.dispose();
    icons.delete(id);forget(id);
  }
  function load(data){
    for(const id of detached.keys())remove(id);
    next=Number.isSafeInteger(data?.next) && data.next>0?data.next:1;
    for(const pair of Array.isArray(data?.items)?data.items:[]){
      if(!Array.isArray(pair))continue;
      const [id,value]=pair, match=typeof id==='string' && tag.exec(id);
      if(!match || detached.has(id))continue;
      if(match[1]==='drive'){
        if(!Array.isArray(value?.items) || !value.items.every(n=>typeof n==='string' && !n.startsWith('magi_drive_')))continue;
      } else if(!Array.isArray(value?.graph?.pages))continue;
      detached.set(id,structuredClone(value));
      next=Math.max(next,Number(match[2])+1);
    }
  }
  const isDrive=id=>!!detached.get(id)?.items;
  const base=id=>!detached.has(id)?id:isDrive(id)?'storage_drive':'circuit_board';
  function look(id){
    const entry=detached.get(id);
    if(!entry)return null;
    if(!icons.has(id)){
      const serial=id.slice(id.lastIndexOf('_')+1);
      const pattern=entry.graph && boardPattern(entry.graph);
      const label=pattern?'Program '+serial+' · '+pattern.cards+(pattern.cards===1?' card':' cards')
        :'Magi-drive '+serial+' · '+entry.used+(entry.used===1?' stack':' stacks');
      icons.set(id,{label,...render(mediaGrid(entry,pattern))});
    }
    return icons.get(id);
  }
  function facts(id){
    const entry=detached.get(id);
    if(!entry)return [];
    if(!entry.items)return [['Cards',boardPattern(entry.graph).cards],['Fits','Programmer or computer']];
    return [['Stored items',entry.items.length],['Slots used',entry.used],['Fits',entry.used>8?'Rack only':'Desktop or rack']];
  }
  function contents(id){
    const entry=detached.get(id);
    if(!entry?.items)return null;
    const counts=new Map();
    for(const item of entry.items)counts.set(item,(counts.get(item)||0)+1);
    return {title:'Contents',rows:[...counts].map(([item,amount])=>({item,amount}))};
  }
  function eject(rec,type,ctx){
    const s=rec?.shop, drive=type==='drive';
    if(!s || !ctx.reach(...rec.origin))return false;
    if(drive?(!computer(rec) || !s.cards?.storage_drive || !s.drive?.items.length)
       :(!programHost(rec) || !s.board || !rec.graph))return false;
    const serial=(drive?s.drive.serial:s.boardSerial) || next;
    const id='magi_'+type+'_'+serial;
    if(detached.has(id))return false;
    const payload=drive?{items:s.drive.items,used:ctx.used(s.drive.items)}:{graph:rec.graph};
    detached.set(id,payload);
    if(!ctx.receive([id])){
      remove(id);return false;
    }
    next=Math.max(serial+1,next);
    if(drive){
      delete s.cards.storage_drive;delete s.drive;
    } else {
      s.board=false;delete s.boardSerial;
      rec.graph=null;rec.brain=null;
    }
    ctx.changed();return true;
  }
  function install(rec,id,ctx){
    const entry=detached.get(id),s=rec?.shop;
    if(!entry || !s || !ctx.reach(...rec.origin) || !ctx.has(id))return false;
    const serial=Number(tag.exec(id)[2]);
    if(entry.items){
      if(!computer(rec) || s.drive || s.cards?.storage_drive){ctx.tip('Use an empty drive slot');return false;}
      const size=driveLimit(rec);
      if(ctx.used(entry.items)>size){ctx.tip('Too many stacks for this case. Use a rack server');return false;}
      if(!ctx.take(id))return false;
      (s.cards ||= {}).storage_drive=true;
      s.drive={name:'Drive '+rec.refId,size,items:entry.items,serial};
    } else {
      if(!programHost(rec) || s.board || rec.graph){ctx.tip('Use an empty magi-circuit slot');return false;}
      if(!ctx.take(id))return false;
      s.board=true;s.boardSerial=serial;
      rec.graph=entry.graph;rec.graph.kind=rec.kind;rec.brain=null;
    }
    remove(id);
    ctx.clearShortcut(id);ctx.changed();return true;
  }
  function choices(rec,ctx,act){
    const s=rec.shop,rows=[];
    if(computer(rec) && s.drive?.items.length)rows.push(['Eject loaded drive · '+ctx.used(s.drive.items)+' / '+s.drive.size+' slots',()=>act('eject-drive'),'storage_drive']);
    if(s.board && rec.graph)rows.push(['Eject programmed board',()=>act('eject-program'),'circuit_board']);
    for(const id of ctx.carriedMedia()){
      if(isDrive(id)?!computer(rec) || s.drive:s.board || rec.graph)continue;
      rows.push(['Fit '+ctx.label(id),()=>act(id),id]);
    }
    return rows;
  }
  return {save,load,has:id=>detached.has(id),base,isDrive,look,facts,contents,eject,install,choices};
}
