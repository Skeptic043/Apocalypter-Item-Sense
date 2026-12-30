# Changelog

## 0.2.4

### Fixed
- Item Sense no longer stops working after startup on default BepInEx 5 installs (`HideManagerGameObject = false`)
- Scanning no longer stops working when another mod loads an additive scene

## 0.2.3

### New
- Added [Apocasetter](https://github.com/Wad67/Apocasetter) support so Item Sense appears in its Mods menu and stays visible while editing settings
- `Filter cycle shortcut` (default `LeftAlt+I`) to cycle between scanning all items and scanning a single group, with a top-of-screen mode popup (thanks jack_c on Discord for the suggestion)

## 0.2.2

### Initial Release
- Send out a scan pulse that outlines loose items around you
- Item names and distances, with matching items nearby combined into one label
- A separate color and on/off setting for each of 12 item groups
- A scan wave that sweeps over the ground and objects, with its own sound
- Hides items behind walls by default, with an option to see through walls
- Loose group detection for modded items and a mod API for assigning custom items to groups
