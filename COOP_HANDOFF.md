# Below The Surface co-op handoff

Use this document to pick up the existing multiplayer deployment. Austin’s Unity clone is at `E:\GameProject-Unity\BelowTheSurface`. The project uses Unity **6000.7.0f1**. At handoff, the game repo is clean on `main` at `6ce4b93` and tracks the co-op source. The game server runs on Render in Oregon. A player’s PC only needs the game client. [Game source repository](https://github.com/SkippyySkipp/BelowTheSurface)

## Live service

| Setting | Value |
| --- | --- |
| Service | `below-the-surface-coop-host` |
| Runtime and plan | Docker Web Service, Render Free at $0/month |
| Region | Oregon (US West) |
| Source | Private `SkippyySkipp/below-the-surface-coop-host`, branch `main` |
| Verified deploy | `c01d7ff` |
| Build context | Repo root, `./Dockerfile` |
| Health check | `/healthz` returns HTTP 200 and `ready` once Unity is connected |
| Game address | `https://below-the-surface-coop-host.onrender.com` |
| Secret | `COOP_JOIN_CODE`, set in Render’s Environment settings |

Render’s GitHub App was granted access only to the private deployment repo. That repo contains the Linux server binary, its Unity data files, the Node gateway, and Docker files. Keep the join code in Render and share it privately with players. [Render dashboard](https://dashboard.render.com/web/srv-dci5338m7kps73898680/deploys) · [Deployment repo](https://github.com/SkippyySkipp/below-the-surface-coop-host) · [Live health check](https://below-the-surface-coop-host.onrender.com/healthz)

## How it works

- The Windows client opens `OceanTest`. Players press **F8**, enter the game address and join code, then join a private session for up to four players. Solo play keeps its own profile.
- Render terminates TLS. The client connects to `wss://…/play` and sends the join code in the `Authorization: Bearer` header. The Node gateway checks the code and the four-player limit, then forwards traffic to the Unity process through a loopback-only WebSocket at `127.0.0.1:10001/engine` inside the container.
- Unity owns movement, the boat, oxygen, fish, drops, inventories, the journal, and sales. It sends shared world snapshots about ten times per second and sends private inventory updates to the owning player. The protocol version is currently `1`.
- Unity networking code is in `Assets/BelowTheSurface/Runtime/Multiplayer/`. The build menu is defined by `Assets/BelowTheSurface/Editor/CoopBuild.cs`. The gateway and Dockerfile are under `CoopHost/` in the game repo. The Dockerfile launches the gateway, which starts the dedicated Unity executable.

## Ship an update

1. Edit the game source in Austin’s Unity clone. Build using **Below The Surface → Co-op → Build Linux server**. The output is `CoopHost/Build/BelowTheSurfaceServer` and its companion files. Unity Hub needs the **Linux Build Support (Mono)** and **Linux Dedicated Server Build Support** modules. Restart the Unity Editor after installing them before exporting.
2. Use **Below The Surface → Co-op → Build Windows client** for a matching client in `Builds/CoopClient/`. Distribute the full folder, including the `BelowTheSurface_Data` directory and `Credits.txt`.
3. Update the separate private deployment repo with the fresh Linux `Build/` directory and any changed Docker or gateway files. The successful deployment used Render’s Git Provider option to build this Dockerfile directly. The private-registry option in `CoopHost/README.md` is an alternate setup.
4. Push the intended deployment commit to the deployment repo’s `main` branch. Confirm that Render built and deployed that commit, that the service still shows **Free**, and that the health check says `ready`. Check the Render deploy logs first if the service fails to start.

The local deployment checkout is `C:\Users\austi\AppData\Local\BelowTheSurface-Render-3483ec9e`. The original Linux container bundle is `Builds/BelowTheSurface-Linux-CoopHost.tar.gz` in the Unity clone. The checkout’s `.env` is ignored by Git and contains the test copy of the join code. Keep it outside any packaged or published files.

## Verification and limits

The Windows client passed a local startup smoke check. Against the live Render server, two independent WebSocket clients joined with distinct player IDs. Both received the same world with two divers. Changing a selected slot affected only the client that sent the action, and the remaining client saw the other diver disappear on disconnect. A graphical two-player dive and fishing playtest remains unverified.

To repeat the live check from the local deployment checkout, use `verify-online.mjs` with the join code loaded from the ignored `.env` file:

```powershell
$joinSetting = Get-Content -LiteralPath .env -Raw
$env:COOP_JOIN_CODE = $joinSetting.Trim().Substring('COOP_JOIN_CODE='.Length)
node verify-online.mjs https://below-the-surface-coop-host.onrender.com
```

Render Free sleeps after about 15 minutes without incoming traffic. The first join after sleep can take about a minute. The free filesystem is ephemeral, so the server’s co-op cash and journal can reset on restart. [Render free service limits](https://render.com/docs/free)
