# Verification

Environment:

| Component | Version |
|---|---|
| Train Goes Right Demo | `0.3.3.5-e4759829-StandaloneLinux64` |
| Unity | `6000.0.60f1` |
| MelonLoader | `0.7.3` |
| ModKit | `0.3.0` |
| MelonMCP | upstream `master` built against this game |

## Live scene test

After clicking Continue on the main menu, ModKit auto-recovered the loader and
spawned the local character:

```text
Scene: GameSceneLoader      (world is loaded additively)
sceneCount: 18
Camera: MainCamera          active
Player: MyColonel-EngineerVariant(Clone)
Position: (0.00, 0.02, 0.00)
Trains: 3
```

Manual command checks:

```text
player info
  Object: MyColonel-EngineerVariant(Clone)
  Position: (0.00, 0.02, 0.00)
  Active: True

player tp -15 2 0
  Player teleported to (-15.00, 2.00, 0.00)
player pos
  (-15, 1.351, 0)

player drop
  Dropped carried item

train list
  0: Demo-Rocket (1)/LocoSIm
  1: Demo-Rocket/LocoSIm
  2: SmallSawmill/SteamDonkeyBoiler/LocoSIm

train info 0
  firebox: FuelLevelNormalized=0, TemperatureCelsius=0, HeatOutputWatts=0
  boiler: PressurePsi=0, TemperatureCelsius=0, WaterLevelNormalized=0, SteamMassKg=0

train water 20 0
  Added 20 kg water
train heat 1000 0
  Boiler.SetHeatInput(1000)

inv list
  Inventory: GO-CartBase/MyColonel-EngineerVariant(Clone)/MainInventory (Main, Player0)
```

## Smoke test

```text
$ python3 tests/smoke_test.py
PASS modkit status
PASS echo
PASS static get
PASS types
PASS find
PASS train list
PASS patch install
PASS patch list
PASS patch remove
PASS quantum console open
PASS quantum console close
PASS melonmcp initialize
PASS melonmcp get_game_info
SMOKE TEST PASSED
```

## Gameplay test

```text
$ python3 tests/gameplay_test.py
PASS Player: MyColonel-EngineerVariant(Clone)
PASS player info - Object: ... | Position: (0.00, 0.02, 0.00) | Active: True
PASS train list - 0: Demo-Rocket (1)/LocoSIm
PASS train info
GAMEPLAY TEST PASSED
```

## Known startup race

In some launches MelonLoader 0.7.3 exits before the support module initializes.
Relaunching once or twice is required. The same game install then runs the full
smoke test above. This is independent of ModKit commands.
