// Player feedback shares the game clock. One small pool serves both forging and breaking.
import {ANVIL_FACE,DETAIL} from './bench-art.js';
import {BITS} from './world.js';
import * as THREE from './shared/three.module.min.js';

export function makeStrikes(scene,particlesOn) {
  const meter=document.createElement('div');
  meter.id='strikeMeter';
  meter.hidden=true;
  meter.innerHTML='<div><span></span><b></b></div><i role="progressbar" aria-valuemin="0" aria-valuemax="100"><em></em></i>';
  document.body.appendChild(meter);
  const title=meter.querySelector('span'),numbers=meter.querySelector('b'),bar=meter.querySelector('i'),fill=bar.firstChild;
  let remaining=0;
  function show(name,ratio,detail='',blocked=false,forge=false) {
    remaining=.28;
    meter.classList.toggle('forging',forge);
    const pct=Math.min(100,Math.max(0,Math.floor(ratio*100)));
    const caption=detail || pct+'%';
    if(title.textContent!==name){title.textContent=name;bar.setAttribute('aria-label',name);}
    if(numbers.textContent!==caption)numbers.textContent=caption;
    if(bar.getAttribute('aria-valuenow')!==String(pct)){
      bar.setAttribute('aria-valuenow',String(pct));
      fill.style.transform='scaleX('+pct/100+')';
    }
    meter.classList.toggle('needsTool',blocked);
    if(meter.hidden)meter.hidden=false;
  }
  const pool=Array.from({length:32},()=>({pos:new THREE.Vector3(),v:new THREE.Vector3(),life:0}));
  const shape=new THREE.Object3D(),shade=new THREE.Color();
  let chips,cursor=0;
  function burst(hit,tool,finish=false) {
    if(!particlesOn())return;
    if(!chips){
      chips=new THREE.InstancedMesh(new THREE.BoxGeometry(),new THREE.MeshBasicMaterial(),pool.length);
      chips.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
      chips.frustumCulled=false;
      scene.add(chips);
    }
    const hot=tool==='hammer',wood=tool==='axe';
    const face=hit.before && hit.bit ? hit.before.map((v,i)=>v-hit.bit[i]):[0,1,0];
    const xyz=hit.bit?hit.bit.map((v,i)=>(v+.5+face[i]*1.1)/BITS):[hit.x+.5,hit.y+1,hit.z+.5];
    for(let i=0;i<(finish?13:5);i++){
      const c=pool[cursor++%pool.length];
      c.pos.set(...xyz);
      c.v.set(face[0]*1.2+Math.random()*2-1,1+Math.random()*1.6,face[2]*1.2+Math.random()*2-1);
      c.life=.18+Math.random()*.22;
      c.size=(hot ? .015 : .032)*(.65+Math.random());
      c.colour=hot?0xffb92f:wood?0xb57c42:tool==='shovel'?0x996740:0xb9ada0;
    }
    chips.visible=true;
  }
  function tick(dt) {
    if(!meter.hidden && (remaining-=dt)<=0)meter.hidden=true;
    if(!chips?.visible)return;
    if(!particlesOn())return clearChips();
    let n=0;
    for(const c of pool){
      if(c.life<=0 || (c.life-=dt)<=0)continue;
      c.v.y-=12*dt;
      c.pos.addScaledVector(c.v,dt);
      const s=c.size*Math.min(1,c.life*8);
      shape.position.copy(c.pos);
      shape.rotation.set(c.life*12,c.life*19,c.life*8);
      shape.scale.set(s,s*1.55,s*.8);
      shape.updateMatrix();
      chips.setMatrixAt(n,shape.matrix);
      chips.setColorAt(n++,shade.setHex(c.colour).multiplyScalar(.66+c.life*1.9));
    }
    chips.count=n;chips.visible=!!n;
    if(n){chips.instanceMatrix.needsUpdate=true;chips.instanceColor.needsUpdate=true;}
  }
  function clearChips(){
    for(const c of pool)c.life=0;
    if(chips)chips.visible=false;
  }
  return {show,tick,burst,reset(){meter.hidden=true;clearChips();}};
}

// Front faces point along local +Z. Rotate that normal to +Y, including on a turned anvil.
// Use the actual underside, including off-centre details like the end of the wire.
export function restOnAnvil(model,top){
  const face=ANVIL_FACE;
  model.rotation.x=-Math.PI/2;
  const box=new THREE.Box3().setFromObject(model);
  const scale=Math.min(1,(face.width-1)/DETAIL/(box.max.x-box.min.x),
    (face.depth-1)/DETAIL/(box.max.z-box.min.z));
  model.scale.setScalar(scale);
  model.position.set((face.x+face.width/2)/DETAIL-.5-(box.min.x+box.max.x)*scale/2,
    top+.001-box.min.y*scale,
    (face.z+face.depth/2)/DETAIL-.5-(box.min.z+box.max.z)*scale/2);
}

// A shared unfinished model per recipe and strike. Geometry belongs to the item cache.
const patterns=new Map();
export function forgePreview(base,recipe,done,geometry) {
  if(!base)return;
  const old=base.getObjectByName('forgePreview');
  if(old)base.remove(old);
  if(!recipe || !done)return;
  const key=recipe.id+'/'+done;
  if(!patterns.has(key)){
    const progress=done/recipe.strikes;
    const surface=new THREE.MeshBasicMaterial({color:0xffba49,transparent:true,opacity:.24+progress*.6,depthWrite:false});
    const model=new THREE.Mesh(geometry,surface);
    model.name='forgePreview';
    const edges=new THREE.LineSegments(new THREE.EdgesGeometry(geometry,35),
      new THREE.LineBasicMaterial({color:0xffdf87,transparent:true,opacity:.30,depthWrite:false}));
    model.add(edges);
    if(!base.geometry.boundingBox)base.geometry.computeBoundingBox();
    restOnAnvil(model,base.geometry.boundingBox.max.y);
    patterns.set(key,model);
  }
  base.add(patterns.get(key).clone());
}
