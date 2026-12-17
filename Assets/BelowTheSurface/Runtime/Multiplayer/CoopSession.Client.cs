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
        private string endpoint, code = "", status;
        private readonly Queue<CoopInput> unacknowledged = new();
        private CoopState previousWorld;
        private int sequence, boardingRevision;
        private float connectDeadline, lastWorldAt, nextInput;
        private int myId, inventoryRevision;
        private bool panel, helloSent, initialInventory, pendingJump, placed;
        private bool previousBackgroundSetting;
        private UnityWebRequest wakeRequest;
        private Uri playAddress;
        private bool Connecting => wakeRequest != null || socket != null;

        private void UpdateClient()
        {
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
                string identity = PlayerPrefs.GetString("BelowTheSurface.Coop.Identity");
                if (!Guid.TryParseExact(identity, "N", out _))
                {
                    identity = Guid.NewGuid().ToString("N");
                    PlayerPrefs.SetString("BelowTheSurface.Coop.Identity", identity);
                    PlayerPrefs.Save();
                }
                Send(new CoopInput { type = "join", version = Version, identity = identity });
            }
            for (int i = 0; i < 64 && socket != null && socket.Read(out var message); i++)
            {
                try { Receive(JsonUtility.FromJson<CoopState>(message)); }
                catch (ArgumentException) { Disconnect("The server sent incompatible game data."); }
            }
            if (socket == null) return;
            if (socket.Finished)
            {
                Disconnect(myId == 0 ? "Connection failed. Check the server address, join code, and available slots." :
                    "Disconnected from the game server.");
                return;
            }
            if (myId == 0)
            {
                if (Time.unscaledTime > connectDeadline) Disconnect("The server did not finish starting. Try connecting again.");
                return;
            }
            if (Time.unscaledTime - lastWorldAt > 12)
            {
                Disconnect("The game server stopped responding.");
                return;
            }
            var keyboard = Keyboard.current;
            bool hasInput = !local.Motor.MenuOpen && !panel && Application.isFocused && !local.Health.IsDead;
            if (hasInput && keyboard?.spaceKey.wasPressedThisFrame == true) pendingJump = true;
            if (placed && !local.Health.IsDead)
            {
                nextInput = Mathf.Max(nextInput, Time.unscaledTime - MovementStep * 2);
                while (Time.unscaledTime >= nextInput)
                {
                    SendMovement(hasInput);
                    nextInput += MovementStep;
                }
            }
            if (world == null || !placed) return;
            float blend = 1 - Mathf.Exp(-Time.deltaTime * 20f);
            hull.position = Vector3.Lerp(hull.position, world.boatPoint, blend);
            hull.rotation = Quaternion.Slerp(hull.rotation, world.boatRotation, blend);
            float interval = previousWorld != null ? world.time - previousWorld.time : SnapshotInterval;
            float t = Mathf.Clamp01((Time.unscaledTime - lastWorldAt) / Mathf.Max(.001f, interval));
            foreach (var pose in world.divers)
            {
                if (pose.id == myId || !avatars.TryGetValue(pose.id, out var avatar)) continue;
                DiverPose earlier = pose;
                if (previousWorld != null)
                    foreach (var old in previousWorld.divers)
                        if (old.id == pose.id && (old.point - pose.point).sqrMagnitude < 6.25f) { earlier = old; break; }
                avatar.Body.SetPositionAndRotation(Vector3.Lerp(earlier.point, pose.point, t),
                    Quaternion.Euler(0, Mathf.LerpAngle(earlier.yaw, pose.yaw, t), 0));
                avatar.Motor.View.localRotation = Quaternion.Euler(Mathf.LerpAngle(earlier.pitch, pose.pitch, t), 0, 0);
            }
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
            local.Inventory.OnlineUse = () => Send(new CoopInput { type = "use" });
            local.Profile.RequestUpgrade = () => Send(new CoopInput { type = "backpack", revision = inventoryRevision });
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
            PlayerPrefs.SetString("BelowTheSurface.Coop.Endpoint", endpoint);
            PlayerPrefs.Save();
            code = "";
            ClosePanel();
        }

        private void ApplyWorld(CoopState state)
        {
            if (state.divers == null || state.fish == null || state.drops == null) return;
            previousWorld = world;
            world = state;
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
                    Quaternion facing = placed ? local.Body.rotation : Quaternion.Euler(0, pose.yaw, 0);
                    float look = placed ? local.Motor.Pitch : pose.pitch;
                    bool warped = !placed || pose.boardingRevision != boardingRevision;
                    boardingRevision = pose.boardingRevision;
                    if (warped || pose.health <= 0 || local.Health.IsDead) unacknowledged.Clear();
                    while (unacknowledged.Count > 0 && unacknowledged.Peek().sequence <= pose.acknowledged)
                        unacknowledged.Dequeue();
                    local.Motor.RestoreMotion(pose.point, pose.velocity, pose.fallSpeed, pose.groundedAge, pose.jumpAge);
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
                    avatars.Add(pose.id, avatar);
                }
                if (Vector3.Distance(avatar.Body.position, pose.point) > 2.5f) avatar.Body.position = pose.point;
                avatar.Visuals.DisplayHeld(Resolve(pose.heldItem));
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
            local.Inventory.ApplyNetworkSlots(slots, state.selected);
            local.Profile.ApplyNetworkState(state.balance, state.journal, Resolve, initialInventory);
            inventoryRevision = state.revision;
            initialInventory = true;
            local.Root.GetComponent<FishingHUD>().RefreshOnline();
        }

        private void OpenPanel()
        {
            endpoint ??= PlayerPrefs.GetString("BelowTheSurface.Coop.Endpoint", "https://");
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
            if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != "wss" && uri.Scheme != "https") || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            {
                status = "Enter the HTTPS address of your game server.";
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

        private void OnGUI()
        {
            if (server || !enabled) return;
            if (!panel)
            {
                string label = myId == 0 ? "F8  Co-op / Graphics" : $"F8  Co-op · {avatars.Count + 1}/{Capacity}";
                if (lastFailure != null) label = "F8  Co-op disconnected";
                GUI.Label(new Rect(16, Screen.height - 42, 210, 26), label);
                return;
            }
            float width = Mathf.Min(430, Screen.width - 28);
            var rect = new Rect((Screen.width - width) / 2, (Screen.height - 362) / 2, width, 362);
            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 18, rect.y + 14, rect.width - 36, rect.height - 24));
            GUILayout.Label(Connecting && myId == 0 ? "Loading private dive…" : "Private co-op");
            GUILayout.Space(6);
            if (myId == 0)
            {
                GUILayout.Label("Server address");
                endpoint = GUILayout.TextField(endpoint, 260);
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
    }
}
