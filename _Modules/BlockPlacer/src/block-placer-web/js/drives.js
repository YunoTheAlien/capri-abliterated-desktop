// Game balance units per shared shaft. A clutch selects the source speed.
// A faster output draws more shaft torque, including when two branches run together.
export const DRIVERS = {
  watermill:{rpm:12, torque:10},
  windmill:{rpm:24, torque:5}
};
export const GEARS = [
  {name:'Direct',ratio:1}, {name:'Small drives large',ratio:0.5}, {name:'Large drives small',ratio:2}
];
export function driveState(sources,loads) {
  const active=sources.filter(s=>s && s.rpm>0 && s.torque>0);
  if(!active.length) return {fault:'idle'};
  // Only a matching speed can join the fast shaft. Freewheels isolate the rest.
  const rpm=Math.max(...active.map(s=>s.rpm));
  const torque=active.reduce((n,s)=>n+(s.rpm===rpm?s.torque:0),0);
  const output=loads.map(l=>rpm*l.ratio);
  const draw=loads.reduce((n,l)=>n+l.torque*l.ratio,0);
  const fault=draw>torque?'knock':loads.some((l,i)=>output[i]<l.min)?'slip':null;
  return {fault,rpm,torque,draw,output};
}

// Global admission per listener, independent of the number of machines in earshot.
// A persistent fault gets one chance to sound. Muted or distant events are discarded.
export function soundGate() {
  let faultAt=-Infinity, lastAttempt=-Infinity, workAt=-Infinity;
  return (kind,now,distance,enabled=true)=>{
    if(!enabled || !(distance<12) || kind==='idle') return 0;
    const fault=kind==='slip' || kind==='knock';
    if(fault) {
      const quiet=now-lastAttempt>=4500;
      lastAttempt=now;
      if(!quiet) return 0;
      faultAt=now;
    } else {
      if(now-workAt<300 || now-faultAt<380) return 0;
      workAt=now;
    }
    return (1-distance/12)**2 * (fault ? .048 : .033);
  };
}
export function playStrike(audio,kind,gain) {
  const t=audio.currentTime;
  const tone=(start,end,delay,duration,level,type)=>{
    const osc=audio.createOscillator(),env=audio.createGain(),at=t+delay;
    osc.type=type;
    osc.frequency.setValueAtTime(start,at);
    osc.frequency.exponentialRampToValueAtTime(end,at+duration);
    env.gain.setValueAtTime(.00001,at);
    env.gain.exponentialRampToValueAtTime(gain*level,at+.006);
    env.gain.exponentialRampToValueAtTime(.00001,at+duration);
    osc.connect(env).connect(audio.destination);
    osc.start(at);osc.stop(at+duration+.01);
  };
  if(kind==='slip') tone(510,1040,0,.14,.72,'triangle');
  else if(kind==='knock') {
    tone(145,51,0,.17,1,'triangle'); tone(120,45,.13,.13,.6,'triangle');
  } else {
    tone(260,70,0,.11,1,'triangle');tone(980,940,0,.28,.56,'sine');tone(1530,1520,0,.16,.23,'sine');
  }
}

// A board is drawn from its actual instructions. Exclude graph pan, layout, title and timestamps.
export function boardPattern(graph) {
  const pages=graph?.pages || [];
  const cards=pages.reduce((n,p)=>n+p.nodes.filter(c=>c.type!=='state').length,0);
  if(!cards) return {cards:0,traces:[]};
  const sortKeys=(_,v)=>v && typeof v==='object' && !Array.isArray(v)
    ? Object.fromEntries(Object.keys(v).sort().map(k=>[k,v[k]])):v;
  const source=JSON.stringify([graph.vars,graph.events,pages.map(p=>[p.name,p.kind,
    p.nodes.map(n=>[n.id,n.type,n.set]),p.wires])],sortKeys);
  let seed=2166136261;
  for(let i=0;i<source.length;i++) seed=Math.imul(seed^source.charCodeAt(i),16777619);
  const roll=limit=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return Math.floor(seed*limit/4294967296);};
  const sites=Array.from({length:48},(_,i)=>i);
  const traces=[];
  for(let i=0;i<Math.min(48,cards*2);i++) {
    const site=sites.splice(roll(sites.length),1)[0];
    traces.push([site%8,Math.floor(site/8),roll(4),roll(3)]);
  }
  return {cards,traces};
}

export function boardImage(graph) {
  const {traces}=boardPattern(graph);
  const canvas=document.createElement('canvas');canvas.width=164;canvas.height=124;
  const ctx=canvas.getContext('2d');
  const box=(x,y,w,h,col)=>{ctx.fillStyle=col;ctx.fillRect(x,y,w,h);};
  box(0,0,164,124,'#ba8549');box(2,2,160,120,'#173b32');
  // Fixed edge contacts are part of the socket. A blank substrate has no routes or chips.
  for(let x=10;x<160;x+=12) box(x,115,7,8,'#dbab60');
  for(const x of [6,154])for(const y of [6,106]) {
    box(x-2,y-2,8,8,'#926536');box(x,y,4,4,'#171d1d');
  }
  let last=[82,116];
  for(const [x,y,d,k] of traces) {
    const at=[12+x*20,11+y*18];
    for(const offset of [-3,2]) {
      const colour=offset===2?'#e5a956':'#a56b37';
      box(Math.min(last[0],at[0])+offset,last[1]+offset,Math.abs(last[0]-at[0])+2,2,colour);
      box(at[0]+offset,Math.min(last[1],at[1])+offset,2,Math.abs(last[1]-at[1])+2,colour);
    }
    last=at;
  }
  for(const [i,[x,y,d,k]] of traces.entries()) {
    ctx.save();ctx.translate(12+x*20,11+y*18);ctx.rotate(d*Math.PI/2);
    box(-10,-1,13,2,'#dfa052');box(1,-10,2,11,'#dfa052');box(-9,-2,4,4,'#ffe899');
    if(i===0 || k===0) {
      for(let y=-4;y<6;y+=4) box(-7,y,14,2,'#e3c685');
      box(-5,-6,10,12,'#08181d');box(-3,-4,5,3,'#51d4c2');
    } else box(0,-7,4,4,k===1?'#7edbd1':'#ffe997');
    ctx.restore();
  }
  return canvas.toDataURL();
}
