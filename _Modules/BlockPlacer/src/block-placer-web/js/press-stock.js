// A loaded hammer keeps whole batches of one recipe. A full output stops the
// job before another input is spent. Input and output travel with the saved piece.
export function pressStock(ctx) {
  const label=r=>ctx.label(r.output[0]);
  const empty=bin=>!bin.output && !bin.batches;
  const room=(bin,r)=>bin.output+r.output[1]<=ctx.limit(r.output[0]);
  const ready=(bin,r)=>bin.batches>0 && room(bin,r);
  const input=(r,n)=>r.inputs.flatMap(row=>Array(n*row.count).fill(row.items[0]));
  const contents=(bin,r)=>input(r,bin.batches).concat(Array(bin.output).fill(r.output[0]));
  function change(rec,op,r) {
    const s=rec.shop, bin=s.stock;
    if(!r?.drive || !ctx.reach(...rec.origin))return false;
    if(op==='storage') {
      if(bin) {
        if(!empty(bin)){ctx.tip('Unload the hammer first');return false;}
        delete s.stock;
      } else s.stock={batches:0,output:0};
    } else if(!bin)return false;
    else if(op==='load') {
      // All current hammer recipes have a single, exact ingredient per input slot.
      // Never convert a substitute or a unique item to a generic name.
      if(r.inputs.some(row=>row.items.length!==1))return false;
      let n=Math.min(4,...r.inputs.map(row=>Math.floor(ctx.limit(row.items[0])/row.count)-bin.batches));
      if(!n){ctx.tip('Input full');return false;}
      while(n>0 && !ctx.load(r.inputs.map(row=>({...row,count:row.count*n}))))n--;
      if(!n){ctx.missing(r);return false;}
      bin.batches+=n;
    } else if(op==='collect') {
      if(!bin.output || !ctx.receive(Array(bin.output).fill(r.output[0])))return false;
      bin.output=0;
    } else if(op==='unload') {
      if(empty(bin) || !ctx.receive(contents(bin,r)))return false;
      bin.batches=bin.output=0;
    } else return false;
    ctx.changed();return true;
  }
  function finish(rec,r) {
    const bin=rec.shop.stock;
    if(!bin)return ctx.finish(rec,r);
    if(!ready(bin,r))return false;
    bin.batches--;bin.output+=r.output[1];
    ctx.changed();return true;
  }
  function controls(rec,r) {
    if(!r?.drive)return [];
    const bin=rec.shop.stock;
    const rows=[ [bin?'Use carried items':'Use machine storage',()=>change(rec,'storage',r)] ];
    if(bin){
      rows.push(['Load up to four batches · '+bin.batches+' ready',()=>change(rec,'load',r)],
        ['Collect '+label(r)+' · '+bin.output+' / '+ctx.limit(r.output[0]),()=>change(rec,'collect',r),r.output[0]]);
      if(!empty(bin))rows.push(['Unload all',()=>change(rec,'unload',r)]);
    }
    return rows;
  }
  return {ready,finish,controls,contents,empty,room};
}
