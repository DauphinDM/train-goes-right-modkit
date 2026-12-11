# Multiplayer

The demo ships an unfinished Steam/Netcode stack:

- `Litho.TrainGame.Engine.Coop.SteamLobby`
- `Il2CppNetcode.Transports.Facepunch.FacepunchTransport`
- `Unity.Netcode.NetworkManager`
- `Litho.TrainGame.Engine.Coop.NetworkPrefabRegistry`
- `CoopController`

No `SteamLobby` or `NetworkManager` object exists in the shipped scenes. ModKit
creates them at runtime and starts the dormant stack.

## Requirements

- Steam running and logged in. Without Steam the original code logs:
  `Could not start host, not connected to steam.`
- Same game build on all players.
- ModKit is only needed for the `coop` commands below. The supported standalone
  multiplayer mod does not require ModKit.

## Commands

| Command | Description |
|---|---|
| `coop status` | host/client/lobby state |
| `coop host [max]` | create Steam lobby and start host |
| `coop join <lobbyId>` | join a lobby by ID |
| `coop invite` | open the Steam invite overlay |
| `coop leave` | stop host or disconnect client |

Wait until the player character is visible before hosting. Hosting during the
loader transition can crash the unfinished game code.

Host flow:

```text
coop host 4
coop status
coop invite
```

`coop status` prints the lobby ID once Steam creates it. The game also prints
`join-lobby <id>` to `Player.log` and copies the ID to the clipboard.

Client flow:

```text
coop join 109775242715478563
coop status
```

## Historical host run

The original experimental `mp.*` commands were replaced by `coop`. The same
host path was verified with the older command surface:

```text
mp.host 4
  Host starting (lobby max 4). task=WaitingForActivation

mp.status
  Co-op: initialized, host=True, client=True, lobby=109775242715478563

mp.lobby
  109775242715478563

mp.leave
  Co-op host stopped

mp.status
  Co-op: initialized, host=False, client=False, lobby=...
```

Original log lines:

```text
[SteamLobby] Starting lobby
[SteamLobby] Host started
[SteamLobby] snobbleDobble created lobby.
[SteamLobby] Lobby was created, give clients `join-lobby 109775242715478563`
```

## Lobby browser

A native lobby browser is planned in the standalone mod but is not shipped.
The current mod exposes host/join by Steam invite or lobby code, roster, chat,
host tools, settings, and host-gated cheats. There is no browser in the current
build.

## Dedicated mod

The standalone mod repository is:

https://github.com/DauphinDM/train-goes-right-multiplayer

It is the supported retail multiplayer product: native host/join panel,
Steam lobby metadata gates, roster/chat/host tools, settings, and an `F7`
host-gated cheat overlay. It drives the game's own `SteamLobbyCommands` stack
directly and does not require ModKit. The old `mp.*` command surface is no
longer the product API.

## Limitations

- Client join, player visibility, movement, pickup/drop, late join, and
  reconnect are not yet verified end-to-end. The mod has code-only gates and
  fake-peer tests for them.
- The retail Linux host smoke reached a one-member Steam lobby. A post-lobby
  native crash was traced to a stale cached `ISteamMatchmaking` pointer in the
  standalone mod; the fix is in that repo and still needs a clean runtime run.
- `coop leave` rehost behavior remains limited by the game's unfinished
  `SteamLobby` lifecycle. The standalone mod has explicit teardown/freshness
  gates; ModKit's raw `coop` path does not.
- The unfinished game code may not network every gameplay system.
- Network prefab registration and late-join ownership were never completed by
  the original developer.
- Same game build is required. The standalone mod also checks mod/protocol/
  prefab/save identity before starting NGO.
