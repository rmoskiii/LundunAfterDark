# Lundun After Dark

Open-world crime game for iPhone set in a fictional London ("Lundun"): driving, on-foot combat, police and wanted levels, radio, shops, the Tube, and an optional story. The player is James; there are 12 story missions (M01–M12) and 3 side missions (M13–M15).

## Working rules

- Preserve existing game logic. Make targeted changes, not rewrites.
- Original designs only: no real brands, logos or copied assets.
- Richard is new to Unity: give click-by-click Editor steps.
- He tests on iPhone only. Never claim something works on a device.
- He commits and pushes himself.

## Current priorities and decisions (Dec 2026)

1. Testing on real phones.
2. Monetization next. The model isn't decided and no ads or purchase package is installed: ask before choosing one.

- iPhone first, Android later: avoid iOS-only choices where an alternative is cheap. Android still has the Unity template's bundle ID.
- Free Roam might come back: keep its code paths and make new features work in both modes.
- Work happens on `missions`; merge to `main` at stable milestones. `main` is far behind, so don't base work on it.

## Stack

- Unity **6000.6.4f1**, URP 17.6, new Input System only, uGUI + TextMeshPro, NavMesh (AI Navigation)
- C#, no asmdefs: `Assets/Scripts` compiles to `Assembly-CSharp`, `Assets/Editor` to `Assembly-CSharp-Editor`
- Target: iOS 15+ (IL2CPP), bundle ID `com.richard.lundunafterdark`. 30 fps by default, 60 is a setting
- Python 3 (standard library only) for map data and voice generation
- Git LFS for models, audio, textures and generated mesh assets

## Layout

| Path | What's there |
|---|---|
| `Assets/Scenes/Lundun.unity` | The game, and the only scene enabled in the build. `Assets/Prototype.unity` is the original it was copied from |
| `Assets/Scripts/` | Player, cars, combat, police, wanted/busted/wasted |
| `Assets/Scripts/World/` | City systems: population, traffic, Tube, radio, weather, clock, shops, maps |
| `Assets/Scripts/Story/` | Game mode and save (`LundunGame.cs`), mission runner (`LundunMissions.cs`), steps, crew, cutscenes |
| `Assets/Scripts/Story/Missions/` | The missions. The list is `LundunMissionBook.All` |
| `Assets/Scripts/UI/` | HUD, touch controls, settings |
| `Assets/Editor/` | The **Lundun** menu: builders that generate the city, plus checks and Play-mode test props |
| `Assets/World/` | World JSON and generated meshes, materials and dressing |
| `Assets/Resources/` | Loaded by path at runtime: `Radio`, `Barks`, `Sfx`, JSON |
| `Tools/WorldData/` | Source of the base map; read `WORLD_DATA_CONTRACT.md` first |
| `Tools/LAD_Audio_Kit/` | ElevenLabs voice generator |
| `builds/iOS/` | Generated Xcode project (git-ignored) |

## Run

Open the project in Unity 6000.6.4f1, open `Assets/Scenes/Lundun.unity`, press Play.

iPhone: File → Build Profiles → iOS → Build into `builds/iOS`, then run `builds/iOS/Unity-iPhone.xcodeproj` from Xcode. There is no build script.

## Test

There are no C# unit tests. Check a change by compiling, then playing it.

Compile check (close the Unity Editor first; it locks the project):

```bash
/Applications/Unity/Hub/Editor/6000.6.4f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -nographics -projectPath "$PWD" -logFile /tmp/lundun-compile.log; echo "exit $?"; grep "error CS" /tmp/lundun-compile.log
```

Takes about a minute with a warm `Library/`. Exit 0 and no `error CS` lines means it compiled.

Map data (from the repo root):

```bash
cd Tools/WorldData && python3 validate.py && python3 validate_world.py LundunWorld.json && python3 test_validator.py LundunWorld.json
```

In the Editor: **Lundun → Test: Phase 5 gate B / C1** spawn mission props (Play mode only). **Lundun → Check People**, **34 Check Characters** and **Radio → Check Imports** check assets.

Skip to any mission: Pause → MISSIONS, in the Editor or a Development Build only (`LundunMissions.SkipToForTest`). It changes the save. The manual phone test is `IPHONE_TEST_CHECKLIST.md`.

## Changing the map

- **Never hand-edit `LundunWorld.json` or `LundunExpansion.json`.**
- Base city: edit `Tools/WorldData/world.py`, run `python3 export.py` in that folder, then copy `LundunWorld.json` to `Assets/World/`. The two copies must stay identical.
- Expansions (Brixtun, Kingsmere): edit `Tools/WorldData/expansion_layout.py`, then from the root run `python3 Tools/WorldData/expansion_layout.py Assets/World/LundunExpansion.json`.
- Then rerun the relevant numbered Lundun menu, **Lundun → 3 Bake Navigation**, and save the scene. Each builder's header comment says what it rebuilds and what to run next.
- Change generated objects in their builder, not by hand in the scene; a rebuild overwrites hand edits.

## Conventions

- New classes are `Lundun*`, one main class per file, in the global namespace. Older core scripts (`PlayerController`, `PoliceAI`) have no prefix.
- Files open with a plain-English comment on what the feature does and the rules it follows. Keep it current. Codes like `G9c` or `S8` are the milestone that added something.
- Many runtime systems create themselves in code (`RuntimeInitializeOnLoadMethod`, or `LundunGame.Attach`) and expose a static `Instance`, so a system missing from the scene hierarchy may still be running. UI is mostly built in code too.
- Game progress goes through `LundunSave` (stored in `story.json`). Device settings use `PlayerPrefs`.
- New mission: subclass `LundunMission`, build it from `LundunStep`s, add it to `LundunMissionBook.All`; story missions also go in `LundunChapters`. Never change an existing mission `Id`: saves store it as `done:<id>`.
- Use the parody names in player-facing text (Lundun, Brixtun, Kingsmere).

## Gotchas

- **Lundun → 0 Create Lundun Scene** replaces the whole city scene with a copy of Prototype. Don't run it.
- The game always boots as Story. Free Roam is switched off for now and only runs in test scenes outside the build.
- iOS builds stop if `RadioManifest.txt` is stale: run **Lundun → Radio → Rebuild Manifest**. Release builds also stop on placeholder or test files under `Resources/Radio`.
- Pressing Play can modify person prefabs (the size guard repairs them). The Console names the file; commit it.
- `Ground.mat` and `Road.mat` often show tiny colour diffs after Play: the wet-road effect in `LundunWeather.cs` writes to the shared materials. That's noise, not a real change.
- Commit every new file's `.meta` with it, or references break on other machines.
- `make_audio.py` calls the paid ElevenLabs API and needs `ELEVENLABS_API_KEY`. Try `--limit 3` first.
