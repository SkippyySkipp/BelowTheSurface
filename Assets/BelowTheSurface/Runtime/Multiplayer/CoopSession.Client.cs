using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private static string lastFailure;
        private readonly Dictionary<int, Diver> avatars = new();
        private CoopState world;
        private string serverName, code = "", status;
        [Serializable] private class Host { public string name, address; }
        [Serializable] private class Directory { public Host[] hosts; }
        private Host[] hosts;
        private readonly Queue<CoopInput> unacknowledged = new();
        private CoopState previousWorld;
        private int sequence, boardingRevision;
        private float connectDeadline, lastWorldAt, nextInput;
        private int myId, inventoryRevision;
        private bool panel, helloSent, initialInventory, pendingJump, placed;
        private bool previousBackgroundSetting;
        private bool betaSession;
        private bool openPanelNextFrame;
        private UnityWebRequest wakeRequest;
        private Uri playAddress;
        private List<(Steamworks.CSteamID Id, string Name)> steamFriends;
        private Vector2 friendsScroll;
        private string inviteStatus;
        private bool Connecting => wakeRequest != null || socket != null;

        private void UpdateClient()
        {
            if (openPanelNextFrame)
            {
                openPanelNextFrame = false;
                OpenPanel();
                if (betaSession)
                {
                    Connect();
                    if (!Connecting)
                    {
                        Disconnect(status);
                        return;
                    }
                }
            }
            if (Keyboard.current?.f8Key.wasPressedThisFrame == true)
            {
                if (!panel) OpenPanel();
                else if (!Connecting || myId != 0) ClosePanel();
            }
            if (wakeRequest != null && wakeRequest.isDone)
            {
                wakeRequest.Dispose();
                wakeRequest = null;
                socket = new CoopSocket(playAddress, code.Trim());
                connectDeadline = Time.unscaledTime + 100;
            }
            if (socket == null) return;
            if (!helloSent && socket.Connected)
            {
                helloSent = true;
                if (steam)
                    Send(new CoopInput { type = "join", version = Version, nickname = steam.DisplayName, joinCode = steam.LobbyId });
                else
                    Send(new CoopInput { type = "join", version = Version, identity = LegacyClientIdentity(),
                        joinCode = lanGuest ? DiveDisplay.SessionCode : null });
            }
            for (int i = 0; i < 64 && socket != null && socket.Read(out var message); i++)
            {
                try { Receive(JsonUtility.FromJson<CoopState>(message)); }
                catch (ArgumentException) { Disconnect("The server sent incompatible game data."); }
            }
            if (socket == null) return;
            if (socket.Finished)
            {
                Disconnect(steam ? socket.Error ?? "The host left the Steam session." :
                    myId == 0 ? "Connection failed. Check the server address, join code, and available slots." :
                    "Disconnected from the game server.");
                return;
            }
            if (myId == 0)
            {
                if (Time.unscaledTime > connectDeadline) Disconnect(steam
                    ? "The host did not respond through Steam Relay. Ask for a fresh invitation."
                    : "The server did not finish starting. Try connecting again.");
                return;
            }
            if (Time.unscaledTime - lastWorldAt > 12)
            {
                Disconnect("The game server stopped responding.");
                return;
            }
            var keyboard = Keyboard.current;
            if (world != null && placed)
            {
                float blend = 1 - Mathf.Exp(-Time.deltaTime * 20f);
                hull.position = Vector3.Lerp(hull.position, world.boatPoint, blend);
                hull.rotation = Quaternion.Slerp(hull.rotation, world.boatRotation, blend);
            }
            bool hasInput = !local.Motor.MenuOpen && !panel && Application.isFocused && !local.Health.IsDead;
            if (hasInput && keyboard?.spaceKey.wasPressedThisFrame == true) pendingJump = true;
            if (local.Motor.Climbing) pendingJump = false;
            if (placed && !local.Health.IsDead && !local.Motor.Climbing)
            {
                nextInput = Mathf.Max(nextInput, Time.unscaledTime - MovementStep * 2);
                while (Time.unscaledTime >= nextInput)
                {
                    SendMovement(hasInput);
                    nextInput += MovementStep;
                }
            }
            if (world == null || !placed) return;
            float interval = previousWorld != null ? world.time - previousWorld.time : SnapshotInterval;
            float t = Mathf.Clamp01((Time.unscaledTime - lastWorldAt) / Mathf.Max(.001f, interval));
            foreach (var pose in world.divers)
            {
                var avatar = local;
                if (pose.id == myId)
                {
                    if (!pose.climb) continue;
                }
                else if (!avatars.TryGetValue(pose.id, out avatar)) continue;
                DiverPose earlier = pose;
                var earlierWorld = world;
                if (previousWorld != null)
                    foreach (var old in previousWorld.divers)
                        if (old.id == pose.id && (old.point - pose.point).sqrMagnitude < 6.25f)
                        {
                            earlier = old;
                            earlierWorld = previousWorld;
                            break;
                        }
                Vector3 target = RenderPoint(pose, world);
                Vector3 origin = RenderPoint(earlier, earlierWorld);
                if (pose.climb)
                    avatar.Motor.SetReplicaClimb(hull.transform, pose.grip,
                        Mathf.Lerp(earlier.climb ? earlier.climbPhase : 0, pose.climbPhase, t));
                avatar.Body.SetPositionAndRotation(Vector3.Lerp(origin, target, t),
                    Quaternion.Euler(0, Mathf.LerpAngle(earlier.yaw, pose.yaw, t), 0));
                avatar.Motor.View.localRotation = Quaternion.Euler(Mathf.LerpAngle(earlier.pitch, pose.pitch, t), 0, 0);
            }
        }

        private static string LegacyClientIdentity()
        {
#if UNITY_EDITOR
            // Editor Players may share PlayerPrefs.
            return Guid.NewGuid().ToString("N");
#else
            const string key = "BelowTheSurface.Coop.Identity";
            string identity = PlayerPrefs.GetString(key);
            if (Guid.TryParseExact(identity, "N", out _)) return identity;
            identity = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString(key, identity);
            PlayerPrefs.Save();
            return identity;
#endif
        }

        private Vector3 RenderPoint(DiverPose pose, CoopState snapshot)
        {
            if (!pose.onDeck && !pose.climb) return pose.point;
            Vector3 deckOffset = Quaternion.Inverse(snapshot.boatRotation) * (pose.point - snapshot.boatPoint);
            return hull.position + hull.rotation * deckOffset;
        }

        private void SendMovement(bool readKeys)
        {
            var keyboard = readKeys ? Keyboard.current : null;
            var input = new CoopInput { type = "move", sequence = ++sequence, yaw = local.Body.eulerAngles.y, pitch = local.Motor.Pitch,
                jump = readKeys && pendingJump };
            if (keyboard != null)
            {
                input.x = Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
                input.z = Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed);
                input.vertical = Axis(keyboard.spaceKey.isPressed, keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed);
            }
            if (unacknowledged.Count >= 120) unacknowledged.Dequeue();
            unacknowledged.Enqueue(input);
            if (!local.Health.IsDead) Predict(input);
            Send(input);
            pendingJump = false;
        }

        private void Predict(CoopInput input)
        {
            local.Motor.StepNetworkInput(new Vector2(input.x, input.z), input.vertical, input.yaw,
                input.pitch, input.jump, MovementStep);
        }

        private static float Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);
        private void Send(CoopInput input) => socket?.Send(JsonUtility.ToJson(input));

        private void Receive(CoopState state)
        {
            if (state == null) return;
            switch (state.type)
            {
                case "rejected": Disconnect(state.feedback); break;
                case "joined": ActivateCoop(state.peer); break;
                case "feedback" when myId != 0: local.Interaction.ReceiveFeedback(state.feedback); break;
                case "purchase_feedback" when myId != 0:
                    local.Root.GetComponent<FishingHUD>().ShowPurchaseFeedback(state.feedback);
                    break;
                case "world" when myId != 0: ApplyWorld(state); break;
                case "inventory" when myId != 0: ApplyInventory(state); break;
            }
        }

        private void ActivateCoop(int id)
        {
            myId = id;
            previousBackgroundSetting = Application.runInBackground;
            Application.runInBackground = true;
            lastWorldAt = Time.unscaledTime;
            local.Inventory.SetOpen(false);
            var hud = local.Root.GetComponent<FishingHUD>();
            if (hud.Open) hud.Close();
            local.Motor.Replica = true;
            local.Vitals.enabled = false;
            local.Health.enabled = false;
            local.Root.GetComponent<PlayerDeathController>().enabled = false;
            local.Root.GetComponent<CharacterController>().enabled = true;
            local.Profile.Load(null);
            local.Inventory.OnlineSelection = slot => Send(new CoopInput { type = "select", slot = slot });
            local.Inventory.OnlineRearrange = (from, to) => Send(new CoopInput
                { type = "swap", slot = from, specimen = to, revision = inventoryRevision });
            local.Inventory.OnlineUse = () => Send(new CoopInput { type = "use" });
            local.Profile.RequestUpgrade = () => Send(new CoopInput { type = "backpack", revision = inventoryRevision });
            local.Profile.OnlineGearPurchase = vacuum => Send(new CoopInput
                { type = vacuum ? "vacuum" : "tank", revision = inventoryRevision });
            local.Profile.OnlineSell = (slot, specimen) => Send(new CoopInput
                { type = "sell", slot = slot, specimen = specimen, revision = inventoryRevision });
            local.Interaction.OnlineAction = drop =>
            {

                Send(new CoopInput { type = drop ? "drop" : "interact" });
            };
            hull.GetComponent<BoatController>().enabled = false;
            hull.interpolation = RigidbodyInterpolation.None;
            hull.isKinematic = true;
            school.StartReplica();
            if (!steam)
            {
                PlayerPrefs.SetString("BelowTheSurface.Coop.ServerName", serverName);
                PlayerPrefs.Save();
            }
            code = "";
            ClosePanel();
        }

        private void ApplyWorld(CoopState state)
        {
            if (state.divers == null || state.fish == null || state.drops == null) return;
            previousWorld = world;
            world = state;
            if (boat.HoldCount != state.holdCount || boat.HoldValue != state.holdValue)
            {
                boat.SetHoldSummary(state.holdCount, state.holdValue);
                local.Root.GetComponent<FishingHUD>().RefreshOnline();
            }
            lastWorldAt = Time.unscaledTime;
            if (OceanRenderer.Active)
                OceanRenderer.Active.NetworkTimeOffset = state.time - Time.time;
            school.ApplyFish(state.fish);
            school.ApplyDrops(state.drops, Resolve);
            var present = new HashSet<int>();
            foreach (var pose in state.divers)
            {
                if (pose.id == myId)
                {
                    if (pose.climb)
                    {
                        unacknowledged.Clear();
                        local.Motor.SetReplicaClimb(hull.transform, pose.grip, pose.climbPhase);
                        local.Motor.SetNetworkState(false, false, 0);
                        local.Vitals.ApplyNetworkState(pose.oxygen, pose.depth);
                        local.Health.ApplyNetworkState(pose.health);
                        if (!placed) nextInput = Time.unscaledTime;
                        placed = true;
                        continue;
                    }
                    if (local.Motor.Climbing)
                    {
                        local.Motor.SetReplicaClimb(null, default, 1);
                        local.Motor.RestoreLook(Quaternion.Euler(0, pose.yaw, 0), pose.pitch);
                        nextInput = Time.unscaledTime;
                    }
                    Quaternion facing = placed ? local.Body.rotation : Quaternion.Euler(0, pose.yaw, 0);
                    float look = placed ? local.Motor.Pitch : pose.pitch;
                    bool warped = !placed || pose.boardingRevision != boardingRevision;
                    boardingRevision = pose.boardingRevision;
                    if (warped || pose.health <= 0 || local.Health.IsDead) unacknowledged.Clear();
                    while (unacknowledged.Count > 0 && unacknowledged.Peek().sequence <= pose.acknowledged)
                        unacknowledged.Dequeue();
                    // Replay from the same point on the client's hull even while it trails the network pose.
                    Vector3 point = RenderPoint(pose, state);
                    local.Motor.RestoreMotion(point, pose.velocity, pose.fallSpeed, pose.groundedAge, pose.jumpAge,
                        pose.onDeck ? hull : null);
                    local.Visuals.ObserveAction(pose.actionSequence, (DiveInteraction.Motion)pose.motion);
                    local.Motor.SetNetworkState(pose.swimming, pose.grounded, pose.movement);
                    foreach (var command in unacknowledged) Predict(command);
                    local.Motor.RestoreLook(facing, look);
                    if (!placed) nextInput = Time.unscaledTime;
                    placed = true;
                    local.Vitals.ApplyNetworkState(pose.oxygen, pose.depth);
                    local.Health.ApplyNetworkState(pose.health);
                    continue;
                }
                present.Add(pose.id);
                if (!avatars.TryGetValue(pose.id, out var avatar))
                {
                    avatar = SpawnDiver(0, false);
                    avatar.Body.SetPositionAndRotation(pose.point, Quaternion.Euler(0, pose.yaw, 0));
                    avatar.Visuals.SetInitialAction(pose.actionSequence);
                    avatars.Add(pose.id, avatar);
                }
                if (Vector3.Distance(avatar.Body.position, pose.point) > 2.5f) avatar.Body.position = pose.point;
                if (!pose.climb && avatar.Motor.Climbing)
                    avatar.Motor.SetReplicaClimb(null, default, 1);
                avatar.Nickname = pose.nickname;
                avatar.RemoteLevel = pose.level;
                avatar.Visuals.DisplayHeld(Resolve(pose.heldItem));
                avatar.Visuals.NetworkVacuum = pose.vacuum;
                avatar.Visuals.ObserveAction(pose.actionSequence, (DiveInteraction.Motion)pose.motion);
                avatar.Motor.SetNetworkState(pose.swimming, pose.grounded, pose.movement);
            }
            var removed = new List<int>();
            foreach (var avatar in avatars)
                if (!present.Contains(avatar.Key)) { Destroy(avatar.Value.Root); removed.Add(avatar.Key); }
            foreach (int id in removed) avatars.Remove(id);
        }

        private void ApplyInventory(CoopState state)
        {
            if (state.slots == null || state.journal == null) return;
            var slots = new List<InventorySlot>();
            foreach (var slot in state.slots)
                slots.Add(new InventorySlot(Resolve(slot.item), slot.count, slot.catches ?? Array.Empty<FishCatch>()));
            local.Profile.SetPackLevel(state.packLevel);
            local.Profile.GearAvailable = state.supportsGear;
            local.Profile.SetGear(state.tankLevel, state.hasVacuum);
            local.Inventory.ApplyNetworkSlots(slots, state.selected);
            local.Profile.ApplyNetworkState(state.balance, state.journal, Resolve, initialInventory);
            inventoryRevision = state.revision;
            initialInventory = true;
            local.Root.GetComponent<FishingHUD>().RefreshOnline();
        }

        private void OpenPanel()
        {
            if (!steam && DiveDisplay.SaveSlot == 0 && hosts == null)
            {
                var config = Resources.Load<TextAsset>("PrivateServers");
                hosts = config ? JsonUtility.FromJson<Directory>(config.text)?.hosts : null;
                hosts ??= Array.Empty<Host>();
            }
            serverName ??= PlayerPrefs.GetString("BelowTheSurface.Coop.ServerName", hosts != null && hosts.Length > 0 ? hosts[0].name : "");
            status ??= lastFailure;
            lastFailure = null;
            local.Inventory.SetOpen(false);
            var hud = local.Root.GetComponent<FishingHUD>();
            if (hud.Open) hud.Close();
            local.Inventory.MenuOpen = true;
            local.Interaction.enabled = false;
            local.Motor.SetMenuOpen(true);
            panel = true;
        }

        private void ClosePanel()
        {
            local.Inventory.MenuOpen = false;
            local.Interaction.enabled = true;
            local.Motor.SetMenuOpen(false);
            panel = false;
        }

        private void Connect()
        {
            if (hosts == null)
            {
                var config = Resources.Load<TextAsset>("PrivateServers");
                hosts = config ? JsonUtility.FromJson<Directory>(config.text)?.hosts : null;
                hosts ??= Array.Empty<Host>();
            }
            Host host = betaSession
                ? Array.Find(hosts, h => h != null && !string.IsNullOrWhiteSpace(h.name))
                : Array.Find(hosts, h => h != null && string.Equals(h.name, (serverName ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));
            if (host == null)
            {
                status = betaSession ? "The beta server is missing from PrivateServers.json." : "Unknown private server name.";
                return;
            }
            serverName = host.name;
            if (!Uri.TryCreate(host.address, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "wss" && uri.Scheme != "https") || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            {
                status = "The private server has an invalid host configuration.";
                return;
            }
            string join = code.Trim();
            if (join.Length < 12 || join.Length > 96 || !System.Text.RegularExpressions.Regex.IsMatch(join, "^[A-Za-z0-9_-]+$"))
            {
                status = "Enter your server's join code.";
                return;
            }
            int port = uri.IsDefaultPort ? -1 : uri.Port;
            playAddress = new UriBuilder(uri) { Scheme = "wss", Path = "/play", Port = port }.Uri;
            var health = new UriBuilder(uri) { Scheme = "https", Path = "/healthz", Port = port }.Uri;
            wakeRequest = UnityWebRequest.Get(health);
            wakeRequest.timeout = 80;
            wakeRequest.SendWebRequest();
            helloSent = false;
            status = "Connecting. A sleeping server can take about a minute to start.";
        }

        private void Disconnect(string reason)
        {
            if(steam || lanGuest || betaSession) {
                DiveDisplay.SessionError=reason;
                enabled=false;
                if (steam) steam.End();
                else socket?.Dispose();
                socket = null;
                SceneManager.LoadSceneAsync("LoadingScreen");
                return;
            }
            socket?.Dispose();
            socket = null;
            wakeRequest?.Dispose();
            wakeRequest = null;
            if (myId == 0)
            {
                status = reason;
                return;
            }
            lastFailure = reason;
            if (DiveDisplay.Active) DiveDisplay.Active.LoadDive();
            else SceneManager.LoadSceneAsync(SceneName);
        }

        private void DrawCrew()
        {
            float y = 14;
            void Row(string name, int level)
            {
                GUI.Box(new Rect(Screen.width - 248, y, 232, 24), $"{name}    Lv. {level}");
                y += 25;
            }
            Row(steam.DisplayName, local.Profile.Level);
            if (steam.Hosting)
            {
                foreach (var peer in peers.Values)
                    if (peer.Diver != local) Row(peer.Diver.Nickname, peer.Diver.Profile.Level);
            }
            else
                foreach (var avatar in avatars.Values) Row(avatar.Nickname, avatar.RemoteLevel);
        }

        private void OnGUI()
        {
            if (server || !enabled) return;
            if (!panel)
            {
                if (steam && (steam.Hosting || myId != 0)) DrawCrew();
                string label = myId == 0 ? "F8  Co-op / Graphics" : $"F8  Co-op · {avatars.Count + 1}/{Capacity}";
                if (steam) label = steam.Hosting ? $"F8  Steam · Invite friends · {peers.Count}/{Capacity}" : $"F8  Steam · {avatars.Count + 1}/{Capacity}";
                if (lastFailure != null) label = "F8  Co-op disconnected";
                GUI.Label(new Rect(16, Screen.height - 42, 330, 26), lan!=null ? $"F8   LAN code  {lan.Code}    {peers.Count}/4" : label);
                return;
            }
            float width = Mathf.Min(430, Screen.width - 28);
            var rect = new Rect((Screen.width - width) / 2, (Screen.height - 362) / 2, width, 362);
            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 18, rect.y + 14, rect.width - 36, rect.height - 24));
            if (steam)
            {
                DrawSteamPanel();
                GUILayout.EndArea();
                return;
            }
            if(betaSession) {
                GUILayout.Label(myId==0 ? status : $"{serverName}   •   {avatars.Count+1}/{Capacity} divers");
                if(myId!=0 && GUILayout.Button("Resume dive")) ClosePanel();
                if(GUILayout.Button(myId==0?"Cancel":"Leave expedition")) Disconnect(null);
                DiveDisplay.Active?.SettingsControls();
                GUILayout.EndArea(); return;
            }
            if(lanGuest) {
                GUILayout.Label(myId==0?"Joining expedition…":"LAN expedition   "+DiveDisplay.SessionCode);
                if(myId!=0 && GUILayout.Button("Resume dive")) ClosePanel();
                if(GUILayout.Button("Leave expedition")) Disconnect(null);
                DiveDisplay.Active?.SettingsControls();
                GUILayout.EndArea(); return;
            }
            if (DiveDisplay.SaveSlot > 0)
            {
                GUILayout.Label($"LAN expedition   /   Save {DiveDisplay.SaveSlot}   /   Code {DiveDisplay.SessionCode}");
                DiveDisplay.Active?.SettingsControls();
                if (GUILayout.Button("Resume dive")) ClosePanel();
                if (GUILayout.Button("Return to main menu")) SceneManager.LoadSceneAsync("LoadingScreen");
                GUILayout.EndArea();
                return;
            }
            GUILayout.Label(Connecting && myId == 0 ? "Loading private dive…" : "Private co-op");
            GUILayout.Space(6);
            if (myId == 0)
            {
                GUILayout.Label("Private server name");
                serverName = GUILayout.TextField(serverName, 64);
                GUILayout.Label("Join code");
                code = GUILayout.PasswordField(code, '•', 96);
                GUILayout.Space(8);
                if (!Connecting && GUILayout.Button("Join session")) Connect();
                if (Connecting && GUILayout.Button("Cancel connection")) Disconnect("Connection canceled.");
                if (!Connecting && GUILayout.Button("Back to solo")) ClosePanel();
                if (!string.IsNullOrEmpty(status)) GUILayout.Label(status);
            }
            else
            {
                GUILayout.Label($"{avatars.Count + 1} of {Capacity} divers connected");
                if (GUILayout.Button("Return to dive")) ClosePanel();
                if (GUILayout.Button("Leave session")) Disconnect(null);
            }
            GUILayout.Space(8);
            DiveDisplay.Active?.SettingsControls();
            GUILayout.EndArea();
        }

        private void DrawSteamPanel()
        {
            bool hosting = steam.Hosting;
            bool joined = hosting || myId != 0;
            int count = hosting ? peers.Count : avatars.Count + 1;
            GUILayout.Label(joined ? $"Private Steam lobby · {count}/{Capacity} divers" : status);
            if (hosting)
            {
                if (steam.OverlayAvailable && GUILayout.Button("Invite Friend via Steam Overlay"))
                    steam.OpenInviteOverlay();
                if (GUILayout.Button(steamFriends == null ? "Invite Friend" : "Refresh Steam Friends"))
                    steamFriends = steam.OnlineFriends();
                if (steamFriends != null)
                {
                    if (steamFriends.Count == 0) GUILayout.Label("No online Steam friends outside this lobby.");
                    friendsScroll = GUILayout.BeginScrollView(friendsScroll, GUILayout.Height(90));
                    foreach (var friend in steamFriends)
                        if (GUILayout.Button(friend.Name))
                            inviteStatus = steam.Invite(friend.Id) ? $"Invitation sent to {friend.Name}." : "Steam could not send the invitation.";
                    GUILayout.EndScrollView();
                }
                if (!string.IsNullOrEmpty(inviteStatus)) GUILayout.Label(inviteStatus);
            }
            if (joined && GUILayout.Button("Resume dive")) ClosePanel();
            if (GUILayout.Button(joined ? "Leave Steam lobby" : "Cancel")) Disconnect(null);
            DiveDisplay.Active?.SettingsControls();
        }
    }
}
