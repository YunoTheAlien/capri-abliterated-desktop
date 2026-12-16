import { WORKSHOP_RECIPES } from './workshop.js';
// Stock survival recipes. A modded piece can expose the same working surface through a use zone.
const logs = ['log', 'log_stripped', 'trunk_white', 'trunk_mid', 'trunk_pine', 'trunk_acacia', 'trunk_jungle'];
export const SPOT_COST = [{ items: ['rocks','small_stone'], label: 'loose stones', count: 3 }, { items: ['stick'], count: 4 }];
export const RECIPES = [
  ...WORKSHOP_RECIPES,
  {id:'garden_shears',label:'Bind clippers',stations:['stone','bench'],inputs:[
    {items:['flint'],count:2},{items:['stick'],count:2},{items:['fibre','bark','leaf_litter'],label:'binding',count:1}
  ],output:['garden_shears',1]},
  { id: 'knap-head', label: 'Shape a stone head', stations: ['stone','bench'], inputs: [{items:['rocks','small_stone'],label:'loose stones',count:2}], output:['flint',1] },
  ...[['stone_hatchet','Bind a stone hatchet'],['stone_pick','Bind a stone pick']].map(([item,label]) => ({
    id:item, label, stations:['stone','bench','pack'], inputs:[{items:['flint'],count:1},{items:['stick'],count:1},{items:['bark','fibre','leaf_litter'],label:'binding',count:1}], output:[item,1]
  })),
  {id:'join-chest',label:'Build a wooden chest',stations:['bench'],inputs:[
    {items:['planks'],count:4},{items:['bark','fibre','leaf_litter'],label:'binding',count:2}
  ],output:['wood_chest',1]},
  {id:'stitch-pack',label:'Make a backpack',stations:['bench'],inputs:[{items:['bark','fibre'],label:'bark or fibre',count:8},{items:['stick'],count:2}],output:['backpack',1]},
  {id:'field-roll',label:'Make a field tool roll',stations:['bench'],inputs:[{items:['bark','fibre'],label:'bark or fibre',count:4},{items:['stick'],count:2}],output:['field_tool_roll',1]},
  { id:'pack-cobble', label:'Pack a cobblestone block', stations:['stone','bench'], inputs:[{items:['rocks','small_stone'],label:'loose stones',count:8}], output:['cobble',1] },
  { id: 'split-boards', label: 'Split boards', stations: ['stone', 'bench'], inputs: [{ items: logs, count: 1 }], output: ['planks', 2] },
  { id:'pack-gravel', label:'Pack gravel', stations:['stone','bench'], inputs:[{items:['gravel'],count:4}], output:['gravel_dirt',1] },
  { id:'pack-snow', label:'Pack snow', stations:['stone','bench'], inputs:[{items:['snowball'],count:4}], output:['snow',1] },
  { id:'lay-bricks', label:'Set bricks in clay', stations:['bench'], inputs:[{items:['loose_brick'],count:4},{items:['clay'],count:1}], output:['brick',1] },
  { id: 'cut-sticks', label: 'Cut sticks', stations: ['stone', 'bench'], inputs: [{ items: ['planks'], count: 1 }], output: ['stick', 4] },
  { id: 'make-table', label: 'Make a work table', stations: ['stone', 'bench'], inputs: [{ items: ['planks'], count: 4 }, { items: ['stick'], count: 4 }], output: ['table', 1] },
  { id: 'make-fence', label: 'Join fence rails', stations: ['bench'], inputs: [{ items: ['planks'], count: 2 }, { items: ['stick'], count: 2 }], output: ['fence_wood', 1] }
];

// Pick only the required records, in bag order. A failed transaction leaves the bag untouched.
export function ingredients(bag, inputs) {
  const selected = new Set();
  for (const { items, count } of inputs) {
    let left = count;
    for (let i = 0; i < bag.length && left; i++) {
      if (!selected.has(i) && items.includes(bag[i].item)) { selected.add(i); left--; }
    }
    if (left) return null;
  }
  return selected;
}

export function stoneSpot() {
  const grid = Array(4096).fill(0);
  const bit = (x,y,z,colour) => { grid[(y*16+z)*16+x] = (0xff000000 | colour) >>> 0; };
  // Each pair describes one row of the slab. The lower strata break differently from the worn top.
  const strata = [
    [[5,9],[4,11],[3,12],[3,12],[2,12],[2,12],[3,12],[3,11],[4,11],[5,9]],
    [[5,10],[4,11],[3,12],[3,12],[3,12],[3,12],[3,11],[4,11],[4,10],[6,9]],
    [[6,9],[5,11],[4,11],[3,11],[3,12],[4,11],[4,11],[5,10],[6,9]]
  ];
  const stone = [0x635d57, 0x817a70, 0xa79e8e];
  strata.forEach((rows,y) => rows.forEach(([lo,hi],row) => {
    for(let x=lo;x<=hi;x++) bit(x,y,row+3,stone[y]);
  }));
  for (const [x,z] of [[4,6],[5,5],[6,5],[7,4],[8,4],[9,4],[10,4]]) bit(x,2,z,0xbdb2a0);
  for (const [x,z] of [[5,10],[6,10],[7,9],[8,9],[9,8],[10,8]]) bit(x,2,z,0x938979);
  function branch(path, bark) {
    path.forEach(([x,z],i) => bit(x,0,z,i === 0 || i === path.length-1 ? 0xbd8958 : bark));
  }
  branch([[1,4],[1,5],[1,6],[1,7],[0,8],[0,9],[0,10]],0x62402c);
  branch([[2,2],[3,2],[4,1],[5,1],[6,1],[7,1],[8,1],[9,1]],0x805635);
  branch([[10,1],[11,2],[12,2],[13,3],[14,3]],0x64422c);
  branch([[14,4],[14,5],[14,6],[15,7],[15,8],[15,9],[15,10],[14,11]],0x825b3b);
  branch([[8,14],[9,14],[10,14],[11,13],[12,13],[13,12]],0x69452e);
  branch([[1,11],[2,12],[3,12],[4,13],[5,14],[6,14],[7,14]],0x825535);
  bit(2,0,6,0x8b6442); bit(3,0,5,0xb28659); bit(13,0,6,0xa77446);
  return { name: 'Stone crafting spot', kind: 'Workstation', version: 1, icon: 'stone', size: [1,1,1],
    cells: [], bits: [[0,0,0,0,grid]], joints: [], zones: [{ name: 'Work surface', kind: 'use', station: 'stone', cells: [[0,0,0]] }] };
}

// Repeatable shore-to-shore sections rotate and use the ordinary solid-cell blueprint path.
export const FOOTBRIDGE = { name: 'Timber footbridge', version: 1, kind: 'Crossings', icon: 'planks',
  size: [2,1,4], cells: Array.from({length:8},(_,i)=>[i%2,0,Math.floor(i/2),'planks',0]), bits: [] };

// Each row records which of the two lanes needed timber at survey time. Rebuild the same
// priced shape on load, even if someone has since put a block in the way.
export const BRIDGE_KEY = ':stock:timber-footbridge';
export const MAX_SPAN = 24;
export function timberSpan(plan) {
  const { eastWest, rows } = plan;
  if (typeof eastWest !== 'boolean' || !Array.isArray(rows) || !rows.length || rows.length > MAX_SPAN) return null;
  const cells = [];
  let continuous = 3;
  for (const [along, mask] of rows.entries()) {
    if (![1,2,3].includes(mask)) return null;
    continuous &= mask;
    for (let lane = 0; lane < 2; lane++) if (mask & (1 << lane)) {
      const [x,z] = eastWest ? [along,lane] : [lane,along];
      cells.push([x,0,z,'planks',0]);
    }
  }
  if (!continuous) return null;
  const size = eastWest ? [rows.length,1,2] : [2,1,rows.length];
  return {...FOOTBRIDGE, size, cells, span:{eastWest, rows:rows.slice()}};
}
