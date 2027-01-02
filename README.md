# MH-60L Black Hawk

![The MH-60L in black, with stub wings, fast ropes and a door team](Preview/front.jpg)

https://www.youtube.com/watch?v=hFJP5Poq6UE

A BepInEx 5 plugin for *Nuclear Option*: a special operations Black Hawk as a helicopter of its own, next to the game's
aircraft. Made for game version 0.35.4.

- **Own model, paint, cockpit and cabin**, built after public photos. Comes in eleven liveries, and there is a kit to paint your own.
- **Two door miniguns**, 6,000 rounds a minute, with simulated fire, smoke, brass and links. They shoot at soft targets by
  themselves, you can fire them as pilot, or sit down behind one of them.
- **Stub wings** with one or two pylons on each side for the game's rockets and missiles, or miniguns locked forward.
- **Fast ropes and soldiers**: the helicopter holds a hover while the men slide down. On the ground they rescue downed pilots
  and take bases. Single player only.
- **Clickable cockpit** with five live displays, a terrain radar page, a missile warning panel with voice, automatic flares and
  jammer turrets.
- **Fits on carriers**: the main rotor blades fold for a ship's lift and unfold again, and the tail wheel stays locked on deck until you taxi.
- **Own flight model and sounds**, set against the public flight manual and made from real recordings.

![Soldiers sliding down the fast ropes](Preview/ropes.jpg)

![In army green with rockets and missiles on all four pylons](Preview/armed.jpg)

![The cockpit with its displays on](Preview/cockpit.jpg)

The pictures here are renders of the model, not from the game.

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) for Nuclear Option and run the game once.
2. Download `MH60.dll` from the [latest release](../../releases/latest) and put it in `BepInEx\plugins`. It is large (about 250 MB)
   because model, pictures and sounds are inside; there are no other files.
3. Choose the MH-60L Black Hawk in the aircraft menu. It costs $29.5m and needs rank 1, like the UH-90 Ibis.

To remove it, delete `MH60.dll`. Settings are in `BepInEx\config\local.mh60.cfg` (created on the first launch; settings from
1.0 and 1.0.1 are taken over).

## How to

| | |
|---|---|
| Gunner's seat | hold **Switch View** to go there and back; Next Weapon changes sides. You can also set a key of your own in the settings. The helicopter flies itself meanwhile: hover when slow, course and height when fast |
| Cockpit or outside | tap **Switch View** |
| Fast ropes | pick them like a weapon. Below 15 m and slowly, fire once: it brakes into a hover, the ropes drop and the men go. Fire again to stop them; hold for a second to let the empty ropes go |
| On the ground | the same trigger sends the men out on foot |
| New soldiers | get in at bases and ammunition trucks, where the game rearms you |
| Cabin doors | the two CABIN DOORS switches on the console between the pilots, one for each door. A key of your own moves both. A door stays open while ropes or men are in it |
| Parking brake | automatic as it comes: the handle on the console is pulled. Click it down and the brakes stay off, also the game's own; the brake key still works |
| Starting up | the rotor is up to speed about 32 seconds after the engines start, as the sound ends; `Fast start-up` makes it about 18 |
| Cockpit controls | point and click with the mouse, right click turns a knob back; on a gamepad press the right stick |
| Change parts | click them on the helicopter in the aircraft menu: probe, hoist, doors, ropes, gun sights and more |

A weapon on an inner pylon closes the door beside it; everyone then goes down the other rope.

## Settings

Shown in the [Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager) window, or in the file.

| Setting | Default | |
|---|---|---|
| **Helicopter** | | |
| `Doors open` | on | the cabin's sliding doors |
| `Pilot doors off` | off | takes the cockpit doors off |
| `Sideslip` | on | drifts a little to one side with level wings, like the real one; off = flies straight |
| `Fast start-up` | off | the rotor is up to speed after about 18 seconds instead of 32 |
| `Rope hover` | on | brakes and holds the hover for the ropes by itself; off = you hover yourself |
| `Automatic flares` | on | one a second while a heat-seeking missile is after you |
| `Warning voice` | 0.6 | loudness, 0 = silent |
| `Voice calls radars and lasers` | on | off = missiles only |
| `Loose gun` | 1 | how much the gun moves in the gunner's seat, 0 = fixed |
| **Keybinds** | | |
| `Cabin doors key` | none | opens and shuts both cabin doors |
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

It comes with Night Stalkers Black, Army Green and Air Force Gray, four liveries for the BDF (Forest, Drab, Navy, Gray) and four
for the PALA (Desert Stripe, Desert, Navy, Black).

To paint your own, download the livery kit `MH-60L_livery_kit_1.0.2.zip` from the [latest release](../../releases/latest). It has the
layers as a `.psd` and as single pictures, a guide to which part is where, a finished example and a how-to. You do not need it to
play.

Liveries work as on every other aircraft: one picture, from the game's `Skins` folder or the Workshop, with
`"Aircraft":"MH-60L Black Hawk"` in `meta.json`. A folder may hold a plain `livery.png` instead of the game's bundle.

## The soldiers

Gunner and soldiers wear bodies of the game. Those are not in this download: the mod puts the men together at start from your
own copy of the game. If a game update changes those bodies, our own men stay away until the mod is updated.

## Building

Needs the .NET SDK, Python 3 and the game with BepInEx installed. Model, pictures and sounds are not in this repository; the last step
takes them out of the released `MH60.dll`.

```
dotnet build MH60 -c Release -p:GameDir="<Nuclear Option folder>"
python MH60/tools/recode.py MH60/bin/MH60.dll <released MH60.dll> 1.0.2 <new MH60.dll>
```

`MH60` is the mod, `HeliKit` the helicopter code compiled into it, `MH60/shaders` the shader sources.

Sources of the sounds are in [CREDITS.md](CREDITS.md).

This is fully AI coded, thanks Claude.
