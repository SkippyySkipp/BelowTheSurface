using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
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
        private readonly List<CoopState> frames = new(6);
        private float playback, holdStart, holdDuration, nextHold;
        private bool boarding;
        private float nextBoardRequest;
        private Vector3 beforeStep, correction;
        private bool stepped;

        private void UpdateBoardHold(bool held)
        {
            if (!boarding) return;
            // Wait for the host to acknowledge the climb before timing completion.
            if (held && !local.Motor.Climbing) return;
            bool complete = Time.time - holdStart >= holdDuration;
            if (held && !complete && Time.unscaledTime < nextHold) return;
            Send(new CoopInput { type = !held ? "releaseBoard" : complete ? "finishBoard" : "holding" });
            nextHold = Time.unscaledTime + .15f;
            boarding = held && !complete;
        }
        private int sequence, boardingRevision;
        private float connectDeadline, lastWorldAt, nextInput;
        private int myId, inventoryRevision;
        private bool panel, helloSent, initialInventory, pendingJump, placed;
        private bool previousBackgroundSetting;
        private bool betaSession;
        private bool openPanelNextFrame;
        private UnityWebRequest wakeRequest;
        private Uri playAddress;
        private VisualElement pauseRoot, actions, graphics;
        private Label sessionInfo;
        private bool subPage, leaving;
        private bool godModePage;
        private bool LocalDive => !server && !leaving && (PlayerHost ||
            (!steam && !Connecting && myId == 0 && !lanGuest && !betaSession));
        private int displayedCount = -1;
        private bool Connecting => wakeRequest != null || socket != null;

        private void UpdateClient()
        {
            if (openPanelNextFrame)
            {
                openPanelNextFrame = false;
                if (betaSession)
                {
                    Connect();
                    if (!Connecting)
                    {
                        Disconnect(status);
                        return;
                    }
                }
                OpenPanel();
            }
            var keyboard = Keyboard.current;
            bool shortcut = keyboard != null && keyboard.ctrlKey.isPressed &&
                (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadEqualsKey.wasPressedThisFrame);
            bool escape = keyboard?.escapeKey.wasPressedThisFrame == true;
            if (godModePage && (shortcut || escape || local.Health.IsDead || !LocalDive))
                ClosePanel();
            else if (shortcut && LocalDive && !panel && !local.Motor.MenuOpen && !local.Health.IsDead)
                OpenGodMode();
            else if (escape)
            {
                if (!panel)
                {
                    if (local.Inventory.IsOpen) local.Inventory.SetOpen(false);
                    else if (!local.Inventory.MenuOpen) OpenPanel();
                }
                else if (subPage) ShowPauseHome();
                else if (!Connecting || myId != 0) ClosePanel();
            }
            if (panel && !subPage && displayedCount != peers.Count + avatars.Count) RefreshSessionInfo();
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
                    Send(new CoopInput { type = "join", version = Version, identity = LegacyClientIdentity(), nickname = local.Nickname,
                        joinCode = lanGuest ? DiveDisplay.SessionCode : null });
            }
            for (int i = 0; i < 64 && socket != null && socket.Read(out var message); i++)
            {
                if (message == null && socket is SteamDiveChannel audio)
                {
                    if (avatars.TryGetValue(BitConverter.ToInt32(audio.VoiceFrame, 1), out var speaker))
                        Hear(speaker, audio.VoiceFrame);
                    continue;
                }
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
            if (world != null && placed)
            {
                float blend = 1 - Mathf.Exp(-Time.deltaTime * 20f);
                hull.position = Vector3.Lerp(hull.position, world.boatPoint, blend);
                hull.rotation = Quaternion.Slerp(hull.rotation, world.boatRotation, blend);
            }
            bool hasInput = !local.Motor.MenuOpen && !panel && Application.isFocused && !local.Health.IsDead;
            UpdateBoardHold(hasInput && keyboard?.spaceKey.isPressed == true);
            if (hasInput && HookKey) Send(new CoopInput { type = "hook" });
            if (hasInput && !local.Motor.IsSwimming && keyboard?.spaceKey.wasPressedThisFrame == true) pendingJump = true;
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
            // Play buffered poses on one continuous server timeline, even when packets arrive in bursts.
            float delay = world.time - playback;
            playback = Mathf.Min(world.time, playback + Time.unscaledDeltaTime *
                Mathf.Clamp(1 + (delay - .15f) * 1.5f, .88f, 1.15f));
            while (frames.Count > 2 && frames[1].time <= playback) frames.RemoveAt(0);
            var previousWorld = frames[0];
            var frame = frames.Count > 1 ? frames[1] : previousWorld;
            float t = Mathf.InverseLerp(previousWorld.time, frame.time, playback);
            if (stepped && !local.Motor.Climbing)
            {
                correction *= Mathf.Exp(-18f * Time.unscaledDeltaTime);
                float remaining = Mathf.Clamp01((nextInput - Time.unscaledTime) / MovementStep);
                local.Visuals.RenderOffset = Vector3.ClampMagnitude(correction +
                    (beforeStep - local.Body.position) * remaining, .32f);
            }
            else local.Visuals.RenderOffset = Vector3.zero;
            foreach (var pose in frame.divers)
            {
                var avatar = local;
                if (pose.id == myId)
                {
                    if (!pose.climb || !local.Motor.Climbing) continue;
                }
                else if (!avatars.TryGetValue(pose.id, out avatar)) continue;
                DiverPose earlier = pose;
                var earlierWorld = frame;
                if (previousWorld != null)
                    foreach (var old in previousWorld.divers)
                        if (old.id == pose.id && (old.point - pose.point).sqrMagnitude < 6.25f)
                        {
                            earlier = old;
                            earlierWorld = previousWorld;
                            break;
                        }
                Vector3 target = RenderPoint(pose, frame);
                Vector3 origin = RenderPoint(earlier, earlierWorld);
                if (!pose.climb && avatar.Motor.Climbing)
                    avatar.Motor.SetReplicaClimb(null, default, 1);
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
                input.winch = WinchKey;
                input.rescue = RescueKey;
                input.rescueTarget = rescueTarget;
                Vector2 pace = local.Motor.Pace(new Vector2(
                    Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed),
                    Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed)), keyboard.shiftKey.isPressed);
                input.x = pace.x;
                input.z = pace.y;
                input.vertical = Axis(keyboard.spaceKey.isPressed, keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed);
            }
            if (unacknowledged.Count >= 120) unacknowledged.Dequeue();
            unacknowledged.Enqueue(input);
            beforeStep = local.Body.position;
            stepped = true;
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
                case "surveyed" when myId != 0:
                    local.Profile.ConfirmSurvey(state.surveyedKey);
                    break;
                case "feedback" when myId != 0:
                    local.Profile.ConfirmSurvey(state.surveyedKey);
                    local.Interaction.ReceiveFeedback(state.feedback);
                    break;
                case "purchase_feedback" when myId != 0:
                    local.Root.GetComponent<FishingHUD>().ShowPurchaseFeedback(state.feedback);
                    break;
                case "cargo" when myId != 0 && state.cargo?.contents != null:
                    local.Profile.ReceiveCargo(state.cargo);
                    if (state.boatGear != null) boat.ReceiveHold(state.boatGear);
                    local.Root.GetComponent<FishingHUD>().RefreshOnline();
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
            local.Profile.OnlineCargo = (action, index) => Send(new CoopInput { type = action, slot = index,
                revision = inventoryRevision, cargoRevision = local.Profile.Cargo.revision });
            local.Profile.RequestUpgrade = () => Send(new CoopInput { type = "backpack", revision = inventoryRevision });
            local.Profile.OnlineGearPurchase = vacuum => Send(new CoopInput
                { type = vacuum ? "vacuum" : "tank", revision = inventoryRevision });
            local.Profile.OnlineSell = (slot, specimen) => Send(new CoopInput
                { type = "sell", slot = slot, specimen = specimen, revision = inventoryRevision, cargoRevision = local.Profile.Cargo.revision });
            local.Interaction.OnlineBoard = () =>
            {
                if (Time.unscaledTime < nextBoardRequest) return;
                nextBoardRequest = Time.unscaledTime + .45f;
                boarding = true;
                holdStart = Time.time;
                holdDuration = local.Motor.ClimbSeconds;
                nextHold = Time.unscaledTime + .15f;
                Send(new CoopInput { type = "board" });
            };
            local.Interaction.OnlineFood = () => Send(new CoopInput { type = "food", revision = inventoryRevision, slot = local.Inventory.SelectedIndex });
            local.Interaction.OnlineVacuum = () => Send(new CoopInput { type = "takeVacuum" });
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
            if (world != null && state.time <= world.time) return;
            if (frames.Count == 0 || state.time - playback > .55f)
            {
                frames.Clear();
                playback = state.time - .15f;
            }
            if (frames.Count == 6) frames.RemoveAt(0);
            frames.Add(state);
            world = state;
            boat.AnchorDown = state.anchorDown;
            anchorBottom = state.anchorBottom;
            boat.WinchDirection = state.direction;
            rescueTarget = 0;
            int helpers = 0;
            foreach (var diver in state.divers)
                if (diver.ropeSide != 0) { rescueTarget = diver.id; helpers = diver.helpers; }
            ShowRescue(myId, helpers);
            lastWorldAt = Time.unscaledTime;
            if (OceanRenderer.Active)
            {
                OceanRenderer.Active.NetworkTimeOffset = state.time - Time.time;
                OceanRenderer.Active.WeatherStart = state.weatherStart;
                OceanRenderer.Active.FloorSeed = state.floorSeed;
            }
            school.ApplyFish(state.fish);
            school.ApplyDrops(state.drops, Resolve);
            var present = new HashSet<int>();
            foreach (var pose in state.divers)
            {
                if (pose.id == myId)
                {
                    local.Profile.EquipSuit(pose.suitId);
                    local.Profile.VacuumTaken = pose.vacuumTaken;
                    local.Motor.Hooked = pose.hooked;
                local.Motor.DeckWork = pose.work;
                local.Motor.SetRescue(boat, pose.ropeSide, pose.helpers);
                    if (pose.climb)
                    {
                        if (!local.Motor.Climbing)
                        {
                            boarding = true;
                            holdStart = Time.time;
                            holdDuration = local.Motor.ClimbSeconds;
                        }
                        stepped = false;
                        correction = Vector3.zero;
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
                        boarding = false;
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
                    Vector3 prior = local.Body.position;
                    Vector3 point = RenderPoint(pose, state);
                    local.Motor.RestoreMotion(point, pose.velocity, pose.fallSpeed, pose.groundedAge, pose.jumpAge,
                        pose.onDeck ? hull : null);
                    local.Visuals.ObserveAction(pose.actionSequence, (DiveInteraction.Motion)pose.motion, Resolve(pose.intake), pose.grip);
                    local.Motor.SetNetworkState(pose.swimming, pose.grounded, pose.movement);
                    foreach (var command in unacknowledged) Predict(command);
                    Vector3 shift = local.Body.position - prior;
                    if (warped || shift.sqrMagnitude > 1 || pose.health <= 0)
                    {
                        stepped = false;
                        correction = Vector3.zero;
                    }
                    else
                    {
                        beforeStep += shift;
                        correction = Vector3.ClampMagnitude(correction - shift, .25f);
                    }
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
                avatar.Vitals.ApplyNetworkState(pose.oxygen, pose.depth);
                avatar.Nickname = pose.nickname;
                avatar.Profile.EquipSuit(pose.suitId);
                avatar.RemoteLevel = pose.level;
                avatar.Visuals.DisplayHeld(Resolve(pose.heldItem));
                avatar.Visuals.SetVisualVelocity(pose.velocity, pose.fallSpeed);
                avatar.Motor.Hooked = pose.hooked;
                avatar.Motor.DeckWork = pose.work;
                avatar.Motor.SetRescue(boat, pose.ropeSide, pose.helpers);
                avatar.Visuals.NetworkVacuum = pose.vacuum;
                avatar.Visuals.NetworkAttractor = pose.activeAttractor;
                avatar.Visuals.NetworkVacuumSpeed = pose.vacuumSpeed;
                avatar.Visuals.ObserveAction(pose.actionSequence, (DiveInteraction.Motion)pose.motion, Resolve(pose.intake), pose.grip);
                avatar.Motor.SetNetworkState(pose.swimming, pose.grounded, pose.movement);
            }
            var removed = new List<int>();
            foreach (var avatar in avatars)
                if (!present.Contains(avatar.Key)) { avatar.Value.Speech?.Release(); Destroy(avatar.Value.Root); removed.Add(avatar.Key); }
            foreach (int id in removed) avatars.Remove(id);
        }

        private void ApplyInventory(CoopState state)
        {
            if (state.slots == null || state.journal == null || (initialInventory && state.revision < inventoryRevision)) return;
            var slots = new List<InventorySlot>();
            foreach (var slot in state.slots)
                slots.Add(new InventorySlot(Resolve(slot.item), slot.count, slot.catches ?? Array.Empty<FishCatch>()));
            local.Profile.SetPackLevel(state.packLevel);
            local.Profile.SetFins(state.finLevel);
            local.Profile.SetAttractor(state.attractorLevel);
            local.Profile.GearAvailable = state.supportsGear;
            local.Profile.EquipSuit(state.suitId);
            local.Profile.SetGear(state.tankLevel, state.hasVacuum);
            local.Inventory.ApplyNetworkSlots(slots, state.selected);
            local.Profile.CatchPoint = state.catchPoint;
            local.Profile.ApplyNetworkState(state.balance, state.journal, Resolve, initialInventory);
            local.Profile.ReceiveSurveys(state.surveys);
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
            pendingJump = false;
            if (pauseRoot == null) LanternWatchMenu.Open(gameObject.scene, BindPause);
            if (pauseRoot == null) return;
            pauseRoot.style.display = DisplayStyle.Flex;
            ShowPauseHome();
        }

        private void OpenGodMode()
        {
            OpenPanel();
            if (pauseRoot == null) { ClosePanel(); return; }
            godModePage = subPage = true;
            bool active = local.Profile.GodMode;
            actions.Clear();
            sessionInfo.text = "Exploration   ·   This session only";
            var card = new VisualElement();
            card.AddToClassList("settings-card");
            actions.Add(card);
            var heading = new Label(active ? "God Mode   ·   ON" : "God Mode   ·   OFF");
            heading.AddToClassList("heading");
            card.Add(heading);
            var info = new Label(active && local.Profile.PressureDepth > local.Profile.DepthLimit
                ? $"You’re below your suit’s {local.Profile.DepthLimit:0.#} m limit. Disabling God Mode here will restart visor cracking."
                : "Swim at any depth with full oxygen, no visor cracks and no damage. Loot still requires the right suit.");
            info.style.whiteSpace = WhiteSpace.Normal;
            info.style.fontSize = 17;
            info.style.marginBottom = 14;
            card.Add(info);
            var toggle = new Button(() =>
            {
                if (!godModePage || !LocalDive || local.Health.IsDead) return;
                local.Profile.SetGodMode(!active);
                ClosePanel();
                local.Interaction.ReceiveFeedback(local.Profile.GodMode ? "God Mode enabled" : "God Mode disabled");
            }) { name = "god-mode-toggle", text = active ? "Disable God Mode" : "Enable God Mode" };
            toggle.AddToClassList("selected");
            card.Add(toggle);
            card.Add(new Button(ClosePanel) { text = "Back to dive   ·   Esc" });
        }

        private void ClosePanel()
        {
            godModePage = false;
            local.Inventory.MenuOpen = false;
            local.Interaction.enabled = true;
            local.Motor.SetMenuOpen(false);
            panel = false;
            if (pauseRoot != null) pauseRoot.style.display = DisplayStyle.None;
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
                if (panel && pauseRoot != null) ShowPauseHome();
                return;
            }
            lastFailure = reason;
            if (DiveDisplay.Active) DiveDisplay.Active.LoadDive();
            else SceneManager.LoadSceneAsync(SceneName);
        }

        private readonly List<(int id, string name)> candidates = new(3);
        private string SelectedName()
        {
            foreach (var entry in candidates)
                if (entry.id == rescueTarget) return entry.name;
            return "diver";
        }

        private void UpdatePicker()
        {
            candidates.Clear();
            local.Interaction.RescuePickerOpen = false;
            if (!BowInput || local.Profile.Focus != FishingProfile.Station.Rope || rescueTarget == 0) return;
            if (PlayerHost)
            {
                foreach (var pair in peers)
                    if (pair.Value.CanRescue()) candidates.Add((pair.Key, pair.Value.Diver.Nickname));
            }
            else if (world?.divers != null)
                foreach (var pose in world.divers)
                    if (pose.eligible) candidates.Add((pose.id, pose.nickname));

            if (candidates.Count < 2) return;
            local.Interaction.RescuePickerOpen = true;
            candidates.Sort((first, second) => first.id.CompareTo(second.id));
            if (Interacting || Keyboard.current?.qKey.wasPressedThisFrame != true) return;
            int current = candidates.FindIndex(candidate => candidate.id == rescueTarget);
            int next = candidates[(current + 1) % candidates.Count].id;
            if (PlayerHost) ChooseDiver(peers[1], next);
            else Send(new CoopInput { type = "chooseDiver", rescueTarget = next });
        }

        private void DrawName(Camera view, Diver diver)
        {
            if (diver == local || !diver.Root.activeInHierarchy || diver.Health.IsDead) return;
            Vector3 head = diver.Body.position + Vector3.up * (diver.Motor.IsSwimming ? 1.6f : 2.15f);
            Vector3 screen = view.WorldToScreenPoint(head);
            if (screen.z <= 0 || (head - view.transform.position).sqrMagnitude > 625) return;
            InteractionText.Draw(new Rect(screen.x - 200, Screen.height - screen.y - 30, 400, 30), diver.Nickname);
        }

        private void DrawCrew()
        {
            var view = Camera.main;
            if (view && Event.current.type == EventType.Repaint)
            {
                if (PlayerHost)
                {
                    foreach (var peer in peers.Values) DrawName(view, peer.Diver);
                }
                else foreach (var avatar in avatars.Values) DrawName(view, avatar);
            }
            if (candidates.Count < 2) return;
            float x = Screen.width * .5f - 200;
            InteractionText.Draw(new Rect(x, 90, 400, 30), "[Q]  Next diver");
            for (int i = 0; i < candidates.Count; i++)
            {
                var entry = candidates[i];
                InteractionText.Draw(new Rect(x, 120 + 28*i, 400, 28), (entry.id == rescueTarget ? ">  " : "") + entry.name);
            }
        }

        private void OnGUI()
        {
            if (server || !enabled) return;
            if (panel || local == null || local.Health.IsDead) return;
            DrawCrew();

            if (steam && (steam.Hosting || myId != 0))
            {
                if (DiveAudio.Chat) InteractionText.Draw(new Rect(16, Screen.height - 68, 400, 26), voiceHint ?? "Hold X   Nearby voice", true);
            }
            InteractionText.Draw(new Rect(16, Screen.height - 42, 330, 26),
                local.Profile.GodMode ? "God Mode ON    Ctrl + =" :
                lastFailure != null ? "Esc   Co-op disconnected" : "Esc   Menu", true);
        }

        private void BindPause(VisualElement root)
        {
            pauseRoot = root;
            actions = root.Q("home");
            graphics = root.Q("graphics");
            graphics.Q("username").RemoveFromHierarchy();
            LanternWatchMenu.BindGraphics(graphics);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            devTab = new Button(ShowDevLogin) { text = "Dev" };
            graphics.Q(className: "settings-tabs").Add(devTab);
#endif
            graphics.Q<Button>("graphics-back").clicked += ShowPauseHome;
            sessionInfo = new Label { enableRichText = false };
            sessionInfo.AddToClassList("error");
            actions.parent.Insert(actions.parent.IndexOf(actions), sessionInfo);
            actions.style.marginTop = 12;
        }

        private static Button AddAction(VisualElement parent, string label, Action callback)
        {
            var button = new Button(callback) { text = label, enableRichText = false };
            button.AddToClassList("action");
            parent.Add(button);
            return button;
        }

        private void RefreshSessionInfo()
        {
            if (sessionInfo == null) return;
            displayedCount = peers.Count + avatars.Count;
            if (Connecting && myId == 0)
                sessionInfo.text = status ?? "Joining expedition…";
            else if (steam)
                sessionInfo.text = $"Private Steam lobby   ·   {(steam.Hosting ? peers.Count : avatars.Count + 1)}/{Capacity} divers";
            else if (lanGuest || lan != null)
                sessionInfo.text = $"LAN   ·   {DiveDisplay.SessionCode}   ·   {(lanGuest ? avatars.Count + 1 : peers.Count)}/{Capacity} divers";
            else if (myId != 0)
                sessionInfo.text = $"{serverName}   ·   {avatars.Count + 1}/{Capacity} divers";
            else sessionInfo.text = status ?? "Solo dive";
        }

        private void ShowPauseHome()
        {
            subPage = false;
            actions.Clear();
            actions.RemoveFromClassList("hidden");
            graphics.AddToClassList("hidden");
            RefreshSessionInfo();
            if (Connecting && myId == 0)
            {
                AddAction(actions, "Cancel Connection", () =>
                {
                    Disconnect(steam || betaSession || lanGuest ? null : "Connection canceled.");
                });
            }
            else
            {
                AddAction(actions, "Resume Game", ClosePanel);
                if (steam && steam.Hosting) AddAction(actions, "Invite Friend", ShowFriends);
                if (!steam && lan == null && !lanGuest && myId == 0)
                    AddAction(actions, "Join Private Server", ShowServerForm);
                if (!steam && !betaSession && !lanGuest && myId != 0)
                    AddAction(actions, "Leave Session", () => Disconnect(null));
            }
            AddAction(actions, "Settings", () =>
            {
                subPage = true;
                actions.AddToClassList("hidden");
                graphics.RemoveFromClassList("hidden");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                devTab.style.display = CanManageDive ? DisplayStyle.Flex : DisplayStyle.None;
#endif
            });
            AddAction(actions, "Main Menu", () =>
            {
                if ((steam && steam.Hosting) || lan != null)
                {
                    subPage = true;
                    actions.Clear();
                    sessionInfo.text = "Returning to the main menu ends the dive for everyone.";
                    AddAction(actions, "Close Private Lobby", ReturnToMenu);
                    AddAction(actions, "Back", ShowPauseHome);
                }
                else ReturnToMenu();
            });
        }

        private void ReturnToMenu()
        {
            if (leaving) return;
            leaving = true;
            enabled = false;
            DiveDisplay.SaveSlot = 0;
            DiveDisplay.SessionError = null;
            if (steam) steam.End();
            SceneManager.LoadSceneAsync("LoadingScreen");
        }

        #if UNITY_EDITOR || DEVELOPMENT_BUILD
        private Button devTab;
        private bool CanManageDive => panel && LocalDive;

        private void ShowDevLogin()
        {
            if (!CanManageDive) return;
            graphics.AddToClassList("hidden");
            actions.RemoveFromClassList("hidden");
            actions.Clear();
            sessionInfo.text = "Developer access";
            var pin = new TextField("Code") { isPasswordField = true, maxLength = 32 };
            actions.Add(pin);
            AddAction(actions, "Unlock", () =>
            {
                if (!CanManageDive) return;
                string entered = pin.value;
                pin.value = "";
                try
                {
                    string path = System.IO.Path.Combine(Application.persistentDataPath, "dev-pin.txt");
                    if (string.IsNullOrWhiteSpace(entered) || entered != System.IO.File.ReadAllText(path).Trim())
                    {
                        sessionInfo.text = "Incorrect code";
                        return;
                    }
                }
                catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
                {
                    sessionInfo.text = "No readable dev-pin.txt on this computer";
                    return;
                }
                ShowDevTools();
            });
            AddAction(actions, "Back", ShowPauseHome);
            pin.Focus();
        }

        private void ShowDevTools()
        {
            actions.Clear();
            string BalanceLabel() => $"Developer   ·   Balance ${local.Profile.Balance:N0}";
            sessionInfo.text = BalanceLabel();
            var amount = new TextField("Amount") { value = "1000", maxLength = 7 };
            actions.Add(amount);
            AddAction(actions, "Give Myself Money", () =>
            {
                if (!CanManageDive) return;
                sessionInfo.text = int.TryParse(amount.value, out int cash) && local.Profile.GrantDevCash(cash)
                    ? BalanceLabel() : "Enter an amount from 1 to 1,000,000";
            });
            void Weather(bool start)
            {
                if (!CanManageDive || !OceanRenderer.Active) return;
                OceanRenderer.Active.SetGale(start);
                sessionInfo.text = start ? "Green Gale started" : "Storm ended   ·   Normal cycle resumed";
            }
            AddAction(actions, "Start Storm", () => Weather(true));
            AddAction(actions, "End Storm", () => Weather(false));
            AddAction(actions, "Back", ShowPauseHome);
        }
#endif

        private void ShowServerForm()
        {
            subPage = true;
            actions.Clear();
            sessionInfo.text = "Private server";
            var name = new TextField("Server name") { maxLength = 64, value = serverName };
            var password = new TextField("Join code") { maxLength = 96, isPasswordField = true };
            actions.Add(name);
            actions.Add(password);
            AddAction(actions, "Join Session", () =>
            {
                serverName = name.value;
                code = password.value;
                Connect();
                if (Connecting) ShowPauseHome();
                else sessionInfo.text = status;
            });
            AddAction(actions, "Back", ShowPauseHome);
            name.Focus();
        }

        private void ShowFriends()
        {
            subPage = true;
            actions.Clear();
            var friends = steam.OnlineFriends();
            sessionInfo.text = friends.Count == 0 ? "No other friends online." : "Invite a Steam friend";
            if (steam.OverlayAvailable)
                AddAction(actions, "Steam Overlay", () => steam.OpenInviteOverlay());
            var list = new ScrollView(ScrollViewMode.Vertical);
            list.style.maxHeight = 208;
            actions.Add(list);
            foreach (var friend in friends)
            {
                var row = AddAction(list, friend.Name, () =>
                    sessionInfo.text = steam.Invite(friend.Id) ? $"Invitation sent to {friend.Name}." : "Couldn’t send the invitation.");
                row.style.maxWidth = Length.Percent(100);
                row.style.overflow = Overflow.Hidden;
                row.style.textOverflow = TextOverflow.Ellipsis;
            }
            AddAction(actions, "Refresh Friends", ShowFriends);
            AddAction(actions, "Back", ShowPauseHome);
        }
    }
}
