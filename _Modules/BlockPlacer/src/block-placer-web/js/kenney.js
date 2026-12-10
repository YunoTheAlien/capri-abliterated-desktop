// Kenney's Voxel Pack (CC0, textures/kenney/CREDITS.txt) as blocks: each one's faces by file, its folder in the blocks
// window, and what it is in the world. A block not named here keeps its seed-drawn faces.
const K = 'kenney/';
const same = f => ({ top: K + f, side: K + f, bottom: K + f });
const tsb = (t, s, b) => ({ top: K + t, side: K + s, bottom: K + b });

export const KENNEY = {
  grass: tsb('grass_top.png', 'dirt_grass.png', 'dirt.png'),
  dirt: same('dirt.png'), stone: same('stone.png'), sand: same('sand.png'),
  // Water keeps SkinMaker's still face: the pack's has waves drawn on it, read as running water (the owner: not wanted).
  snow: tsb('snow.png', 'dirt_snow.png', 'dirt.png'),
  planks: same('wood.png'), cobble: same('greystone.png'), flagstone: same('gravel_stone.png'),
  brick: same('brick_red.png'), glass: same('glass_frame.png'), leaves: same('leaves_transparent.png'),
  log: tsb('trunk_top.png', 'trunk_side.png', 'trunk_top.png')
};

// More blocks, all from the pack: [name, label, folder, faces, flags]
export const MORE = [
  ['grass_brown', 'Dry grass', 'Farm', same('grass_brown.png'), { plant: true }],
  ['grass_tan', 'Pale grass', 'Farm', same('grass_tan.png'), { plant: true }],
  ['dirt_sand', 'Sandy dirt', 'Natural', same('dirt_sand.png')],
  ['gravel_dirt', 'Gravel', 'Natural', same('gravel_dirt.png')],
  ['greysand', 'Grey sand', 'Natural', same('greysand.png')],
  ['redsand', 'Red sand', 'Natural', same('redsand.png')],
  // A rock is a small stone on its own in a clear picture: drawn crossed, like a mushroom.
  ['rock', 'Rock', 'Natural', same('rock.png'), { plant: true }],
  ['rock_moss', 'Mossy rock', 'Natural', same('rock_moss.png'), { plant: true }],
  ['stone_dirt', 'Stone and dirt', 'Natural', same('stone_dirt.png')],
  ['stone_grass', 'Grassy stone', 'Natural', tsb('grass_top.png', 'stone_grass.png', 'stone.png')],
  ['stone_sand', 'Sandstone', 'Natural', same('stone_sand.png')],
  ['stone_snow', 'Snowy stone', 'Natural', tsb('snow.png', 'stone_snow.png', 'stone.png')],
  ['greystone_sand', 'Grey sandstone', 'Natural', same('greystone_sand.png')],
  ['redstone', 'Red stone', 'Natural', same('redstone.png')],
  ['redstone_sand', 'Red sandstone', 'Natural', same('redstone_sand.png')],
  ['ice', 'Ice', 'Natural', same('ice.png'), { alpha: 0.85 }],
  ['lava', 'Lava', 'Natural', same('lava.png'), { liquid: true }],
  ['leaves_orange', 'Autumn leaves', 'Natural', same('leaves_orange_transparent.png'), { cutout: true }],
  ['trunk_white', 'Birch log', 'Natural', tsb('trunk_white_top.png', 'trunk_white_side.png', 'trunk_white_top.png')],
  ['trunk_mid', 'Log end', 'Natural', same('trunk_mid.png'), { cutout: true }],
  ['cactus', 'Cactus', 'Natural', tsb('cactus_top.png', 'cactus_side.png', 'cactus_inside.png')],
  ['mushroom_brown', 'Brown mushroom', 'Natural', same('mushroom_brown.png'), { plant: true }],
  ['mushroom_red', 'Red mushroom', 'Natural', same('mushroom_red.png'), { plant: true }],
  ['mushroom_tan', 'Tan mushroom', 'Natural', same('mushroom_tan.png'), { plant: true }],
  ['wheat1', 'Wheat, sown', 'Farm', same('wheat_stage1.png'), { plant: true }],
  ['wheat2', 'Wheat, sprouting', 'Farm', same('wheat_stage2.png'), { plant: true }],
  ['wheat3', 'Wheat, growing', 'Farm', same('wheat_stage3.png'), { plant: true }],
  ['wheat4', 'Wheat, ripe', 'Farm', same('wheat_stage4.png'), { plant: true }],
  ['grass1', 'Tall grass', 'Farm', same('grass1.png'), { plant: true }], ['grass2', 'Tall grass 2', 'Farm', same('grass2.png'), { plant: true }],
  ['grass3', 'Tall grass 3', 'Farm', same('grass3.png'), { plant: true }], ['grass4', 'Tall grass 4', 'Farm', same('grass4.png'), { plant: true }],
  ['stone_coal', 'Coal ore', 'Ores', same('stone_coal.png')], ['stone_coal_alt', 'Coal ore 2', 'Ores', same('stone_coal_alt.png')],
  ['stone_iron', 'Iron ore', 'Ores', same('stone_iron.png')], ['stone_iron_alt', 'Iron ore 2', 'Ores', same('stone_iron_alt.png')],
  ['stone_browniron', 'Brown iron ore', 'Ores', same('stone_browniron.png')], ['stone_browniron_alt', 'Brown iron ore 2', 'Ores', same('stone_browniron_alt.png')],
  ['stone_gold', 'Gold ore', 'Ores', same('stone_gold.png')], ['stone_gold_alt', 'Gold ore 2', 'Ores', same('stone_gold_alt.png')],
  ['stone_silver', 'Silver ore', 'Ores', same('stone_silver.png')], ['stone_silver_alt', 'Silver ore 2', 'Ores', same('stone_silver_alt.png')],
  ['stone_diamond', 'Diamond ore', 'Ores', same('stone_diamond.png')], ['stone_diamond_alt', 'Diamond ore 2', 'Ores', same('stone_diamond_alt.png')],
  ['redstone_emerald', 'Emerald ore', 'Ores', same('redstone_emerald.png')], ['redstone_emerald_alt', 'Emerald ore 2', 'Ores', same('redstone_emerald_alt.png')],
  ['greystone_ruby', 'Ruby ore', 'Ores', same('greystone_ruby.png')], ['greystone_ruby_alt', 'Ruby ore 2', 'Ores', same('greystone_ruby_alt.png')],
  ['brick_grey', 'Grey brick', 'Building', same('brick_grey.png')],
  ['wood_red', 'Red planks', 'Building', same('wood_red.png')],
  ['glass_clear', 'Clear glass', 'Building', same('glass.png'), { alpha: 0.4 }],
  ['fence_wood', 'Wood fence', 'Building', same('fence_wood.png'), { cutout: true }],
  ['fence_stone', 'Stone fence', 'Building', same('fence_stone.png'), { cutout: true }],
  ['cotton_blue', 'Blue cotton', 'Colours', same('cotton_blue.png')], ['cotton_green', 'Green cotton', 'Colours', same('cotton_green.png')],
  ['cotton_red', 'Red cotton', 'Colours', same('cotton_red.png')], ['cotton_tan', 'Tan cotton', 'Colours', same('cotton_tan.png')],
  // The oven's front on the one side it faces; its other sides, top and bottom the stone its front is edged in.
  ['oven', 'Oven', 'Furniture', { top: K + 'stone.png', side: K + 'stone.png', bottom: K + 'stone.png', front: K + 'oven.png' }, { use: 'Stove' }],
  ['table', 'Table', 'Furniture', same('table.png'), { use: 'Table' }],
  // A track lies flat on the block below it, its clear pixels cut out, turned the way it was placed.
  ['track_straight', 'Track', 'Tracks', same('track_straight.png'), { plant: true, flat: true }],
  ['track_straight_alt', 'Track 2', 'Tracks', same('track_straight_alt.png'), { plant: true, flat: true }],
  ['track_corner', 'Track corner', 'Tracks', same('track_corner.png'), { plant: true, flat: true }],
  ['track_corner_alt', 'Track corner 2', 'Tracks', same('track_corner_alt.png'), { plant: true, flat: true }],
  // Added after version 2 saves, which kept blocks by number: a number from SINCE_V2 on in one of those moves up by
  // SINCE_V2_COUNT. Saves from version 3 keep blocks by name.
  ['leaves_solid', 'Thick leaves', 'Natural', same('leaves.png')],
  ['leaves_orange_solid', 'Thick autumn leaves', 'Natural', same('leaves_orange.png')],
  ['trunk_bottom', 'Log base', 'Natural', same('trunk_bottom.png'), { cutout: true }],
  // The blueprint world's floor: never in Tab's lists, never broken.
  ['bp_floor', 'Blueprint floor', 'Hidden', null, { hidden: true, flag: true, all: ['#7a8a96', '#728290', '#5d6b75'] }]
];
export const SINCE_V2 = 'leaves_solid', SINCE_V2_COUNT = 4;
