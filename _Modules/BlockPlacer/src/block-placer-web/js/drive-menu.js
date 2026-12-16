// Work with the drives themselves. Totals are a view, never a second inventory.
export function networkView(drives,limit){
  const totals=new Map(), rooms=[];
  let capacity=0,used=0;
  for(const {ch} of drives){
    const own=new Map();
    for(const item of ch.items)own.set(item,(own.get(item)||0)+1);
    let stacks=0;
    for(const [item,n] of own){
      totals.set(item,(totals.get(item)||0)+n);
      stacks+=Math.ceil(n/limit(item));
    }
    rooms.push({ch,own,free:Math.max(0,ch.size-stacks)});
    capacity+=ch.size;used+=stacks;
  }
  // Plan a single click before mutating anything. Fill existing stacks across
  // the whole network before opening another slot. One click moves at most one stack.
  function plan(item,deposit,count){
    const size=limit(item), moves=new Map();
    let rest=Math.min(size,count);
    for(const {ch,own} of rooms){
      const n=own.get(item)||0;
      const room=deposit?(size-n%size)%size:n, move=Math.min(room,rest);
      if(move){moves.set(ch,move);rest-=move;}
      if(!rest)break;
    }
    if(deposit && rest)for(const {ch,free} of rooms)if(free){
      moves.set(ch,(moves.get(ch)||0)+rest);break;
    }
    return moves;
  }
  return {totals,capacity,used,plan};
}

export function openDriveMenu(ctx,rec,deposit=false,filter=''){
  const drives=ctx.drives(rec);
  if(!drives.length){ctx.tip('Connect an online magi-drive');return;}
  const view=networkView(drives,ctx.limit);
  const source=deposit?ctx.carried():view.totals;
  const items=[...source.entries()].filter(([id])=>ctx.look(id) && (!deposit || ctx.canStore(id)))
    .sort(([a],[b])=>ctx.look(a).label.localeCompare(ctx.look(b).label));
  const redraw=mode=>openDriveMenu(ctx,rec,mode,search.value);
  const entries=[
    ['Take',()=>redraw(false)],['Store',()=>redraw(true)],['Close',()=>{}],
    ...items.map(([id])=>[ctx.look(id).label,()=>{
      // The window may have been open during a disconnect or an inventory change.
      if(deposit && !ctx.canStore(id))return;
      const live=networkView(ctx.drives(rec),ctx.limit);
      const available=deposit?ctx.carried().get(id)||0:ctx.room(id);
      const moves=live.plan(id,deposit,available);
      const n=[...moves.values()].reduce((a,b)=>a+b,0);
      if(!n)ctx.tip(deposit?'No room on the drives':'No room or no stock');
      else if(ctx.transfer(id,n,deposit)){
        for(const [ch,amount] of moves){
          if(deposit)for(let i=0;i<amount;i++)ch.items.push(id);
          else {
            let left=amount;
            ch.items=ch.items.filter(name=>name!==id || left--<=0);
          }
        }
        ctx.changed();
      }
      redraw(deposit);
    }])
  ];
  const menu=ctx.show(entries), [take,store,close,...buttons]=menu.querySelectorAll('button');
  const head=document.createElement('div');head.className='driveHead';
  const title=document.createElement('strong');title.textContent='Magi-storage';
  const usage=document.createElement('span');
  usage.textContent=drives.length+(drives.length===1?' drive':' drives')+' · '+view.used+' / '+view.capacity+' slots';
  const search=document.createElement('input');search.type='search';search.value=filter;
  search.placeholder=deposit?'Search carried items':'Search linked drives';
  search.setAttribute('aria-label',search.placeholder);
  search.addEventListener('keydown',e=>{if(e.code!=='Escape')e.stopPropagation();});
  const tabs=document.createElement('div');tabs.append(take,store);
  (deposit?store:take).classList.add('active');
  const tip=document.createElement('small');tip.textContent='Click an item to move up to one stack';
  head.append(title,usage,close,tabs,search,tip);menu.prepend(head);
  buttons.forEach((b,i)=>{
    const [id,n]=items[i], img=document.createElement('img'), count=document.createElement('b');
    img.src=ctx.look(id).icon;img.alt='';b.prepend(img);count.textContent=n;b.append(count);
  });
  const none=document.createElement('p');menu.append(none);
  search.oninput=()=>{
    const q=search.value.trim().toLowerCase();
    for(const [i,b] of buttons.entries())b.hidden=!entries[i+3][0].toLowerCase().includes(q);
    none.hidden=buttons.some(b=>!b.hidden);none.textContent=q?'No matching items':deposit?'Nothing carried':'Drives empty';
    ctx.position(menu);
  };
  search.oninput();
}
