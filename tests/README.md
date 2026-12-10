# Smoke test

Requires a running game with ModKit (port `27016`) and optionally MelonMCP
(port `27015`).

```bash
python3 tests/smoke_test.py
python3 tests/smoke_test.py --skip-melonmcp
```

Checks: `status`, `echo`, static `get`, `types`, `find`, `train list`, patch
install/list/remove, Quantum Console open/close, and MelonMCP initialize plus
`get_game_info`.

Multiplayer host/leave test (requires Steam running and the player loaded):

```bash
python3 tests/multiplayer_test.py
```

It creates a real Steam lobby, checks `IsHost=true`, prints the lobby ID, and
stops hosting.

Gameplay test (requires the player/world to be loaded):

```bash
python3 tests/gameplay_test.py
```

Checks the local player is active, `player info` has a position, and at least one
train reports a boiler. Output:

```text
PASS Player: MyColonel-EngineerVariant(Clone)
PASS player info - Object: ... | Position: (0.00, 0.02, 0.00) | Active: True
PASS train list - 0: Demo-Rocket (1)/LocoSIm
PASS train info
GAMEPLAY TEST PASSED
```
