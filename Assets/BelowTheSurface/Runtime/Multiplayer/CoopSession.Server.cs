using System;
using System.Collections.Generic;
using System.Linq;
using Station = BelowTheSurface.Inventory.FishingProfile.Station;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private sealed class Peer
        {
            public Diver Diver;
            public int Seat, Revision, SentRevision = -1;
            public int SurveyPass;
            public readonly HashSet<string> SentSurveys = new();
            public readonly List<Vector3> CatchPoints = new(4);
            public float DevUntil, NextDevAction;
            public string Identity;
            public int SentCargo = -1, SentBoatGear = -1, PullTarget;
            public float RescueUntil, WinchUntil, NextFoodRequest, NextDiveAction;
            public bool FinishedStroke, Arrived, ReleaseRequired;
            public bool CanRescue()
            {
                var motor = Diver.Motor;
                if (!motor.Hooked || !motor.IsSwimming || Diver.Health.IsDead || motor.Climbing)
                {
                    Arrived = false;
                    return false;
                }
                if (!Diver.Vitals.HeadUnderwater && Diver.Interaction.CanBoard()) Arrived = true;
                // Avoid restarting the pull when a passing wave covers the diver.
                else if (Diver.Vitals.DepthMeters > 1.5f ||
                    (motor.transform.position - Diver.Profile.Boat.transform.position).sqrMagnitude > 25f)
                    Arrived = false;
                return !Arrived;
            }
            public bool Signalling => Time.unscaledTime < RescueUntil && !Diver.Health.IsDead && !Diver.Motor.Climbing;
            public int Acknowledged;
            public float MovementCredit = MovementStep * 2, LastMoveAt;
        }

        // Manual helpers share one target. Each equipped emergency line can run independently.
        private int rescueTarget;
        private void ChooseDiver(Peer operatorPeer, int requested)
        {
            if (operatorPeer.Diver.Profile.Focus != Station.Rope || operatorPeer.Diver.Health.IsDead ||
                !peers.TryGetValue(requested, out var next) || !next.CanRescue()) return;
            if (peers.TryGetValue(rescueTarget, out var current) && current.Diver.Motor.Helpers > 0) return;
            rescueTarget = requested;
        }
        private void UpdateRescue()
        {
            if (!server && peers.TryGetValue(1, out var host))
            {
                host.RescueUntil = RescueKey ? Time.unscaledTime + .25f : 0;
                if (!Interacting) host.ReleaseRequired = false;
                host.PullTarget = rescueTarget;
                host.WinchUntil = WinchKey ? Time.unscaledTime + .2f : 0;
                if (HookKey) ToggleHook(host);
            }
            if (boat.HasCrownfin)
            {
                bool occupied = false;
                foreach (var peer in peers.Values)
                    if (!peer.Diver.Health.IsDead && boat.Bell.Near(boat, peer.Diver.Motor.transform.position))
                    {
                        occupied = true;
                        break;
                    }
                boat.Bell.Tick(boat, occupied);
            }
            UpdateWinch();
            if (!peers.TryGetValue(rescueTarget, out var target) || !target.CanRescue())
            {
                // A held key must never transfer the winch to the next swimmer.
                if (rescueTarget != 0)
                    foreach (var helper in peers.Values)
                        if (helper.Signalling && helper.PullTarget == rescueTarget) helper.ReleaseRequired = true;
                rescueTarget = 0;
                foreach (var pair in peers)
                    if (pair.Value.CanRescue())
                    {
                        rescueTarget = pair.Key;
                        target = pair.Value;
                        break;
                    }
            }
            int helpers = 0;
            foreach (var peer in peers.Values)
                if (rescueTarget != 0 && !peer.ReleaseRequired && peer.Signalling && peer.PullTarget == rescueTarget &&
                    peer.Diver.Motor.DeckWork == 0 && peer.Diver.Profile.Focus == Station.Rope)
                {
                    peer.Diver.Motor.DeckWork = 2;
                    helpers++;
                }
            foreach (var pair in peers)
            {
                var diver = pair.Value.Diver;
                var motor = diver.Motor;
                bool manual = pair.Key == rescueTarget;
                int side = motor.RopeSide != 0 ? motor.RopeSide : hull.transform.InverseTransformPoint(motor.transform.position).x < 0 ? -1 : 1;
                bool automatic = boat.HasCrownfin && diver.Profile.AutoRescue && pair.Value.CanRescue() &&
                    motor.NeedsRescue(boat, diver.Vitals, side);
                if ((automatic || manual && helpers > 0) && dive.phase == Hunt.Hold && dive.target == pair.Key)
                    Retreat(-dive.direction);
                motor.SetRescue(boat, manual || automatic ? side : 0, manual ? helpers : 0, automatic);
            }
            if (!server) ShowRescue(1, helpers);
        }

        private bool BowInput => Application.isFocused && !panel && !local.Motor.MenuOpen && !local.Inventory.IsOpen && !local.Health.IsDead;
        private bool Interacting => BowInput && UnityEngine.InputSystem.Keyboard.current?.eKey.isPressed == true;
        private bool RescueKey => rescueTarget != 0 && Interacting && local.Profile.Focus == Station.Rope;
        private bool WinchKey => Interacting && local.Profile.Focus == Station.Anchor;
        private bool HookKey => BowInput &&
            UnityEngine.InputSystem.Keyboard.current?.tKey.wasPressedThisFrame == true && local.Profile.Focus == Station.Rope;

        private void ToggleHook(Peer peer)
        {
            var motor = peer.Diver.Motor;
            if (peer.Diver.Profile.Focus == Station.Rope && !peer.Diver.Health.IsDead) motor.Hooked = !motor.Hooked;
        }

        private void UpdateWinch()
        {
            int hands = 0;
            foreach (var peer in peers.Values)
            {
                var motor = peer.Diver.Motor;
                motor.DeckWork = 0;
                if (peer.Diver.Health.IsDead) motor.Hooked = false;
                if (boat.Bell.Out || peer.WinchUntil <= Time.unscaledTime || peer.Diver.Health.IsDead || peer.Diver.Profile.Focus != Station.Anchor)
                {
                    peer.FinishedStroke = false;
                    continue;
                }
                if (peer.FinishedStroke) continue;
                if (boat.WinchDirection == 0) boat.WinchDirection = boat.AnchorDown >= 1 ? -1 : 1;
                motor.DeckWork = boat.WinchDirection;
                hands++;
            }
            if (hands == 0) return;
            bool drop = boat.WinchDirection > 0;
            float speed = Boats.BoatPrefab.Factor(boat.Level(drop ? 4 : 5)) * (1 + .5f * (hands - 1));
            boat.AnchorDown = Mathf.MoveTowards(boat.AnchorDown, drop ? 1 : 0,
                Time.deltaTime * speed / (drop ? boat.dropSeconds : boat.reelSeconds));
            if (boat.AnchorDown != (drop ? 1 : 0)) return;
            anchorBottom = drop ? Boats.AnchorRope.Landing(boat) : Vector3.zero;
            boat.WinchDirection = 0;
            foreach (var peer in peers.Values)
                if (peer.Diver.Motor.DeckWork != 0) peer.FinishedStroke = true;
        }

        private void ShowRescue(int id, int helpers)
        {
            var m = local.Motor;
            string hint = null;
            if (m.EmergencyPull && !local.Interaction.CanBoard()) hint = "Low oxygen   ·   Emergency rescue";
            else if (id == rescueTarget && helpers > 0 && !local.Interaction.CanBoard()) hint = $"Being pulled aboard   {helpers}/3";
            else if (local.Profile.Focus == Station.Rope)
                {
                string clip = m.Hooked ? "[T] Unclip rope" : "[T] Clip on rope";
                hint = rescueTarget == 0 ? clip : $"[Hold E] Pull {SelectedName()}" +
                    (candidates.Count > 1 ? "\n[Q] Next Diver" : string.Empty) + $"\n{clip}";
            }
            else if (local.Profile.Focus == Station.Anchor)
                hint = boat.Bell.Out ? "Raise the diving bell first" : boat.AnchorDown >= 1 || boat.WinchDirection < 0 ? "Hold E to raise anchor" : "Hold E to drop anchor";
            else if (m.OnDeck && rescueTarget != 0 && local.Profile.Focus == Station.None) hint = "Rescue available at the starboard winch";
            local.Interaction.RescueHint = hint;
        }

        private readonly Dictionary<int, Peer> peers = new();
        private readonly List<Transform> observers = new(Capacity);
        private float nextSnapshot;
        private readonly List<int> departed=new();
        private void UpdateLanHost()
        {
            try { lan.Poll(Time.unscaledTime); }
            catch(System.Net.Sockets.SocketException e) {
                Player.DiveDisplay.SessionError="Local network disconnected: "+e.Message;
                enabled=false;
                UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("LoadingScreen");
                return;
            }
            UpdatePlayerHost(lan.Guests, lan.ConnectedAt, lan.Code);
        }

        private void UpdatePlayerHost<T>(Dictionary<int, T> guests, Dictionary<int, float> connectedAt, string joinCode)
            where T : class, IDiveChannel
        {
            foreach(var pair in guests)
            {
                int id=pair.Key;
                var channel=pair.Value;
                for(int n=0;n<64 && channel.Read(out string raw);n++) {
                    try {
                        if (raw == null && channel is SteamDiveChannel audio)
                        {
                            RelayVoice(id, audio.VoiceFrame);
                            continue;
                        }
                        var input=JsonUtility.FromJson<CoopInput>(raw);
                        if(!peers.ContainsKey(id) && input?.joinCode != joinCode) { channel.Dispose(); break; }
                        string identity = channel is SteamDiveChannel relay ? "steam." + relay.Remote : null;
                        HandleInput(id, input, identity);
                    } catch(ArgumentException) {channel.Dispose();break;}
                }
                if(channel.Finished || (!peers.ContainsKey(id) && Time.unscaledTime-connectedAt[id]>30))
                    departed.Add(id);
            }
            foreach(int id in departed) {
                RemovePeer(id); guests[id].Dispose(); guests.Remove(id); connectedAt.Remove(id);
            }
            departed.Clear();
            if(peers.Count<2 || Time.unscaledTime<nextSnapshot) return;
            // Preserve cadence on variable frame rates without sending catch-up bursts.
            nextSnapshot = Mathf.Max(nextSnapshot + SnapshotInterval, Time.unscaledTime + SnapshotInterval * .5f);
            PublishWorld();
            foreach(var pair in peers) if(pair.Key!=1) {
                var diver=pair.Value.Diver;
                diver.Visuals.DisplayHeld(diver.Inventory.SelectedSlot?.Item, diver.Profile.NetLevel);
                diver.Visuals.NetworkVacuum=diver.Profile.VacuumInHand;
                PublishInventory(pair.Key,pair.Value);
            }
        }

        private void StartServer()
        {
            Application.targetFrameRate = 30;
            local.Root.SetActive(false);
            school.OnlineObservers = observers;
            string endpoint = Environment.GetEnvironmentVariable("COOP_ENGINE_URL") ?? "ws://127.0.0.1:10001/engine";
            socket = new CoopSocket(new Uri(endpoint));
        }

        private void UpdateServer()
        {
            if (socket.Finished)
            {
                Debug.LogError($"Co-op gateway disconnected. {socket.Error}");
                Application.Quit(1);
                enabled = false;
                return;
            }
            for (int i = 0; i < 64 && socket.Read(out var raw); i++)
            {
                try
                {
                    var envelope = JsonUtility.FromJson<CoopEnvelope>(raw);
                    if (envelope == null || envelope.peer <= 0) continue;
                    if (envelope.left) RemovePeer(envelope.peer);
                    else HandleInput(envelope.peer, JsonUtility.FromJson<CoopInput>(envelope.message));
                }
                catch (ArgumentException) { }
            }
            if (peers.Count == 0 || Time.unscaledTime < nextSnapshot) return;
            nextSnapshot = Time.unscaledTime + SnapshotInterval;
            PublishWorld();
            foreach (var pair in peers) PublishInventory(pair.Key, pair.Value);
        }

        private void HandleInput(int id, CoopInput input, string authenticatedIdentity = null)
        {
            if (input == null) return;
            if (!peers.TryGetValue(id, out var peer))
            {
                if (input.type == "join") AddPeer(id, input, authenticatedIdentity);
                return;
            }
            var diver = peer.Diver;
            if (input.type?.StartsWith("dev.", StringComparison.Ordinal) == true)
            {
                HandleDev(id, peer, input);
                return;
            }
            if (diver.Health.IsDead) return;
            switch (input.type)
            {
                case "dive":
                    if (Time.unscaledTime >= peer.NextDiveAction)
                    {
                        peer.NextDiveAction = Time.unscaledTime + (input.slot == EscapeHold ? .11f : .25f);
                        TryDiveAction(id, peer.Diver, input.slot);
                    }
                    break;
                case "chooseDiver": ChooseDiver(peer, input.rescueTarget); break;
                case "move":
                    if (input.sequence > peer.Acknowledged && float.IsFinite(input.x) && float.IsFinite(input.z) && float.IsFinite(input.vertical) &&
                        float.IsFinite(input.yaw) && float.IsFinite(input.pitch))
                    {
                        // Only server elapsed time grants simulation steps, regardless of packet rate.
                        float now = Time.unscaledTime;
                        peer.MovementCredit = Mathf.Min(.18f, peer.MovementCredit + now - peer.LastMoveAt);
                        peer.LastMoveAt = now;
                        peer.Acknowledged = input.sequence;
                        if (peer.MovementCredit < MovementStep) break;
                        peer.MovementCredit -= MovementStep;
                        peer.RescueUntil = input.rescue ? now + .45f : 0;
                        peer.PullTarget = input.rescueTarget;
                        if (!input.rescue) peer.ReleaseRequired = false;
                        peer.WinchUntil = input.winch ? now + .45f : 0;
                        diver.Motor.StepNetworkInput(new Vector2(Mathf.Clamp(input.x, -1, 1), Mathf.Clamp(input.z, -1, 1)),
                            input.vertical, input.yaw % 360, input.pitch, input.jump, MovementStep, input.weights);
                    }
                    break;
                case "board":
                    diver.Interaction.Climb();
                    diver.Motor.HoldClimb(false);
                    break;
                case "holding": diver.Motor.HoldClimb(false); break;
                case "finishBoard": diver.Motor.HoldClimb(true); break;
                case "releaseBoard": diver.Motor.DropFromRail(); break;
                case "powerOptic":
                case "deckLight":
                case "floodlight":
                    diver.Profile.CargoAction(input.type, input.slot);
                    break;
                case "takeVacuum": diver.Interaction.ToggleVacuum(); break;
                case "hook": ToggleHook(peer); break;
                case "select": diver.Inventory.ToggleSlot(input.slot); break;
                case "swap":
                    if (input.revision == peer.Revision) diver.Inventory.SwapSlots(input.slot, input.specimen);
                    break;
                case "deposit":
                case "withdraw":
                case "suit":
                case "buyFood":
                case "sonar":
                case "drive":
                case "recovery":
                case "fins":
                case "net":
                case "weights":
                case "buyOptic":
                case "equipOptic":
                case "bellBuy":
                case "bellMove":
                case "refrigerate":
                case "silentFins":
                case "autoRescue":
                case "attractor":
                case "hullStorage":
                case "hull":
                case "pump":
                    if (input.revision != peer.Revision || input.cargoRevision != diver.Profile.Cargo.revision ||
                        !diver.Profile.CargoAction(input.type, input.slot))
                        SendTo(id, new CoopState { type = "purchase_feedback", feedback = "Check capacity, balance or changed stock." });
                    break;
                case "backpack":
                case "tank":
                case "vacuum":
                    if (input.revision != peer.Revision) break;
                    bool purchased = input.type == "backpack" ? diver.Profile.BuyBackpack() :
                        diver.Profile.BuyGear(input.type == "vacuum");
                    if (!purchased) SendTo(id, new CoopState
                        { type = "purchase_feedback", feedback = "Purchase unavailable. Check your balance and upgrade level." });
                    break;
                case "use": diver.Inventory.UseSelectedItem(); break;
                case "food":
                    if (input.revision != peer.Revision || input.slot != diver.Inventory.SelectedIndex ||
                        Time.unscaledTime < peer.NextFoodRequest) break;
                    peer.NextFoodRequest = Time.unscaledTime + .5f;
                    string result = diver.Interaction.Feed();
                    if (result != null) SendTo(id, new CoopState { type = "feedback", feedback = result });
                    break;
                case "interact":
                case "drop":
                    string feedback = diver.Interaction.ExecuteNetworkAction(input.type == "drop");
                    if (feedback != null) SendTo(id, new CoopState { type = "feedback", feedback = feedback });
                    break;
                case "sell":
                    if (input.revision != peer.Revision) break;
                    if (input.slot == -1 && input.cargoRevision == diver.Profile.Cargo.revision) diver.Profile.Sell();
                    else if (input.slot >= 0 && input.slot < diver.Inventory.Slots.Count)
                        diver.Profile.Sell(diver.Inventory.Slots[input.slot], input.specimen);
                    break;
            }
        }

        private void AddPeer(int id, CoopInput input, string authenticatedIdentity)
        {
            string key = authenticatedIdentity;
            if (key == null && Guid.TryParseExact(input.identity, "N", out var identity) && identity != Guid.Empty)
                key = identity.ToString("N");
            if (input.version != Version || key == null)
            {
                SendTo(id, new CoopState { type = "rejected", feedback = "This client is incompatible with the server." });
                return;
            }
            if (peers.Count >= Capacity || peers.Values.Any(p => p.Identity == key))
            {
                SendTo(id, new CoopState { type = "rejected", feedback = "This player is already connected or the session is full." });
                return;
            }
            int seat = Enumerable.Range(0, Capacity).First(index => !peers.Values.Any(p => p.Seat == index));
            var diver = SpawnDiver(seat, true);
            string baseName = SteamDiveLobby.CleanName(input.nickname);
            diver.Nickname = baseName;
            for (int suffix = 2; peers.Values.Any(p => p.Diver.Nickname == diver.Nickname); suffix++)
                diver.Nickname = baseName + " " + suffix;
            diver.Profile.Load("coop." + key);
            if(PlayerHost) RestoreInventory(diver,InventoryKey+"."+key);
            var peer = new Peer { Diver = diver, Seat = seat, Identity = key, LastMoveAt = Time.unscaledTime };
            diver.Inventory.Changed += () => peer.Revision++;
            diver.Profile.Sold += () => peer.Revision++;
            diver.Profile.XpEarned += _ => peer.CatchPoints.Add(diver.Profile.CatchPoint);
            peers.Add(id, peer);
            observers.Add(diver.Motor.View);
            SendTo(id, new CoopState { type = "joined", peer = id });
            PublishInventory(id, peer);
        }

        private void RemovePeer(int id)
        {
            if (dive.phase == Hunt.Hold && dive.target == id) Retreat(-dive.direction);
            if (!peers.Remove(id, out var peer)) return;
            peer.Diver.Speech?.Release();
            observers.Remove(peer.Diver.Motor.View);
            peer.Diver.Root.SetActive(false);
            Destroy(peer.Diver.Root);
        }

        private void PublishWorld()
        {
            var ocean = Ocean.OceanRenderer.Active;
            var state = new CoopState { type = "world", time = Time.time, boatPoint = hull.position, boatRotation = hull.rotation,
                solarFrozen = ocean && ocean.SolarFrozen, solarOffset = ocean ? ocean.SolarOffset : 0,
                stormStrength = ocean ? ocean.StormStrength : 1,
                floorSeed = Ocean.OceanRenderer.Active ? Ocean.OceanRenderer.Active.FloorSeed : 0,
                weatherStart = Ocean.OceanRenderer.Active ? Ocean.OceanRenderer.Active.WeatherStart : 0,
                manualTarget = rescueTarget,
                bellDepth = boat.Bell.Depth, bellDirection = boat.Bell.Direction, bellBlocked = boat.Bell.Blocked,
                anchorDown = boat.AnchorDown, anchorBottom = anchorBottom, direction = boat.WinchDirection,
                dive = dive, fish = school.CaptureFish(), drops = school.CaptureDrops(), divers = new DiverPose[peers.Count] };
            int index = 0;
            foreach (var pair in peers)
            {
                var diver = pair.Value.Diver;
                state.divers[index++] = new DiverPose { id = pair.Key, point = diver.Body.position, yaw = diver.Body.eulerAngles.y,
                    boardingRevision = diver.Motor.BoardingRevision, acknowledged = pair.Value.Acknowledged, velocity = diver.Motor.Velocity, fallSpeed = diver.Motor.FallSpeed,
                    groundedAge = diver.Motor.GroundedAge, jumpAge = diver.Motor.JumpAge,
                    netLevel = diver.Profile.NetLevel, fins = diver.Profile.FinLevel, tanks = diver.Profile.TankLevel,
                    drive = diver.Profile.Expedition.drive, sonar = diver.Profile.Expedition.sonar,
                    vacuumFinish = diver.Profile.VacuumFinish, ballast = diver.Profile.ActiveWeights, stealth = diver.Profile.ActiveSilent,
                    heldItem = diver.Inventory.SelectedSlot is { IsEmpty: false } held ? held.Item.ItemId : null,
                    eligible = pair.Value.CanRescue(), vacuumSpeed = diver.Profile.VacuumSpeed, work = diver.Motor.DeckWork, hooked = diver.Motor.Hooked,
                    helpers = diver.Motor.Helpers, ropeSide = diver.Motor.RopeSide, emergency = diver.Motor.EmergencyPull,
                    intake = diver.Interaction.LastMotion is Player.DiveInteraction.Motion.Vacuum or Player.DiveInteraction.Motion.Treat
                        or Player.DiveInteraction.Motion.Grab or Player.DiveInteraction.Motion.Cast ? diver.Interaction.Intake?.ItemId : null,
                    onDeck = diver.Motor.OnDeck, vacuum = diver.Profile.VacuumInHand, vacuumTaken = diver.Profile.VacuumTaken,
                    actionSequence = diver.Interaction.ActionSequence, climb = diver.Motor.Climbing, climbPhase = diver.Motor.ClimbPhase,
                    motion = (int)diver.Interaction.LastMotion,
                    // The grip is boat-relative when climbing, diver-relative for catches, drops and food.
                    grip = !diver.Motor.Climbing && diver.Interaction.LastMotion is
                        (Player.DiveInteraction.Motion.Grab or Player.DiveInteraction.Motion.Vacuum or Player.DiveInteraction.Motion.Cast)
                        ? diver.Interaction.PickUpLocal : diver.Motor.GripLocal,
                    optic = diver.Profile.Optic, opticOn = diver.Profile.OpticOn,
                    suitId = diver.Profile.Suit.id, nickname = diver.Nickname, level = diver.Profile.Level,
                    pitch = diver.Motor.Pitch, movement = diver.Motor.MovementAmount, grounded = diver.Motor.IsGrounded,
                    swimming = diver.Motor.IsSwimming, oxygen = diver.Vitals.Oxygen, depth = diver.Vitals.DepthMeters,
                    activeAttractor = diver.Profile.ActiveAttractor,
                    health = diver.Health.CurrentHealth };
            }
            if (!steam) { SendTo(0, state); return; }
            var snapshot = SteamWorld.Encode(state);
            foreach (var entry in steam.Guests)
                if (peers.ContainsKey(entry.Key)) entry.Value.Send(snapshot, true);
        }

        private void PublishInventory(int id, Peer peer)
        {
            var diver = peer.Diver;
            // On reconnect the journal only carries the latest site of each type.
            // Restore older receipts as the guest reaches those chunks again.
            if (peer.SurveyPass != pass)
            {
                peer.SurveyPass = pass;
                if (peer.SentSurveys.Count > 512) peer.SentSurveys.Clear();
                foreach (var mark in landmarks.Values)
                {
                    if ((mark.site.position - diver.Motor.View.position).sqrMagnitude > 26 * 26 ||
                        peer.SentSurveys.Contains(mark.key) || !diver.Profile.Surveyed(mark.key)) continue;
                    peer.SentSurveys.Add(mark.key);
                    SendTo(id, new CoopState { type = "surveyed", surveyedKey = mark.key });
                }
            }
            var cargo = diver.Profile.Cargo;
            var gear = boat.Storage;
            if (peer.SentCargo != cargo.revision || peer.SentBoatGear != gear.revision)
            {
                SendTo(id, new CoopState { type = "cargo", cargo = cargo, boatGear = new Boats.BoatPrefab.Hold
                {
                    deckLit = gear.deckLit, floodLit = gear.floodLit, chillLevel = gear.chillLevel,
                    crownfin = gear.crownfin, fleetTier = gear.fleetTier, hullTier = gear.hullTier,
                    divingBell = gear.divingBell, revision = gear.revision, rescueLevel = gear.rescueLevel,
                    dropLevel = gear.dropLevel, reelLevel = gear.reelLevel
                } });
                peer.SentCargo = cargo.revision;
                peer.SentBoatGear = gear.revision;
            }
            if (peer.SentRevision == peer.Revision) return;
            SendTo(id, new CoopState { type = "inventory", selected = diver.Inventory.SelectedIndex, revision = peer.Revision,
                slots = diver.Inventory.Slots.Select(slot => new CoopSlot { item = slot.Item ? slot.Item.ItemId : null,
                    count = slot.Quantity, catches = slot.Catches.ToArray() }).ToArray(),
                suitId = diver.Profile.Suit.id, supportsGear = true, finLevel = diver.Profile.FinLevel, tankLevel = diver.Profile.TankLevel, hasVacuum = diver.Profile.HasVacuum,
                attractorLevel = diver.Profile.AttractorLevel,
                expedition = diver.Profile.Expedition,
                netLevel = diver.Profile.NetLevel, weightLevel = diver.Profile.WeightLevel,
                devSwimStep = diver.Motor.DevSwimStep, devGod = diver.Profile.GodMode, devAir = diver.Vitals.UnlimitedOxygen,
                optic = diver.Profile.Optic, opticOn = diver.Profile.OpticOn,
                lampLevel = diver.Profile.LampLevel, visionLevel = diver.Profile.VisionLevel,
                silentLevel = diver.Profile.SilentLevel, rescueDisabled = !diver.Profile.AutoRescue,
                levelOffset = diver.Profile.LevelOffset,
                catchPoints = peer.CatchPoints.Count > 1 ? peer.CatchPoints.ToArray() : null,
                catchPoint = diver.Profile.CatchPoint,
                packLevel = diver.Profile.PackLevel, balance = diver.Profile.Balance, fishLedger = CoopState.PackJournal(diver.Profile.Journal),
                surveys = diver.Profile.Surveys.ToArray() });
            peer.SentRevision = peer.Revision;
            peer.CatchPoints.Clear();
        }

        private void SendTo(int peer, CoopState state)
        {
            string message=JsonUtility.ToJson(state);
            if (steam)
            {
                if (steam.Guests.TryGetValue(peer, out var relay)) relay.Send(message);
            }
            else if(lan==null) socket.Send(JsonUtility.ToJson(new CoopEnvelope {peer=peer,message=message}));
            else if(peer==0) {
                foreach(var entry in lan.Guests) if(peers.ContainsKey(entry.Key)) entry.Value.Send(message);
            } else if(lan.Guests.TryGetValue(peer,out var guest)) guest.Send(message);
        }
    }
}
