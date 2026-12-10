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
- Both players run ModKit plus the multiplayer mod.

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

## Verified host run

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

The dedicated mod adds a native lobby browser:

- `PUBLIC` uses `SteamMatchmaking.LobbyList.RequestAsync()`, filters to lobbies
  carrying ModKit lobby data, and shows name, member count and lobby ID.
- `FRIENDS` enumerates `SteamFriends.GetFriends()` and shows each friend whose
  `Friend.IsPlayingThisGame` and `Friend.Lobby` are set, including private
  friend lobbies.
- Clicking a row calls `Coop.JoinLobby(id, save)` and then loads the selected
  local save in `GameSceneLoader` while the network client connects.
- `REFRESH` re-runs the active query; `BACK` returns to the lobby panel.

## Dedicated mod

The standalone mod repository is:

https://github.com/DauphinDM/train-goes-right-multiplayer

It registers `mp.status`, `mp.host`, `mp.join`, `mp.invite`, `mp.leave`,
`mp.lobby` and calls the same `Coop` API.

## Limitations

- Client join needs a second Steam account/game instance to verify end-to-end;
  the client loads its selected local save after connecting because the original
  project did not finish network scene synchronization.
- Re-hosting after `coop leave` is not reliable; the game's `SteamLobby`
  reports "not connected to steam" on a second start. Restart the game to host
  again.
- The unfinished game code may not network every gameplay system.
- Network prefab registration and late-join ownership were never completed by
  the original developer.
- Same ModKit/mod versions are required.
