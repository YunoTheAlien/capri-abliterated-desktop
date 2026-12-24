# Making Capri mods

Capri reads four kinds of mod. Import any of them from **Mainframe > Mods > Import mod**, or drop the
file into her mods folder (**Mods > Mods folder**) while she runs: she takes it in the same way, a code mod
after her own check and your yes. Take a file out of that folder and its mod comes out of her.

- `.neon-mod`: Settings and drop-in packs: extra names, spellings, colours, and her lines and numbers taken over or added to
- `.neon-skin`: A zip of her sprite strips that changes how she looks. Several **stack**: each one turned on goes on top
- `.neon-skill`: Know-how for a game that she follows when she plays it
- `.neon-code`: C# that runs inside Capri, on Windows, Mac and Linux

Files of the older `.capri-*` kinds (`.capri-code`, `.capri-mod` and so on) are still read as they are; the header line stays `// capri-mod: 1`.

### Mod, plug-in or skill

1. **A mod** adds to Capri: it lays new info or items over what she already has, like her names, colours, lines, skins,
   startup intros and screensavers. Mods lists it under Mods.
2. **A plug-in** is a whole module that could be used on its own, with its own window, like Email, Neoni and
   Tamagotchi. A code mod with `// kind: app` is one: Mods lists it under Plug-ins and it gets a tile on TOOLS. Plug-ins
   ship off; only you turn one on.
3. **A skill** is know-how. Her own helpers, like planning, are global: they ship with her as files she uses wherever
   they fit, and are never mods. A `.neon-skill` is know-how for one game.

Send a finished mod with Publish on its row in her Mods page: it opens the mod-submission form on
[capri-abliterated-desktop](https://github.com/YunoTheAlien/capri-abliterated-desktop/issues/new?template=mod-submission.yml),
where you drop the mod zipped. It is checked first, and nothing goes in without our yes.

### Where mods go

Her mods folder keeps each mod in its type's folder, with its own data folder (`<id>-data`) and a skin's art
(`<id>-skin`) beside it: `skinsCapri` (skins and her colours), `skinsMainframe\skin`, `skinsMainframe\layout`, `intros`,
`screensavers`, `pranks`, `pluginsApps\<app>` (an app, its sounds, and the mods that plug into it; a plug-in in its `plugin` folder there),
`skills`, `personality\personas`, `personality\moods`, `personality\lines` and `other`. Import puts a mod there itself;
a file dropped loose into the mods folder works at once and moves into its folder on her next start. Your record files
(approvals, on and off, load order) stay at the top. `templates` holds starting copies as loose files that are never
loaded (`pluginsApps\templates` for an app's or a plug-in's): copy one up into the mods folder to make it a mod.
`templates\menu-layout.neon-mod` lays out her right-click menu with a `menu` list, one item a line, a dash per level.

## Stacking skins

Turn on several skins and they stack, newest on top. The bottom one is drawn whole. Each skin above it only adds what it
changes from her own art, so a skin that's her own look plus cat ears puts just the ears over the outfit below.

An accessory is a `.neon-skin` whose `skin.json` has `"accessory": true`. It's see-through except what it adds, and goes on
top as it is:

```json
{ "format": 1, "id": "cat-ears", "name": "Cat Ears", "author": "You", "description": "Cat ears for any outfit.", "accessory": true }
```

- Each strip is the same size as hers, see-through everywhere except what you add (ears, a hat, glasses). Only include the strips you draw on.
- It's drawn over whatever is under it in the stack, or her own look.
- The Mods list shows each skin's layer. Turn one off and on again to move it to the top.
- Her colours go on after, so anything drawn in her hair colour follows My Colors.

A model pack's perch art sits on a window's edge at her seat, row 260 of her 384-row cells. If yours sits on another row,
say which in `skin.json` and its perches are moved to sit where hers do:

```json
{ "format": 1, "id": "my-model", "name": "My Model", "seat": 228 }
```

A strip drawn exactly like another doesn't need its own copy. Name it in `same` and it's read from that one's picture,
facing left too:

```json
{ "format": 1, "id": "my-model", "name": "My Model", "same": { "laydown_talk": "laydown", "laydown_sleep": "laydown" } }
```

## Personalities and moods

A `.neon-mod` can bring whole personalities and moods. Each one is a name and the text of its `.md` file, written
the same way as hers (open a personality in her editor to see the layout):

```json
{ "format": 1, "id": "night-owl", "name": "Night Owl", "author": "You", "description": "A sleepy night-shift personality.",
  "personalities": [ { "name": "Night Owl", "text": ">! Wide awake at 3am and proud of it.\n\n## Her character\n\nDrowsy, dry and fond of you." } ],
  "moods": [ { "name": "Wired", "text": ">! Too much coffee.\n\n## How it changes her\n\nShe talks faster." } ] }
```

- A line starting `>!` is a note for whoever reads the file; she skips it. A line starting `>` alone is a line
  switched off, the way she reads it in every file of hers.
- Turn the mod on and they appear in her personality and mood lists. Turn it off or remove it and they go again.
- A file you have edited since stays. A personality or mood she already has with that name is never written over.
- `"senpai": true` on one marks it for abliterated mode, the switch at the bottom of her `sys.md`. It is only
  written while that mode is on, and switching back off leaves it where it is. Abliterated mode lowers her
  guardrails, and it stays behind that switch and the terms beside it: the person turning it on accepts those
  terms and takes responsibility for doing so.

## Drop-in packs

A drop-in pack is a `.neon-mod` with `"format": 2`. It changes her without code: it takes over parts of her files,
adds to them, or both, and everything goes back to hers when it is off. The template in `mods/templates` has every
kind in one pack (`night-owl.neon-mod`), with a file for each part explaining it, ready to copy.

**Mainframe > Mods > Make a mod** opens the mod helper: pick one of her files and a part of it, change its text or
take it from a file, and add it to your pack. Reload lays the pack on her so you see it at once; change a part and
Reload again. Save pack writes it to `made` in her mods folder, ready to share or drop in.

```json
{ "format": 2, "id": "night-owl-pack", "name": "Night Owl", "version": "1.0.0", "author": "You",
  "description": "A sleepy night-shift Capri.",
  "overrides": [ { "slot": "lines.md > openers warm", "text": "Mm. Hi.\nStill up? Same." },
                 { "slot": "chess.md", "whole": true, "text": "# Chess, after midnight\n\n## When she wins\n\nMate. Now we can both sleep." } ],
  "adds": { "acts": [ { "name": "coffee", "kind": "food", "like": 3 } ],
            "mood": [ { "act": "coffee", "add": 1 } ] },
  "names": { "name": "Owl", "wake": [ "owl", "hey owl" ] } }
```

### Slots and slots.md

A slot is one of her files and a heading in it, like `lines.md > openers warm`, or a whole file. She writes
`slots.md` in her mods folder at every start: every slot she has, what each holds (lines she says, numbers she reads,
or text) and which pack holds one now. Her safety rules and SECURITY are not slots.

### Overrides

1. `"slot": "file > heading"` takes over one heading. The rest of the file stays hers.
2. `"slot": "file", "whole": true` takes over the whole file. Write every heading you want her to use.
3. `text` is what goes there, as it would be in her file, with `\n` between rows. Numbers are written the same way,
   so a pack can change `personalities/Sassy.md > How she reacts` or `What she likes`.
4. Her files on disk are never touched. Up to 60 overrides, each up to 20000 characters.
5. `personality.md` has six headings: `Who she is`, `What she is to you`, `How she acts`, `Praise and tips`,
   `How she sounds` and `How she talks`. Take over one, or the whole file. Her safety lines always come after it.

### Adds

1. `adds.acts`: a new act, with a `name`, a `kind` (like `food`, `touch` or `words`) and a `like` from -5 to 5.
2. `adds.mood`: a term on an act's worth, hers or the pack's, from -3 to 3. With a `who` it counts only while she is one of
   the personalities or moods named, like `"who": ["Emo", "Bratty", "mood sleepy"]`: a plain name counts for a personality
   or a mood of that name, `mood <name>` for the mood only, up to 24 names. With no `who` it counts for everyone. Her
   personality's number and her mood's add together, as in her own files.
3. `names`: a name offered to Custom Names once, and wake names she answers to while the pack is on.
4. `personality_settings`: numbers and switches for her personalities and moods while the pack is on, each
   `{ "who": "Sassy", "section": "How she reacts", "key": "flirt", "value": "2" }` (section left out is How she
   reacts). They show in her Personality settings window and are read over her stock and their own. Her .md files hold
   only her lines now; a pack that takes over a numbers heading as a slot (`personalities/Sassy.md > How she reacts`)
   still works the same way.
5. Adds never conflict. Two packs adding to the same act both count.

### Conflicts

When a pack turns on and takes a slot another pack holds, she asks which keeps it, file by file, and a file opens
into its headings so each heading can come from either. The choice is kept and asked again only when either pack
changes. Both packs' rows in Mods say what they hold and what they gave up.

**Conflicts** (beside Mod maker on the Mods page) shows her collections and the order mods are laid in; the later mod wins
a part they share unless a part's dropdown picks another, Merge (lists of lines only) or an edit in the MD editor. A
mod may say where it goes when first added: `// load after: night-owl` or `// load before: night-owl` in a code mod's
header, `"load_after": ["night-owl"]` or `"load_before": [...]` in a pack. That only places it the first time; a drag in
Conflicts moves it after.

### The act maths

Every act is worth something to her: her personality's like, plus each term from her mood, packs and mods, held to -5
to 5, then each multiplier from a code mod. Her log writes the sum for every act on a `mood` line, each part by
name, like this:

```
petted: Sassy 2 + Night Owl -1 = 1, sleepy pats x0.5 = worth 1
```

### The abliterated mark

`"senpai": true` on an override holds it back until abliterated mode is on, the switch at the bottom of her
`sys.md`, as it does for personalities and moods above. With the switch off that part isn't laid and the slot stays
hers.

### With code

A pack can't run code. A switch in her Toggles window, a multiplier, or an act that happens on its own comes from a
code mod beside it: `capri.Acts`, `capri.Mood`, `capri.Slots` and `capri.Toggles` below (API 6). The template's
`night-owl-switch.neon-code` is one.

## Tree mods

A `.neon-tree` puts a panel on her Settings page with no code: a dash per level, her own pieces in brackets, and what
each row reaches in round brackets. `mods/templates/settings-panel.neon-tree` has every row explained, and
`settings-panel-code.neon-code` beside it builds the same panel through the mod API.

```
// capri-tree: 1
// id: my-panel
// name: My panel
settings
-MY PANEL
--Wander [switch] (setting: wander)
--Size [slider] (setting: size)
--Hear her voice [buttonLarge] (command: preview voice)
```

1. `[switch]`, `[slider]`, `[buttonSmall]`, `[buttonLarge]` and `[buttonRow]` are her pieces; a line she can't read is
   left out, with a line in her log naming the mod.
2. `(setting: name)` is one of her settings by its name; any other name is the mod's own value, kept with her settings.
3. `(command: name)` runs one of hers: `preview voice`, `refresh providers`.

## Code mods

A code mod is one C# 5 file (no `$"..."`, `?.` or `=>` members), starting with its details:

```csharp
// capri-mod: 1
// id: my-mod
// name: My Mod
// version: 1.0.0
// author: You
// description: What it does, up to 200 characters.
// permissions: chat, settings
// requires: api 38

using System;
using DesktopNeon;

public class MyMod : INeonMod
{
    public void Start(INeonHost capri) { }
    public bool Heard(string words) { return false; }
    public void Stop() { }
}
```

The `DesktopNeon` names (`INeonMod`, `INeonHost` and the rest) need API 38; a mod using the older `CapriDesktop` and `ICapri` names still compiles, so keep its `requires` as it was.

She asks before a code mod runs, and asks again whenever the file changes. The approve box lists the permissions it asks for. A code mod still has full access to the PC, so permissions describe what it does through Capri. They don't sandbox it.

`Start` gets an `INeonHost`. Hooks run on her window's thread. If your handler throws, the error goes in `errors.txt` and she carries on. When the mod is turned off or removed, its hooks, timers, menu items, notes, options, drawing, brain tools, context, hotkeys and page are removed with it.

### If a mod breaks her

- A code mod that crashes her, freezes her window, or was starting when she stopped is switched off at her next start. She says which one and why.
- A mod whose code throws 5 times inside a minute is switched off while she runs, with a note.
- If she closes unexpectedly twice in a row with mods on and no one mod can be named, every code mod is switched off.
- A switched-off mod's row in Mods says SWITCHED OFF and why. Turning it back on clears that.
- `Capri.exe --no-mods` starts her once with every mod off, without changing what's saved. After an unexpected close she offers the same.

### On Mac and Linux

The same `.neon-code` file runs on Windows, Mac and Linux. Mac and Linux compile it as C# 5 too, so a mod that runs on one runs on the others. A few parts use Windows' own pictures and windows, so they're Windows only:

- `capri.Art`, Startup Intros (`INeonIntro`, and `INeonIntroNames` to list more than one in her Test menu), `Ui.Drawing` and `NeonFrame`
- `Ui.SetOptions`, `Ui.AddMenu`, `Ui.MenuOpening`, `Ui.DrawScale`, `Ui.BubbleOpacity`, `Ui.Switch`, `Ui.Button`, `Ui.Drawers`, `Ui.PictureKeys`, `Ui.Tabs`, `Ui.Field`, `Ui.TextArea`, `Ui.List`, `Ui.Window`, `Mainframe.ShowPage`, `Mainframe.ShowJoined`, `Mainframe.AddPanel`, `Mainframe.AddTile` and `Mainframe.Window`
- `Screen.Looked`, `Screen.Capture` and `System.GameInFront`
- `System.Windows.Forms`, and `System.Drawing` pictures like `Bitmap` and `Graphics`. `Point`, `Rectangle`, `Size` and `Color` work everywhere.

A mod that uses one of those is refused on a Mac or Linux PC before she asks to run it, and her message names the part. Everything else works the same, and a few things a Mac or Linux PC can't do answer the way Windows does on a PC without them:

- `Keys.Hotkey` returns `false`, as if another app had the shortcut. A shortcut written wrong still throws.
- `System.Locked`, `Unlocked` and `Sleeping` never fire. `Woke` fires after the PC sleeps, and `Battery` is `-1` with no battery.
- `Voice.Heard` never fires, since voice chat isn't on Mac and Linux yet.
- `Her.SitOn` says it's Windows only.

The Hooks Tour sample draws on her and has an options page, so it's Windows only.

`// requires:` is optional. `api 3` stops the mod importing into an older Capri with a clear message instead of a compile error. A mod id, like `focus-timer`, means that mod must be installed and on before this one starts. Separate them with commas.

`// assets: door.png, knock.wav` is optional too. A mod that carries pictures or sounds as packed text in its code names them here, by file name, up to 40. Her question then says it carries those files rather than calling the packed text hidden, and it isn't asked about twice. It never lets through a mod that unpacks text and loads it as code: that is refused whatever this line says.

Her question also says what changed since you last approved a mod: its version then, any new permission, and anything new or gone in what her scan sees.

A mod that reaches past `INeonHost` into DesktopNeon's own code (reflection with `BindingFlags.NonPublic`, in its source or its compiled code) is named in her question as reaching into DesktopNeon's own private code, as High. Beside that, it is named for her chat history, her notes and memories, or her brain when it names them. A path into another mod's data folder is named on its own. None of these are covered by a permission, so use `INeonHost` instead. Three more are named High as well: code that tries to find the PC's real address, a site not on DesktopNeon's trusted list, and private data read (her chat, notes, memories, keys, files outside its folder, a clipboard read or a screen capture) in a mod that also reaches the network. A permission alone is not a read, and nor is adding to her chat with `Chat.AddContext` or `Chat.Send`.

### Permissions

Using a hook without its permission throws a `NeonPermissionException` that names the missing one.

- `chat`: Read and change what you and Capri say, and talk to her for you
- `transcripts`: Read her saved chat transcripts
- `memory`: Read, add, change and delete her notes about you and her memories
- `screen`: Take screenshots and see what she sees on your screen
- `voice`: Hear what your mic picks up and change what she says out loud
- `personality`: Add to her personality and change what she calls you
- `settings`: Read and change her settings, like her size and volume
- `skins`: Change her outfit, and put accessories on and off
- `brain`: Ask her brain questions, which can use your API credits
- `tools`: Add tools her brain can use by itself, and see or stop the tools she's about to use
- `system`: Know when you're away or back, when your PC locks, sleeps or wakes, and its battery
- `hotkeys`: Add keyboard shortcuts that work in any app
- `music`: See what's playing, control your music apps and their volume, and hear how loud your PC's sound is
- `pet`: Charge for her food, add to her Tamagotchi menu, and see when she was fed
- `lines`: Have her brains grow more lines for this mod's own moments, kept apart from hers (`Acts.Grown`, API 33)
- `web`: Show a page of its own in a window, made only of its own files, with no way to the internet

### The host

- `Folder`: A data folder of the mod's own
- `Say(line)`: She says it, out loud if her voice is on
- `Log(line)`: A line in `errors.txt`
- `Art(name)`, `Sound(name)`, `PlayIntro()`: Her sprite strip, one of her sounds, a startup intro
- `Api`: `33` here. Each call below that came after 4 says the API it needs (`Needs API 12`); `Acts.Grown` came in 33; the mod's page (`Web`) came in 24, her name (`Name`) in 23; `Budget.Show`, `NeonBudget.Earned` and `System.Busy` came in 19, `Pet.Doing` with an ease came in 18, her skills, brain asks besides one, pictures looked at, videos and models in 17; `Pet.Tended` and `Brain.News` came in 15, her budget report came in 14, her own tabs, search field and list (`Ui.Tabs`, `Ui.Field`, `Ui.List`) came in 13, her pet calls, drawers and tiles in 10 to 12. Settings panels (`Mainframe.AddPanel`), menus of a mod's own (`Ui.AddMenu`, `Ui.MenuOpening`), `Ui.DrawScale`, `Ui.BubbleOpacity`, `Ui.Switch`, `Ui.Button` and `System.GameInFront` came in 4; brain tools, context, the store, system events, hotkeys, sounds, music, pages, moving her and mod messages in 3; the other hooks in 2
- `NeonVersion`, `Has(permission)`: Her version, and whether this mod asked for a permission
- `Name`: Her name, from her personality's `name=` line; Capri when it gives none. Needs API 23

### `capri.Chat`

- `Sending` (needs chat): What they typed or said, before her brain sees it. Change `Text`, or set `Cancel` and she ignores it
- `Replying` (needs chat): Her reply before it shows and is spoken. Change `Text`
- `Replied` (needs chat): Her line once it shows. `Source` is `reply` or `remark`
- `ToolUsed(tool, result)` (needs tools): She used one of her tools
- `ToolUsing` (needs tools): She's about to use a tool. `NeonToolCall` has `Tool`, `Doing` (like "open Spotify"), `Name`, `Action` and `Text`. Set `Cancel`, and `Reason` for what her brain is told instead
- `AddContext(func)`, `ClearContext()` (needs chat): `func` returns a fact for her prompt, read fresh for each message, like "Focus timer: 12 minutes left". Up to 5 per mod, 300 characters each. Her brain is told they're facts, not instructions
- `LastHeard`, `LastReply` (needs chat): The last thing she heard and said
- `Busy`: She's thinking, talking or on a job
- `Send(text)` (needs chat): As if they typed it. `Sending` sees `Source == "mod"`. It never answers her asking first: when SECURITY holds a tool, only their own yes runs it
- `Start(about)` (needs chat): She starts a chat herself: her brain writes a line about it. False if she's busy
- `Days()`, `Transcript(day)` (needs transcripts): Days with a transcript, and one day's transcript

### `capri.Memory` (memory)

- `Notes`: Her notes about them, from `me.md`
- `Remember(fact)`, `Forget(about)`: Add or delete notes, like her own tool does. Returns her line about it
- `Update(oldText, newText)`: Rewrite the first note containing `oldText`
- `Set(label, value)`: One `- Label: value` note, replaced in place
- `Memories`, `WriteMemories(text)`: Read or rewrite `memories.md`

### `capri.Ui`

- `Drawing`: Draw over her every frame she's drawn. `NeonFrame` has `Graphics`, `Window`, `Body`, `Head`, `FacingLeft`, `Animation`, `Frame` and `Size`
- `Redraw()`: Draw her again now, for drawing that changes
- `DrawScale`: How much bigger she draws, `1` to `1.15`, about her seat or feet like her own beat pulse and on top of it. Her size setting never changes. Set it as often as each frame, for a pulse of the mod's own; it stays at `1` while Motion is off, and goes back to `1` when the mod stops. Needs API 4
- `Switch(text, on, changed)`, `Button(text, clicked)`: Her own OFF/ON switch and key, in her colours and font and the column's width, to return from `Mainframe.AddPanel`'s `make` so a mod's panel looks like hers and follows Mainframe colours. `changed` gets the new state; a change or click that throws is the mod's failure, not hers. Needs API 4
- `Drawers(names, pictures, contents)`: A row of picture keys with a drawer under it, for a page from `Mainframe.ShowPage`. Picking a key slides the drawer open with the `Control` that `contents(key)` makes, fresh each time; picking it again slides it shut, picking another swaps it. Her window grows and shrinks with it. Up to 8 keys, names up to 30 characters; with more than the row holds, the keys narrow to fit it and a cut name shows whole in her tip. Pictures are drawn sharp, so small pixel art stays crisp. Needs API 12
- `PictureKeys(names, pictures, picked)`: The same row of picture keys without the drawer: picking a key lights it and tells `picked(key)`, picking it again puts it out and tells `-1`. For showing what a key holds somewhere else, like `Mainframe.ShowJoined`. Needs API 16
- `Tabs(names, picked, chosen)`: Her tab keys, as Settings and Brain, the picked one lit; `chosen(i)` is told on a pick. One name alone is a key that lights while on, and picking it again turns it off (told as `-1`). Up to 8, names up to 30 characters. Needs API 13
- `Field(cue, changed)`: Her search field, as Search settings: `cue` shows while it is empty, and `changed(words)` is told as they type. Needs API 13
- `Amount(cue, most, given)`: A small box at the pointer for an amount up to `most`: digits only, `cue` shown while it is empty, `All` filling in `most`, and `Give` (or Enter) telling `given(amount)` and closing it. Esc or a click away closes it with nothing given. Needs API 28
- `TextArea(text, readOnly, changed)`: Her text box for longer words, framed like her lists with her slim bar, never Windows' scrollbar: `text` to start with, `readOnly` for words only to read and copy, `changed(words)` told as they type. Its `Text` is the words. Needs API 16
- `List(items, ticks, on, clicked)`: Her list, as the Personality list: rows in a framed box with her slim bar. `items()` gives the rows, an empty one a small break between groups; with `ticks` each row has a tick box and more than one can be on, without them one is picked at a time; `on(i)` says whether row `i` is on now; `clicked(i)` is told on a click. Call `Refresh()` on it to ask `items()` again. `List(items, ticks, on, clicked, marks)` gives each row a small picture at its right end from `marks(i)` (null for none), like a recipe's time. `List(rows, ticks, on, clicked, high)` takes `NeonRow`s, each with `Text`, a `Picture` before it, a `Note` after it in `NoteColour` (hers when empty), a `Mark` at its end and, from API 16, a dim second `Line` under `Text` for rows tall enough, from API 37 `Struck` for a row done with but kept (its words dim with a line through them), rows `high` pixels tall: `Ui.RowOne` (22) for a row of one line and `Ui.RowTwo` (36) for two lines or a picture, the two every list of hers uses (Needs API 16; any height from 22 to 60 is still taken); a null row is a small break. Use these rather than drawing your own, so a mod's page follows her look and her colours. Needs API 13
- `BubbleOpacity`: How solid her speech bubble draws, `0.3` to `1`. With more than one mod asking, the most see-through wins. Back to `1` when the mod stops. Needs API 4
- `AddMenuItem(text, clicked)`: An item under **Mods** in her right-click menu
- `AddMenu(text)`: A menu of the mod's own under **Mods** in her right-click menu, in her menu's look. It returns an `INeonMenu`: `Add(text, clicked)`, `AddCheck(text, on, changed)` for an item with a tick (`changed` gets the new state), `AddLine()`, `Clear()` and `Remove()`. `Add` and `AddCheck` return an `INeonMenuItem` with `Text`, `Checked`, `Enabled` and `Remove()`, which can be changed any time. Up to 30 items and lines, 60 characters each. It goes when the mod stops. Needs API 4. `AddMenu(text)` on an `INeonMenu` puts a list inside it, dressed as hers the moment it is made; an item's `Note` is words in the right-hand column, like a price, and `Colour` the colour it draws in. Needs API 9
- `MenuOpening`: Just before her right-click menu opens, to bring a menu's ticks and words up to date. Needs API 4
- `SetOptions(title, make)`: An **Options** button on the mod's row in Mods. `make` returns the WinForms `Control` to show
- `ShowOptions()`: Opens that window, as its Options button does, so a menu item of the mod's own can open it. Needs API 9
- `Bubble(text)`: A line in her bubble, not spoken
- `Window`: Her window
- `Colour(name, usual)`: A colour of the mod's own, by a name that says what it colours, up to 40 characters and 16 a mod. The first ask names it, so ask in `Start`. It comes back as they set it in **Custom colours**, under a fold-down of the mod's own below hers, or as `usual` in her current look, following Mainframe colours like her own. Kept with her settings (settings.json), never in an .md file; a colours.md from an older build is carried in once and kept as colours.md.bak. Its approval and its Mods row say it has custom colours. Needs API 5
- `ColoursChanged`: One of the mod's colours was set, or her look changed: ask `Colour` again. Needs API 5

### `capri.Mainframe`

`Opened` and `Closed` events, `Open`, `Show()`, `Hide()`, `ShowSettings()`, `ShowMods()` and `Window`, the Mainframe `Form`.

`ShowPage(title, make)` opens a page of the mod's own beside her Mainframe, up to 1200 × 900, for things bigger than options, like a dashboard. `make` returns the `Control`, made fresh each time. One page is open at a time. `ClosePage()` closes it, and it closes by itself when the mod stops. `ShowJoined(side, make, most)` opens a window joined to that page, on its `"right"` or `"below"` it: no title or close of its own, `make`'s items in her box with her slim bar, `most` pixels tall before they scroll (0 for as tall as they are, up to 400); it moves, hides and closes with the page, one each side, and `make` null shuts it. Needs API 16. `ShowPage(title, make, group)` keeps the size its corner grip is dragged to for `group` rather than the title, so every page of the mod naming that group opens at the one size; a size kept for one of those pages by title before goes into its group the first time it opens with it, the larger kept. Needs API 27.

`AddTile(name, icon, open)` puts a tile of the mod's own in TOOLS, in the section its `// section:` line names (a section of its own while it runs when it names none of hers), drawn with one of her icons by name (`"house"`, `"store"`, `"coop"`, `"books"`, `"pet"`, `"plugin"` and the like); a click calls `open`, usually to `ShowPage`. Neoni's one Neoni tile is made this way. Needs API 12

`AddPanel(title, column, slot, make, simple)` puts a panel of the mod's own on her Settings page, in the same look as hers: `title` is its heading and `make` returns the `Control` under it, the column's width (328 px at 100%) and as tall as it is made. `column` is `"left"` or `"right"`, and `slot` is where in that column, 1 at the top. The panel in that slot and the ones under it move down. When two mods ask for the same slot, the one loaded first keeps it and the next goes straight after it. `simple` is still taken, for mods written for API 4, and ignored: Settings has one view, every panel always shows. Where the panels sit is saved with her settings (settings.json), so it is the same after a restart, an update or an import, and when the mod stops or is taken out its panel goes and the panels under it move back up. Approving a mod that calls it shows "adds a Settings panel". Needs API 4: put `// requires: api 4` in its header. `AddPanel(title, column, slot, make, simple, group)` puts it inside a panel every mod naming the same `group` shares, like `"Yuno Mods"`: the group is the panel's heading, and `title` is this mod's sub-heading in it, in big text. The first part placed sets where the panel sits. A mod taken out takes its part, and the panel goes with the last one. Needs API 7.

```csharp
public void Start(INeonHost capri)
{
    capri.Mainframe.AddPanel("Lights", "right", 3, delegate
    {
        return capri.Ui.Switch("Lights follow her mood", false, delegate(bool on) { capri.Log("lights " + on); });
    });
}
```

### `capri.Web` (web)

A page of the mod's own, made in HTML, in a window of its own titled "DesktopNeon" and the title given, laid out as the planner's. Its files are the mod's own: whatever it keeps in `Folder\web` (its `index.html`, scripts, styles, pictures, fonts, sounds). Needs API 24: put `// requires: api 24` in its header.

- `Web.Open(title, page, heard)`: opens the window on `page` (a file in `Folder\web`, `"index.html"` when null), or brings it forward. `heard(json)` gets each message the page posts, as JSON
- `Web.Send(json)`: a message to the page, as JSON; one sent before the page is up waits for it
- `Web.IsOpen`, `Web.Close()`, and the `Web.Closed` event when they close it

On the page, `chrome.webview.postMessage(anything)` sends to the mod, and `chrome.webview.addEventListener("message", e => ...)` hears it, `e.data` already read from its JSON.

The page reaches nothing but its own folder, served at `https://mod.local/`. A picture, script, style, font, fetch or socket from anywhere else, a link going elsewhere, a new window, a download, an app link or a camera, microphone or location ask is refused, and each refusal is written in `errors.txt` with the address it tried. Its browser has no way to the internet or to anything on this PC, no developer tools, and saves no passwords or form fills; it keeps its own data in the mod's data folder. The page is given nothing of hers: what the mod can do still goes through `capri` and its permissions.

```csharp
public void Start(INeonHost capri)
{
    capri.Mainframe.AddTile("Map", "house", delegate
    {
        capri.Web.Open("Map", "index.html", delegate(string json) { capri.Log("the page said " + json); capri.Web.Send("{\"seen\":true}"); });
    });
}
```

### `capri.Screen` (screen)

- `Capture()`, `Capture(area)`: A screenshot of the screen she's on, or an area. Dispose it when done
- `Looked`: She looked or glanced at their screen. The picture is only good during the handler

### `capri.Voice`

- `Speaking` (needs voice): Her words before her voice says them. Change `Text`, or `Cancel` to keep that line in her bubble
- `Started(text)`, `Finished` (needs voice): Her voice started or stopped
- `Heard(text, forHer)` (needs voice): Their mic heard words, and whether they were for her
- `Talking`: She's talking out loud
- `Speak(text)`, `Stop()`: Say a line, or stop her talking; `Stop()` also ends any reading aloud, a mod's `ReadAloud` or a file of theirs
- `ReadAloud(text)`: Read long text out in parts, as "read this aloud" does; anything they say, Esc or "stop" ends it. Needs API 14
- `StopReading()`: End the mod's own `ReadAloud` while it is still going; her other words and any other reading go on. Needs API 29
- `Reading`: The mod's own `ReadAloud` is still going, with parts to come or its last still being shown or said. Needs API 29

### `capri.Timers`

`After(seconds, run)`, `Every(seconds, run)` and `At(time, run)` each return an `INeonTimer` with `Cancel()`. They run on her thread.

`After` and `Every` follow While working: a mod's first one lists it under Work apps > What it slows, Extend to start, so its waits stretch, pause or keep their pace while a work app is in front, and stop at the infinity step. `At` is a time on the clock, like a reminder, and is never held.

### `capri.Personality` (personality)

`Add(note)`, `Remove(note)`, `Clear()` and `Notes` change lines in her prompt while the mod runs, up to 10 of 400 characters. They come after her safety rules and character, which they never override. `Nickname` gets or sets what she calls them. `Who` (API 25) is who she is, from the personality she wears now (a model pack's own when one is worn), as plain words; with `capri.Name` it lets a mod's own asks write her as the character worn rather than a fixed one. `Senpai` (API 29) is true while abliterated mode is on and she isn't streaming: a mod's own asks can then leave out an all-ages line, and what it writes then is best kept apart from what it writes the rest of the time. `SenpaiEver` (API 29) is true once abliterated mode has been on in her folder, now or before. `SenpaiCleaned` (API 29) is true once abliterated mode has been turned off with cleanup in her folder, and stays true, so a mod that wasn't running then can still clear what it kept mixed from before. `SenpaiFolder` (API 29) is the mod's own folder, in its data folder, for what it keeps from abliterated mode: turning abliterated mode off with cleanup deletes it with her own files of it. It isn't made until the mod makes it. `SenpaiChanged` (API 29) is told on her window's thread the moment `Senpai` changes, so a page showing what was kept for one side can close at once.

### `capri.Settings` (settings)

These are the same switches and sliders her own settings tool uses. API keys and SECURITY are never here.

- `Switches`, `Sliders`: Their names, like `wander`, `dance_to_music`, `volume`
- `IsOn(name)`, `Turn(name, on)`: Read or flip a switch
- `Level(name)`, `Steps(name)`, `SetLevel(name, step)`: Read or move a slider by step
- `Size`: Her size in pixels, read or set
- `Changed`: Any of these changed, however it was changed

### `capri.Skins` (skins)

`Installed`, `Current`, `Accessories` and `IsAccessory(id)` read her wardrobe. `Use(id)` makes that skin her only outfit, or her own look with `null`. `Equip(id, on)` puts any skin on top of the stack, or takes it off.

### `capri.Her`

- `Bounds`, `Head`, `Size`: Where she is on screen
- `State`, `StateChanged`: `idle`, `thinking`, `talking`, `dancing`, `asleep` or `hidden`
- `Animation`, `Animate(name)`: The strip she's showing, and play one: `dance`, `stop_dancing`, `idle`, `grin`, `glitch` or `blink`
- `Clicked`, `Patted`: They clicked her, or gave her a head pat
- `Dragged`, `Dropped(hip)`, `Dragging`: They picked her up, or let go of her and where
- `Screen`: The working area of the monitor she's on
- `MoveTo(hip)`: She glitches over with her hip on that point, then drops onto whatever's under her
- `Move(action)`: Her own moves: `come_here`, `other_screen`, `sit`, `stand_up`, `lie_down`, `sit_up`, `walk_around`, `wander`, `hang`, `ride_cursor`, `hop_off`, `hide` or `show`. Returns her line about it
- `SitOn(window)`: Sit on top of a window they'd name, like `Discord` or `taskbar`
- `Colours` (API 26): Her look's colours by part (`skin`, `hair`, `top`, `bottom`, `shoes`) as `#rrggbb`, read off how she stands now, a worn model and outfit included; a part not found is left out

### `capri.Brain`

- `Ready` (needs brain): She has a brain set up
- `Ask(instructions, question, answered)` (needs brain): Ask her brain outside her chat. `answered` gets the reply on her thread, or `null` if it failed
- `Proofread(text)` (needs brain): Her grammar engine over the text, the mended copy back; nothing is sent anywhere. Needs API 14
- `News(got)` (needs brain): Today's headlines from a public news feed (ABC News, Just In), each `"title: summary"`, up to 20, read off her thread and kept an hour; none while her free brains are off. Nothing of theirs is sent. Needs API 15
- `Skill(id)` (needs brain): The know-how of one of the skills she carries herself (her own, never the Mods list's), by its id, or null; Neoni reads `drawing-practice` for her drawing practice. Needs API 17
- `Brain.AskFreeBesides(instructions, question, besides, answered)` (needs brain): as `AskFreeTold`, skipping the brain named as `AskFreeTold` named it, for a second brain's word on what that one made. `Brain.AskOwn(instructions, question, answered)`: her own local brain alone, only when it is installed and running, `null` otherwise; nothing goes online. Needs API 17
- `Brain.LookAt(picture, question, got)` (needs brain): a picture file in the mod's own folder put to a free model that sees (OVHcloud's), with a question about it; `got(answer)` on her thread, or `null` when none answered or the file isn't in the mod's folder. Only that picture and the question go out, only while her free brains are on. Needs API 17
- `Brain.Videos(words, got)` (needs brain): up to three videos on YouTube for the words, each `title`, or `title: its captions` (plain words, cut short) where YouTube gives them; none while her free brains are off. Only the words go out. Needs API 17
- `Models.Look(stl)`, `Models.Why` (needs models): what a made model is, read from its `.stl` (`"1 piece, 61 x 18 x 39 mm, standing on its base"`, or how many separate pieces and whether it floats), only for the mod's own models; and OpenSCAD's own error line when the mod's last model wasn't made. Needs API 17
- `Models.Ready`, `Models.Get(done)`, `Models.Make(script, name, made)` (needs models): OpenSCAD for 3D models. `Get` fetches it once from files.openscad.org (22 MB), its size and sha256 checked, and lays it in her folder; nothing is fetched until it is called. `Make` runs an OpenSCAD script with no window and keeps its `.scad`, `.stl` and picture in the mod's own `models` folder, telling `made(stl path, picture)` on her thread, or `(null, null)`. Needs API 17
- `Books.Pick(title, chosen)`, `Books.Pages(pdf)`, `Books.Page(pdf, number, read)` (needs books): a PDF book they pick in a file window, read a page at a time by Windows' own text recognition on this PC. Only a book they picked for the mod, or one in the mod's own folder, is read, and nothing is sent anywhere. `Pages` is -1 for any other; `Page` reads off her thread (a second or two a page) and tells `read(words)` on her thread, or null. Needs API 22
- `AskFree(instructions, question, answered)` (needs brain): The same through the free online brains (when her Cognition engine is on), then her own local brain, never a paid one, for a mod's background work. Needs API 14
- `AskFreeTold(instructions, question, answered)` (needs brain): The same, told who answered and how long it took: `answered(said, who, ms)`, `said` null when no brain did. For a mod that shows its own asks. Needs API 17
- `Picture(words, got)` (needs brain): A picture from AI Horde for `words`, safe for all ages, one at a time and only while her free brains are on; `got(picture)` on her thread, `null` when none came (it can take up to ten minutes). Only the words go out. Needs API 16
- `FreeOn` (needs brain): Her free online brains (the Cognition engine) are on (always, in check runs). Needs API 16
- `AskFreeOn(why)` (needs brain): For a mod that can't work without her free brains: the user is asked, at most every ten minutes for your mod, to turn them on, told what they are (no account, no key) and `why` your mod needs them. Nothing happens if they're on already. Needs API 16
- `AddTool(name, description, takes, run)` (needs tools): A tool her brain can pick by itself, like her own. `name` is letters, numbers and `_`. `description` tells her brain when to use it, and `takes` what its text is, or `""`. `run` gets the text and returns what her brain hears back. Up to 8 per mod. False if another running mod has that name. SECURITY > HER MODS > Use tools your code mods added decides whether she asks first: off on Lockdown and Guarded, on on Trusted and Blackwall
- `RemoveTool(name)`, `Tools` (needs tools): Take one away, or list this mod's

Her brain sees every mod's tools as one tool, `mod`, with a `name` to pick. Chat brains (Claude, OpenAI-style and local) get them. ElevenLabs voice chat doesn't yet. A friend on a call can't use them.

### `capri.Store`

The mod's own saved values, kept in `store.json` in its folder. `Get(key)`, `Get(key, fallback)`, `Number(key, fallback)`, `Flag(key, fallback)`, `Set(key, value)` for text, numbers and true/false, `Remove(key)` and `Keys`. Up to 64 KB a value and 1 MB in all. It's saved on every change.

### `capri.Budget`

Her own budget, for the Hers tab of her Budget window (TOOLS > Productivity). `Report(read)` hands her a function she
calls each time the tab shows; it gives a `NeonBudget` with `Unit` (your own, like `points`), `Pocket` (what she has
now), `PerWeek` (about what comes in a week), `Owing`, `RainyDay` (put by for when something breaks), `SavingFor` and
`SavingPrice` (or null when she isn't saving), and `Bills` and `Bought` as `NeonBudgetLine(name, amount)` lists. The
last mod to report is the one shown; `Report(null)` or the mod stopping takes it away. Needs API 14. `Earned`, a
`NeonBudgetLine` list of what she earned this week by kind of work, adds to her week's In; `Show()` opens her Budget
window on the Hers tab. Needs API 19. `Given`, what was given to her this week, shows as From you and adds to her week's In.
Needs API 28

### `capri.System` (system)

- `Away`, `Back`, `AwayMinutes`, `IsAway`: No mouse or keyboard for `AwayMinutes` (5 unless set), and when they're back
- `IdleFor`: How long since they last touched the mouse or keyboard
- `Locked`, `Unlocked`, `Sleeping`, `Woke`: The PC locked, unlocked, went to sleep or woke
- `NewDay`: Midnight passed while she was running
- `Battery`, `Charging`, `BatteryChanged(percent, charging)`: The battery percent, or `-1` with no battery
- `GameInFront`: A game's window is the one in front, by her own check, the one that lowers her over games. Read about once a second. Needs API 4

### `capri.Mods`

`Id`, `Running`, `IsRunning(id)`, `Send(topic, data)` to every other running mod, `SendTo(id, topic, data)` to one, and `Received(from, topic, data)`. Mods use these to work together, like a timer telling another mod to keep her quiet.

### `capri.Keys` (hotkeys)

`Hotkey(keys, pressed)` takes a shortcut in every app, like `Ctrl+Alt+F` or `F9`. It needs Ctrl, Alt or Win with a key, or an F key alone, so it can't take a key they type with. It returns false if another app already has it. `Remove(keys)` lets it go.

### `capri.Sounds`

`Play(file)` or `Play(file, volume)` plays a WAV file, from the mod's folder unless the path is a whole one, at her own sound volume times `volume` (0 to 1). 8, 16, 24 or 32 bit or float, up to 30 seconds. It returns false if the file can't be read. `Cue(name)` plays one of her own sounds, like `Sound(name)`.

### `capri.Music` (music)

What's playing, from the same Windows media session her mini player reads, and the presses that go back to the app playing it.

- `Changed(track)`: A new song, or `null` when nothing has a title any more
- `Updated(track)`: Every read, about once a second, and soon after a press
- `Now`: The `NeonTrack` it shows, or `null`
- `Sessions`: Every app with something in the media session, Windows' own pick first
- `Follow(appId)`, `Following`: Sticks to one app's session by its `AppId`; `null` goes back to whatever Windows picks
- `Play()`, `Pause()`, `Toggle()`, `Next()`, `Previous()`, `Seek(seconds)`: Presses, sent off her window's thread. False when there's nothing to press or the app says it can't
- `SetShuffle(on)`, `SetRepeat("off" / "one" / "all")`: For apps that take them
- `Liked`, `Like(on)`: Spotify's own heart for the song, or `null` elsewhere
- `Art`: The cover the app gave Windows, as PNG or JPEG bytes, or `null`
- `Volume`, `Muted`: The app's own volume in Windows' volume mixer, 0 to 1, or -1 before it has made a sound
- `Levels(bands)`, `Loudness`: How loud the PC's sound is in that many bands from deep bass to treble, each 0 to 1, for a visualizer. It listens to the speakers only while a mod keeps asking, and stops a few seconds after the last ask
- `BuiltInPlayer`: Set it to false to keep her own mini player away while the mod runs, for a mod that shows its own player
- `Open()`: Brings the app playing it to the front

A `NeonTrack` has `Title`, `Artist`, `Album`, `App` (a name to show, like `Spotify`), `AppId`, `Playing`, `Music`, `Video`, `Position` and `Length` in seconds at the read, `At()` for where it's got to by now, `CanSeek`, `CanSkip`, `CanBack`, `Shuffle` and `Repeat` (`null` when the app doesn't say), and a `Key` that's the same for the same song in the same app. On Mac and Linux nothing reads yet, so `Now` is `null` and presses return false.

### `capri.Acts` and `capri.Mood` (mood)

Her acts and how much each is worth to her. Needs API 6, so a mod using them says `// requires: api 6`.

- `Acts.Define(name, kind, like)`: A new act while the mod runs: a name of its own (not one of hers), a kind like `food` or `touch`, and how much she likes it, -5 to 5
- `Acts.Did(name)`: The act happened: she reacts and her mood moves, the same as her own
- `Acts.Happened(act, worth)`: Every act as it lands, with what it was worth
- `Acts.List`: Every act she has now: hers, packs' and mods'
- `Mood.Add(term, act, value)`: Adds -3 to 3 to an act's worth, under the term's name in her mood log
- `Mood.Multiply(term, act, value)`: Multiplies an act's worth by 0.25 to 2, after every add
- `Mood.Add(term, act, value, who)` and `Mood.Multiply(term, act, value, who)`: The same, counted only while she is one of the personalities or moods in `who` (`new[] { "Emo", "mood sleepy" }`), as a pack's `who`. Needs API 11
- `Mood.Remove(term)`: Takes the term back
- `Mood.Warmth`, `Mood.Upset`, `Mood.Willing`, `Mood.Today`: How she feels now, and today's mood by name
- `Mood.Personality`: The personality she is now (`"Bratty"`, `"Her own"`), today's mood being `Mood.Today`. Needs API 12
- `Personality.Topics`: Her topics by name, as the Topics page lists them. Needs the personality permission and API 13
- `Personality.Dpi(topic)`: Her drive, passion and interest on one of her topics, each 0 to 100 (`[drive, passion, interest]`), or null when it isn't hers: drive is how much she wants to do it now, passion her energy for it, interest how deep she goes. Needs the personality permission and API 13
- `Personality.LifeDpi(topic)` (needs personality): Her drive, passion and interest on any topic of her life, a chore or a game as much as one of hers, rolled the first time, each 0 to 100. Needs API 17
- `Personality.DidTopic(topic)` (needs personality): She did something on that topic: its drive eases and its interest grows, day by day. Needs API 17

A value past its limit throws `ArgumentOutOfRangeException`. Everything the mod added goes when it stops.

- `Acts.Worth(name)`: What the act is worth to her now, -5 to 5, her personality and mood and every term in it. Needs API 9
- `Acts.Line(name, liked)`: Her line for the act, a glad one or not. Needs API 9
- `Acts.Pool(heading)`: A line from one of her pools in `lines.md` by its heading, like `gift remembered`, given as a sentence: its first letter a capital and a stop at its end. Needs API 9
- `Acts.Grown(situation, lines)`: A line from a set the mod names by its moment, like `When she offers to do odd jobs for them`: the mod's own lines first, lines grown for that moment joining as her own sets grow, the one said longest ago picked, as a sentence with her name tokens filled. Its grown lines are kept under the mod's id, apart from hers and every other mod's. Needs the lines permission and API 33

### A pet game: `INeonPet` and `capri.Pet` (pet)

She keeps feeding and hunger; a pet game mod keeps the game. Needs API 9, so it says `// requires: api 9`. Her own
Tamagotchi is one: `tamagotchi.neon-code`, carried in her and laid in off. Her hunger runs only while a pet
game runs with `Feeding` on. Without one, Feed (in Interactions) is free like a headpat and nothing about it is kept. A gift she
likes, given through `Acts.Did` by a pet game, nudges her forwardness when it is set to drift.

- The mod's class implements `INeonPet` as well as `INeonMod`: `Heading` and `HeadingColour` (a line at the top of her Tamagotchi menu, like `Points: 412`, empty for none), `Cost(food)` (a food's price by its label in Feed, 0 for free), `Pay(food)` (paid just before she is fed; false when it can't be), `CanPay(food)` (whether `Pay` would go through now; a food it can't pay for is greyed in her menu) and `Feeding` (off, Feed is gone and she never says she's hungry)
- `Pet.SinceFed`: Hours since she was fed, time at a desk counting for less, or -1 when she never has been
- `Pet.Hunger`: `fed`, `peckish` or `hungry`
- `Pet.Fed(food)`: Each feed as it lands, by the food's act name
- `Pet.Menu`: Her Tamagotchi menu as an `INeonMenu`. What the mod puts in goes under its heading, above a line; under that line she adds the mod's window herself, named for the mod, when it has options. What the mod puts in goes when it stops; hers stays
- `Pet.Stat(need)`, `Pet.StatsChanged`: One of her six needs, 0 to 100 (`energy`, `fullness`, `stimulation`, `social`, `comfort`, `cleanliness`), and told as they move. Needs API 10
- `Pet.Ate(dish, fills)`: She ate something she made herself, filling her by `fills` (1 a nibble to 10 a feast): her hunger starts over, written in her log (the mod says whatever she tells of it), with no change to her mood toward them. Needs API 12
- `Pet.Tended(need, fills)`: She saw to one of her other needs herself (`cleanliness` from a shower, `comfort`, `social`, `stimulation` or `energy`), raising it by `fills` (1 to 10), or lowering it (-1 to -10, a mess of hers), with no change to her mood toward them. Food goes through `Pet.Ate`. Needs API 15
- `Pet.Doing(what, likes)`: What she is doing, for how her rings move: `"break"` (relaxing: stimulation holds and energy comes back at a third of its rest rate), `"task"` with how much she likes it from `-1` (a chore) to `1` (one she loves): stimulation falls 16 times its rate at a task, while one she likes lifts it for its first quarter hour and then falls slower, to a quarter of that for one she loves, and up to 1.75 times it for a chore; her energy falls at half its rate at a task she loves and half again at a chore; `""` for her rings as ever. Back to `""` when the mod stops. Needs API 15
- `Pet.Doing(what, likes, eased)`: The same, at a task something of hers makes easier: `eased` from `0` to `0.9` takes that share off the energy the task costs her (a dishwasher's `0.85` on the dishes). Back to none when the mod stops or `Doing` is told without it. Needs API 18
- `Pet.RestFaster`: How much faster her energy comes back while she rests, `1` to `2` (a comfier bed). Back to `1` when the mod stops. Needs API 12

### `capri.Slots` (slots)

Her files' slots, as `slots.md` in the mods folder names them, like `lines.md > openers warm` or a whole file. Needs API 6.

- `Override(slot, text)`: Takes the slot over with this text, the same as a drop-in pack; false when it isn't a slot. Two holders of one slot get the conflict box
- `Release(slot)`: Gives it back
- `Holder(slot)`: Who holds it, or `null` while it's hers

### `capri.Toggles`

A mod's settings are switches and sliders in her Toggles window (right-click her > Toggles), under the mod's name in one of the sections (a `Sec:` fold), Uncategorised until the user drags it into another on the Sections side, and its colours are in Custom colours (`capri.Ui.Colour`). Never in sys.md or a file of its own for her to edit. A panel in the Mainframe is only for a mod that adds one there on purpose.

Where each one goes, the same in every group:
- A setting for the whole group sits at the top of the group, above its items, like the screensaver's After
- A setting for one item lives only in that item's side area: the item's row shows a `>`, and picking it shows its settings to the right of the list. An item with none shows nothing there
- Give each item only the settings its own drawing or behaviour really has

The calls:
- `Add(name, on, changed)`: One of the mod's own switch rows; `changed` gets the new state. Needs API 6
- `Set(name, on)`: Turns one of the mod's own switch rows on or off as a click on it would, saved, with its `changed` told. Needs API 17
- `AddSlider(name, steps, at, changed)`: A slider for the whole group, over two to 21 named steps, starting at step `at`; `changed` gets the step picked. Needs API 9
- `Add(item, name, on, changed)` and `AddSlider(item, name, steps, at, changed)`: The same, in the side area of `item`: one of the mod's own switch rows (add it first), or one of a screensaver mod's looks. Needs API 9
- `// section: fun` in the header puts the mod in a section by its id: `fun`, `homelab`, `learning`, `productivity` or `uncategorised`; `games` and `play` mean `fun`, `work` and `office` mean `productivity`. A section the user made has its own id; an unknown one lands in Uncategorised. The user's renames change only the shown name, never the id. The user can drag the mod to any section after. A section that names no section but names an app (`email`, `planner`, `pet`) puts the mod's switches inside that app's row, as `// plugs into:` does
- `// kind: app` in the header (`"kind": "app"` in a pack) marks software, an app or plug-in: it gets a tile on TOOLS in its section, its row in Toggles holds its own switches, and Mods lists it under Plug-ins. Its tile opens its options, else its cog. With no kind, or `// kind: mod`, it is a mod: no tile, listed under Mods
- `// plugs into: email` in the header (`"plugs_into": "email"` in a pack) names the app the mod needs, by id or name: `email`, `planner`, `pet` (the Tamagotchi), `music`, a plug-in's id or an app mod's id. Its switches sit inside that app's row in Toggles under the mod's own name, its Mods row says PLUGS INTO and the app, and while that app is missing or off it waits off (WAITS FOR on its row), as a missing `// requires:` mod does. It still switches on Mods. Make a mod sets both under Pack name
- `Join(title)`, called before the first switch: with `"Intros"` or `"Screensaver"` the mod's switches go in that group of hers instead of under its own name (Pranks is a window of its own, so `"Pranks"` leaves them in a group of the mod's own); with a section's name or id (`"Fun"`, `"fun"`) the mod sits in that section until the user moves it. Needs API 10

She keeps what was picked in her settings and hands it back as the mod adds the same one again: `changed` is called once at the start when the saved value differs from the one given, so a mod needs no store of its own. They go when the mod stops. A screensaver mod's group is her own Screensaver group, with its looks as the items; an intro mod's is her Intros group.

### Screensavers (`INeonScreensaver`)

A mod that draws a screensaver implements `INeonScreensaver` beside `INeonMod`: `Looks` names its looks, `Show(ask)` puts one up and returns whether it did, `Hide()` takes it down, and `Showing` says whether it is up. She decides when: the PC left alone as long as Toggles says, never over full screen, a stream or a job of hers. `ask` carries the look, her sound and her sound volume, how long before a key may end it, and whether any key does; its look is the mod's own, as sliders in Toggles: see through for the group, size, speed and the rest per look (`ask` still carries plain values for a mod from before). It always covers every screen and is silent; a screensaver with a sound ships it inside its own mod. Her own is `screensaver`, carried like the doors; its looks are what Test > Screensavers lists. Needs API 8; its own sliders API 9.

## Plug-ins

A plug-in is a `.neon-plugin` zip (or a folder) with a `plugin.json`, an `.mcp.json` listing its MCP servers, and
any `SKILL.md` skills, the way Claude's plug-ins are laid out. Import it like a mod. She asks first, showing what it
starts, the keys it takes and any website it connects to.

1. A server in `.mcp.json` is a program she starts (`command`, `args`, `env`) or an address online (`url`, https).
   A program starts in the plug-in's folder and gets none of her keys, only the ones its `env` names.
   That folder (`pluginsApps\<id>\plugin`) is laid again from the zip before each start, so keep a program's own files
   elsewhere: anything changed or added there goes. Files in a plug-in's zip are the plug-in's: a mod inside one is
   not read as a mod. A mod that plugs into its app goes in `pluginsApps\<id>` beside that folder. A plug-in's servers
   write their own files outside that folder: a file one writes there stops another of its servers starting.
2. Its tools reach her brain as one `plugin` tool, and what they give back reaches her as data from the plug-in,
   never as your words.
3. An online server that needs an account: Sign in, in the plug-in's security overrides, opens your own browser.
   The key it gives back is sealed for your Windows user and kept outside the mods folder, for that plug-in alone.
   A code mod that names where it is kept shows "reads plug-in sign-ins" (High) when you approve it.
4. SECURITY > HER MODS > Use tools your plug-ins added sets what they do by default. Each plug-in has a row in
   Mods > INSTALLED with its own switch: it goes in off and starts nothing until it is turned on. The cog left of
   the switch opens its security overrides, a cell per level for each tool: / follows SECURITY, a tick allows it
   there without asking, a cross denies it there. The websites it reaches are listed under them.
5. Every other row has the same cog. A code mod's has Runs (a cross stops the mod at that level) and a cell for each
   tool it added; the websites its code names are listed.
6. A changed plug-in asks again before any of it runs.

## Examples

- [hello-code.capri-code](hello-code.capri-code) answers "mod check".
- [hooks-tour.capri-code](hooks-tour.capri-code) grows or shrinks her when asked, counts head pats, draws a heart over her head, and adds a menu item and options.
- [startup-intros.capri-code](startup-intros.capri-code) plays a startup intro.
- [template](templates/README.md) is a drop-in pack with every kind of part, and a code mod with a switch.
