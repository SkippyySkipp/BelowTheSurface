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
        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
        private static string lastFailure;
        private readonly Dictionary<int, Diver> avatars = new();
        private CoopState world;
        private string serverName, code = "", status;
        [Serializable] private class Host { public string name, address; }
        [Serializable] private class Directory { public Host[] hosts; }
        private Host[] hosts;
        private readonly Queue<CoopInput> unacknowledged = new();
        private readonly List<CoopState> frames = new(12);
        private readonly HashSet<int> present = new();
        private readonly List<int> removed = new();
        private float jitter, sampleStart;
        private int sampleFrames, sampleUpdates, sampleStalls;
        private bool showNetwork;
        private long priorReceived,priorSent;
        private int missingFrames,corrections;
        private string traffic;
        private float protection;
        private string networkText;
        private CoopState renderedWorld;
        private float BufferTarget => Mathf.Clamp(SnapshotInterval * 1.8f + jitter * 2f + protection, .075f, .24f);
        private float playback;
        private float nextBoardRequest;
        private Vector3 stepBack, correction;
        private bool stepped;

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
        private bool subPage, leaving, adminKeyDown;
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
            if (keyboard?.f4Key.wasPressedThisFrame == true && socket != null)
                showNetwork = !showNetwork;
            CheckAdminSession();
            bool held = keyboard?.f3Key.isPressed == true;
            bool shortcut = !adminKeyDown && (held || keyboard?.f3Key.wasPressedThisFrame == true);
            adminKeyDown = held;
            bool escape = keyboard?.escapeKey.wasPressedThisFrame == true;
            PilotKeysAtSea(keyboard);
            if (SoundingKeys(keyboard,escape) || HarborKeys(keyboard,escape)) { }
            else if (devOpen && (shortcut || escape || local.Health.IsDead)) ClosePanel();
            else if (shortcut && (panel || !local.Motor.MenuOpen && !local.Motor.HelmInput)) OpenAdmin();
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
            if (devOpen && Time.unscaledTime >= devDeadline)
            {
                bool waiting = devStats == null;
                ShowPauseHome();
                sessionInfo.text = waiting ? "No admin response from the host." : "Admin panel timed out.";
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
                // A LAN socket is already open during scene setup. Slow loading
                // must not consume the host's response window before join is sent.
                if (lanGuest) connectDeadline = Mathf.Max(connectDeadline, Time.unscaledTime + 10);
                if (steam)
                    Send(new CoopInput { type = "join", version = Version, nickname = steam.DisplayName, joinCode = steam.LobbyId });
                else
                    Send(new CoopInput { type = "join", version = Version, identity = LegacyClientIdentity(), nickname = local.Nickname,
                        joinCode = lanGuest ? DiveDisplay.SessionCode : null });
            }
            // Keep the two most recent world samples when relay packets arrive together.
            // Reliable inventory, actions and other commands are still handled in order.
            CoopState olderSample = null, newestSample = null;
            void QueueWorld(CoopState sample)
            {
                if (sample == null || myId == 0 || !sample.HasValidGeometry()) return;
                if (newestSample == null || sample.time > newestSample.time)
                {
                    olderSample = newestSample;
                    newestSample = sample;
                }
                else if (sample.time < newestSample.time && (olderSample == null || sample.time > olderSample.time))
                    olderSample = sample;
            }
            for (int i = 0; i < 64 && socket != null && socket.Read(out var message); i++)
            {
                if (message=="") continue;
                if (message == null && socket is SteamDiveChannel audio)
                {
                    if (audio.Snapshot != null)
                    {
                        QueueWorld(audio.Snapshot);
                        continue;
                    }
                    if (avatars.TryGetValue(BitConverter.ToInt32(audio.VoiceFrame, 1), out var speaker))
                        Hear(speaker, audio.VoiceFrame);
                    continue;
                }
                try
                {
                    if (message.StartsWith(CoopSocket.WorldPrefix, StringComparison.Ordinal))
                    {
                        byte[] packet = Convert.FromBase64String(message.Substring(CoopSocket.WorldPrefix.Length));
                        QueueWorld(SteamWorld.Decode(packet, packet.Length));
                        continue;
                    }
                    var state = JsonUtility.FromJson<CoopState>(message);
                    if (state?.type == "world") QueueWorld(state);
                    else Receive(state);
                }
                catch (Exception error) when (error is ArgumentException or FormatException or System.IO.IOException)
                { Disconnect("The server sent incompatible game data."); }
            }
            if (socket == null) return;
            if (olderSample != null) ApplyWorld(olderSample);
            if (newestSample != null) ApplyWorld(newestSample);
            if (socket.Finished)
            {
                Disconnect(steam ? socket.Error ?? "The host left the Steam session." :
                    socket.Error ?? (myId == 0 ? "Connection failed. Check the server address, join code, and available slots." :
                    "Disconnected from the game server."));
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
            if (world == null || !placed) return;
            // Drive the hull and everything standing on it from the same buffered instant.
            float delay = world.time - playback;
            // A loss or long frame drains the buffer. Grow quickly, then release headroom slowly.
            float speed = PlayoutRate(delay,Time.unscaledDeltaTime,SnapshotInterval,jitter,ref protection);
            playback = Mathf.Min(world.time, playback + Time.unscaledDeltaTime * speed);
            while (frames.Count > 2 && frames[1].time <= playback) frames.RemoveAt(0);
            var previousWorld = frames[0];
            var frame = frames.Count > 1 ? frames[1] : previousWorld;
            float t = Mathf.InverseLerp(previousWorld.time, frame.time, playback);
            InterpolateHull(primary, previousWorld, frame, t);
            BlendGuardians(previousWorld,frame,t);
            for(int n=1;n<=frame.LastBoat;n++) InterpolateHull(CrewFor(n),previousWorld.Vessel(n),frame.Vessel(n),t);
            // A pilot is seated. Follow every buffered hull pose before a
            // subsequent snapshot can rebase the input predictor's deck frame.
            if (local.Motor.HelmBoat) local.Motor.HoldWheel();
            if (OceanRenderer.Active) OceanRenderer.Active.NetworkTimeOffset = playback - Time.time;
            if (renderedWorld != frame)
            {
                school.ApplyFish(frame.fish);
                school.ReceiveBird(frame.bird);
                school.ApplyDrops(frame.drops, Resolve);
                renderedWorld = frame;
            }
            school.InterpolateFish(previousWorld.fish, frame.fish, t);
            school.InterpolateDrops(previousWorld.drops, frame.drops, t);
            if (frame.dive != null && previousWorld.dive != null)
            {
                var a = previousWorld.dive;
                var b = frame.dive;
                predatorPoint = a.hunter == b.hunter && a.phase != Hunt.Away && (b.shark - a.shark).sqrMagnitude < 25
                    ? Vector3.Lerp(a.shark, b.shark, t) : b.shark;
            }
            UpdateNetworkReadout();
            bool hasInput = !local.Motor.HelmInput && !local.Motor.MenuOpen && !panel && Application.isFocused && !local.Health.IsDead;
            if (hasInput && HookKey) Send(new CoopInput { type = "hook" });
            if (authority)
            {
                steam.PumpLinks(receiveSpeech ??= HearDirect);
                SendOwnedMovement(hasInput);
            }
            else UpdatePredictedMovement(hasInput, keyboard);
            DrawAvatars(frame, previousWorld, t);
        }

        private void UpdatePredictedMovement(bool hasInput, Keyboard keyboard)
        {
            if (!hasInput || !placed || local.Motor.IsSwimming || local.Motor.Climbing) pendingJump = false;
            else if (DiveBindings.Pressed(keyboard,DiveBindings.Binding.Jump)) pendingJump = true;
            if (placed && !local.Health.IsDead && !local.Motor.InGuardianAttack && !local.Motor.Climbing)
            {
                nextInput = Mathf.Max(nextInput, Time.unscaledTime - MovementStep * 2);
                while (Time.unscaledTime >= nextInput)
                {
                    SendMovement(hasInput);
                    nextInput += MovementStep;
                }
            }
            if (stepped && !local.Motor.Climbing)
            {
                correction *= Mathf.Exp(-18f * Time.unscaledDeltaTime);
                float remaining = Mathf.Clamp01((nextInput - Time.unscaledTime) / MovementStep);
                var offset = Vector3.ClampMagnitude(correction + stepBack * remaining, .32f);
                var body = local.Motor.PhysicsPoint;
                local.Visuals.PredictionOffset = DivingBell.Reconcile(body,body+offset,myId)-body;
            }
            else local.Visuals.PredictionOffset = Vector3.zero;
        }

        private void DrawAvatars(CoopState frame, CoopState previousWorld, float t)
        {
            foreach (var pose in frame.divers)
            {
                var avatar = local;
                if (pose.id == myId)
                {
                    ReadGuardianMotion(local.Motor,myId);
                    if(!local.Motor.InGuardianAttack && (authority || !pose.climb || !local.Motor.Climbing))continue;
                }
                else if (!avatars.TryGetValue(pose.id, out avatar)) continue;
                if(avatar!=local)ReadGuardianMotion(avatar.Motor,pose.id);
                DiverPose earlier = pose;
                var earlierWorld = frame;
                if (previousWorld != null)
                    foreach (var old in previousWorld.divers)
                        if (old.id == pose.id && old.Deck == pose.Deck && (old.point - pose.point).sqrMagnitude < 6.25f)
                        {
                            earlier = old;
                            earlierWorld = previousWorld;
                            break;
                        }
                Vector3 target = RenderPoint(pose, frame);
                Vector3 origin = RenderPoint(earlier, earlierWorld);
                if (authority && !avatar.Motor.InGuardianAttack && !avatar.Motor.Climbing && steam.Links.TryGetValue(pose.id, out var link) &&
                    link.view.Sample(pose, CrewFor(pose.Deck).hull, target, out var direct))
                {
                    avatar.Body.SetPositionAndRotation(direct.point, Quaternion.Euler(0, direct.yaw, 0));
                    avatar.Motor.View.localRotation = Quaternion.Euler(direct.pitch, 0, 0);
                    avatar.Motor.SetNetworkState(direct.Has(ClientAuthPlayerController.Swimming),
                        direct.Has(ClientAuthPlayerController.Grounded), direct.move);
                    continue;
                }
                if (!pose.climb && avatar.Motor.Climbing)
                    avatar.Motor.SetReplicaClimb(null, default, 1);
                if (pose.climb)
                    avatar.Motor.SetReplicaClimb(CrewFor(pose.Deck).hull.transform, pose.grip,
                        Mathf.Lerp(earlier.climb ? earlier.climbPhase : 0, pose.climbPhase, t));
                if(avatar==local && avatar.Motor.InGuardianAttack)
                {
                    avatar.Body.position=Vector3.Lerp(origin,target,t);
                    avatar.Visuals.PredictionOffset=Vector3.zero;
                    continue;
                }
                avatar.Body.SetPositionAndRotation(Vector3.Lerp(origin, target, t),
                    Quaternion.Euler(0, Mathf.LerpAngle(earlier.yaw, pose.yaw, t), 0));
                avatar.Motor.View.localRotation = Quaternion.Euler(Mathf.LerpAngle(earlier.pitch, pose.pitch, t), 0, 0);
            }
        }

        internal static float PlayoutRate(float delay,float dt,float interval,float jitter,ref float reserve)
        {
            reserve=Mathf.MoveTowards(reserve,0,dt*.007f);
            if (delay<dt) reserve=Mathf.Max(reserve,interval);
            float target=Mathf.Clamp(interval*1.8f+jitter*2f+reserve,.075f,.24f);
            return Mathf.Clamp(1+(delay-target-interval*.5f)*3f,.82f,1.12f);
        }

        // Count actual playback starvation separately from ping and rendering FPS.
        private void UpdateNetworkReadout()
        {
            sampleFrames++;
            if (playback >= world.time) sampleStalls++;
            float seconds = Time.unscaledTime - sampleStart;
            if (seconds < 1f) return;
            if (socket is SteamDiveChannel channel)
            {
                if(showNetwork) traffic=$"{(channel.ReceivedBytes-priorReceived)/seconds/1000:0.0} KB/s in    " +
                    $"{(channel.SentBytes-priorSent)/seconds/1000:0.0} KB/s out    {channel.SnapshotBytes} B snapshot    " +
                    $"{100f*missingFrames/Mathf.Max(1,missingFrames+sampleUpdates):0.#}% gaps    {corrections/seconds:0.#} corrections/s";
                priorReceived=channel.ReceivedBytes;
                priorSent=channel.SentBytes;
            }
            if (showNetwork)
            {
                int ping = socket is SteamDiveChannel relay ? relay.Ping() : -1;
                networkText = $"{sampleFrames/seconds:0} FPS    " + (ping < 0 ? "" : $"{ping} ms ping    ") +
                    $"{sampleUpdates/seconds:0} updates/s    {jitter*1000:0} ms jitter    " +
                    $"{BufferTarget*1000:0} ms buffer    {100f*sampleStalls/sampleFrames:0.#}% stalled frames";
            }
            sampleStart = Time.unscaledTime;
            sampleFrames = sampleUpdates = sampleStalls = missingFrames = corrections = 0;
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
            var vessel = snapshot.Vessel(pose.Deck);
            var hull = CrewFor(pose.Deck).hull;
            Vector3 deckOffset = Quaternion.Inverse(vessel.boatRotation) * (pose.point - vessel.boatPoint);
            return hull.position + hull.rotation * deckOffset;
        }

        private void SendMovement(bool readKeys)
        {
            var keyboard = readKeys ? Keyboard.current : null;
            var input = new CoopInput { type = "move", sequence = ++sequence, yaw = local.Body.eulerAngles.y, pitch = local.Motor.Pitch,
                holdingMenu=local.Motor.MenuOpen || !readKeys, jump = readKeys && pendingJump };
            if (keyboard != null)
            {
                input.winch = WinchKey;
                input.airlock = Interacting;
                input.releaseCarry = ReleaseKey;
                input.weights = keyboard.shiftKey.isPressed;
                input.rescue = RescueKey;
                input.rescueTarget = rescueTarget;
                Vector2 pace = local.Motor.Pace(DiveBindings.Movement(keyboard),keyboard.shiftKey.isPressed);
                input.x = pace.x;
                input.z = pace.y;
                input.vertical = BoatTestPlayer.SwimAxis(keyboard);
            }
            if (unacknowledged.Count >= 120) unacknowledged.Dequeue();
            unacknowledged.Enqueue(input);
            // Smooth only the player's stride. Hull travel is already interpolated every frame.
            var start = local.Motor.PhysicsPoint;
            stepped = true;
            if (!local.Health.IsDead) Predict(input);
            stepBack = start - local.Body.position;
            if (socket is SteamDiveChannel relay) relay.Send(SteamWorld.Movement(input),false);
            else Send(input);
            pendingJump = false;
        }

        private void Predict(CoopInput input)
        {
            local.Motor.StepNetworkInput(new Vector2(input.x, input.z), input.vertical, input.yaw,
                input.pitch, input.jump, MovementStep, input.weights, input.holdingMenu);
        }

        private static float Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);
        private void Send(CoopInput input) => socket?.Send(JsonUtility.ToJson(input));

        private void Receive(CoopState state)
        {
            if (state == null) return;
            switch (state.type)
            {
                case "tender": ReceiveLaunch(state.feedback); break;
                case "pelican": AcceptPressure(state.feedback); break;
                case "wren": ReceiveWren(state.feedback); break;
                case "harbor": ReadHarbor(state.feedback); break;
                case "skyCourse": ReadAirship(state.feedback); break;
                case "harborNote": HarborNotice(state.feedback); break;
                case "link" when authority && steam && !steam.Hosting:
                    steam.PeerChanged(state.peer, state.seat, state.feedback);
                    break;
                case "boatInvite" when Race: ReceiveBoatInvitation(state); break;
                case "boatNotice" when Race: ReceiveBoatNotice(state.feedback); break;
                case "rejected": Disconnect(state.feedback); break;
                case "joined" when myId == 0 && state.seat >= 0 && state.seat < SessionLimit:
                    JoinCrew(state.seat);
                    ActivateCoop(state.peer);
                    break;
                case "fleet" when myId != 0 && state.boatGear != null:
                    if(state.seat<0 || state.seat>(Race?Capacity-1:0) || state.seat==myCrew)break;
                    EnsureFleet(state.seat,true);
                    CrewFor(state.seat).boat.ReceiveHold(state.boatGear);
                    break;
                case "expedition" when myId!=0 && ExpeditionMode && !steam.Hosting:
                    ReceiveSignal(JsonUtility.FromJson<ExpeditionState>(state.feedback));
                    break;
                case "playhead" when guestScreen && state.guide==chapterIndex && ExpeditionMode && !steam.Hosting:
                    SetPlayhead(state.time,state.seat!=0);
                    break;
                case "mission" when myId!=0 && ExpeditionMode:
                    if(state.feedback?.Length<=150)objective=state.feedback;
                    break;
                case "standings" when myId!=0: ReceiveScores(state.feedback);break;
                case "devReply": ReceiveDev(state); break;
                case "court" when myId != 0: ReceiveCourt(state.court); break;
                case "surveyed" when myId != 0:
                    local.Profile.ConfirmSurvey(state.surveyedKey);
                    break;
                case "sounding" when myId != 0: ReceiveSounding(state.feedback); break;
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
                case "world" when myId != 0 && state.HasValidGeometry(): ApplyWorld(state); break;
                case "guide" when myId != 0:
                    local.Profile.ReceiveReef(state.reefRun,state.reefCount,state.reefBand,state.reefStep);
                    local.Profile.ReceiveGuide(state.guide);
                    break;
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
            local.Profile.GuideReady = false;
            local.Inventory.OnlineCycle = step => Send(new CoopInput { type = "cycle", slot = step });
            local.Inventory.OnlineSelection = slot => Send(new CoopInput { type = "select", slot = slot });
            local.Inventory.OnlineRearrange = (from, to) => Send(new CoopInput
                { type = "swap", slot = from, specimen = to, revision = inventoryRevision });
            local.Inventory.OnlineUse = () => Send(new CoopInput { type = "use" });
            local.Profile.OnlineCargo = (action, index) => Send(new CoopInput { type = action, slot = index,
                quotePlayers = boat.Divers, boatRevision = boat.Storage.revision,
                revision = inventoryRevision, cargoRevision = local.Profile.Cargo.revision });
            local.Profile.RequestUpgrade = () => Send(new CoopInput { type = "backpack", revision = inventoryRevision });
            local.Profile.OnlineGearPurchase = vacuum => Send(new CoopInput
                { type = vacuum ? "vacuum" : "tank", revision = inventoryRevision });
            local.Profile.OnlineKeep = (slot, specimen) => Send(new CoopInput
                { type = "keep", slot = slot, specimen = specimen, revision = inventoryRevision, cargoRevision = local.Profile.Cargo.revision });
            local.Profile.OnlineSell = (slot, specimen, quote) => Send(new CoopInput
                { type = "sell", slot = slot, specimen = specimen, identity=quote, revision = inventoryRevision, cargoRevision = local.Profile.Cargo.revision });
            local.Interaction.OnlineBoard = () =>
            {
                if (Time.unscaledTime < nextBoardRequest) return;
                nextBoardRequest = Time.unscaledTime + .45f;
                if (authority) { if (!local.Motor.Replica) local.Interaction.Climb(); return; }
                Send(new CoopInput { type = "board" });
            };
            local.Interaction.OnlineFood = () => Send(new CoopInput { type = "food", revision = inventoryRevision, slot = local.Inventory.SelectedIndex });
            local.Interaction.OnlineVacuum = () => Send(new CoopInput { type = "takeVacuum" });
            local.Interaction.OnlineSuction = () => Send(new CoopInput { type = "suction", specimen = local.Interaction.AimedTarget, slot = local.Interaction.AimedSpecies });
            local.Interaction.OnlineAction = drop =>
            {

                Send(new CoopInput { type = drop ? "drop" : "interact", specimen = local.Interaction.AimedTarget,
                    slot = drop ? local.Inventory.SelectedIndex : local.Interaction.AimedSpecies });
            };
            school.StartReplica();
            if (socket is SteamDiveChannel relay)
            {
                steam.BeginLinks(id);
                authority = SteamLobbyManager.StartSession(this, relay);
                if (!authority) { Disconnect("Could not connect Steam player synchronization."); return; }
            }
            if (!steam)
            {
                PlayerPrefs.SetString("BelowTheSurface.Coop.ServerName", serverName);
                PlayerPrefs.Save();
            }
            code = "";
            ClosePanel();
        }

        private static void ApplyVessel(Crew crew, VesselState state)
        {
            var boat = crew.boat;
            boat.AnchorDown = BoatPrefab.AnchorsEnabled ? state.anchorDown : 0;
            boat.Bell.Depth = Mathf.Max(Boats.DivingBell.Dock, state.bellDepth);
            boat.Bell.Direction = state.bellDirection;
            boat.Bell.Blocked = state.bellBlocked;
            if (state.lights?.aim?.Length == 4 && state.lights.beam?.Length == 4) boat.Bell.Lights = state.lights;
            boat.Bell.Wreck=state.bellWreck;
            boat.Bell.shallow=state.shallow;
            boat.Bell.Pumping=state.draining;
            boat.Bell.Repairer=state.repairer;
            boat.Bell.RepairWindow=state.repairWindow;
            boat.Bell.Ingress=state.ingress;
            boat.Bell.Progress=state.progress;
            boat.Bell.Lock = state.bellLock;
            boat.Bell.Target = state.bellTarget;
            boat.Bell.Occupants = state.bellOccupants;
            crew.anchorBottom = BoatPrefab.AnchorsEnabled ? state.anchorBottom : Vector3.zero;
            boat.WinchDirection = BoatPrefab.AnchorsEnabled ? state.direction : 0;
            boat.AutoDrop=BoatPrefab.AnchorsEnabled && (state.winchFlags&1)!=0;
            boat.Underway=(state.winchFlags&8)!=0;
            boat.AllAboard=(state.winchFlags&16)!=0;
            boat.Uncrewed=(state.winchFlags&32)!=0;
            boat.Manual=(state.winchFlags&64)!=0;
            boat.Berthing=state.driver==VesselState.Berthing;
            boat.Driver=Mathf.Max(0,state.driver);
            boat.Throttle=state.throttle/127f;
            boat.Rudder=state.rudder/127f;
            boat.Stroke=state.stroke/255f;
            boat.WinchLock=!BoatPrefab.AnchorsEnabled ? null :
                (state.winchFlags&2)!=0?BoatPrefab.SuitLock:(state.winchFlags&4)!=0?BoatPrefab.CrewLock:null;
            crew.target = state.manualTarget;
        }

        private void ApplyWorld(CoopState state)
        {
            if (state.divers == null || state.fish == null || state.drops == null) return;
            if (world != null && state.time <= world.time) return;
            if(state.LastBoat<myCrew || state.LastBoat>(Race?Capacity-1:0))return;
            foreach(var pose in state.divers)
                if(pose.crew<0 || pose.crew>state.LastBoat || pose.id==myId && pose.crew!=myCrew ||
                    pose.visiting && (!Race || pose.Deck==pose.crew || pose.Deck>state.LastBoat || !(pose.onDeck || pose.climb)))return;
            for(int n=1;n<=state.LastBoat;n++)if(state.Vessel(n)==null)return;
            EnsureFleet(state.LastBoat,true);
            for(int n=1;n<=state.LastBoat;n++)
                if(world==null || world.LastBoat<n) InterpolateHull(CrewFor(n),null,state.Vessel(n),1);
            // Include lost frames in the jitter estimate. Never extrapolate beyond the host.
            if (frames.Count == 0 || state.time - playback > .55f)
            {
                frames.Clear();
                jitter = 0;
                playback = state.time - BufferTarget;
                InterpolateHull(primary,null,state,1);
                for(int n=1;n<=state.LastBoat;n++)InterpolateHull(CrewFor(n),null,state.Vessel(n),1);
                sampleStart = Time.unscaledTime;
            }
            else
            {
                float deviation = Mathf.Abs(Time.unscaledTime - lastWorldAt - (state.time-world.time));
                jitter = Mathf.Lerp(jitter, Mathf.Min(.2f, deviation), .1f);
            }
            if (world!=null && world.snapshotId>0 && state.snapshotId>world.snapshotId)
                missingFrames+=state.snapshotId-world.snapshotId-1;
            sampleUpdates++;
            if (frames.Count == 12) frames.RemoveAt(0);
            frames.Add(state);
            bool crewChanged = world?.divers?.Length != state.divers.Length;
            world = state;
            if (crewChanged) PopulationChanged(state.divers.Length);
            ApplyVessel(primary,state);
            for(int n=1;n<=state.LastBoat;n++)ApplyVessel(CrewFor(n),state.Vessel(n));
            for(int i=0;i<=state.LastBoat;i++)
            {
                var vessel=state.Vessel(i);
                // Only the physical fit comes from the expanded-skiff flag.
                FitPassengers(CrewFor(i),(vessel.winchFlags&128)!=0?3:1);
            }
            local.Motor.HelmBoat=myId>0 && (boat.Driver==myId ||
                boat.Berthing && local.Motor.HelmBoat==boat)?boat:null;
            local.Motor.CabinSeat = myId;
            int helpers = 0;
            foreach (var diver in state.divers)
            {
                if (diver.crew != myCrew) continue;
                if (diver.id == rescueTarget) helpers = diver.helpers;
                else if (state.Vessel(myCrew).manualTarget == 0 && diver.ropeSide != 0 && !diver.emergency)
                { rescueTarget = diver.id; helpers = diver.helpers; }
            }
            lastWorldAt = Time.unscaledTime;
            ApplyVoyageClock(OceanRenderer.Active,state,playback,frames.Count==1);
            present.Clear();
            foreach (var pose in state.divers)
            {
                if (pose.id == myId)
                {
                    if (local.Profile.Suit.id != pose.suitId) local.Profile.EquipSuit(pose.suitId);
                    ApplyTool(local,pose);
                    local.Profile.ReceiveOptic(pose.optic, pose.opticOn);
                    local.Profile.VacuumTaken = pose.vacuumTaken;
                    local.Motor.Hooked = pose.hooked;
                    local.Profile.ChamberHose = pose.chamberHose;
                    local.Motor.ChamberLine = pose.chamberLine;
                    local.Motor.ChamberEmergency = pose.hooked && pose.chamberEmergency;
                    local.Motor.Seating = !pose.hooked && pose.chamberEmergency;
                    local.Motor.Carrying = pose.carrying;
                    local.Motor.Carried = pose.carried;
                    local.Motor.HasPanel = pose.hasPanel;
                    local.Motor.DeckWork = pose.work;
                    local.alarm = pose.alarm;
                    local.biteUntil = pose.lunarBite ? Time.time+.18f : 0;
                    local.Motor.SetRescue(boat, pose.ropeSide, pose.helpers, pose.emergency);
                    ApplyContact(local.Motor, state.dive, pose.id);
                    ShowRescue(myId, helpers);
                    if (authority)
                    {
                        ReceiveOwnerState(pose, state);
                        continue;
                    }
                    if (pose.climb)
                    {
                        local.Motor.SetReplicaClimb(CrewFor(pose.Deck).hull.transform, pose.grip, pose.climbPhase);
                        stepped = false;
                        correction = Vector3.zero;
                        unacknowledged.Clear();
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
                    Quaternion facing = local.Motor.PhysicsFacing;
                    float look = placed ? local.Motor.Pitch : pose.pitch;
                    bool warped = !placed || pose.boardingRevision != boardingRevision;
                    boardingRevision = pose.boardingRevision;
                    if (warped || pose.health <= 0 || local.Health.IsDead)
                    {
                        pendingJump = false;
                        unacknowledged.Clear();
                    }
                    while (unacknowledged.Count > 0 && unacknowledged.Peek().sequence <= pose.acknowledged)
                        unacknowledged.Dequeue();
                    // Replay from the same point on the client's hull even while it trails the network pose.
                    Vector3 prior = local.Motor.PhysicsPoint;
                    Vector3 point = RenderPoint(pose, state);
                    if (!warped && pose.health>0 && !local.Health.IsDead && !pose.onDeck)
                        point = DivingBell.Reconcile(prior,point,myId);
                    local.Motor.RestoreMotion(point, pose.velocity, pose.fallSpeed, pose.groundedAge, pose.jumpAge,
                        pose.onDeck ? CrewFor(pose.Deck).hull : null);
                    local.Visuals.ObserveAction(pose.actionSequence, (DiveInteraction.Motion)pose.motion, Resolve(pose.intake),
                        pose.grip, pose.intakeLength, pose.intakeAppearance);
                    local.Motor.SetNetworkState(pose.swimming, pose.grounded, pose.movement);
                    foreach (var command in unacknowledged) Predict(command);
                    Vector3 shift = local.Body.position - prior;
                    if (!warped && shift.sqrMagnitude>.0004f) corrections++;
                    if (warped || shift.sqrMagnitude > 1 || pose.health <= 0)
                    {
                        stepped = false;
                        correction = Vector3.zero;
                    }
                    else
                    {
                        correction = Vector3.ClampMagnitude(correction - shift, .25f);
                    }
                    local.Motor.RestoreLook(warped?Quaternion.Euler(0,pose.yaw,0):facing, warped?pose.pitch:look);
                    if (!placed) nextInput = Time.unscaledTime;
                    placed = true;
                    local.Vitals.ApplyNetworkState(pose.oxygen, pose.depth);
                    local.Health.ApplyNetworkState(pose.health);
                    continue;
                }
                present.Add(pose.id);
                if (!avatars.TryGetValue(pose.id, out var avatar))
                {
                    avatar = SpawnDiver(pose.crew * Seats, false);
                    avatar.Body.SetPositionAndRotation(pose.point, Quaternion.Euler(0, pose.yaw, 0));
                    avatar.Visuals.SetInitialAction(pose.actionSequence);
                    avatars.Add(pose.id, avatar);
                }
                else if (avatar.Profile.Boat != CrewFor(pose.crew).boat)
                {
                    // Rebalancing changes the home rope and hose. A visit only changes the deck frame.
                    avatar.Profile.AssignVessel(CrewFor(pose.crew).boat);
                    BindOtherDeck(avatar);
                }
                var driving=CrewFor(pose.crew).boat;
                avatar.Motor.HelmBoat=driving.Driver==pose.id ||
                    driving.Berthing && avatar.Motor.HelmBoat==driving?driving:null;
                avatar.Vitals.ApplyNetworkState(pose.oxygen, pose.depth);
                avatar.Health.ApplyNetworkState(pose.health);
                avatar.Nickname = pose.nickname;
                if (avatar.Profile.Suit.id!=pose.suitId) avatar.Profile.EquipSuit(pose.suitId);
                ApplyTool(avatar,pose);
                avatar.Profile.ReceiveOptic(pose.optic, pose.opticOn);
                avatar.Visuals.RemoteGear(pose.fins, pose.tanks, pose.drive, pose.sonar,
                    pose.vacuumFinish, pose.ballast, pose.stealth);
                avatar.RemoteLevel = pose.level;
                avatar.Visuals.DisplayHeld(Resolve(pose.heldItem), pose.netLevel, pose.heldLength, pose.heldAppearance);
                avatar.Visuals.SetVisualVelocity(pose.velocity, pose.fallSpeed);
                avatar.Motor.CabinSeat = pose.id;
                avatar.Motor.Hooked = pose.hooked;
                avatar.Profile.ChamberHose = pose.chamberHose;
                avatar.Motor.ChamberLine = pose.chamberLine;
                avatar.Motor.ChamberEmergency = pose.hooked && pose.chamberEmergency;
                avatar.Motor.Seating = !pose.hooked && pose.chamberEmergency;
                avatar.Motor.Carrying = pose.carrying;
                avatar.Motor.Carried = pose.carried;
                avatar.Motor.HasPanel = pose.hasPanel;
                avatar.Motor.DeckWork = pose.work;
                avatar.Motor.SetRescue(avatar.Profile.Boat, pose.ropeSide, pose.helpers, pose.emergency);
                ApplyContact(avatar.Motor, state.dive, pose.id);
                avatar.Visuals.NetworkVacuum = pose.vacuum;
                avatar.Visuals.NetworkAttractor = pose.activeAttractor;
                avatar.Visuals.NetworkVacuumSpeed = pose.vacuumSpeed;
                avatar.Visuals.ObserveAction(pose.actionSequence, (DiveInteraction.Motion)pose.motion, Resolve(pose.intake),
                    pose.grip, pose.intakeLength, pose.intakeAppearance);
                avatar.Motor.SetNetworkState(pose.swimming, pose.grounded, pose.movement);
            }
            removed.Clear();
            foreach (var avatar in avatars)
                if (!present.Contains(avatar.Key)) { avatar.Value.Speech?.Release(); Destroy(avatar.Value.Root); removed.Add(avatar.Key); }
            foreach (int id in removed) avatars.Remove(id);
        }

        private void ApplyInventory(CoopState state)
        {
            if (state.slots == null || (initialInventory && state.revision < inventoryRevision)) return;
            var journal = state.ReadJournal();
            if (journal == null) return;
            // Initial sync restores an existing ledger. Only a new personal
            // payout on a later inventory revision can earn a Keelmark.
            bool questPaid=initialInventory && world!=null && state.revision>inventoryRevision &&
                state.expedition.voyages==local.Profile.Expedition.voyages+1;
            var slots = new List<InventorySlot>();
            foreach (var slot in state.slots)
                slots.Add(new InventorySlot(Resolve(slot.item), slot.count, slot.catches ?? Array.Empty<FishCatch>()));
            local.Profile.StoryRewards=state.storyRewards;
            local.Profile.SetPackLevel(state.packLevel);
            local.Profile.SetFins(state.finLevel);
            local.Profile.SetExpedition(state.expedition);
            local.Profile.SetTools(state.netLevel, state.weightLevel);
            local.Profile.SetOptics(state.lampLevel, state.visionLevel, state.optic, state.opticOn);
            local.Profile.SetDiveOptions(state.silentLevel, state.rescueDisabled, state.levelOffset, state.chamberRescue);
            bool admin = steam && SignedInAdmin;
            local.Motor.DevSwimStep = admin ? Mathf.Clamp(state.devSwimStep, -3, 8) : 0;
            local.Vitals.UnlimitedOxygen = admin && state.devAir;
            if (local.Profile.GodMode != (admin && state.devGod))
                local.Profile.SetGodMode(admin && state.devGod);
            local.Profile.SetAttractor(state.attractorLevel);
            local.Profile.SetFoodPack(state.foodPack);
            local.Profile.SetBaitSpeed(state.baitSpeed);
            local.Profile.GearAvailable = state.supportsGear;
            local.Profile.EquipSuit(state.suitId);
            local.Profile.SetGear(state.tankLevel, state.hasVacuum);
            local.Inventory.ApplyNetworkSlots(slots, state.selected);
            local.Inventory.ReconcileWeapons(local.Profile.Expedition.knife,local.Profile.Expedition.spear,local.Profile.Expedition.scooter);
            local.Inventory.ReconcileKits(local.Profile);
            local.Profile.CatchPoint = state.catchPoint;
            local.Profile.ApplyNetworkState(state.balance, journal, Resolve, initialInventory, state.catchPoints);
            local.Profile.ReceiveSurveys(state.surveys);
            local.Profile.ReceiveGiants(state.giants);
            local.Profile.ReceiveRelics(state.relics);
            inventoryRevision = state.revision;
            initialInventory = true;
            if(questPaid)local.Profile.QuestKeelmark();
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

        private void ClosePanel()
        {
            CloseDev();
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
            StopAuthority();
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
                    if (pair.Value.Seat / Seats == myCrew && pair.Value.CanRescue()) candidates.Add((pair.Key, pair.Value.Diver.Nickname));
            }
            else if (world?.divers != null)
                foreach (var pose in world.divers)
                    if (pose.crew == myCrew && pose.eligible) candidates.Add((pose.id, pose.nickname));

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
            if (HideOpponent(diver) || diver == impersonated || diver == local || !diver.Root.activeInHierarchy || diver.Health.IsDead) return;
            Vector3 head = diver.Body.position + Vector3.up * (diver.Motor.IsSwimming ? 1.6f : 2.15f);
            Vector3 screen = view.WorldToScreenPoint(head);
            if (screen.z <= 0 || (head - view.transform.position).sqrMagnitude > 625) return;
            InteractionText.Draw(new Rect(screen.x - 200, Screen.height - screen.y - 30, 400, 30), diver.Health.Critical ? "+  INJURED   "+diver.Nickname : diver.Nickname);
        }

        private void DrawVessels(Camera view)
        {
            for(int n=0;n<=LastBoat;n++)
            {
                var vessel=CrewFor(n).boat;
                Vector3 point=vessel.transform.position+Vector3.up*5;
                float distance=(view.transform.position-point).sqrMagnitude;
                if(distance<100 || distance>22500)continue;
                Vector3 pixel=view.WorldToScreenPoint(point);
                if(pixel.z<=0 || pixel.x<0 || pixel.x>Screen.width || pixel.y<0 || pixel.y>Screen.height) continue;
                string label=BoatPrefab.HullName(vessel.HullTier);
                if(Race)
                {
                    string owner=null;
                    if(PlayerHost)
                    {
                        foreach(var p in peers.Values)if(p.Seat==n){owner=p.Diver.Nickname;break;}
                    }
                    else if(world?.divers!=null)
                        foreach(var p in world.divers)if(p.crew==n){owner=p.nickname;break;}
                    if(owner==null)continue;
                    label=owner+"  ·  "+label;
                }
                InteractionText.Draw(new Rect(pixel.x-220,Screen.height-pixel.y-30,440,30),
                    n==myCrew?"Your boat  ·  "+label:label);
            }
        }

        private void DrawCrew()
        {
            var view = Camera.main;
            if (view && Event.current.type == EventType.Repaint && local.Inventory.HUD?.ViewingStandings != true)
            {
                if (PlayerHost)
                {
                    foreach (var peer in peers.Values) DrawName(view, peer.Diver);
                }
                else foreach (var avatar in avatars.Values) DrawName(view, avatar);
                if(steam)DrawVessels(view);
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
            if(stage!=null){ShowSignal();return;}
            if(SoundingsChartOpen)return;
            if (panel || piloting || local == null || local.Health.IsDead || local.Motor.HelmInput) return;

            if(ledgerOpen)return;
            DrawHarbor();
            DrawFinder();
            DrawTracing();
            DrawCrew();
            if(ExpeditionMode)ShowStory();
            DrawImpostor();
            if (showNetwork && socket != null && networkText != null)
            {
                InteractionText.Draw(new Rect(16, Screen.height - 128, 960, 26), networkText, true);
                if(traffic!=null) InteractionText.Draw(new Rect(16, Screen.height - 99, 960, 26), traffic, true);
            }

            if (steam && (steam.Hosting || myId != 0))
            {
                if (DiveAudio.Chat) InteractionText.Draw(new Rect(16, Screen.height - 68, 400, 26), voiceHint ?? "Hold X to talk to nearby players", true);
            }
            InteractionText.Draw(new Rect(16, Screen.height - 42, 330, 26),
                local.Profile.GodMode ? "God Mode ON    F3" :
                lastFailure != null ? "Esc   Co-op disconnected" : "Esc   Menu"+ChartShortcut, true);
        }

        private void BindPause(VisualElement root)
        {
            pauseRoot = root;
            actions = root.Q("home");
            graphics = root.Q("graphics");
            graphics.Q("username").RemoveFromHierarchy();
            LanternWatchMenu.BindGraphics(graphics);
            FirstDive.BindSettings(graphics,local.Profile);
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
                sessionInfo.text = status ?? "Joining game…";
            else if (steam)
                sessionInfo.text = $"Private Steam lobby   ·   {(steam.Hosting ? peers.Count : avatars.Count + 1)}/{SessionLimit} divers";
            else if (lanGuest || lan != null)
                sessionInfo.text = $"LAN   ·   {DiveDisplay.SessionCode}   ·   {(lanGuest ? avatars.Count + 1 : peers.Count)}/{SessionLimit} divers";
            else if (myId != 0)
                sessionInfo.text = $"{serverName}   ·   {avatars.Count + 1}/{SessionLimit} divers";
            else sessionInfo.text = status ?? "Solo dive";
            if (secondary != null && (myId != 0 || PlayerHost))
                sessionInfo.text += $"   ·   Boat {myCrew+1}";
        }

        private void ShowPauseHome()
        {
            CloseDev();
            subPage = boatInvitationPage = false;
            actions.Clear();
            actions.RemoveFromClassList("hidden");
            graphics.AddToClassList("hidden");
            pauseRoot.Q("shade").style.width=StyleKeyword.Null;
            actions.parent.style.display = DisplayStyle.Flex;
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
                if (steam && steam.HasLobby) AddAction(actions, "Invite Steam Friend", ShowFriends);
                if (Race && (PlayerHost || myId != 0)) AddAction(actions,
                    HasBoatInvitation ? "Boat Invitations • NEW" : "Boat Invitations", ShowBoatInvitations);
                if (!steam && lan == null && !lanGuest && myId == 0)
                    AddAction(actions, "Join Private Server", ShowServerForm);
                if (!steam && !betaSession && !lanGuest && myId != 0)
                    AddAction(actions, "Leave Game", () => Disconnect(null));
            }
            AddAction(actions, "Settings", () =>
            {
                subPage = true;
                actions.AddToClassList("hidden");
                graphics.RemoveFromClassList("hidden");
                pauseRoot.Q("shade").style.width=Length.Percent(100);
                actions.parent.style.display = DisplayStyle.None;
            });
            AddAction(actions, "Main Menu", () =>
            {
                if ((steam && steam.Hosting) || lan != null)
                {
                    subPage = true;
                    actions.Clear();
                    sessionInfo.text = "If you leave, the dive ends for everyone.";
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
            SaveRace();
            DiveDisplay.SaveSlot = 0;
            DiveDisplay.SessionError = null;
            StopAuthority();
            if (steam) steam.End();
            SceneManager.LoadSceneAsync("LoadingScreen");
        }


        private void ShowServerForm()
        {
            subPage = true;
            actions.Clear();
            sessionInfo.text = "Private server";
            var name = new TextField("Server name") { maxLength = 64, value = serverName };
            var password = new TextField("Join code") { maxLength = 96, isPasswordField = true };
            actions.Add(name);
            actions.Add(password);
            AddAction(actions, "Join Game", () =>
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
            sessionInfo.text = friends.Count == 0 ? "No other friends online." : "Invite a Steam friend to this game";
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
