// A bellows keeps one crucible recipe, including the actual ore, fuel and binders
// offered. It owns the feed and tray. The adjacent crucible remains usable by hand.
import {GEARS} from './drives.js';
export const BLOWER='double_bellows';
export const airLoad={torque:2,min:6};
const capacity=4;

export function makeBellows(ctx,recipes) {
  const heats=recipes.filter(r=>r.stations.includes('crucible'));
  const recipe=s=>heats.find(r=>r.id===s.fire?.recipe);
  const adjacent=rec=>[[1,0],[-1,0],[0,-1],[0,1]].map(([x,z])=>
    ctx.at(rec.origin[0]+x,rec.origin[1],rec.origin[2]+z));
  // One blower per pot, matched by stable refID. Several adjacent pots cannot
  // multiply a batch. Unloading a chunk pauses work without changing the pairing.
  function pot(rec){
    for(const other of adjacent(rec)){
      if(other?.shop?.item!=='crucible')continue;
      if(adjacent(other).some(r=>r?.shop?.item===BLOWER && r.refId<rec.refId))continue;
      return other;
    }
  }
  function contents(s){
    const r=recipe(s);
    return r?s.fire.loads.flat().concat(Array(s.fire.output).fill(r.output[0])):[];
  }
  function ready(s,r){
    return s.fire?.recipe===r.id && s.fire.loads.length>0 && s.fire.output+r.output[1]<=ctx.limit(r.output[0]);
  }
  function load(rec,r){
    const s=rec.shop;
    if(!pot(rec)){ctx.tip('Place a free crucible beside the bellows');return false;}
    if(!r || s.fire && (s.fire.loads.length || s.fire.recipe!==r.id))return false;
    const free=ctx.limit(r.output[0])-(s.fire?.output||0);
    const n=Math.min(capacity,Math.floor(free/r.output[1]));
    if(!n){ctx.tip('Collect the output first');return false;}
    const loads=ctx.reserve(r.inputs,n);
    if(!loads.length){ctx.missing(r);return false;}
    s.fire={recipe:r.id,loads,output:s.fire?.output||0,progress:0,paused:false};
    ctx.changed();return true;
  }
  function pause(s,why){
    if(!s.fire?.loads.length)return;
    s.fire.paused=true;s.fire.reason=why;
  }
  function finish(rec,r){
    const s=rec.shop;
    if(!ready(s,r))return false;
    s.fire.loads.shift();s.fire.output+=r.output[1];
    if(!s.fire.loads.length)s.fire.progress=0;
    ctx.changed();ctx.made(rec,r);
    return !!s.fire.loads.length;
  }
  function take(s,all){
    const r=recipe(s);
    if(!r)return false;
    const items=all?contents(s):Array(s.fire.output).fill(r.output[0]);
    if(!items.length || !ctx.receive(items))return false;
    if(all || !s.fire.loads.length)delete s.fire;
    else s.fire.output=0;
    ctx.changed();return true;
  }
  function status(rec){
    const s=rec.shop,f=s.fire,r=recipe(s);
    if(!r)return pot(rec)?'Choose a recipe · Loads up to 4 batches':'Place a free crucible beside the bellows';
    const work=f.loads.length?(f.paused?f.reason:'Heating · '+Math.floor(f.progress*100)+'%')+' · '+f.loads.length+' left':'Finished';
    return work+' · '+ctx.label(r.output[0])+' × '+f.output;
  }
  function controls(rec,run,stop,active){
    const s=rec.shop,f=s.fire,r=recipe(s),rows=[];
    if(!active)rows.push(['Gears · '+GEARS[s.gear||0].name,()=>{s.gear=((s.gear||0)+1)%GEARS.length;ctx.changed();}]);
    if(f?.loads.length){
      if(active)rows.push(['Pause bellows',()=>{pause(s,'Paused');stop();}]);
      else rows.push(['Resume bellows',run,BLOWER]);
    }else for(const task of heats) {
      if(r && r!==task)continue;
      rows.push([task.label,()=>{if(load(rec,task))run();},task.output[0],task]);
    }
    if(r){
      rows.push(['Collect '+ctx.label(r.output[0]),()=>{if(!s.fire.output)ctx.tip('Still heating');else take(s,false);},r.output[0]]);
      if(f.loads.length)rows.push(['Unload all',()=>{if(take(s,true))stop();}]);
    }
    return rows;
  }
  return {recipe,pot,ready,contents,controls,status,pause,finish};
}
