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
