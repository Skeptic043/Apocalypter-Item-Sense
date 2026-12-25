# Item Sense

Send out a scan pulse that outlines loose items around you in Apocalypter, with a name, a distance and a color for each kind of item.

![Item Sense](https://raw.githubusercontent.com/Skeptic043/Apocalypter-Item-Sense/main/assets/item-sense-title.png)

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in your Apocalypter game folder, following its installation instructions.
2. Download the [Item Sense ZIP](https://github.com/Skeptic043/Apocalypter-Item-Sense/releases/latest) and extract it into the game folder, so `ItemSense.dll` ends up in `BepInEx/plugins/ItemSense`.
3. Launch Apocalypter normally.

## How it works

Press `I` by default to pulse. A wave sweeps outward from you, and items light up as it reaches them. They stay outlined for a few seconds and then fade, and items you walk up to while the pulse is active are detected as well. The item in your hands and parts bolted to a vehicle are left out. Press `LeftAlt+I` to cycle between scanning all items and scanning a single group.

![Color-coded item outlines and labels in Apocalypter](https://raw.githubusercontent.com/Skeptic043/Apocalypter-Item-Sense/main/assets/item-sense-banner.png)

| Group | Color | Items |
| --- | --- | --- |
| Weapons | Red | Guns, melee weapons and grenades |
| Ammo | Yellow | Ammo boxes and arrows |
| Food | Green | Food, drink and meat |
| Medical | Pink | Bandages, first aid kits, sanity pills and smokes |
| Armor | Blue | Body armor and armor plates |
| Gear | White | Flashlights, batteries, binoculars, camping gear, cassettes and nuts |
| Fuel and liquids | Cyan | Fuel, oil and water |
| Backpacks and storage | Purple | Backpacks, crates and boxes |
| Vehicle parts | Orange | Loose vehicle parts |
| Repair items | Teal | Repair boxes and toolboxes |
| Carcasses | Maroon | Animal, mutant and human bodies |
| General | Gray | Everything else, such as plants and trophies |

![Scan pulse and category filter cycling in Apocalypter](https://raw.githubusercontent.com/Skeptic043/Apocalypter-Item-Sense/main/assets/item-sense-categories.gif)

## Configuration

Settings are in `BepInEx/config/com.skeptic043.apocalypter.itemsense.cfg` after the first launch, or in game with [Apocasetter](https://github.com/Wad67/Apocasetter) or the BepInEx 5 version of [BepInEx Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager).

Every group has its own color under `Colors` and can be turned off under `Categories`.

| Setting | Default | Options |
| --- | --- | --- |
| `Apocasetter` | `true` | Shows Item Sense in the Apocasetter Mods menu |
| `Enabled` | `true` | Turns the mod on or off |
| `Pulse shortcut` | `I` | Key or key combination that sends a pulse |
| `Filter cycle shortcut` | `LeftAlt+I` | Key or key combination that cycles between scanning all items and scanning a single group |
| `Scan radius (meters)` | `10` | How far away items are found, from 5 to 60 |
| `Wave speed (m/s)` | `35` | How fast the wave launches, from 8 to 100. It slows down as it travels |
| `Wave fade width (meters)` | `3.5` | How gradually items light up as the wave reaches them, from 0.5 to 12. Uses at most half the scan radius |
| `Hold duration (seconds)` | `4.5` | How long items stay highlighted, from 1 to 20 |
| `Fade out duration (seconds)` | `1.5` | How long highlights take to fade, from 0.25 to 6 |
| `Cooldown (seconds)` | `0.5` | Wait between pulses, from 0 to 15 |
| `Show expanding wave` | `true` | Shows the wave sweeping over the ground and objects |
| `Wave color` | White | Color of the wave |
| `Wave width (meters)` | `0.4` | Thickness of the front of the wave, from 0.4 to 4 |
| `Wave intensity` | `0.3` | Brightness of the wave, from 0.1 to 1.5 |
| `Trail duration (seconds)` | `0.4` | How long surfaces stay lit after the wave passes, from 0.2 to 5 |
| `Play pulse sound` | `true` | Plays a sound with each pulse |
| `Pulse sound volume` | `0.55` | From 0 to 1 |
| `3D glowing outlines` | `true` | Outlines items |
| `Outline thickness` | `2` | From 0.75 to 5 pixels |
| `Outline intensity` | `0.95` | Brightness of the outline, from 0.1 to 1.5 |
| `Glow intensity` | `0.55` | Strength of the glow around the outline, from 0 to 2 |
| `Inner tint` | `0.06` | Strength of the color over the item itself, from 0 to 0.7 |
| `Occlude behind walls` | `true` | Hides items that are behind walls and other solid objects |
| `Occlusion depth bias` | `0.05` | Raise this if items on the ground flicker while `Occlude behind walls` is on, from 0 to 0.25 |
| `Show name labels` | `true` | Shows item names |
| `Show leader lines` | `true` | Draws a line from each label to its item |
| `Show distance in label` | `true` | Shows the distance to each item |
| `Label distance (meters)` | `10` | Items closer than this get a label, from 0 to 60 |
| `Crosshair label radius (px)` | `180` | Items farther away also get a label when they are this close to the crosshair, from 0 to 600 |
| `Label font size` | `13` | From 10 to 24 |
| `Max visible labels` | `12` | From 1 to 40. Items without a label keep their outline |
| `Stack nearby duplicates` | `true` | Combines matching items into one label, such as Bandage x3 |
| `Stack distance (meters)` | `2.5` | How close matching items must be to share a label, from 0.5 to 10 |
| `Ignore bolted vehicle parts` | `true` | Leaves out parts attached to a vehicle |

## Compatibility

No known incompatibilities. Items added by other mods on the game's pickup layer are detected automatically, and mod authors can assign custom items to any group through the [Mod API](https://github.com/Skeptic043/Apocalypter-Item-Sense/blob/main/API.md).

## Credits

Inspired by [Amands's Sense](https://github.com/Amands2Mello/AmandsSense) by Amands2Mello, a mod for SPT, and the [version maintained by DrakiaXYZ](https://github.com/DrakiaXYZ/SPT-AmandsSense).

## AI Use

AI was used to write all of the code in this project. The original concept, design direction, testing, debugging, and release decisions are my own. If you prefer not to use mods developed with AI assistance, I understand and respect that choice.

## Links

[Report an issue](https://github.com/Skeptic043/Apocalypter-Item-Sense/issues) · [Source code](https://github.com/Skeptic043/Apocalypter-Item-Sense) · [Release notes](https://github.com/Skeptic043/Apocalypter-Item-Sense/blob/main/CHANGELOG.md) · [Mod API](https://github.com/Skeptic043/Apocalypter-Item-Sense/blob/main/API.md) · [Build instructions](https://github.com/Skeptic043/Apocalypter-Item-Sense/blob/main/BUILDING.md) · [License](https://github.com/Skeptic043/Apocalypter-Item-Sense/blob/main/LICENSE) · [Support on Ko-fi](https://ko-fi.com/skeptic043) · skeptic043
