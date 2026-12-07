# Volumetrics Performance

A Kerbal Space Program 1.12 plugin for players of **Volumetric Clouds V5** and the cloud packs built on it.

**Now (0.3.0):** one key or one toolbar click hides every volumetric cloud effect of the planet you are looking at: cloud layers, fog, rain and snow, auroras, dust storms, lightning, cloud shadows and wet ground. Press again and they come back. Useful for testing craft in atmospheres, for picking a landing site, and for a quick frame rate boost.

**Planned:** performance tuning patches for Volumetric Clouds V5, SPVE and SPVE_OPM that keep the look while costing less GPU time, and survive updates of those packs. See [Roadmap](#roadmap).

**Support and discussion:** [KSP forum thread](https://forum.kerbalspaceprogram.com/topic/232306-112x-volumetrics-performance-030/). Bug reports also welcome as [GitHub issues](../../issues).

## Requirements

- KSP 1.12.x
- **EVE Redux, volumetric build**, and **Volumetric Clouds V5** by blackrack (from blackrack's Patreon; not available through CKAN). The public EVE Redux on CKAN and SpaceDock has no volumetric clouds and is untested with this mod.
- Scatterer (required by Volumetric Clouds V5 itself)

Tested with the cloud layers of:

- Volumetric Clouds V5 (stock planets)
- SPVE, SpacePotato's Visual Enhancements
- SPVE_OPM (Outer Planets Mod)
- JOVE_LITE

Other cloud configs for the volumetric EVE build should work (the mod hides every EVE cloud layer of the planet, whichever pack made it) but are untested.

No other mod is required. ModuleManager is not needed.

## Installation

- **CKAN:** search for Volumetrics Performance (identifier VolumetricsPerformance).
- **Manual:** download the zip from the [Releases](../../releases) page and copy its `GameData/VolumetricsPerformance` folder into your KSP `GameData` folder.

## Use

| Action | Result |
|---|---|
| Left Alt + Equals key (the "+" key right of 0 on Nordic layouts, "=" on US layouts) | Hide or show the clouds of the planet in view |
| Left click on the toolbar button | Same as the key |
| Right click on the toolbar button | Open or close the settings window |
| Mouse over the toolbar button | Short help (tooltip) |

Works in flight, in map view, in the Tracking Station and in the Space Center. The planet in view is the planet your vessel orbits in flight, the focused planet in map view and the Tracking Station, and Kerbin (the home planet) in the Space Center. One planet is hidden at a time: when you move to another planet, the first one shows its clouds again.

The toolbar icon shows the state: a globe with clouds means the clouds of the planet in view are shown; without clouds, hidden. A lock badge means "Keep clouds hidden" is on.

### Settings window

Open it with a right click on the toolbar button; close it with the small x in its top-right corner or another right click.

- **Keep clouds hidden:** the clouds of every planet you view are hidden automatically, also after launches, reverts, scene changes and a game restart. The key or a left click still shows one planet again; that planet stays shown until you press again or quit KSP.
- **Change key:** press the new key, alone or with one Alt, Ctrl or Shift key held. Esc cancels. **Default** restores Left Alt + Equals.

Settings are stored in `GameData/VolumetricsPerformance/PluginData/settings.cfg`. Delete that file to reset everything.

### Limits

- Hiding is not unloading: the cloud textures stay in memory, so video memory use does not drop. GPU load does (on the author's PC about 80 percent instead of 100 percent on the launch pad).
- Planets other than the one in view keep their clouds (Kerbin seen from the Mun, Jool from Laythe).
- Not active in the editors (VAB and SPH).
- A lightning bolt already on screen when you hide the clouds should fade out within a few seconds. If one stays frozen, toggle twice.

## Roadmap

1. Optional diagnostic logging. Optional: the same key also hides Firefly re-entry effects and Scatterer's atmosphere, if that turns out easy and fast. Maybe later: the button on the Blizzy toolbar through ToolbarControl.
2. **Performance tuning patches** for Volumetric Clouds V5, SPVE and SPVE_OPM (the main goal of this mod): ModuleManager patches that cut GPU cost with little visible change, written so that they survive updates of those packs.

## Building from source

Needs the .NET SDK (any recent version) and a KSP 1.12 install.

```
dotnet build src/VolumetricsPerformance.csproj -c Release -p:KspRefs="C:\Path\To\Kerbal Space Program\KSP_x64_Data\Managed"
```

Copy `src/bin/Release/VolumetricsPerformance.dll` into `GameData/VolumetricsPerformance/Plugins/` together with the `VolumetricsPerformance` folder of this repository.

EVE is reached only by reflection at run time; the build needs no EVE files.

## Licence

GNU General Public License version 3 or later, see [LICENSE](LICENSE).

## Credits

- blackrack: EVE Redux and Volumetric Clouds V5
- SpacePotato: SPVE and SPVE_OPM
- jonasfdb: JOVE_LITE

This mod contains no files from these mods.
