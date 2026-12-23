# SJG Server Connect

Connects **Soviet Jump Game** to a **self-hosted server**. This is the online half
of the old `soviet-jump-game-patch`: it points the client's dead backend calls at
your server, browses the server list, and joins.

Requires **SJG Auth Bypass** (which requires **SJG API**).

## What it does

- Redirects the client's `SovietAPI.BASE_API_URL` to your server.
- Stubs the PlayFab QoS probe so the join path completes.
- Adds a **server browser** (`/servers`), **matchmaking** (join the best open
  server, else host a local bot match), and **direct connect**.
- **Heartbeat**: advertises a locally-hosted match so other players can find it.
- Guards Bolt against malformed input packets that would otherwise kick players.
- Bootstraps the headless dedicated server (map scene + ServerCallbacks).

## Controls

| Input | Action |
| --- | --- |
| `MATCHMAKING` | Join the best open server, else host a local bot match |
| **F6** | Join `Server.DirectConnectAddress` |
| **F9** | Log the server list |

## Configuration

`BepInEx/config/games.gfi.sjg.server.cfg`:

| Key | Default | Meaning |
| --- | --- | --- |
| `Server.ApiBaseUrl` | `sjg.dnd.wtf` | Backend base URL (bare host = HTTPS) |
| `Server.DirectConnectAddress` | `sjg.dnd.wtf:42010` | `host:port` for F6 |
| `Server.ConnectHotkey` | `F6` | Direct-connect hotkey |
| `Server.ServerBrowserHotkey` | `F9` | Server-list hotkey |
| `Server.MatchmakingMode` | `Auto` | `Auto` / `Connect` / `Host` / `Vanilla` |
| `Server.RegisterWithServer` | `true` | Advertise hosted matches |
| `Server.KeepAliveWhenEmpty` | `true` | Keep a dedicated server up when idle |

## Requires

- **BepInEx 5** (x64)
- **SJG API** (`gfisher-SJG_API`)
- **SJG Auth Bypass** (`gfisher-SJG_AuthBypass`)

## Server

Pair this with the self-hosted backend + headless game server
(`soviet-jump-game-server`). Point `Server.ApiBaseUrl` at it and click
MATCHMAKING.

## License

MIT. Reverse-engineered for interoperability and preservation, using a legally purchased copy. No game assets included.
