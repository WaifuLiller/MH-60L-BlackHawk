# MH-60L Black Hawk

![The MH-60L in black, with stub wings, fast ropes and a door team](Preview/front.jpg)

https://www.youtube.com/watch?v=hFJP5Poq6UE

A BepInEx 5 plugin for *Nuclear Option*: a special operations Black Hawk as a helicopter of its own, next to the game's
aircraft. Made for game version 0.35.4.

- **Own model, paint, cockpit and cabin**, built after public photos. Comes in black and army green.
- **Two door miniguns**, 6,000 rounds a minute, with simulated fire, smoke, brass and links. They shoot at soft targets by
  themselves, you can fire them as pilot, or sit down behind one of them.
- **Stub wings** with one or two pylons on each side for the game's rockets and missiles, or miniguns locked forward.
- **Fast ropes and soldiers**: the helicopter holds a hover while the men slide down. On the ground they rescue downed pilots
  and take bases. Single player only.
- **Clickable cockpit** with five live displays, a terrain radar page, a missile warning panel with voice, automatic flares and
  jammer turrets.
- **Fits on carriers**: the main rotor blades fold for a ship's lift and unfold again.
- **Own flight model and sounds**, set against the public flight manual and made from real recordings.

![Soldiers sliding down the fast ropes](Preview/ropes.jpg)

![In army green with rockets and missiles on all four pylons](Preview/armed.jpg)

![The cockpit with its displays on](Preview/cockpit.jpg)

The pictures here are renders of the model, not from the game.

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) for Nuclear Option and run the game once.
2. Download `MH60.dll` from the [latest release](../../releases/latest) and put it in `BepInEx\plugins`. It is large (about 230 MB)
   because model, pictures and sounds are inside; there are no other files.
3. Choose the MH-60L Black Hawk in the aircraft menu. It costs $29.5m and needs rank 1, like the UH-90 Ibis.

To remove it, delete `MH60.dll`. Settings are in `BepInEx\config\local.uh60.cfg` (created on the first launch).

## How to

| | |
|---|---|
| Gunner's seat | hold **Switch View** to go there and back; Next Weapon changes sides. You can also set a key of your own in the settings. The helicopter flies itself meanwhile: hover when slow, course and height when fast |
| Cockpit or outside | tap **Switch View** |
| Fast ropes | pick them like a weapon. Below 15 m and slowly, fire once: it brakes into a hover, the ropes drop and the men go. Fire again to stop them; hold for a second to let the empty ropes go |
| On the ground | the same trigger sends the men out on foot |
| New soldiers | get in at bases and ammunition trucks, where the game rearms you |
| Cabin doors | the CABIN DOORS switch on the console between the pilots, or a key of your own. They stay open while ropes or men are in them |
| Cockpit controls | point and click with the mouse, right click turns a knob back; on a gamepad press the right stick |
| Change parts | click them on the helicopter in the aircraft menu: probe, hoist, doors, ropes, gun sights and more |

Ropes cannot be combined with weapons on the inner pylons.

## Settings

Shown in the [Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager) window, or in the file.

| Setting | Default | |
|---|---|---|
| **Helicopter** | | |
| `Doors open` | on | the cabin's sliding doors |
| `Pilot doors off` | off | takes the cockpit doors off |
| `Sideslip` | on | drifts a little to one side with level wings, like the real one; off = flies straight |
| `Rope hover` | on | brakes and holds the hover for the ropes by itself; off = you hover yourself |
| `Automatic flares` | on | one a second while a heat-seeking missile is after you |
| `Warning voice` | 0.6 | loudness, 0 = silent |
| `Voice calls radars and lasers` | on | off = missiles only |
| `Loose gun` | 1 | how much the gun moves in the gunner's seat, 0 = fixed |
| **Keybinds** | | |
| `Cabin doors key` | none | opens and shuts the cabin doors |
| `Gunner seat key` | none | key, mouse or controller button for the gunner's seat |
| **Cockpit** | | |
| `Display brightness` | 1 | all displays together |
| `Cockpit lamps` | 1 | green lamps after dark, 0 = off |
| `Map range` | 10 | kilometres |
| `Clickable cockpit` | on | with settings for the click buttons, a controller and the dot's speed |
| **Multiplayer** | | |
| `Black Hawk in games you host` | off | experimental, see below |

`Show debug settings` opens everything else: flight tuning, single displays, rope behaviour and how much the hover sways (`Hover: sway`).

## Multiplayer (experimental)

Off by default; expect faults. The host turns it on before opening the game. Everyone who joins needs this mod in the same
version and sets nothing; others are told so and cannot join. Fast ropes, soldiers and door teams stay off online. It has been tested with two
copies of the game on one PC, not over the internet yet.

## Works with

- **NOInfantry**: its squads can ride along, rope down and get back in. Its pilot rescue replaces ours.
- **Better Weather**: rain on the glass, and wipers that start by themselves.
- **Better Flares**: a flare look of its own for this helicopter.

None of them is needed.

## Liveries

Liveries work as on every other aircraft: one picture, from the game's `Skins` folder or the Workshop, with
`"Aircraft":"MH-60L Black Hawk"` in `meta.json`. A folder may hold a plain `livery.png` instead of the game's bundle.

## The soldiers

Gunner and soldiers wear bodies of the game. Those are not in this download: the mod puts the men together at start from your
own copy of the game. If a game update changes those bodies, our own men stay away until the mod is updated.

## Building

Needs the .NET SDK, Python 3 and the game with BepInEx installed. Model, pictures and sounds are not in this repository; the last step
takes them out of the released `MH60.dll`.

```
dotnet build UH60 -c Release -p:GameDir="<Nuclear Option folder>"
python UH60/tools/recode.py UH60/bin/UH60.dll <released MH60.dll> 1.0.1 <new MH60.dll>
```

`UH60` is the mod, `HeliKit` the helicopter code compiled into it, `UH60/shaders` the shader sources. Inside, the mod is still called
UH60. Folders such as `E:\UH60` in the comments are the author's own.

Sources of the sounds are in [CREDITS.md](CREDITS.md).

This is fully AI coded, thanks Claude.
