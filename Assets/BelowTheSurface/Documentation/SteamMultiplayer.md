# Steam multiplayer development

## Unity setup

1. Open the project with Unity 6000.7.0f1. Allow Package Manager to resolve the checked-in manifest and lockfile. Under **Window → Package Management → Package Manager → In Project**, verify **Netcode for GameObjects 2.14.0** and **Steamworks.NET 2025.165.0**. Multiplayer Play Mode is an editor tool.
2. If restoring a missing package, use **Install package by name** with `com.unity.netcode.gameobjects` version `2.14.0` or `com.rlabrecque.steamworks.net` version `2025.165.0`. Keep the existing OpenUPM registry scope and the embedded Steamworks.NET package. Unity resolves NGO's transport dependency automatically.
3. The Steam adapter is part of this project in `Runtime/Multiplayer/SteamRelayTransport.cs`. It implements Unity's [NetworkTransport](https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@2.14/api/Unity.Netcode.NetworkTransport.html) using [SteamNetworkingSockets](https://partner.steamgames.com/doc/api/ISteamNetworkingSockets). The existing lobby initializes [Steam Datagram Relay](https://partner.steamgames.com/doc/features/multiplayer/steamdatagramrelay), disables ICE, and requires a relayed connection. Leave router ports closed.
4. Check the Steam App ID below and start both copies from the same revision. SteamDiveLobby checks lobby protocol 61. CoopSession and SteamLobbyManager use version 54 for the Steam connection.

## Inspector

The scenes are already wired. Use the following steps to check or restore configuration.

1. Open `Assets/BelowTheSurface/Resources/Netcode/DiverAuthority.prefab`. Retain one **NetworkObject** with **Synchronize Transform** off and **Spawn With Observers** on. **Client Auth Player Controller** sends up to 30 poses per second plus control transitions. The actual playable diver, CharacterController, input, visuals, inventory and camera live in OceanTest. This network identity links to that diver. Adding a second camera, motor or NetworkTransform would compete with the existing owner and playback code.
2. Inspect `Resources/Netcode/VesselAuthority.prefab` with the same NetworkObject settings and **Dynamic Ownership Interactable**. The defaults are 20 updates per second and a 1.75 second timeout. The server sets DontDestroyWithOwner before spawning a vessel identity on the first remote winch interaction. Keep the rigidbody and BoatController on the scene hull. **Work deck buoyancy** in BoatController tunes the larger boats.
3. In a Steam session inspect **Steam / Dive network** in the Hierarchy. SteamLobbyManager creates one **NetworkManager**, selects **Steam Relay Transport**, registers both prefabs, assigns **DiverAuthority** as Player Prefab, and sets 30 ticks per second. Scene management is off because DiveDisplay loads OceanTest. Prefab matching is on. The game checks Steam membership, protocol and join admission before attaching a peer, so the additional NGO connection-approval callback is off. Keep the title screen and OceanTest free of additional NetworkManagers.
4. On the guest, inspect the spawned DiverAuthority during play. Exactly one instance should have local player ownership. Remote avatars have no active cameras, audio listeners or input. On the host, a guest operating the winch should become owner of VesselAuthority while the corresponding BoatController is suspended.

## Play together from Unity

1. Sign in to Steam on separate PCs with separate online accounts. Add each other as friends.
2. Open `Assets/Scenes/LoadingScreen.unity` and press Play on each computer.
3. Select **Play → Multiplayer** and choose **Cooperative** or **Competitive**. You can host either mode before playing Story Mode. Start a new world or open an existing one. When the ocean loads, use **Esc → Invite Steam Friend**.
4. On the guest title screen accept the Steam invitation. The in-game join button changes to **Accept Steam Invitation**. **Resume Game** closes the lobby menu. Any lobby member can invite Steam friends. Only **Competitive** offers **Esc → Boat Invitations**. Both boats must be anchored and within 50 metres. Invited divers visit without changing their assigned boat or upgrades.
5. **Esc → Main Menu → Close Private Lobby** ends a hosted dive. If the original owner leaves or the connection times out, guests return to the title and can rejoin a new session. There is no mid-dive host migration.

The Editor works with the in-game invite list when the overlay is unavailable. Use one game process per Steam account. App ID 480 may show the name **Spacewar**. It cannot reliably launch a local Unity project or an unregistered BelowTheSurface executable from Steam. Start the game on both computers before inviting during development. A Steam-registered standalone client can consume Steam's `+connect_lobby` launch argument when Steam launches it.

Package Manager may show a **Missing Signature** notice for Steamworks.NET from OpenUPM. The project pins version `2025.165.0` and scopes the registry to that one package. No Package Manager security setting needs to change.

## Configuration and fallback

The App ID is in `Assets/BelowTheSurface/Resources/SteamMultiplayer.json`. Both copies need the same ID. If there is a leftover local `steam_appid.txt`, make sure it agrees with that configuration. Use an official App ID for release. When an incompatible Steam multiplayer change lands, bump `Protocol` in `SteamDiveLobby.cs` on both copies.

**Dedicated Multiplayer** connects all players directly to the existing Render service. The dedicated server runs cooperative crews and compressed world snapshots. It administers its own world and saves. Story and competitive saves remain player-hosted. The Steam host uses separate local progress keys for the host and each authenticated guest. Render progress stays on the existing backend.

## Crews and visits

- Cooperative supports six diver berths on one vessel. The crew shares its highest suit tier in this world. The buyer must meet the normal level, hull and Guardian requirements and pays once. Returning players and new guests catch up when they join. Equipment, money and cosmetics stay personal.
- In Competitive, each player has a named house, their own pier and a boat. Follow the bridges to visit other houses. Owners can upgrade indoors, decorate their island and manage their own fish. Visitors can look around and return home via **K → Visits & decor**. If a player leaves, their visitors return home and the adjacent piers reconnect.
- Competitive assigns one vessel and independent suit progression per player. Swim to an anchored boat and climb aboard or accept an invitation. The host returns visitors home when the captain starts lifting the anchor. Crew membership and winch control stay with the original owner.
- Only in Story Mode does the host save a shared story journal for the world. Every crew member can tune the deck radio and recover evidence. The host checks the current chapter, clue order, diver, water, visibility, depth and range. Each accepted action refreshes everyone’s Clues tab. Rejoining restores the host’s route and discoveries.
- With the scene recovered, anchor and bring everyone onto the deck. Each diver presses V, D-pad up or taps the radio card. Press again to cancel. Local loading precedes readiness. The host controls pause and skip, and the guest clock follows the host. A disconnected diver no longer counts toward readiness. Cooperative, Competitive and Legacy worlds have no story prompts, clues or cutscenes.
- Steam lobby protocol 61 includes the length, mutations, scars and weather markings of held, lifted and dropped fish. The host also sends the swimming state for fish released underwater or overboard. Check that a guest sees the same escape route and can recover a nearby release once. Catch two of the same species on opposite sides of a storm and switch slots to check both sizes and markings from a guest's view. Mixed versions cannot join. The visitor boat slot is one-based. Zero indicates no visit. Check the sixth boat in both directions, including a boarding attempt while the anchor is going up.

## Ownership and bandwidth

- Each guest sends its own sequenced movement to the host over Steam virtual port 21367. Local movement, jumping, swimming, climbing, looking, camera, character collision and target picking run on that player's PC. The guest ignores echoes of ordinary movement. Spawn, death, assisted carry and authoritative corrections can reset position.
- Guests use a second Steam relay connection on virtual port 21368 for nearby visual poses and proximity voice. The later arrival calls the earlier one. Steam identity must match the host-supplied roster and lobby membership. A stale or implausible visual sample falls back to the buffered world. Voice falls back through the host when a direct send is unavailable. F4 on a guest reports the connection to the host, excluding the additional guest links.
- The winch is the transfer point for a shared boat. The host checks focus, crew and anchor locks, assigns ownership and sends the initial pose. Only the active owner advances the hull. The host checks the sender, generation, sequence and motion limits. Another operator, a completed stop, loss of the driver or a timeout returns or transfers control. NPC ships are rendered locally from shared time and seed.
- Global AI, world events, winch rules, health, catch validation, purchases, inventory, rewards and saves stay with the host. The host rechecks the targeted pool index and species or the stable loose item ID before granting a pickup. This prevents a second pickup from using a stale slot. Loose item collection is an atomic inventory change, with no physics lease.
- The host compresses a shared snapshot once and transmits a copy to each guest. Each snapshot decodes independently. Every participant uses their own Internet connection. A player host still has upload and CPU costs. Offloading those entirely requires separate server hosting. LAN uses protocol 48 for independent fish slots and swimming releases. The dedicated server uses protocol 42 with independent compressed snapshots.

## Two-computer verification

- Host with one account, invite the other, and check that both screens show two divers and that each can move and swim. Repeat with the other developer hosting.
- Catch, drop, pick up, and sell fish. Check held items, the net, vacuum storage, oxygen, death, and respawn from both screens. Verify a guest's inventory changes stay private.
- Leave and rejoin as the guest. Then leave as host and check that the guest returns to the title with a disconnect message. Repeat with six accounts to verify the cap, with a seventh rejected.
- Add a third PC to verify direct guest poses and proximity chat, including entering and leaving voice range. Check late joins while underway. Test disconnecting the driver, changing operators and raising the anchor again. Test all six competitive boats on distinct accounts.
- Test the overlay and the in-game invite list separately. For protocol rejection, temporarily bump the Steam protocol on one developer's local copy and try to join.
