namespace BlockPlacer.Gameplay;

// The base game's creatures and spawns, read by Creatures.cs in the same format as a mod's creatures.txt and spawns.txt.
static class CreatureBase
{
    internal const string Table=""""
// Each creature line, then its drops. Fields only the base game sets: height, radius, glide, crystal_height,
// crystal_glide, trophy, coat, meat, rarity, shore, habitat.
creature compy name "Compy" crystal_name "Glasswing compy" mass 1 resist 1 health 3 speed 2.2 height 0.76 radius 0.25 crystal_glide 2.35 trophy base:item:compy_skull:plain coat base:item:feather:plain meat 1 rarity rare habitat wetland
drop 1 base:item:animal_bone:plain
drop 1 base:item:compy_skull:plain
drop 1 base:item:feather:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_claw:plain
creature tyrannosaur name "Tyrannosaur" crystal_name "Rift tyrant" mass 9 resist 3 health 28 speed 1.78 height 5.85 radius 1.36 trophy base:item:tyrant_skull:plain coat base:item:bone:plain meat 8 rarity legendary habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:tyrant_skull:plain
drop 1 base:item:bone:plain
drop 8 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
creature raptor name "Feathered raptor" crystal_name "Veil raptor" mass 5 resist 2 health 11 speed 2.6 height 4.95 radius 0.94 trophy base:item:raptor_skull:plain coat base:item:feather:plain meat 3 rarity epic habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:raptor_skull:plain
drop 1 base:item:feather:plain
drop 3 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature three_horn name "Triceratops" crystal_name "Crown grazer" mass 9 resist 3 health 23 speed 1 height 3.65 radius 1.1 trophy base:item:three_horn_skull:plain coat base:item:bone:plain meat 6 rarity epic habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:three_horn_skull:plain
drop 1 base:item:bone:plain
drop 6 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
creature club_tail name "Ankylosaurus" crystal_name "Shieldback" mass 8 resist 3 health 22 speed 0.87 height 2.38 radius 1.03 trophy base:item:club_tail_skull:plain coat base:item:carapace:plain meat 5 rarity epic habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:club_tail_skull:plain
drop 1 base:item:carapace:plain
drop 5 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
creature plate_back name "Stegosaurus" crystal_name "Ribbonback" mass 8 resist 2 health 19 speed 1.02 height 4.18 radius 1.05 trophy base:item:plate_back_skull:plain coat base:item:bone:plain meat 5 rarity epic habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:plate_back_skull:plain
drop 1 base:item:bone:plain
drop 5 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
creature crest_grazer name "Parasaurolophus" crystal_name "Chime grazer" mass 6 resist 2 health 15 speed 1.35 height 4.57 radius 0.82 trophy base:item:crest_grazer_skull:plain coat base:item:bone:plain meat 4 rarity epic habitat wetland
drop 1 base:item:animal_bone:plain
drop 1 base:item:crest_grazer_skull:plain
drop 1 base:item:bone:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
creature sail_back name "Spinosaurus" crystal_name "Tide sail" mass 9 resist 3 health 22 speed 1.45 height 5.36 radius 1.06 trophy base:item:sail_back_skull:plain coat base:item:bone:plain meat 6 rarity epic shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:sail_back_skull:plain
drop 1 base:item:bone:plain
drop 6 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
creature sky_beak name "Pteranodon" crystal_name "Lantern wing" mass 3 resist 1 health 6 speed 1.52 height 2.06 radius 0.55 glide 1.1 trophy base:item:sky_beak_skull:plain coat base:item:feather:plain meat 2 rarity epic habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:sky_beak_skull:plain
drop 1 base:item:feather:plain
drop 2 base:item:raw_meat:plain
creature long_neck name "Apatosaurus" crystal_name "Moon grazer" mass 10 resist 2 health 26 speed 0.85 height 8.3 radius 1.39 trophy base:item:long_neck_skull:plain coat base:item:bone:plain meat 7 rarity epic habitat wetland
drop 1 base:item:animal_bone:plain
drop 1 base:item:long_neck_skull:plain
drop 1 base:item:bone:plain
drop 7 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
creature moth_mouse name "Moth mouse" crystal_name "Aurora mouse" mass 1 resist 0 health 3 speed 1.65 height 0.53 radius 0.29 glide 2 trophy base:item:moth_mouse_skull:plain coat base:item:fur:plain meat 1 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:moth_mouse_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
creature prowler name "Sixfoot prowler" crystal_name "Deep prowler" mass 7 resist 3 health 16 speed 2.24 height 1.3 radius 0.53 trophy base:item:prowler_skull:plain coat base:item:fur:plain meat 4 rarity unique habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:prowler_skull:plain
drop 1 base:item:fur:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature drake name "River drake" crystal_name "Reef drake" mass 7 resist 2 health 15 speed 1.8 height 2.35 radius 0.74 glide 1.55 trophy base:item:drake_skull:plain coat base:item:shell:plain meat 4 rarity epic shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:drake_skull:plain
drop 1 base:item:shell:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature giant_crab name "Giant crab" crystal_name "Abyss crab" mass 6 resist 3 health 15 speed 1.12 height 2.22 radius 1.03 trophy base:item:giant_claw:plain coat base:item:carapace:plain meat 3 rarity unique shore
drop 1 base:item:giant_claw:plain
drop 1 base:item:carapace:plain
drop 3 base:item:raw_meat:plain
creature cerbear name "Cerbear" crystal_name "Night cerbear" mass 8 resist 3 health 18 speed 1.13 height 1.8 radius 0.61 trophy base:item:cerbear_horn:plain coat base:item:fur:plain meat 4 rarity unique habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:cerbear_horn:plain
drop 1 base:item:fur:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature golem name "Basalt golem" crystal_name "Fault walker" mass 9 resist 3 health 24 speed 0.78 height 3.85 radius 1.02 trophy base:item:golem_core:plain coat base:fuel:coal:plain meat 0 rarity unique habitat highland
drop 1 base:item:golem_core:plain
drop 1 base:fuel:coal:plain
creature lamia name "Lamia" crystal_name "Tide lamia" mass 5 resist 2 health 13 speed 1.63 height 2.05 radius 0.53 trophy base:item:lamia_scale:plain coat base:item:shell:plain meat 0 rarity unique shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:lamia_scale:plain
drop 1 base:item:shell:plain
creature centaur name "Centaur" crystal_name "Starlit centaur" mass 7 resist 2 health 19 speed 2.5 height 2.78 radius 0.72 trophy base:item:centaur_braid:plain coat base:item:fur:plain meat 0 rarity unique habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:centaur_braid:plain
drop 1 base:item:fur:plain
creature arachne name "Arachne" crystal_name "Glassweaver" mass 6 resist 3 health 17 speed 1.96 height 2.28 radius 0.83 trophy base:item:silk_spool:plain coat base:item:carapace:plain meat 0 rarity unique habitat wetland
drop 1 base:item:animal_bone:plain
drop 1 base:item:silk_spool:plain
drop 1 base:item:carapace:plain
creature wolfkin name "Wolfkin" crystal_name "Frost wolfkin" mass 4 resist 2 health 11 speed 2.1 height 1.98 radius 0.43 trophy base:item:wolf_tuft:plain coat base:item:fur:plain meat 0 rarity unique habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:wolf_tuft:plain
drop 1 base:item:fur:plain
creature harpy name "Harpy" crystal_name "Wind harpy" mass 4 resist 2 health 10 speed 1.48 height 1.88 radius 0.44 glide 1.25 trophy base:item:harpy_plume:plain coat base:item:feather:plain meat 0 rarity unique habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:harpy_plume:plain
drop 1 base:item:feather:plain
creature siren name "Siren" crystal_name "Reef siren" mass 4 resist 2 health 10 speed 1.28 height 1.56 radius 0.42 trophy base:item:siren_fin:plain coat base:item:shell:plain meat 0 rarity unique shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:siren_fin:plain
drop 1 base:item:shell:plain
creature stag name "Orchard stag" crystal_name "Starbough stag" mass 6 resist 2 health 13 speed 1.88 height 2.48 radius 0.56 trophy base:item:stag_skull:plain coat base:item:fur:plain meat 4 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:stag_skull:plain
drop 1 base:item:fur:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
creature goat name "Cliff goat" crystal_name "Moonhorn goat" mass 4 resist 1 health 9 speed 1.54 height 1.49 radius 0.42 trophy base:item:goat_skull:plain coat base:item:fur:plain meat 3 rarity common habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:goat_skull:plain
drop 1 base:item:fur:plain
drop 3 base:item:raw_meat:plain
drop 1 adult base:item:animal_fat:plain
creature panda name "Red panda" crystal_name "Orchid panda" mass 2 resist 1 health 6 speed 1.23 height 0.78 radius 0.35 crystal_height 0.84 trophy base:item:panda_skull:plain coat base:item:fur:plain meat 1 rarity uncommon habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:panda_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
creature lynx name "Highland lynx" crystal_name "Frostveil lynx" mass 4 resist 2 health 11 speed 2.13 height 1.19 radius 0.45 trophy base:item:lynx_skull:plain coat base:item:fur:plain meat 2 rarity uncommon habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:lynx_skull:plain
drop 1 base:item:fur:plain
drop 2 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature otter name "River otter" crystal_name "Tideglow otter" mass 2 resist 1 health 5 speed 1.62 height 0.46 radius 0.28 trophy base:item:otter_skull:plain coat base:item:fur:plain meat 1 rarity common shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:otter_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
creature raccoon name "Raccoon" crystal_name "Duskmask" mass 2 resist 1 health 6 speed 1.4 height 0.72 radius 0.32 trophy base:item:raccoon_skull:plain coat base:item:fur:plain meat 1 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:raccoon_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
creature skunk name "Striped skunk" crystal_name "Comet skunk" mass 2 resist 1 health 5 speed 1.23 height 0.77 radius 0.31 trophy base:item:skunk_skull:plain coat base:item:fur:plain meat 1 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:skunk_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
creature badger name "Honey badger" crystal_name "Pumice badger" mass 3 resist 2 health 9 speed 1.53 height 0.69 radius 0.34 trophy base:item:badger_skull:plain coat base:item:fur:plain meat 2 rarity uncommon habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:badger_skull:plain
drop 1 base:item:fur:plain
drop 2 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature beaver name "Beaver" crystal_name "Reed beaver" mass 3 resist 1 health 7 speed 1.09 height 0.71 radius 0.37 trophy base:item:beaver_skull:plain coat base:item:fur:plain meat 2 rarity common shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:beaver_skull:plain
drop 1 base:item:fur:plain
drop 2 base:item:raw_meat:plain
drop 1 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
creature moose name "Moose" crystal_name "Canopy moose" mass 7 resist 2 health 17 speed 1.76 height 2.95 radius 0.71 trophy base:item:moose_skull:plain coat base:item:fur:plain meat 5 rarity uncommon habitat wetland
drop 1 base:item:animal_bone:plain
drop 1 base:item:moose_skull:plain
drop 1 base:item:fur:plain
drop 5 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
creature zebra name "Plains zebra" crystal_name "Prism zebra" mass 5 resist 2 health 12 speed 2.17 height 1.94 radius 0.57 trophy base:item:zebra_skull:plain coat base:item:fur:plain meat 4 rarity common habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:zebra_skull:plain
drop 1 base:item:fur:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
creature elephant name "Savanna elephant" crystal_name "Opal elephant" mass 9 resist 3 health 26 speed 1.15 height 3.55 radius 0.99 trophy base:item:elephant_skull:plain coat base:item:fur:plain meat 8 rarity uncommon habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:elephant_skull:plain
drop 1 base:item:fur:plain
drop 8 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
creature toucan name "Toucan" crystal_name "Prism toucan" mass 1 resist 1 health 4 speed 1.29 height 0.57 radius 0.24 glide 1.42 trophy base:item:toucan_skull:plain coat base:item:feather:plain meat 1 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:toucan_skull:plain
drop 1 base:item:feather:plain
drop 1 base:item:raw_meat:plain
creature owl name "Eagle owl" crystal_name "Star owl" mass 2 resist 1 health 5 speed 1.13 height 0.73 radius 0.32 glide 1.06 trophy base:item:owl_skull:plain coat base:item:feather:plain meat 1 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:owl_skull:plain
drop 1 base:item:feather:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_claw:plain
creature puffin name "Puffin" crystal_name "Glacier puffin" mass 1 resist 1 health 3 speed 1.06 height 0.44 radius 0.24 glide 1.72 trophy base:item:puffin_skull:plain coat base:item:feather:plain meat 1 rarity common shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:puffin_skull:plain
drop 1 base:item:feather:plain
drop 1 base:item:raw_meat:plain
creature blue_jay name "Blue jay" crystal_name "Dusk jay" mass 1 resist 0 health 3 speed 1.32 height 0.39 radius 0.21 glide 1.25 trophy base:item:blue_jay_skull:plain coat base:item:feather:plain meat 1 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:blue_jay_skull:plain
drop 1 base:item:feather:plain
drop 1 base:item:raw_meat:plain
creature flamingo name "Flamingo" crystal_name "Glass flamingo" mass 3 resist 1 health 7 speed 1.17 height 1.64 radius 0.35 glide 1.56 trophy base:item:flamingo_skull:plain coat base:item:feather:plain meat 2 rarity common shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:flamingo_skull:plain
drop 1 base:item:feather:plain
drop 2 base:item:raw_meat:plain
creature alligator name "Alligator" crystal_name "Glowjaw" mass 6 resist 2 health 15 speed 1.27 height 0.87 radius 0.62 trophy base:item:alligator_skull:plain coat base:item:shell:plain meat 4 rarity uncommon shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:alligator_skull:plain
drop 1 base:item:shell:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature monitor name "Komodo dragon" crystal_name "Slate monitor" mass 4 resist 2 health 11 speed 1.43 height 0.77 radius 0.48 trophy base:item:monitor_skull:plain coat base:item:shell:plain meat 3 rarity uncommon habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:monitor_skull:plain
drop 1 base:item:shell:plain
drop 3 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature boar name "Wild boar" crystal_name "Copper boar" mass 4 resist 2 health 11 speed 1.68 height 1.21 radius 0.48 trophy base:item:boar_skull:plain coat base:item:fur:plain meat 4 rarity common habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:boar_skull:plain
drop 1 base:item:fur:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
creature wolf name "Grey wolf" crystal_name "Mist wolf" mass 4 resist 2 health 10 speed 2.18 height 1.21 radius 0.4 trophy base:item:wolf_skull:plain coat base:item:fur:plain meat 2 rarity uncommon habitat woodland
drop 1 base:item:animal_bone:plain
drop 1 base:item:wolf_skull:plain
drop 1 base:item:fur:plain
drop 2 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature leopard name "Snow leopard" crystal_name "Nebula leopard" mass 4 resist 2 health 12 speed 2.32 height 1.04 radius 0.42 trophy base:item:leopard_skull:plain coat base:item:fur:plain meat 2 rarity uncommon habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:leopard_skull:plain
drop 1 base:item:fur:plain
drop 2 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature grizzly name "Grizzly bear" crystal_name "Amber bear" mass 8 resist 3 health 21 speed 1.53 height 1.63 radius 0.66 trophy base:item:grizzly_skull:plain coat base:item:fur:plain meat 5 rarity rare habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:grizzly_skull:plain
drop 1 base:item:fur:plain
drop 5 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature bison name "Plains bison" crystal_name "Storm bison" mass 8 resist 3 health 20 speed 1.42 height 2.04 radius 0.73 trophy base:item:bison_skull:plain coat base:item:fur:plain meat 6 rarity common habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:bison_skull:plain
drop 1 base:item:fur:plain
drop 6 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
creature mammoth name "Woolly mammoth" crystal_name "Moon mammoth" mass 9 resist 3 health 29 speed 1.04 height 3.91 radius 1.05 trophy base:item:mammoth_skull:plain coat base:item:fur:plain meat 8 rarity epic habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:mammoth_skull:plain
drop 1 base:item:fur:plain
drop 8 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 2 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
creature pachy name "Pachycephalosaurus" crystal_name "Glass dome" mass 6 resist 2 health 15 speed 1.95 height 2.15 radius 0.57 trophy base:item:pachy_skull:plain coat base:item:bone:plain meat 4 rarity epic habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:pachy_skull:plain
drop 1 base:item:bone:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_fat:plain
creature cinderbell name "Cinderbell" crystal_name "Roseglass bell" mass 6 resist 2 health 16 speed 1.55 height 1.41 radius 0.64 glide 1.86 trophy base:item:bell_skull:plain coat base:item:shell:plain meat 4 rarity rare habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:bell_skull:plain
drop 1 base:item:shell:plain
drop 4 base:item:raw_meat:plain
drop 1 base:item:prime_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature ribbonkite name "Ribbonkite" crystal_name "Aurora kite" mass 5 resist 2 health 12 speed 1.93 height 2.03 radius 0.52 glide 1.16 trophy base:item:kite_skull:plain coat base:item:shell:plain meat 3 rarity rare habitat highland
drop 1 base:item:animal_bone:plain
drop 1 base:item:kite_skull:plain
drop 1 base:item:shell:plain
drop 3 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
drop 1 adult base:item:animal_claw:plain
creature fox name "Red fox" crystal_name "Forktail fox" mass 2 resist 1 health 6 speed 1.5 height 0.94 radius 0.43 trophy base:item:fox_skull:plain coat base:item:fur:plain meat 2 rarity common
drop 1 base:item:animal_bone:plain
drop 1 base:item:fox_skull:plain
drop 1 base:item:fur:plain
drop 2 base:item:raw_meat:plain
drop 1 adult base:item:animal_fat:plain
drop 1 adult base:item:animal_tooth:plain
creature rabbit name "Cottontail" crystal_name "Sail hare" mass 1 resist 0 health 3 speed 1.3 height 0.65 radius 0.29 crystal_glide 2.35 trophy base:item:rabbit_skull:plain coat base:item:fur:plain meat 1 rarity common
drop 1 base:item:animal_bone:plain
drop 1 base:item:rabbit_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
creature ferret name "Ferret" crystal_name "Dusk glider" mass 1 resist 1 health 3 speed 1.6 height 0.46 radius 0.3 crystal_glide 2.35 trophy base:item:ferret_skull:plain coat base:item:fur:plain meat 1 rarity common
drop 1 base:item:animal_bone:plain
drop 1 base:item:ferret_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_tooth:plain
creature squirrel name "Red squirrel" crystal_name "Fan squirrel" mass 1 resist 0 health 2 speed 1.7 height 0.48 radius 0.24 crystal_glide 2.35 trophy base:item:squirrel_skull:plain coat base:item:fur:plain meat 1 rarity common
drop 1 base:item:animal_bone:plain
drop 1 base:item:squirrel_skull:plain
drop 1 base:item:fur:plain
drop 1 base:item:raw_meat:plain
creature chicken name "Chicken" crystal_name "Veil hen" mass 2 resist 0 health 4 speed 1 height 0.65 radius 0.31 glide 1.65 trophy base:item:chicken_skull:plain coat base:item:feather:plain meat 1 rarity common
drop 1 base:item:animal_bone:plain
drop 1 base:item:chicken_skull:plain
drop 1 base:item:feather:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_fat:plain
creature duck name "Mallard" crystal_name "Reed diver" mass 2 resist 0 health 4 speed 1.1 height 0.58 radius 0.33 trophy base:item:duck_skull:plain coat base:item:feather:plain meat 1 rarity common shore
drop 1 base:item:animal_bone:plain
drop 1 base:item:duck_skull:plain
drop 1 base:item:feather:plain
drop 1 base:item:raw_meat:plain
drop 1 adult base:item:animal_fat:plain
creature crest_runner name "Crest runner" crystal_name "Tide runner" mass 5 resist 2 health 9 speed 2.1 height 1.18 radius 0.49 trophy base:item:runner_skull:plain coat base:item:feather:plain meat 3 rarity rare habitat meadow
drop 1 base:item:animal_bone:plain
drop 1 base:item:runner_skull:plain
drop 1 base:item:feather:plain
drop 3 base:item:raw_meat:plain
drop 1 adult base:item:animal_fat:plain
creature crab name "Shore crab" crystal_name "Tide crab" mass 1 resist 1 health 3 speed 0.9 height 0.32 radius 0.31 trophy base:item:carapace:plain coat base:item:shell:plain meat 1 rarity common shore
drop 1 base:item:carapace:plain
drop 1 base:item:shell:plain
drop 1 base:item:raw_meat:plain
"""";

    // Each region's pool in pick order. Surface weights are the rarity weight, three times over in the creature's
    // favoured ground; caves use the rarity weight and the lake picks evenly.
    internal const string Spawns=""""
spawn base:rabbit meadow weight 300 group 2-3
spawn base:chicken meadow weight 300 group 2-3
spawn base:squirrel meadow weight 100 group 2-3
spawn base:ferret meadow weight 300 group 2-3
spawn base:fox meadow weight 100 group 1-1
spawn base:compy meadow weight 50 group 3-4
spawn base:crest_runner meadow weight 150 group 2-2
spawn base:raptor meadow weight 25 group 2-3
spawn base:three_horn meadow weight 75 group 2-3
spawn base:club_tail meadow weight 25 group 1-2
spawn base:plate_back meadow weight 25 group 2-3
spawn base:crest_grazer meadow weight 25 group 2-3
spawn base:sky_beak meadow weight 25 group 2-2
spawn base:long_neck meadow weight 25 group 2-3
spawn base:moth_mouse meadow weight 100 group 2-4
spawn base:prowler meadow weight 10 group 1-1
spawn base:tyrannosaur meadow weight 15 group 1-1
spawn base:cerbear meadow weight 10 group 1-1
spawn base:golem meadow weight 10 group 1-1
spawn base:harpy meadow weight 10 group 1-2
spawn base:centaur meadow weight 30 group 1-2
spawn base:arachne meadow weight 10 group 1-1
spawn base:wolfkin meadow weight 10 group 1-2
spawn base:stag meadow weight 100 group 2-3
spawn base:goat meadow weight 100 group 2-3
spawn base:panda meadow weight 75 group 1-2
spawn base:lynx meadow weight 75 group 1-1
spawn base:cinderbell meadow weight 50 group 1-1
spawn base:ribbonkite meadow weight 50 group 1-1
spawn base:raccoon meadow weight 100 group 1-2
spawn base:skunk meadow weight 100 group 1-2
spawn base:badger meadow weight 225 group 1-1
spawn base:moose meadow weight 75 group 1-2
spawn base:zebra meadow weight 300 group 2-4
spawn base:elephant meadow weight 225 group 2-3
spawn base:toucan meadow weight 100 group 2-3
spawn base:owl meadow weight 100 group 1-1
spawn base:blue_jay meadow weight 100 group 2-4
spawn base:monitor meadow weight 75 group 1-1
spawn base:boar meadow weight 100 group 2-3
spawn base:wolf meadow weight 75 group 2-3
spawn base:leopard meadow weight 75 group 1-1
spawn base:grizzly meadow weight 50 group 1-1
spawn base:bison meadow weight 300 group 2-4
spawn base:mammoth meadow weight 25 group 2-3
spawn base:pachy meadow weight 75 group 2-3
spawn base:rabbit wetland weight 100 group 2-3
spawn base:chicken wetland weight 100 group 2-3
spawn base:squirrel wetland weight 100 group 2-3
spawn base:ferret wetland weight 100 group 2-3
spawn base:fox wetland weight 100 group 1-1
spawn base:compy wetland weight 150 group 3-4
spawn base:crest_runner wetland weight 50 group 2-2
spawn base:raptor wetland weight 25 group 2-3
spawn base:three_horn wetland weight 25 group 2-3
spawn base:club_tail wetland weight 25 group 1-2
spawn base:plate_back wetland weight 25 group 2-3
spawn base:crest_grazer wetland weight 75 group 2-3
spawn base:sky_beak wetland weight 25 group 2-2
spawn base:long_neck wetland weight 75 group 2-3
spawn base:moth_mouse wetland weight 100 group 2-4
spawn base:prowler wetland weight 10 group 1-1
spawn base:tyrannosaur wetland weight 5 group 1-1
spawn base:cerbear wetland weight 10 group 1-1
spawn base:golem wetland weight 10 group 1-1
spawn base:harpy wetland weight 10 group 1-2
spawn base:centaur wetland weight 10 group 1-2
spawn base:arachne wetland weight 30 group 1-1
spawn base:wolfkin wetland weight 10 group 1-2
spawn base:stag wetland weight 100 group 2-3
spawn base:goat wetland weight 100 group 2-3
spawn base:panda wetland weight 75 group 1-2
spawn base:lynx wetland weight 75 group 1-1
spawn base:cinderbell wetland weight 50 group 1-1
spawn base:ribbonkite wetland weight 50 group 1-1
spawn base:raccoon wetland weight 100 group 1-2
spawn base:skunk wetland weight 100 group 1-2
spawn base:badger wetland weight 75 group 1-1
spawn base:moose wetland weight 225 group 1-2
spawn base:zebra wetland weight 100 group 2-4
spawn base:elephant wetland weight 75 group 2-3
spawn base:toucan wetland weight 100 group 2-3
spawn base:owl wetland weight 100 group 1-1
spawn base:blue_jay wetland weight 100 group 2-4
spawn base:monitor wetland weight 75 group 1-1
spawn base:boar wetland weight 100 group 2-3
spawn base:wolf wetland weight 75 group 2-3
spawn base:leopard wetland weight 75 group 1-1
spawn base:grizzly wetland weight 50 group 1-1
spawn base:bison wetland weight 100 group 2-4
spawn base:mammoth wetland weight 25 group 2-3
spawn base:pachy wetland weight 25 group 2-3
spawn base:rabbit woodland weight 100 group 2-3
spawn base:chicken woodland weight 100 group 2-3
spawn base:squirrel woodland weight 300 group 2-3
spawn base:ferret woodland weight 100 group 2-3
spawn base:fox woodland weight 300 group 1-1
spawn base:compy woodland weight 50 group 3-4
spawn base:crest_runner woodland weight 50 group 2-2
spawn base:raptor woodland weight 25 group 2-3
spawn base:three_horn woodland weight 25 group 2-3
spawn base:club_tail woodland weight 75 group 1-2
spawn base:plate_back woodland weight 75 group 2-3
spawn base:crest_grazer woodland weight 25 group 2-3
spawn base:sky_beak woodland weight 25 group 2-2
spawn base:long_neck woodland weight 25 group 2-3
spawn base:moth_mouse woodland weight 300 group 2-4
spawn base:prowler woodland weight 30 group 1-1
spawn base:tyrannosaur woodland weight 5 group 1-1
spawn base:cerbear woodland weight 30 group 1-1
spawn base:golem woodland weight 10 group 1-1
spawn base:harpy woodland weight 10 group 1-2
spawn base:centaur woodland weight 10 group 1-2
spawn base:arachne woodland weight 10 group 1-1
spawn base:wolfkin woodland weight 30 group 1-2
spawn base:stag woodland weight 300 group 2-3
spawn base:goat woodland weight 100 group 2-3
spawn base:panda woodland weight 225 group 1-2
spawn base:lynx woodland weight 75 group 1-1
spawn base:cinderbell woodland weight 50 group 1-1
spawn base:ribbonkite woodland weight 50 group 1-1
spawn base:raccoon woodland weight 300 group 1-2
spawn base:skunk woodland weight 300 group 1-2
spawn base:badger woodland weight 75 group 1-1
spawn base:moose woodland weight 75 group 1-2
spawn base:zebra woodland weight 100 group 2-4
spawn base:elephant woodland weight 75 group 2-3
spawn base:toucan woodland weight 300 group 2-3
spawn base:owl woodland weight 300 group 1-1
spawn base:blue_jay woodland weight 300 group 2-4
spawn base:monitor woodland weight 75 group 1-1
spawn base:boar woodland weight 300 group 2-3
spawn base:wolf woodland weight 225 group 2-3
spawn base:leopard woodland weight 75 group 1-1
spawn base:grizzly woodland weight 50 group 1-1
spawn base:bison woodland weight 100 group 2-4
spawn base:mammoth woodland weight 25 group 2-3
spawn base:pachy woodland weight 25 group 2-3
spawn base:rabbit highland weight 100 group 2-3
spawn base:chicken highland weight 100 group 2-3
spawn base:squirrel highland weight 100 group 2-3
spawn base:ferret highland weight 100 group 2-3
spawn base:fox highland weight 100 group 1-1
spawn base:compy highland weight 50 group 3-4
spawn base:crest_runner highland weight 50 group 2-2
spawn base:raptor highland weight 75 group 2-3
spawn base:three_horn highland weight 25 group 2-3
spawn base:club_tail highland weight 25 group 1-2
spawn base:plate_back highland weight 25 group 2-3
spawn base:crest_grazer highland weight 25 group 2-3
spawn base:sky_beak highland weight 75 group 2-2
spawn base:long_neck highland weight 25 group 2-3
spawn base:moth_mouse highland weight 100 group 2-4
spawn base:prowler highland weight 10 group 1-1
spawn base:tyrannosaur highland weight 5 group 1-1
spawn base:cerbear highland weight 10 group 1-1
spawn base:golem highland weight 30 group 1-1
spawn base:harpy highland weight 30 group 1-2
spawn base:centaur highland weight 10 group 1-2
spawn base:arachne highland weight 10 group 1-1
spawn base:wolfkin highland weight 10 group 1-2
spawn base:stag highland weight 100 group 2-3
spawn base:goat highland weight 300 group 2-3
spawn base:panda highland weight 75 group 1-2
spawn base:lynx highland weight 225 group 1-1
spawn base:cinderbell highland weight 150 group 1-1
spawn base:ribbonkite highland weight 150 group 1-1
spawn base:raccoon highland weight 100 group 1-2
spawn base:skunk highland weight 100 group 1-2
spawn base:badger highland weight 75 group 1-1
spawn base:moose highland weight 75 group 1-2
spawn base:zebra highland weight 100 group 2-4
spawn base:elephant highland weight 75 group 2-3
spawn base:toucan highland weight 100 group 2-3
spawn base:owl highland weight 100 group 1-1
spawn base:blue_jay highland weight 100 group 2-4
spawn base:monitor highland weight 225 group 1-1
spawn base:boar highland weight 100 group 2-3
spawn base:wolf highland weight 75 group 2-3
spawn base:leopard highland weight 225 group 1-1
spawn base:grizzly highland weight 150 group 1-1
spawn base:bison highland weight 100 group 2-4
spawn base:mammoth highland weight 75 group 2-3
spawn base:pachy highland weight 25 group 2-3
spawn base:duck riverbank weight 300 group 2-3
spawn base:crab riverbank weight 300 group 2-3
spawn base:sail_back riverbank weight 75 group 1-1
spawn base:drake riverbank weight 75 group 1-1
spawn base:giant_crab riverbank weight 30 group 1-1
spawn base:siren riverbank weight 30 group 1-2
spawn base:lamia riverbank weight 30 group 1-1
spawn base:otter riverbank weight 300 group 2-3
spawn base:beaver riverbank weight 300 group 1-2
spawn base:puffin riverbank weight 300 group 2-4
spawn base:flamingo riverbank weight 300 group 2-4
spawn base:alligator riverbank weight 225 group 1-1
spawn base:rabbit cave_forest weight 100 group 2-2
spawn base:chicken cave_forest weight 100 group 2-2
spawn base:squirrel cave_forest weight 100 group 2-2
spawn base:ferret cave_forest weight 100 group 2-2
spawn base:rabbit cave_forest weight 100 group 2-2
spawn base:chicken cave_forest weight 100 group 2-2
spawn base:moth_mouse cave_crystal weight 100 group 2-4
spawn base:drake cave_crystal weight 25 group 1-1
spawn base:prowler cave_crystal weight 10 group 1-1
spawn base:golem cave_crystal weight 10 group 1-1
spawn base:cerbear cave_crystal weight 10 group 1-1
spawn base:harpy cave_crystal weight 10 group 1-2
spawn base:arachne cave_crystal weight 10 group 1-1
spawn base:cinderbell cave_crystal weight 50 group 1-1
spawn base:ribbonkite cave_crystal weight 50 group 1-1
spawn base:otter cave_crystal weight 100 group 2-3
spawn base:siren cave_crystal weight 10 group 1-2
spawn base:drake cave_crystal weight 25 group 1-1
spawn base:moth_mouse cave_crystal weight 100 group 2-4
spawn base:compy cave_lava weight 50 group 3-4
spawn base:crest_runner cave_lava weight 50 group 2-2
spawn base:raptor cave_lava weight 25 group 2-3
spawn base:three_horn cave_lava weight 25 group 2-3
spawn base:club_tail cave_lava weight 25 group 1-2
spawn base:plate_back cave_lava weight 25 group 2-3
spawn base:crest_grazer cave_lava weight 25 group 2-3
spawn base:tyrannosaur cave_lava weight 5 group 1-1
spawn base:pachy cave_lava weight 25 group 2-3
spawn base:long_neck cave_lava weight 25 group 2-3
spawn base:sail_back cave_lava weight 25 group 1-1
spawn base:raptor cave_lava weight 25 group 2-3
spawn base:crab cave_lake weight 1 group 2-2
spawn base:giant_crab cave_lake weight 1 group 1-1
spawn base:alligator cave_lake weight 1 group 1-1
"""";
}
