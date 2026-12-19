# Steam multiplayer development

## Play together from Unity

1. Both developers open the Steam desktop client, sign into separate accounts, go online, and add each other as Steam friends.
2. Both open the same BelowTheSurface revision in Unity and let Package Manager finish importing Steamworks.NET. Open `Assets/Scenes/LoadingScreen.unity` and press Play.
3. On either computer, select **Host Private Lobby**. Once OceanTest loads, select **Invite Friend** and click the other developer's Steam name. **Invite Friend via Steam Overlay** also appears if this Steam session supports the overlay.
4. The guest stays on the title screen. Accept the Steam invitation there with **Accept Steam Invitation** or accept it from Steam's chat or overlay. Once it is accepted, the game loads OceanTest and connects through Steam Datagram Relay.
5. On the host, select **Resume dive**. Press **F8** to reopen the lobby panel for invitations, player count, and **Leave Steam lobby**.

The Editor works with the in-game invite list when the overlay is unavailable. Use one game process per Steam account. App ID 480 may show the name **Spacewar**. It cannot reliably launch a local Unity project or an unregistered BelowTheSurface executable from Steam. Start the game on both computers before inviting during development. A Steam-registered standalone client can consume Steam's `+connect_lobby` launch argument when Steam launches it.

Package Manager may show a **Missing Signature** notice for Steamworks.NET from OpenUPM. The project pins version `2025.165.0` and scopes the registry to that one package. No Package Manager security setting needs to change.

## Configuration and fallback

The App ID is in `Assets/BelowTheSurface/Resources/SteamMultiplayer.json`. Both copies need the same ID. If there is a leftover local `steam_appid.txt`, make sure it agrees with that configuration. Use an official App ID for release. When an incompatible Steam multiplayer change lands, bump `Protocol` in `SteamDiveLobby.cs` on both copies.

**Render Beta** on the title screen still takes the existing Render code. The Steam host uses separate local progress keys for the host and each authenticated guest. Render progress stays on the existing backend.

Steam connections use the lobby owner's Steam identity and a virtual port. ICE is disabled on both ends, and the channel requires Steam to report a relay before sending gameplay packets. The host runs the existing authority for fish, boat, inventory, and remote movement. No dedicated Unity instance runs alongside the host.

## Two-computer verification

- Host with one account, invite the other, and check that both screens show two divers and that each can move and swim. Repeat with the other developer hosting.
- Catch, drop, pick up, and sell fish. Check held items, the net, vacuum storage, oxygen, death, and respawn from both screens. Verify a guest's inventory changes stay private.
- Leave and rejoin as the guest. Then leave as host and check that the guest returns to the title with a disconnect message. Repeat with four accounts to verify the cap.
- Test the overlay and the in-game invite list separately. For protocol rejection, temporarily bump the Steam protocol on one developer's local copy and try to join.
