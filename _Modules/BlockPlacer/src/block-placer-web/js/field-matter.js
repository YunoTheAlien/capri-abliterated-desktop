// Portable matter uses whole units. The charge is part of a packed tank's item ID because
// Storage, blueprint slots and loose drops all exchange item names.
export const TANK = 'matter_storage_tank', CAPACITY = 16, INITIAL_CHARGE = 8;
export const packedTank = charge => charge ? TANK+'_'+charge : TANK;
export const tankItems = new Map(Array.from({length:CAPACITY+1}, (_,charge) => [packedTank(charge),charge]));
export const CANISTERS = ['matter_canister_empty','matter_canister_1','matter_canister_half','matter_canister_3','matter_canister_full'];
export const FIELD_EXCHANGE = [
  {id:'convert-rock', label:'Convert a loose stone', inputs:[{items:['rocks','small_stone'],count:1}], change:1},
  {id:'convert-bark', label:'Convert bark', inputs:[{items:['bark'],count:1}], change:1},
  {id:'convert-cobble', label:'Convert cobblestone', inputs:[{items:['cobble'],count:1}], change:5},
  {id:'form-stone', label:'Form a loose stone', output:'rocks', change:-2},
  {id:'form-stick', label:'Form a stick', output:'stick', change:-2},
  {id:'form-canister', label:'Form an empty canister', output:'matter_canister_empty', change:-2},
  {id:'fill-canister',label:'Fill a canister'},
  {id:'drain-canister',label:'Drain a canister'}
];
// Finish partial canisters first. A transfer stops at either vessel's remaining capacity.
export function tankExchange(rule,bag,stored) {
  if (rule.change != null) return rule;
  const fill = rule.id === 'fill-canister', order = fill ? [3,2,1,0] : [1,2,3,4];
  const charge = order.find(n => bag.some(e => e.item === CANISTERS[n]));
  if (charge == null) return {reason:fill ? 'Needs a canister with room' : 'Needs a charged canister'};
  const change = fill ? -Math.min(4-charge,stored) : Math.min(charge,CAPACITY-stored);
  if (!change) return {reason:fill ? 'The tank is empty' : 'The tank is full'};
  return {...rule,change,inputs:[{items:[CANISTERS[charge]],count:1}],output:CANISTERS[charge-change]};
}
