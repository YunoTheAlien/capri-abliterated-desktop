// The pick reads only rock already in memory. Classify the drops once, so
// the sample and the crucible agree on ore variants and usable crystals.
export function makeSampler(blocks,parts,recipes,radius=5) {
  const goals=[['iron','Iron','raw_iron'],['copper','Copper','raw_copper'],['grow-chip','Crystal','rough_amethyst']];
  const wanted=new Map();
  goals.forEach(([id],index)=>{
    for(const item of recipes.find(r=>r.id===id).inputs[0].items)wanted.set(item,index);
  });
  const minerals=blocks.list.map(block=>{
    for(const [item,min,,chance] of parts[block?.name] || []){
      if(wanted.has(item) && min>0 && (chance===undefined || chance===1))return {item,index:wanted.get(item)};
    }
  });
  const offsets=[];
  for(let x=-radius;x<=radius;x++)for(let z=-radius;z<=radius;z++)for(let y=-radius;y<=radius;y++){
    const d=x*x+y*y+z*z;
    if(d<=radius*radius)offsets.push({x,y,z,d});
  }
  offsets.sort((a,b)=>a.d-b.d);
  return (world,x,y,z,yaw)=>{
    const finds=goals.map(([id,name,icon])=>({id,name,icon}));
    const sin=Math.sin(yaw),cos=Math.cos(yaw);
    let missing=false,remaining=finds.length;
    for(const p of offsets){
      const block=world.peek(x+p.x,y+p.y,z+p.z);
      if(block===undefined){missing=true;continue;}
      const ore=minerals[block];
      if(!ore || finds[ore.index].trace)continue;
      const forward=-p.x*sin-p.z*cos,right=p.x*cos-p.z*sin;
      const towards=[];
      if(Math.abs(forward)>.42*Math.hypot(p.x,p.z))towards.push(forward>0?'ahead':'behind');
      if(Math.abs(right)>.42*Math.hypot(p.x,p.z))towards.push(right>0?'right':'left');
      if(p.y)towards.push(p.y>0?'up':'down');
      const trace=p.d===0?'Here':(p.d<=4?'Close':'Faint')+' · '+towards.join(', ');
      Object.assign(finds[ore.index],{icon:ore.item,trace});
      if(!--remaining)break;
    }
    return {radius,finds,partial:missing};
  };
}
