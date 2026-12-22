# Below The Surface private co-op

The Windows client opens `OceanTest`. Press **F8**, enter the private server name (initially **Jimmy's Dive**) and join code, then select **Join session**. Share the name and code with up to five friends. Host operators can rename a server or add another named host in `Assets/BelowTheSurface/Resources/PrivateServers.json`. Distribute the same directory with each client. Change the private code using the host's `COOP_JOIN_CODE` environment variable.

At the fish market press **T** for the next oxygen tank or **V** for the hose vacuum. Prices and tank capacities are on the player's Fishing Profile. With the vacuum purchased, deselect your held item, swim within hose range, aim at a fish and press **E**. The boat holds the actual catches for the session. **Sell All** sells your carried fish and the shared hold to the player making the sale.

## Server build

In Unity 6000.7.0f1, use **Below The Surface → Co-op → Build Linux server**. The build appears under `CoopHost/Build`. It targets Linux x86-64 and includes `OceanTest`. **Build Windows client** creates a matching client in `Builds/CoopClient`.

## Cloud deployment

The cloud host needs a Linux x86-64 instance and an HTTPS endpoint that accepts WebSocket upgrades. The gateway listens on `$PORT`, forwards `/play` connections to the Unity process, and returns HTTP 200 from `/healthz` when the engine is connected. The engine's port binds to loopback inside the cloud host.

Build the server image from the `CoopHost` directory with `docker build --platform linux/amd64 -t <private-registry-image> .` and push it to your private registry. In Render, create a **Free Web Service** from the existing image, add the registry credential, set `/healthz` as its health check, and set `COOP_JOIN_CODE` to a randomly generated private value of 12–96 letters, digits, underscores, or hyphens. Use the assigned `https://…onrender.com` URL in the game. On another Linux container host, pass the same environment variable and route its public TLS endpoint to the gateway port, default `10000`.

The server simulates two boats with up to three divers each, divers, fish, drops, oxygen, inventory, and market. Each player's balance and journal are stored on the server under a separate co-op profile. A host with a persistent filesystem can keep those saves by retaining Unity's Linux PlayerPrefs directory under `~/.config/unity3d/DefaultCompany/BelowTheSurface`. Render's free filesystem is ephemeral, so those profiles can reset on restart or spin-down. Render also sleeps after 15 minutes without incoming traffic and limits free memory and outbound usage. [Render free service limits](https://render.com/docs/free)

## Verify the deployment

1. Request `/healthz` over HTTPS and confirm it returns `ready`.
2. Connect two clients using distinct player profiles. Walk around the moving boat, swim past each other, and catch, drop, and recover a fish. Confirm a fish disappears for both players after one catches it.
3. Sell a catch and confirm only the seller's wallet changes. Disconnect and reconnect to the same running instance and check the co-op journal and wallet.
4. Disconnect one client and verify it disappears from the remaining client's world. Check that an incorrect code and a seventh simultaneous connection are rejected.
