// Costs are gameplay units. Every required ingredient has a route from generated terrain.
import {DRIVERS, GEARS, driveState, soundGate, playStrike, boardPattern, boardImage} from './drives.js';
import {BLOWER,airLoad,makeBellows} from './bellows.js';
import {pressStock} from './press-stock.js';
import {computer,online,cardsOf,makeComputers,sockets} from './computers.js';
import {MILL_ITEMS} from './mill-models.js';
const fuel=['charcoal','coal'], binding=['fibre','bark','leaf_litter'];
const sand=['sand','greysand','redsand'];
const gems=['rough_amethyst','rough_quartz','rough_rose_quartz','yellow_crystal_shard','rough_jade','rough_agate_blue','rough_amber','rough_fluorite','rough_sodalite','rough_moonstone'];
const need=(items,count=1,label)=>({items:Array.isArray(items)?items:[items],count,label});
const job=(station,id,label,output,inputs,strikes=1,drive=null)=>({
  id,label,output:typeof output==='string'?[output,1]:output,inputs,strikes,drive,
  stations:drive?[station,'waterwheel_trip_hammer']:[station],workshop:true
});
const fire=()=>need(fuel,1,'coal or charcoal'), rope=()=>need(binding,2,'binding');
const w=(...args)=>job('bench',...args), c=(...args)=>job('crucible',...args);
const computing=(...args)=>({...w(...args),computing:true});
const heavy={torque:8,min:5},light={torque:2,min:16};
export const WORKSHOP_RECIPES=[
  w('smith-hammer','Bind a hammer','cross_peen_hammer',[need('flint'),need('stick'),rope()]),
  w('wood-pinion','Carve a small gear','small_gear',[need('planks'),need('stick')]),
  w('wood-wheel','Carve a large gear','large_gear',[need('planks',2),need('stick',2)]),
  w('make-belt','Fit a belt to a shaft','drive_belt',[need('stick',2),rope()]),
  w('make-clutch','Fit a clutch','drive_clutch',[need('gear'),need('stick'),need('iron_ingot')]),
  computing('computer-case','Wire a desktop case','computer_case',[need('steel_ingot',2),need('metal_wire',4),need('circuit_board')]),
  computing('crt','Build a CRT display','crt_display',[need('glass',3),need('metal_wire',4),need('iron_ingot'),need('magi_chip')]),
  computing('cpu','Seat a CPU','cpu_card',[need('magi_chip',2),need('circuit_board'),need('copper_ingot')]),
  computing('ram','Pair memory cards','ram_card',[need('magi_chip',2),need('metal_wire',2),need('glass')]),
  computing('gpu','Fit graphics and cooling','gpu_card',[need('magi_chip',2),need('circuit_board'),need('gear')]),
  computing('disk','Build a magi-drive','storage_drive',[need('circuit_board'),need('magi_chip',2),need('steel_ingot')]),
  computing('server','Assemble a rack server','rack_server',[need('computer_case'),need('steel_ingot',4),need('circuit_board',2),need('metal_wire',4)]),
  w('sort-calcite','Sort calcite from gravel','calcite_chip',[need('gravel',8)]),
  w('sort-quartz','Sift out rough quartz','rough_quartz',[need(sand,12,'sand'),need('gravel',4)]),
  w('pan-clay','Sift clay','clay',[need('dirt',3),need('gravel')]),
  w('make-pot','Shape a crucible','crucible',[need('clay',2),need('rocks',4),need('stick',2)]),
  w('make-anvil','Mount an anvil','anvil',[need('iron_ingot',3),need('planks',2)]),
  w('wind-drive','Build a windmill','windmill',[need('large_gear'),need('planks',4),rope()]),
  w('water-drive','Build a watermill','watermill',[need('large_gear'),need('planks',6),need('stick',2)]),
  w('fit-bellows','Build double bellows',BLOWER,[need('small_gear'),need('planks',3),need('copper_ingot'),rope()]),
  w('trip-hammer','Build a trip hammer','waterwheel_trip_hammer',[need('iron_ingot',2),need('gear'),need('small_gear'),need('large_gear'),need('planks',2)]),
  w('make-terminal','Build a crank programmer','magi_terminal',[need('small_gear'),need('gear'),need('planks',2),need('metal_wire',2),need('glass')]),
  w('bone-meal','Recover bone fragments',['bone_fragments',2],[need(['fish_cod','fish','bone','dinosaur_bone'],1,'fish or bone')]),
  c('char','Make charcoal',['charcoal',3],[need('planks',2)]),
  c('iron','Smelt iron','iron_ingot',[need(['raw_iron','raw_browniron','raw_hematite'],1,'iron ore'),fire()]),
  c('copper','Smelt copper','copper_ingot',[need('raw_copper'),fire()]),
  c('glass','Fuse glass','glass',[need(sand,2,'sand'),fire()]),
  c('steel','Cast steel',['steel_ingot',2],[need('iron_ingot',2),need(['glass_shard','glass'],1,'glass or shard'),need(['bone_fragments','shell','calcite_chip'],1,'bone, shell or calcite'),fire()]),
  c('grow-chip','Set a crystal in glass',['magi_chip',2],[need(gems,1,'crystal'),need('glass'),need('metal_wire'),fire()]),
  job('anvil','forge-gear','Hammer a gear','gear',[need('iron_ingot')],3,heavy),
  job('anvil','draw-wire','Draw copper wire',['metal_wire',4],[need('copper_ingot')],2,light),
  job('anvil','stamp-board','Stamp a blank board','circuit_board',[need('steel_ingot'),need('metal_wire',2),need('magi_chip')],3,heavy)
];

const trip='waterwheel_trip_hammer', terminal='magi_terminal';
const driveParts=new Set(['drive_belt','drive_clutch','small_gear','large_gear']);
const faces=[[1,0,0],[-1,0,0],[0,0,1],[0,0,-1],[0,1,0],[0,-1,0]];
export function makeWorkshop(ctx) {
  const stock=pressStock(ctx), devices=makeComputers(ctx), air=makeBellows(ctx,WORKSHOP_RECIPES);
  const jobs=new Map(), lastFault=new WeakMap(), gate=soundGate();
  const advice={
    idle:'Check the wheel, belt and clutch',
    knock:'Too much load · Gear down or stop a machine',
    slip:'Too slow · Gear up the slow machine'
  };
  function status(rec){
    if(jobs.has(rec))return jobs.get(rec).waiting?'Part of the drive is out of range':'Hammer running';
    const batch=rec.shop.batch;
    if(batch?.fault)return advice[batch.fault];
    return advice[lastFault.get(rec)] || '';
  }
  const recipe=id=>WORKSHOP_RECIPES.find(r=>r.id===id);
  const near=rec=>ctx.reach(...rec.origin);
  const kind=rec=>rec?.shop?.item;
  const blower=rec=>kind(rec)===BLOWER;
  function pump(rec){
    const s=rec.shop,r=air.recipe(s);
    if(!r || !air.ready(s,r) || jobs.has(rec))return false;
    if(!air.pot(rec)){ctx.tip('Place a free crucible beside the bellows');return false;}
    s.fire.paused=false;delete s.fire.reason;
    jobs.set(rec,{r,batch:s.fire});ctx.changed();return true;
  }
  const neighbours=rec=>faces.map(d=>rec.origin.map((v,i)=>v+d[i]));
  const speak=(k,rec)=>{
    const gain=gate(k,performance.now(),ctx.distance(...rec.origin),ctx.sounds());
    if(gain) try { playStrike(ctx.audio(),k,gain); } catch {}
  };
  // Check the site only inside the simulation radius. An unseen water cell
  // matters only if we haven't already found a usable one on this side.
  function powered(source) {
    const [x,y,z]=source.origin;
    if(kind(source)==='windmill'){
      for(const h of [y+1,y+2]){
        if(!ctx.loaded(x,h,z))return null;
        if(!ctx.clear(x,h,z))return false;
      }
      return true;
    }
    let unknown=false;
    const water=(i,j,k)=>{
      if(!ctx.loaded(i,j,k)){unknown=true;return false;}
      return ctx.water(i,j,k);
    };
    for(const [a,b,c] of faces){
      if(water(x+a,y+b,z+c) || (!b && water(x+a,y-1,z+c)))return true;
    }
    return unknown?null:false;
  }
  // Use the piece index here. Looking up a world cell can materialise a
  // distant chunk. A closed drive is one torque budget, even at its edge.
  function line(rec,running) {
    const seen=new Set([rec]), queue=[rec], parts=[],sources=[],ends=[rec];
    let waiting=false;
    for(const link of queue) for(const at of neighbours(link)) {
      const other=ctx.local(at), type=kind(other);
      if(!type || seen.has(other) || (type==='drive_clutch' && other.shop.open)) continue;
      if(!driveParts.has(kind(link)) && !driveParts.has(type)) continue;
      seen.add(other);
      if(driveParts.has(type) || DRIVERS[type]){
        if(!ctx.loaded(...other.origin)){waiting=true;continue;}
        if(driveParts.has(type))parts.push(other);
        else {
          const works=powered(other);
          if(works===null)waiting=true;
          if(!works)continue;
          sources.push(other);
        }
        queue.push(other);
      }else if(running.has(other)){
        // An active press touching two belts joins their load. Follow both
        // sides once, whichever press happened to start first.
        ends.push(other);queue.push(other);
      }
    }
    return {ends,parts,sources,waiting};
  }
  const profile=(rec,r)=>({...(blower(rec)?airLoad:r.drive),ratio:GEARS[rec.shop.gear]?.ratio || 1});
  const available=(rec,r)=>rec.shop.stock?stock.ready(rec.shop.stock,r):ctx.hasInputs(r);
  function start(rec,r,batch){
    lastFault.delete(rec);
    jobs.set(rec,{r,batch});
    if(rec.shop.stock)rec.shop.batch=batch;
  }
  function queue(rec,id,n=1) {
    const r=recipe(id);
    if(kind(rec)!==trip || !near(rec) || !r?.drive || jobs.has(rec) || ![1,4].includes(n))return false;
    const s=rec.shop;
    if(s.stock && s.selected!==id){ctx.tip('Select the loaded recipe');return false;}
    if(!available(rec,r)){
      if(s.stock)ctx.tip(stock.room(s.stock,r)?'Load the input first':'Collect the output first');
      else ctx.missing(r);
      return false;
    }
    s.selected=id;
    const paused=s.stock && s.batch?.fault && s.batch;
    const remaining=s.stock?Math.min(n,s.stock.batches):n;
    start(rec,r,paused?{remaining:paused.remaining,progress:paused.progress}:{remaining,progress:0});
    ctx.changed();
    return true;
  }
  function stop(rec) {
    if(!jobs.delete(rec) && !rec.shop.batch?.fault)return false;
    lastFault.delete(rec);
    delete rec.shop.batch;ctx.stop(rec);ctx.changed();
    return true;
  }
  function restore(rec) {
    devices.register(rec);
    const s=rec.shop;
    if(blower(rec)){
      const r=air.recipe(s);
      if(r && !s.fire.paused && air.ready(s,r))jobs.set(rec,{r,batch:s.fire});
      return;
    }
    if(kind(rec)!==trip || !s.stock || !s.batch)return;
    const r=recipe(s.selected), {remaining,progress}=s.batch;
    if(r?.drive && Number.isInteger(remaining) && remaining>=1 && remaining<=4 && Number.isFinite(progress) && progress>=0 && progress<1 && available(rec,r)){
      if(!Object.hasOwn(advice,s.batch.fault))start(rec,r,{remaining,progress});
    }
    else delete s.batch;
  }
  function forget(rec) { jobs.delete(rec); devices.forget(rec);ctx.stop(rec); }
  function returns(rec) {
    const s=rec.shop, r=recipe(s.selected), items=cardsOf(rec).filter(id=>id!=='circuit_board');
    if(blower(rec))items.push(...air.contents(s));
    if(s.stock && r?.drive)items.push(...stock.contents(s.stock,r));
    return items;
  }
  let elapsed=0;
  function tick(dt) {
    if(!jobs.size) return;
    elapsed+=dt;
    if(elapsed<.1) return;
    const step=Math.min(.25,elapsed);elapsed=0;
    const seen=new Set(), running=new Set();
    for(const [rec,{r}] of jobs){
      if(blower(rec)){
        if(!ctx.loaded(...rec.origin))continue;
        const pot=air.pot(rec);
        if(!pot || !air.ready(rec.shop,r)){
          air.pause(rec.shop,pot?'Collect the output':'Replace the crucible');stop(rec);
        }else if(ctx.loaded(...pot.origin))running.add(rec);
        continue;
      }
      if(rec.shop.stock && !ctx.loaded(...rec.origin))continue;
      if((!rec.shop.stock && !near(rec)) || !available(rec,r))stop(rec);
      else running.add(rec);
    }
    for(const rec of running) {
      if(seen.has(rec)) continue;
      const network=line(rec,running), loads=network.ends;
      for(const load of loads){
        seen.add(load);
        jobs.get(load).waiting=network.waiting;
      }
      // Waiting is transient. Leave the feed, progress and saved job intact.
      if(network.waiting)continue;
      const drive=driveState(network.sources.map(r=>DRIVERS[kind(r)]),loads.map(r=>profile(r,jobs.get(r).r)));
      for(const [i,r] of loads.entries()) {
        if(drive.fault) {
          if(blower(r))air.pause(r.shop,{idle:'Check the wheel and belt',knock:'Too much load',slip:'Speed too low'}[drive.fault]);
          speak(drive.fault,r);
          if(r.shop.stock && kind(r)===trip){
            // Machine storage owns the inputs. Park the partial stroke with
            // them and leave the active list until the player resumes.
            jobs.delete(r);r.shop.batch.fault=drive.fault;
            ctx.stop(r);ctx.changed();
          }else{
            stop(r);
            if(kind(r)===trip)lastFault.set(r,drive.fault);
          }
          continue;
        }
        const {r:task,batch}=jobs.get(r);
        batch.progress+=step*drive.output[i]/(blower(r)?18:6);
        ctx.move(r,batch.progress);
        if(batch.progress<1) continue;
        batch.progress-=1;
        if(blower(r)){
          if(!air.finish(r,task))stop(r);
          continue;
        }
        speak('strike',r);
        if(!stock.finish(r,task) || --batch.remaining===0 || !available(r,task))stop(r);
      }
      if(!drive.fault) for(const r of [...network.sources,...network.parts]) ctx.move(r,drive.rpm/60);
    }
  }
  function hand(rec,r) {
    if(!rec || !r.drive) return false;
    if(kind(rec)===trip) return queue(rec,r.id);
    if(kind(rec)!=='anvil' || !near(rec) || !ctx.has('cross_peen_hammer')) {ctx.tip('Carry a smithing hammer');return false;}
    if(!ctx.hasInputs(r)) {ctx.missing(r);return false;}
    const s=rec.shop;
    if(s.selected!==r.id) {s.selected=r.id;s.hits=0;}
    speak('strike',rec);
    if((s.hits||0)+1>=r.strikes) {
      if(!ctx.finish(rec,r)) return false;
      s.hits=0;
    } else {
      s.hits=(s.hits||0)+1;
      // The active anvil shows the output and strike count at the crosshair.
    }
    ctx.changed();
    return true;
  }
  function program(rec,action,target) {
    if(!near(rec))return false;
    if(sockets.includes(action))return devices.change(rec,action);
    if(action==='eject-drive' || action==='eject-program' || ctx.media.has(action)){
      const ok=action==='eject-drive'?ctx.media.eject(rec,'drive',ctx):
        action==='eject-program'?ctx.media.eject(rec,'program',ctx):ctx.media.install(rec,action,ctx);
      if(ok){
        ctx.brain(rec);
        if(computer(rec))devices.repaint(rec);
      }
      return ok;
    }
    if(kind(rec)!==terminal && !computer(rec))return false;
    const s=rec.shop;
    if(action==='insert' && !s.board) {
      if(!ctx.take('circuit_board')) {ctx.tip('Bring a blank magi-circuit');return false;}
      s.board=true;rec.graph=null;rec.brain=null;
      if(computer(rec)){ctx.brain(rec);devices.repaint(rec);}
    } else if(action==='eject' && s.board && !rec.graph && computer(rec)){
      if(!ctx.receive(['circuit_board']))return false;
      s.board=false;ctx.brain(rec);devices.repaint(rec);
    } else if(!s.board || (computer(rec) && !online(rec))) return false;
    else if(action==='stock') {
      // Ordinary Blueprint cards. An installed board can be edited like any other piece.
      const graph={name:'Drive control',kind:rec.kind,vars:[],events:[],pages:[{kind:'state',name:'Main',
        nodes:[{id:1,type:'interact',set:{},x:40,y:40},{id:2,type:'sendmsg',set:{target:'Network',message:'Run',type:'',kind:''},x:300,y:40}],
        wires:[{from:[1,''],to:[2,'']}]}]};
      ctx.write(rec,graph);
    } else if(action==='link' && kind(target)===trip && near(target)) {
      ctx.link(rec,target);
    } else if(action==='run' && rec.graph) {
      ctx.run(rec);
    } else if(action==='edit') return ctx.edit(rec);
    else return false;
    ctx.changed();return true;
  }
  function signal(from,to,message) {
    if((kind(from)!==terminal && !online(from)) || !from.shop.board || kind(to)!==trip || !near(from)) return false;
    const cmd=message.trim().toLowerCase();
    if(cmd==='stop') return stop(to);
    if(cmd==='run') return queue(to,to.shop.selected,4);
    return false;
  }
  function controls(rec) {
    if(!rec?.shop) return [];
    const s=rec.shop;
    if(blower(rec))return air.controls(rec,()=>pump(rec),()=>stop(rec),jobs.has(rec));
    if(kind(rec)==='drive_clutch') return [[s.open?'Engage clutch':'Disengage clutch',()=>{
      s.open=!s.open;ctx.repaint(rec);ctx.changed();
    }]];
    if(kind(rec)===trip) {
      if(jobs.has(rec))return [['Stop',()=>stop(rec)]];
      const gears=['Gears · '+GEARS[s.gear||0].name,()=>{if(near(rec) && !jobs.has(rec)){s.gear=((s.gear||0)+1)%GEARS.length;ctx.changed();}}];
      if(s.batch?.fault)return [gears,['Resume hammer',()=>queue(rec,s.selected,4)],['Stop',()=>stop(rec)]];
      const fixed=s.stock && !stock.empty(s.stock);
      return [
        gears,
        ...WORKSHOP_RECIPES.filter(r=>r.drive && !fixed).map(r=>['Set for '+MILL_ITEMS[r.output[0]].label+(s.selected===r.id?' ✓':''),()=>{if(near(rec)&&!jobs.has(rec)){lastFault.delete(rec);s.selected=r.id;ctx.changed();}}]),
        ...stock.controls(rec,recipe(s.selected)),
        ...(s.selected?[['Start up to four batches',()=>queue(rec,s.selected,4)]]:[])
      ];
    }
    const rows=devices.controls(rec);
    if(kind(rec)!==terminal && !computer(rec)) return rows;
    rows.push(...ctx.media.choices(rec,ctx,action=>program(rec,action)));
    if(!s.board)return [...rows,['Insert blank magi-circuit',()=>program(rec,'insert'),'circuit_board']];
    if(computer(rec) && !rec.graph)rows.push(['Eject blank magi-circuit',()=>program(rec,'eject'),'circuit_board']);
    if(computer(rec) && !online(rec))return rows;
    return [
      ...rows,
      ...(rec.graph?[[computer(rec)?'Run program':'Turn crank · Run',()=>program(rec,'run')]]:[['Write starter program',()=>program(rec,'stock')]]),
      ['Edit Blueprint',()=>program(rec,'edit')],
      ...ctx.nearby().filter(r=>kind(r)===trip && near(r)).map(r=>[(rec.links.includes(r.refId)?'Unlink ':'Link ')+r.name+' '+r.refId,()=>program(rec,'link',r)])
    ];
  }
  return {tick,hand,queue,forget,controls,program,signal,devices,restore,returns,air,status,
    read:rec=>(kind(rec)===terminal || computer(rec)) && rec.shop.board?boardPattern(rec.graph):null,
    image:rec=>(kind(rec)===terminal || computer(rec)) && rec.shop.board?boardImage(rec.graph):null,
    waiting:rec=>!!jobs.get(rec)?.waiting,active:rec=>jobs.has(rec)};
}
