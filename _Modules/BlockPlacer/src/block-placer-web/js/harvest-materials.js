// Loose material names are stable inventory IDs. Only build a voxel grid when a view requests it.
import { MORE, GEM_NAMES, CAVE_NAMES, FLOWSTONE_NAMES } from './kenney.js';

export const materials = Object.create(null);
export const mineralDrops = Object.create(null);
const labels = new Map(MORE.map(([name,label]) => [name,label]));
function part(id,label,shape,colour) {
  materials[id] = {id,label,shape,colour};
  return id;
}

const metals = {
  iron:0xc68d70, browniron:0x885332, copper:0xf37836, tin:0x78a6b7, silver:0xd1e3f4, gold:0xffbc2b
};
for (const [name,colour] of Object.entries(metals)) {
  part('raw_'+name,'Raw '+(name==='browniron'?'brown iron':name),'ore',colour);
  if (name==='browniron') continue;
  const metal = name[0].toUpperCase()+name.slice(1);
  part(name+'_ingot',metal+' ingot','ingot',colour);
  part(name+'_nugget',metal+' nugget','nugget',colour);
}
part('coal','Coal','coal',0x39404c);
part('diamond','Diamond','gem',0x56e4f0);
part('emerald','Emerald','gem',0x20ce7f);
part('ruby','Ruby','gem',0xe23856);

const stones = {
  aegirine:0x526d55, agate_blue:0x609fdf, agate_gray:0xa6a9ba, agate_green:0x57ad88,
  agate_moss:0x92aa67, agate_orange:0xe38849, agate_purple:0xa181bd, agate_red:0xcd5f45,
  amazonite:0x51bbc0, amber:0xec9320, amethyst:0xad70ed, ammolite:0x57ae9e, black_moonstone:0x65597a,
  carnotite:0xdacf35, celestine:0x8ac7f1, citrine:0xffb837, chalcanthite:0x3196ee,
  chrysoprase:0x66ca92, covellite:0x496eb3, crocoite:0xf56332, erythrite:0xc24479,
  eudialite:0xbf546c, fluorite:0x9c88d0, heliodor:0xdad370, howlite:0xe3dbd9,
  ilvaite:0x53505b, jade:0x48996a, jasper_red:0xbc4832, kyanite:0x4d87d0,
  lapis_lazuli:0x365cca, lepidolite:0xb589ba, moonstone:0xc0d7ed, morion_quartz:0x645a65,
  black_opal:0x446786, fire_opal:0xe56724, opal:0x9edcdb, picture_jasper:0xb5865e,
  prasiolite:0x8dc698, quartz:0xe3eaf3, rhodonite:0xc47383, rose_quartz:0xf4acbc,
  smokey_quartz:0x9c8275, sodalite:0x557dc2, sugilite:0x9353c4, tourmaline_green:0x56af72,
  tourmaline_paraiba:0x3ae2e5, tourmaline_pink:0xe2769f, vivianite:0x418e84, pyroxene:0x6b915f,
  galena:0x78839d, pyrite:0xd5ae51, hematite:0xa44b43
};
const glow = {apatite:0x61d7e4,calcite:0xffc785,esperite:0xdee55b,fluorite:0xc892ff,
  selenite:0xc7ebfb,sodalite:0xf3955b,willemite:0x96ee56};
const ore = new Set(['galena','pyrite','hematite']);
for (const [name,colour] of Object.entries(stones)) {
  const label=labels.get(name).toLowerCase();
  if (ore.has(name)) part('raw_'+name,'Raw '+label,'ore',colour);
  else part('rough_'+name,'Rough '+label,'crystal',colour);
}
for (const [name,colour] of Object.entries(glow))
  part('glow_'+name+'_shard','Glowing '+name+' shard','shard',colour);
part('turquoise_pebble','Turquoise pebble','nugget',0x21c2be);
part('yellow_crystal_shard','Yellow crystal shard','crystal',0xffdb45);
mineralDrops.stone_crystal_yellow = [['rocks',1,2],['yellow_crystal_shard',1,1]];
mineralDrops.crystal_yellow_block = [['yellow_crystal_shard',2,4]];
for (const name of [...GEM_NAMES,...CAVE_NAMES]) {
  if (name.startsWith('glow_')) {
    const family=name.split('_')[1];
    mineralDrops[name]=[['glow_'+family+'_shard',1,2],['rocks',1,2]];
  } else if (name.endsWith('_turquoise')) {
    const sand=name.includes('_red_')?'redsand':name.includes('_grey_')?'greysand':'sand';
    mineralDrops[name]=[[sand,1,1],['turquoise_pebble',1,2]];
  } else if (FLOWSTONE_NAMES.includes(name)) {
    mineralDrops[name]=[['rocks',1,2]];
  } else if (ore.has(name)) {
    mineralDrops[name]=[['rocks',1,2],['raw_'+name,1,1]];
  } else {
    const base=name.replace(/_(crystal|budding)$/,'');
    const rough=['rough_'+base,1,2];
    mineralDrops[name]=name.endsWith('_crystal')?[rough]:[['rocks',1,2],rough];
  }
}

part('gravel','Loose gravel','pebbles',0xa89580);
part('small_stone','Pebble','nugget',0x958a7d);
part('snowball','Snowball','ball',0xe8f5fd);
part('glass_shard','Glass shard','shard',0xb1e1de);
part('ice_shard','Ice shard','shard',0x6dbdea);
part('obsidian_shard','Obsidian shard','shard',0x524077);
part('iron_bit','Iron bit','nugget',0xb0a399);
part('loose_brick','Loose brick','brick',0xb55432);
part('shell','Shell','shell',0xf4c397);
part('moss','Moss','moss',0x82a039);
part('cactus_fruit','Cactus fruit','fruit',0xcc385b);
part('flower','Wildflower','flower',0xffce48);
part('spores','Mushroom spores','pebbles',0xd28e55);
part('wheat','Wheat','wheat',0xe5a236);
part('worm','Worm','worm',0xdf8670);
part('coral_fragment','Coral fragment','coral',0xed794d);
