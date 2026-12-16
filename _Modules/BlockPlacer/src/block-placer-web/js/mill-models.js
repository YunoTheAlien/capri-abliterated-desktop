// The fine drawings supply world, held and inventory views. Only the editable save grid is reduced.
import { coarseGrid } from './bench-art.js';
const definitions={
  computer_case:'Desktop computer', rack_server:'Rack server', crt_display:'CRT display',
  cpu_card:'CPU card', ram_card:'RAM pair', gpu_card:'Graphics card', storage_drive:'Magi-drive',
  wood_chest:'Wooden chest', calcite_chip:'Calcite chip',
  cross_peen_hammer:'Smithing hammer', crucible:'Clay crucible',
  double_bellows:'Double bellows', anvil:'Anvil', small_gear:'Small wooden gear', large_gear:'Large wooden gear',
  gear:'Iron gear', drive_belt:'Belt and shaft', drive_clutch:'Clutch', metal_wire:'Copper wire',
  watermill:'Watermill', windmill:'Windmill', waterwheel_trip_hammer:'Trip hammer',
  steel_ingot:'Steel ingot', charcoal:'Charcoal', bone_fragments:'Bone fragments',
  magi_chip:'Magi-chip', circuit_board:'Blank magi-circuit', magi_terminal:'Crank programmer'
};
export const MILL_ITEMS=Object.fromEntries(Object.entries(definitions).map(([id,label])=>[id,{label}]));
export const MACHINES=new Set(['wood_chest','computer_case','rack_server','crt_display','crucible','double_bellows','anvil','drive_belt','drive_clutch','watermill','windmill','small_gear','large_gear','waterwheel_trip_hammer','magi_terminal']);

export function drawMill(id,put,layer='all') {
  const g=coarseGrid(id,layer);
  for(let i=0;i<g.length;i++) if(g[i])put(i&15,i>>8,(i>>4)&15,g[i]&0xffffff);
}
