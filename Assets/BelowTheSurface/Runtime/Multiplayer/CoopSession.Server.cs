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
            public int Id;
            public readonly Mooring Harbor=new();
            public float OwnerDistance = 3;
            public readonly RescueRecord rescue=new();
            internal LengthLog length;
            public float nextThanks;
            public int heardSequence, pumpMemory;
            public float heardUntil, ascending, scatterAfter, nextRiseRoll;
            public Inventory.FishingProfile.ReefRun SentReef;
            public int SentCount, SentBand;
            public bool SentStep;
            public int Seat, Revision, SentRevision = -1, SentGuide = -1;
            public readonly Dictionary<string,int> SentCourts=new();
            public int SurveyPass;
            public float NextSurveyScan;
            public readonly HashSet<string> SentSurveys = new();
            public readonly List<Vector3> CatchPoints = new(4);
            public float DevUntil, NextDevAction;
            public string Identity;
            public readonly int[] FleetRevision=Enumerable.Repeat(-1,Capacity).ToArray();
            public int SentCargo = -1, SentBoatGear = -1, SentOtherGear = -1, PullTarget;
            public bool ToBoat, LetGo, MustRelease;
            public int Patient, Carrier, GripTarget, TransferStage;
            public float GripTime, SafeUntil, TransferUntil;
            public float NextWarning, ZipUntil, RescueUntil, WinchUntil, NextFoodRequest, NextDiveAction;
            public bool FinishedStroke, Arrived, ReleaseRequired;
            public bool CanRescue()
            {
                var motor = Diver.Motor;
                if (motor.Carried || motor.Carrying || !motor.Hooked || !motor.IsSwimming || Diver.Health.IsDead || motor.Climbing)
                {
                    Arrived = false;
                    return false;
                }
                var lift = Diver.Profile.Boat.Bell;
                if (lift.Ready && Boats.CabinLock.InLock(lift.Local(Diver.Profile.Boat,motor.transform.position))) return false;
                if (motor.ChamberLine && !motor.EmergencyPull)
                {
                    var boat = Diver.Profile.Boat;
                    float distance = Vector3.Distance(boat.Bell.Approach(boat), motor.transform.position);
                    if (distance < .46f) Arrived = true;
                    if (distance > 2.5f) Arrived = false;
                    return !Arrived;
                }
                if (!Diver.Vitals.HeadUnderwater && Diver.Interaction.AtHomeRail()) Arrived = true;
                // Avoid restarting the pull when a passing wave covers the diver.
                else if (Diver.Vitals.DepthMeters > 1.5f ||
                    (motor.transform.position - Diver.Profile.Boat.transform.position).sqrMagnitude > 25f)
                    Arrived = false;
                return !Arrived;
            }
            public bool Signalling => Time.unscaledTime < RescueUntil && !Diver.Health.IsDead && !Diver.Motor.Climbing;
            public int Acknowledged;
            public float RecallUntil;
            public float MovementCredit = MovementStep * 2, LastMoveAt;
        }

        // Manual helpers share one target. Each equipped emergency line can run independently.
        private void ChooseDiver(Peer operatorPeer, int requested)
        {
            if (operatorPeer.Diver.Profile.Focus != Station.Rope || operatorPeer.Diver.Health.IsDead ||
                !peers.TryGetValue(requested, out var next) || operatorPeer.Seat / Seats != next.Seat / Seats || !next.CanRescue()) return;
            var crew = CrewFor(operatorPeer.Seat / Seats);
            if (peers.TryGetValue(crew.target, out var current) && current.Diver.Motor.Helpers > 0) return;
            crew.target = requested;
        }
        private void UpdateRescue()
        {
            if (!server && crewPeers.TryGetValue(1, out var host))
            {
                host.RescueUntil = RescueKey ? Time.unscaledTime + .25f : 0;
                if (!Interacting) host.ReleaseRequired = false;
                host.PullTarget = rescueTarget;
                host.LetGo = ReleaseKey;
                host.RecallUntil=ReleaseKey?Time.unscaledTime+.2f:0;
                host.ZipUntil = Interacting ? Time.unscaledTime + .18f : 0;
                host.WinchUntil = WinchKey ? Time.unscaledTime + .2f : 0;
                if (HookKey) ToggleHook(host);
            }
            Assist();
            if (boat.HasCrownfin)
            {
                if (boat.HasBell) UpdateMaintenance();
                PlanRetrieval();
                UpdateHabitat();
            }
            // A visitor may reach the other crew's airlock before their own
            // vessel has a habitat. Still release their original deck reel.
            else if (secondary!=null) PlanRetrieval();
            UpdateWinch();
            if (!crewPeers.TryGetValue(rescueTarget, out var target) || !target.CanRescue())
            {
                // A held key must never transfer the winch to the next swimmer.
                if (rescueTarget != 0)
                    foreach (var helper in crewPeers.Values)
                        if (helper.Signalling && helper.PullTarget == rescueTarget) helper.ReleaseRequired = true;
                rescueTarget = 0;
                foreach (var pair in crewPeers)
                    if (pair.Value.CanRescue())
                    {
                        rescueTarget = pair.Key;
                        target = pair.Value;
                        break;
                    }
            }
            int helpers = 0;
            foreach (var peer in crewPeers.Values)
                if (rescueTarget != 0 && !peer.ReleaseRequired && peer.Signalling && peer.PullTarget == rescueTarget &&
                    peer.Diver.Motor.DeckWork == 0 && peer.Diver.Profile.Focus == Station.Rope)
                {
                    peer.Diver.Motor.DeckWork = 2;
                    CreditEffort(peer,target,Time.deltaTime);
                    helpers++;
                }
            foreach (var pair in crewPeers)
            {
                var diver = pair.Value.Diver;
                var motor = diver.Motor;
                bool manual = pair.Key == rescueTarget;
                int side = motor.RopeSide != 0 ? motor.RopeSide : hull.transform.InverseTransformPoint(motor.transform.position).x < 0 ? -1 : 1;
                bool chamber = motor.ChamberLine && diver.Profile.ChamberRescue;
                bool automatic = motor.ChamberEmergency || pair.Value.ToBoat ||
                    (!chamber && boat.HasCrownfin && diver.Profile.AutoRescue && pair.Value.CanRescue() &&
                    motor.NeedsRescue(boat, diver.Vitals, side));
                if (diver.Profile.ChamberRescue && !motor.Hooked && diver.Vitals.HeadUnderwater && !motor.Carried &&
                    diver.Vitals.Oxygen < diver.Vitals.DrainRate*8 && !Boats.DivingBell.Sheltered(motor.transform.position+.8f*Vector3.up))
                    Warn(pair.Value,pair.Key,"Rope off! It cannot pull you back");
                if (automatic && diver.Profile.ChamberRescue && !motor.ChamberLine)
                    Warn(pair.Value,pair.Key,"Chamber disconnected  ·  Pulling to boat");
                bool recall=diver.Profile.StoryRewards && pair.Value.RecallUntil>Time.unscaledTime &&
                    !motor.HasPanel && pair.Value.CanRescue();
                if ((recall || automatic || manual && helpers > 0) && dive.phase == Hunt.Hold && dive.target == pair.Key)
                    Retreat(-dive.direction);
                motor.SetRescue(boat, manual || automatic || recall ? side : 0,
                    Mathf.Max(manual ? helpers : 0,recall ? 1 : 0),automatic);
            }
            if (!server && current == primary) ShowRescue(1, helpers);
        }

        private void UpdateHabitat()
        {
            var bell = boat.Bell;
            bell.Occupants = 0;
            bool blocked = false, held = false;
            int operatorId = 0;
            Vector3 waist = default;
            foreach (var pair in crewPeers)
            {
                var peer = pair.Value;
                var motor = peer.Diver.Motor;
                motor.CabinSeat = pair.Key;
                if (peer.Diver.Health.IsDead || !motor.Hooked || !bell.Ready || motor.OnDeck)
                    motor.ChamberLine = false;
                if (peer.Diver.Health.IsDead || !peer.Diver.Profile.VacuumTaken || !bell.Ready || motor.OnDeck)
                    peer.Diver.Profile.ChamberHose = false;
                blocked |= motor.ChamberLine || peer.Diver.Profile.ChamberHose;
                if (peer.Diver.Health.IsDead) continue;
                var feet = motor.transform.position;
                blocked |= bell.Near(boat, feet);
                if (!boat.HasBell || !bell.Ready) continue;
                var p = bell.Local(boat, feet);
                if (Boats.DivingBell.Room(p) || Boats.CabinLock.InLock(p)) bell.Occupants++;
                if (!Boats.CabinLock.AtEntrance(p) || operatorId != 0) continue;
                bool pressed = peer.ZipUntil > Time.unscaledTime && !motor.Carrying && !peer.MustRelease && peer.GripTarget == 0;
                if (bell.Lock.owner != 0 ? bell.Lock.owner != pair.Key : !pressed) continue;
                operatorId = pair.Key;
                waist = p;
                held = pressed;
            }
            PrepareRescue(ref operatorId,ref waist,ref held);
            TransferPatient(ref operatorId,ref waist,ref held);
            if (boat.HasBell && bell.Ready)
                bell.Lock.Advance(Mathf.Min(.1f, Time.deltaTime), boat.pumpSeconds, boat.unzipSeconds, operatorId, waist, held);
            bell.Tick(boat, blocked);
        }

        private bool ReleaseKey => BowInput && UnityEngine.InputSystem.Keyboard.current?.rKey.isPressed == true;
        private bool BowInput => !local.Motor.HelmInput && Application.isFocused && !panel && !local.Motor.MenuOpen && !local.Inventory.IsOpen && !local.Health.IsDead;
        private bool Interacting => BowInput && UnityEngine.InputSystem.Keyboard.current?.eKey.isPressed == true;
        private bool RescueKey => rescueTarget != 0 && Interacting && local.Profile.Focus == Station.Rope;
        private bool WinchKey => Boats.BoatPrefab.AnchorsEnabled && Interacting && local.Profile.Focus == Station.Anchor;
        private bool HookKey => BowInput &&
            UnityEngine.InputSystem.Keyboard.current?.tKey.wasPressedThisFrame == true && local.Profile.Focus == Station.Rope;

        private void ToggleHook(Peer peer)
        {
            var motor = peer.Diver.Motor;
            if (peer.Diver.Profile.Focus == Station.Rope && !peer.Diver.Health.IsDead) motor.Hooked = !motor.Hooked;
        }

        private void UpdateWinch()
        {
            if (ServiceWheel(current))return;
            int hands = 0;
            boat.Uncrewed = true;
            boat.AllAboard = true;
            int shelf=int.MaxValue;
            foreach(var sailor in crewPeers.Values)
            {
                var diver=sailor.Diver;
                if(!Boats.BoatPrefab.AnchorsEnabled)
                {
                    diver.Motor.DeckWork=0;
                    if(diver.Health.IsDead)diver.Motor.Hooked=false;
                }
                if(diver.Profile.AtHarbor)continue;
                boat.Uncrewed=false;
                boat.AllAboard &= diver.Motor.DeckFrame==boat.transform && !diver.Health.IsDead;
                shelf=Mathf.Min(shelf,Inventory.FishingProfile.PassageFor(diver.Profile.Suit.tier));
            }
            boat.AllAboard &= !boat.Uncrewed;
            if(!Boats.BoatPrefab.AnchorsEnabled)
            {
                // Keep the deck guard through the natural braking distance.
                // Underway already travels in the hull snapshot for every peer.
                bool moving=boat.Manual && !boat.Uncrewed && !boat.Bell.Out &&
                    (boat.Driver!=0 || Mathf.Abs(current.controller.TransitSpeed)>.01f);
                if(boat.Underway && !moving)boat.CheckpointRoute(hull.position.z);
                boat.Underway=moving;
                boat.FirstDiveMoored=boat.Manual && boat.Driver==0 && boat.AtRest && boat.InDiveZone;
                return;
            }
            var sea=Ocean.OceanRenderer.Active;
            bool guided=sea && sea.HasFloor && !boat.Uncrewed;
            float distance=guided ? Ocean.Seafloor.ShelfCenter(sea.FloorSeed,shelf,hull.position.x)-hull.position.z : float.PositiveInfinity;
            // Only the unattended diving passage chooses a stop for the crew.
            // A helmsman can explore beyond any suit's safe diving depth.
            bool locked=guided && !boat.Manual && (shelf==0 || distance<=Inventory.FishingProfile.DropLead);
            boat.WinchLock=locked ? Boats.BoatPrefab.SuitLock :
                !boat.AllAboard ? Boats.BoatPrefab.CrewLock : null;
            float lead=Mathf.Min(15f,1f+.2f*hull.linearVelocity.magnitude*boat.dropSeconds/Boats.BoatPrefab.Factor(boat.Level(4)));
            if(boat.Underway && (boat.Uncrewed || !boat.Manual && guided && (shelf==0 || distance<=lead)))
                boat.AutoDrop=true;
            if(!boat.Underway && boat.WinchDirection<0 && boat.AnchorDown<1 && (locked || boat.Uncrewed))
                boat.AutoDrop=true;
            if(boat.AutoDrop) boat.WinchDirection=1;
            foreach (var peer in crewPeers.Values)
            {
                var motor = peer.Diver.Motor;

                motor.DeckWork = 0;
                if (peer.Diver.Health.IsDead) motor.Hooked = false;
                if (motor.HelmBoat || boat.Bell.Out || peer.WinchUntil <= Time.unscaledTime || peer.Diver.Profile.AtHarbor ||
                    peer.Diver.Health.IsDead || peer.Diver.Profile.Focus != Station.Anchor)
                {
                    // Focus can flicker over a wave. Only releasing interact should
                    // arm the opposite stroke. ZipUntil tracks the raw held E key.
                    if (peer.ZipUntil <= Time.unscaledTime) peer.FinishedStroke = false;
                    continue;
                }
                if (peer.FinishedStroke || boat.AutoDrop ||
                    !boat.Underway && (locked || !boat.AllAboard)) continue;
                if (boat.WinchDirection == 0) boat.WinchDirection = boat.AnchorDown >= 1 ? -1 : 1;
                if (hands == 0 && authority && !boat.Manual) authority.HandOver(myCrew, peer.Diver == local ? 1 : peer.Id);
                motor.DeckWork = boat.WinchDirection;
                hands++;
            }
            if(current.poweredWinch && boat.WinchDirection<0 && (!boat.AllAboard || boat.Bell.Out))
            {
                boat.AutoDrop=true;
                boat.WinchDirection=1;
            }
            // A released brake must finish paying out the chain. The disabled
            // anchor path above never enters this state or arms an automatic drop.
            if(hands==0 && boat.WinchDirection>0 && boat.AnchorDown>0 && boat.AnchorDown<1)
                boat.AutoDrop=true;
            if(boat.AutoDrop || current.poweredWinch) hands=Mathf.Max(hands,1);
            if (hands == 0) return;
            bool drop = boat.WinchDirection > 0;
            float speed = Boats.BoatPrefab.Factor(boat.Level(drop ? 4 : 5)) * (1 + .5f * (hands - 1));
            float end = drop ? 1f : 0f;
            // Slipping a mooring line is quicker than weighing anchor at sea.
            float seconds=drop ? boat.dropSeconds : current.castingOff ? .7f : boat.reelSeconds;
            boat.AnchorDown = Mathf.MoveTowards(boat.AnchorDown, end, Time.deltaTime * speed / seconds);
            // Seat the last half-percent on the same tick the display would
            // round to the endpoint. The motor still requires a fully raised anchor.
            if (Mathf.Abs(boat.AnchorDown - end) > .005f) return;
            boat.AnchorDown = end;
            boat.FirstDiveMoored=drop && !boat.AutoDrop && boat.InDiveZone;
            current.castingOff=current.poweredWinch=false;
            boat.AutoDrop=false;
            boat.Underway = !drop;
            if (drop) boat.CheckpointRoute(hull.position.z);
            current.anchorBottom = drop ? Boats.AnchorRope.Landing(boat) : Vector3.zero;
            boat.WinchDirection = 0;
            foreach (var peer in crewPeers.Values)
                if (peer.Diver.Motor.DeckWork != 0 || peer.WinchUntil > Time.unscaledTime)
                {
                    peer.FinishedStroke = true;
                    peer.Diver.Motor.DeckWork = 0;
                }
        }

        private void ShowRescue(int id, int helpers)
        {
            var m = local.Motor;
            string hint = null;
            if (m.ChamberEmergency) hint = boat.Bell.Lock.owner == id ? "Rescue on the way! Airlock ready" : "Rescue waiting for the airlock";
            else if (m.EmergencyPull && !local.Interaction.AtHomeRail()) hint = "Low oxygen   ·   Emergency rescue";
            else if (id == rescueTarget && helpers > 0 && !local.Interaction.AtHomeRail()) hint = $"Being pulled aboard   {helpers}/3";
            else if (local.Profile.Focus == Station.Rope)
                {
                string clip = m.Hooked ? "[T] Unclip rope" : "[T] Clip on rope";
                hint = rescueTarget == 0 ? clip : $"[Hold E] Pull {SelectedName()}" +
                    (candidates.Count > 1 ? "\n[Q] Next Diver" : string.Empty) + $"\n{clip}";
            }
            else if (Boats.BoatPrefab.AnchorsEnabled && local.Profile.Focus == Station.Anchor)
                hint = boat.Bell.Out ? "Raise the diving bell first" :
                    boat.AutoDrop ? "Anchoring automatically" :
                    boat.AnchorDown >= 1 || boat.WinchDirection < 0 ? boat.WinchLock ?? "Hold E to raise anchor" :
                    boat.WinchDirection > 0 ? "Keep holding E to lower anchor" :
                    boat.WinchLock == Boats.BoatPrefab.CrewLock ? "Waiting for crew to board. Hold E to drop anchor" :
                    local.Profile.DistanceToShelf > Inventory.FishingProfile.DropLead ? "Hold E to stop early" :
                    "Hold E to drop anchor";
            else if (m.OnDeck && rescueTarget != 0 && local.Profile.Focus == Station.None) hint = "Get help at the winch on the right";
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
                        if (raw == "") continue;
                        if (raw == null && channel is SteamDiveChannel audio)
                        {
                            if (audio.Motion != null) HandleInput(id,audio.Motion,null);
                            else RelayVoice(id, audio.VoiceFrame);
                            continue;
                        }
                        var input=JsonUtility.FromJson<CoopInput>(raw);
                        if(!peers.ContainsKey(id) && input?.joinCode != joinCode) { channel.Dispose(); break; }
                        string identity = channel is SteamDiveChannel relay ? "steam." + relay.Remote : null;
                        HandleInput(id, input, identity);
                    } catch(ArgumentException) {channel.Dispose();break;}
                }
                if(channel.Finished || (Time.unscaledTime-connectedAt[id]>30 && (!peers.ContainsKey(id) || authority && !authority.IsReady(id))))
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
                diver.Visuals.DisplaySlot(diver.Inventory.SelectedSlot, diver.Profile.NetLevel);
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
            if (authority && input.type is "move" or "board" or "holding" or "finishBoard" or "releaseBoard") return;
            if (!peers.TryGetValue(id, out var peer))
            {
                if (input.type == "join") AddPeer(id, input, authenticatedIdentity);
                return;
            }
            var diver = peer.Diver;
            if (input.type is "boatInvite" or "boatAccept" or "boatDecline")
            {
                HandleBoatInvitation(id, input);
                return;
            }
            if (input.type?.StartsWith("dev.", StringComparison.Ordinal) == true)
            {
                HandleDev(id, peer, input);
                return;
            }
            if (input.type == "guide") { diver.Profile.GuideRequest((Inventory.FishingProfile.Lesson)input.slot); return; }
            if (diver.Health.IsDead || diver.Motor.InGuardianAttack) return;
            switch (input.type)
            {
                case "cove": PlotOrder(id,peer,input);break;
                case "port": PortOrder(id,peer,input); break;
                case "pelican": PressureOrder(id,peer,input); break;
                case "wren": WrenOrder(id,peer,input); break;
                case "partner": PartnerOrder(id,peer,input); break;
                case "harbor": HarborOrder(id,peer,input); break;
                case "gannet": WorkMine(id,peer,input); break;
                case "reserveAir": UseReserve(id,peer,input); break;
                case "hydroplane": OpenFoil(id,peer,input); break;
                case "ascentVest": PullTab(id,peer,input); break;
                case "steerBoat": PilotCommand(id,peer,input); break;
                case "skyHelm": SteerAirship(id,peer,input); break;
                case "hitch": HandleHitch(id,peer,input); break;
                case "readPearl": ReadPearl(id,peer,input); break;
                case "film": RecoverFilm(id,peer,input); break;
                case "morrow": StudyMorrow(id,peer,input); break;
                case "harp": WorkReef(id,peer,input); break;
                case "curio": CollectCurio(id,peer,input); break;
                case "salvageSweep": SurveyWork(id,peer,input); break;
                case "tidevault": HandleVault(id,peer,input); break;
                case "signal": HandleSignal(id,input); break;
                case "sounding": RequestSounding(id,diver); break;
                case "fieldUse": UseTool(id,diver,input.slot); break;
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
                        if (peer.MovementCredit+.00001f < MovementStep) break;
                        peer.Acknowledged = input.sequence;
                        peer.MovementCredit -= MovementStep;
                        peer.RescueUntil = input.rescue ? now + .45f : 0;
                        peer.PullTarget = input.rescueTarget;
                        if (!input.rescue) peer.ReleaseRequired = false;
                        peer.LetGo = input.releaseCarry;
                        peer.RecallUntil=input.releaseCarry?now+.26f:0;
                        peer.ZipUntil = input.airlock ? now + .22f : 0;
                        peer.WinchUntil = Boats.BoatPrefab.AnchorsEnabled && input.winch ? now + .45f : 0;
                        diver.Motor.StepNetworkInput(new Vector2(Mathf.Clamp(input.x, -1, 1), Mathf.Clamp(input.z, -1, 1)),
                            input.vertical, input.yaw % 360, input.pitch, input.jump, MovementStep, input.weights, input.holdingMenu);
                    }
                    break;
                case "board":
                    diver.Interaction.Climb();
                    // The host owns the duration. A single reliable request starts the whole climb.
                    diver.Motor.HoldClimb(true);
                    break;
                case "holding": diver.Motor.HoldClimb(false); break;
                case "finishBoard": diver.Motor.HoldClimb(true); break;
                case "releaseBoard": diver.Motor.DropFromRail(); break;
                case "relay":
                case "brew":
                case "habitatRope":
                case "habitatHose":
                case "powerOptic":
                case "deckLight":
                case "floodlight":
                    diver.Profile.CargoAction(input.type, input.slot);
                    break;
                case "takeVacuum": diver.Interaction.ToggleVacuum(); break;
                case "hook": ToggleHook(peer); break;
                case "cycle": diver.Inventory.CycleHotbar(input.slot); break;
                case "select": diver.Inventory.ToggleSlot(input.slot); break;
                case "swap":
                    if (input.revision == peer.Revision) diver.Inventory.SwapSlots(input.slot, input.specimen);
                    break;
                case "deposit":
                case "withdraw":
                case "craft":
                case "field":
                case "appearance":
                case "suit":
                case "foodPack":
                case "baitSpeed":
                case "buyFood":
                case "sonar":
                case "drive":
                case "recovery":
                case "fins":
                case "net":
                case "liftHarness":
                case "weights":
                case "buyOptic":
                case "equipOptic":
                case "bellBuy":
                case "bellMove":
                case "supply":
                case "panel":
                case "bellOptics":
                case "propeller":
                case "bellUpgrade":
                case "bellDial":
                case "bellPanel":
                case "bellHome":
                case "refrigerate":
                case "silentFins":
                case "autoRescue":
                case "attractor":
                case "hullStorage":
                case "hull":
                case "pump":
                    if (SharedPurchase(input) && (input.quotePlayers != (Race?1:peers.Count) ||
                        input.boatRevision != diver.Profile.Boat.Storage.revision))
                    {
                        SendTo(id,new CoopState { type="purchase_feedback", feedback="Your crew or gear changed. Check the new price." });
                        break;
                    }
                    if (input.revision != peer.Revision || input.cargoRevision != diver.Profile.Cargo.revision ||
                        !diver.Profile.CargoAction(input.type, input.slot))
                        SendTo(id, new CoopState { type = "purchase_feedback", feedback = "Check your space, money and the shop." });
                    break;
                case "backpack":
                case "tank":
                case "vacuum":
                    if (input.revision != peer.Revision) break;
                    bool purchased = input.type == "backpack" ? diver.Profile.BuyBackpack() :
                        diver.Profile.BuyGear(input.type == "vacuum");
                    if (!purchased) SendTo(id, new CoopState
                        { type = "purchase_feedback", feedback = "Can't buy this yet. Check your money and level." });
                    break;
                case "use": diver.Inventory.UseSelectedItem(); break;
                case "food":
                    if (input.revision != peer.Revision || input.slot != diver.Inventory.SelectedIndex ||
                        Time.unscaledTime < peer.NextFoodRequest) break;
                    peer.NextFoodRequest = Time.unscaledTime + .5f;
                    string result = diver.Interaction.Feed();
                    if (result != null) SendTo(id, new CoopState { type = "feedback", feedback = result });
                    break;
                case "suction":
                case "interact":
                case "drop":
                    if (input.type=="drop" && input.slot!=diver.Inventory.SelectedIndex) break;
                    string feedback = diver.Interaction.ExecuteNetworkAction(input.type == "drop", input.type == "suction",
                        authority ? input.specimen : null, input.slot);
                    if (feedback != null) SendTo(id, new CoopState { type = "feedback", feedback = feedback });
                    break;
                case "keep":
                    string keepNote=input.revision!=peer.Revision || input.cargoRevision!=diver.Profile.Cargo.revision
                        ?"That catch changed. Choose a fish again.":diver.Profile.KeepCatch(input.slot,input.specimen);
                    if(!server && diver==local)diver.Root.GetComponent<Inventory.FishingHUD>().ShowPurchaseFeedback(keepNote);
                    else SendTo(id,new CoopState{type="purchase_feedback",feedback=keepNote});
                    nextHarbor=0;
                    break;
                case "sell":
                    diver.Profile.FixedMarket=Race;
                    if(input.revision!=peer.Revision || input.slot<0 && input.cargoRevision!=diver.Profile.Cargo.revision ||
                        diver.Profile.SettleQuote(input.slot,input.specimen,input.identity)<=0)
                    {
                        const string change="Quote expired or catch changed. Check the current market.";
                        if(!server && diver==local)diver.Root.GetComponent<Inventory.FishingHUD>().ShowPurchaseFeedback(change);
                        else SendTo(id,new CoopState{type="purchase_feedback",feedback=change});
                    }
                    nextHarbor=0;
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
                SendTo(id, new CoopState { type = "rejected", feedback = "Update BelowTheSurface. Your game and the host need the same version." });
                return;
            }
            if (peers.Count >= SessionLimit || peers.Values.Any(p => p.Identity == key))
            {
                SendTo(id, new CoopState { type = "rejected", feedback = "This player is already connected or the session is full." });
                return;
            }
            if(!Inventory.FishingProfile.ReadableProfile(Player.DiveDisplay.SlotKey(Player.DiveDisplay.SaveSlot)+".profile.coop."+key) ||
                !Inventory.FishingProfile.ReadableInventory(InventoryKey+"."+key) ||
                Race && !ExpeditionArchive.ReadableHold(InventoryKey+".race."+key+".cargo"))
            {
                SendTo(id,new CoopState{type="rejected",feedback=Inventory.FishingProfile.DamagedSave});
                return;
            }
            int seat = OpenSeat();
            EnsureFleet(seat/Seats,false);
            if(Race)
            {
                var assigned=CrewFor(seat);
                assigned.boat.LoadHold(InventoryKey+".race."+key,extraTemplate.transform.position.z);
                assigned.boat.AutoDrop=false;
                assigned.boat.WinchDirection=0;
                assigned.Moor();
                foreach(var participant in peers.Values)participant.FleetRevision[seat]=-1;
            }
            var diver = SpawnDiver(seat, true);
            string baseName = SteamDiveLobby.CleanName(input.nickname);
            diver.Nickname = baseName;
            for (int suffix = 2; peers.Values.Any(p => p.Diver.Nickname == diver.Nickname); suffix++)
                diver.Nickname = baseName + " " + suffix;
            diver.Profile.Load("coop." + key);
            RestoreInventory(diver,InventoryKey+"."+key);
            var peer = new Peer { Id = id, Diver = diver, Seat = seat, Identity = key, LastMoveAt = Time.unscaledTime };
            diver.Inventory.Changed += () => peer.Revision++;
            diver.Profile.Sold += () => peer.Revision++;
            diver.Profile.XpEarned += _ => peer.CatchPoints.Add(diver.Profile.CatchPoint);
            peers.Add(id, peer);
            signalDirty=true;
            diver.Profile.SuitPurchased=ShareSuit;
            ShareSuit();
            if (authority && steam.Guests.TryGetValue(id, out var authenticated))
            {
                diver.Motor.Replica = true;
                authority.AddPeer(id, authenticated);
            }
            if(Race)EnterRace(peer);
            ArriveAtHarbor(id,peer);
            observers.Add(diver.Motor.View);
            PopulationChanged(peers.Count);
            SendTo(id, new CoopState { type = "joined", peer = id, seat = seat });
            if (authority && steam.Guests.TryGetValue(id, out var incoming))
            {
                foreach (var other in steam.Guests)
                {
                    if (other.Key == id || !peers.TryGetValue(other.Key, out var participant)) continue;
                    SendTo(other.Key, new CoopState { type = "link", peer = id, seat = seat, feedback = incoming.Remote.ToString() });
                    SendTo(id, new CoopState { type = "link", peer = other.Key, seat = participant.Seat, feedback = other.Value.Remote.ToString() });
                }
            }
            PublishInventory(id, peer);
        }

        private void RemovePeer(int id)
        {
            if (dive.phase == Hunt.Hold && dive.target == id) Retreat(-dive.direction);
            if (authority) authority.RemovePeer(id);
            if (!peers.Remove(id, out var peer)) return;
            if(peer.Harbor.card.litter!=0)ReturnReefPiece(peer.Harbor.card,Wreck?.reef);
            var vessel=CrewFor(peer.Seat/Seats);
            if(vessel.boat.Driver==id)EmergencyStop(vessel,peer);
            PassHomePort(vessel,peer.Harbor.card);
            if(vessel.mooredAt==id)LeavePier(vessel);
            screening.Remove(id);
            signalDirty=true;
            if (Race)
            {
                var crew=CrewFor(peer.Seat);
                crew.boat.CheckpointRoute(crew.hull.position.z);
            }
            ClearBoatInvitations(id);
            if (authority)
                foreach (var other in steam.Guests.Keys)
                    if (peers.ContainsKey(other)) SendTo(other, new CoopState { type = "link", peer = id, seat = -1 });
            peer.Diver.Speech?.Release();
            observers.Remove(peer.Diver.Motor.View);
            PopulationChanged(peers.Count);
            peer.Diver.Root.SetActive(false);
            Destroy(peer.Diver.Root);
        }

        private int snapshotId;
        private WorldState CaptureWorld()
        {
            var ocean = Ocean.OceanRenderer.Active;
            // CaptureVessel reads the latest physics pose. At 20 updates per
            // second that can be two or three 50 Hz steps since the last pose.
            // Use the time of that step so a steady turn plays at a steady rate.
            var state = new WorldState { type = "world", snapshotId = ++snapshotId, time = Time.fixedTime, twoBoats = secondary != null, additionalBoats = Mathf.Max(0,LastBoat-1),
                solarFrozen = ocean && ocean.SolarFrozen, solarOffset = ocean ? ocean.SolarOffset : 0,
                packIce=ocean?ocean.packIce:default,
                climate=ocean ? ocean.ClimateOverrides : (byte)0, breaches=ocean ? ocean.ActiveBreaches() : null,
                visitor=VisitingKind, visitCenter=VisitingKind>0 ? grounds[Visiting].center : default,
                front=ocean ? ocean.Front : (byte)0, lightning=lightning, bolt=bolt, boltAt=boltAt,
                stormStrength = ocean ? ocean.StormStrength : 1,
                floorSeed = Ocean.OceanRenderer.Active ? Ocean.OceanRenderer.Active.FloorSeed : 0,
                weatherStart = Ocean.OceanRenderer.Active ? Ocean.OceanRenderer.Active.WeatherStart : 0,
                bird=school.raid, guardians = GuardianSnapshot(), tide = tide, migration = migration, dive = dive, fish = school.CaptureFish(), drops = school.CaptureDrops(), divers = new DiverPose[peers.Count] };
            CaptureVessel(primary,state);
            if (state.twoBoats) CaptureVessel(secondary,state.second = new VesselState());
            if(third!=null) CaptureVessel(third,state.third=new VesselState());
            if(fourth!=null) CaptureVessel(fourth,state.fourth=new VesselState());
            if(fifth!=null) CaptureVessel(fifth,state.fifth=new VesselState());
            if(sixth!=null) CaptureVessel(sixth,state.sixth=new VesselState());
            int index = 0;
            foreach (var pair in peers)
            {
                var diver = pair.Value.Diver;
                var slot = diver.Inventory.SelectedSlot;
                state.divers[index++] = new DiverPose { id = pair.Key, crew = pair.Value.Seat / Seats, alarm = diver.alarm, lunarBite = Time.time<diver.biteUntil, point = diver.Motor.PhysicsPoint, yaw = diver.Body.eulerAngles.y,
                    boardingRevision = diver.Motor.BoardingRevision, acknowledged = pair.Value.Acknowledged, velocity = diver.Motor.Velocity, fallSpeed = diver.Motor.FallSpeed,
                    groundedAge = diver.Motor.GroundedAge, jumpAge = diver.Motor.JumpAge,
                    netLevel = diver.Profile.NetLevel, fins = diver.Profile.FinLevel, tanks = diver.Profile.TankLevel,
                    drive = diver.Profile.Expedition.drive, sonar = diver.Profile.Expedition.sonar,
                    vacuumFinish = diver.Profile.VacuumFinish, ballast = diver.Profile.ActiveWeights, stealth = diver.Profile.ActiveSilent,
                    heldItem = slot is { IsEmpty: false } ? slot.Item.ItemId : null,
                    heldLength = slot?.HeldLength ?? 0,
                    heldAppearance = slot?.HeldCatch.Appearance ?? 0,
                    hasPanel = diver.Motor.HasPanel, carried = diver.Motor.Carried, carrying = diver.Motor.Carrying,
                    chamberEmergency = diver.Motor.ChamberEmergency || diver.Motor.Seating, chamberLine = diver.Motor.ChamberLine, chamberHose = diver.Profile.ChamberHose,
                    eligible = pair.Value.CanRescue(), vacuumSpeed = diver.Profile.VacuumSpeed, work = diver.Motor.DeckWork, hooked = diver.Motor.Hooked,
                    helpers = diver.Motor.Helpers, ropeSide = diver.Motor.RopeSide, emergency = diver.Motor.EmergencyPull,
                    intake = diver.Interaction.Intake?.ItemId, intakeLength = diver.Interaction.IntakeLength,
                    intakeAppearance = diver.Interaction.IntakeAppearance,
                    visitSlot = diver.Motor.VisitSlot,
                    onDeck = diver.Motor.DeckFrame == diver.Profile.Boat.transform || (diver.Motor.VisitingDeck && !diver.Motor.Climbing), vacuum = diver.Profile.VacuumInHand, vacuumTaken = diver.Profile.VacuumTaken,
                    actionSequence = diver.Interaction.ActionSequence, climb = diver.Motor.Climbing, climbPhase = diver.Motor.ClimbPhase,
                    motion = (int)diver.Interaction.LastMotion,
                    // The grip is boat-relative when climbing, diver-relative for catches, drops and food.
                    grip = !diver.Motor.Climbing && diver.Interaction.LastMotion is
                        (Player.DiveInteraction.Motion.Grab or Player.DiveInteraction.Motion.Scoop or Player.DiveInteraction.Motion.Vacuum or Player.DiveInteraction.Motion.Cast)
                        ? diver.Interaction.PickUpLocal : diver.Motor.GripLocal,
                    optic = diver.Profile.Optic, opticOn = diver.Profile.OpticOn,
                    costume=(byte)diver.Profile.Expedition.costume, armament=diver.tool, swing=diver.swing, forgeMask=diver.Profile.Expedition.ForgeMask,
                    spearPoint=diver.tip, spearDir=diver.aim,
                    suitId = diver.Profile.Suit.id, nickname = diver.Nickname, level = diver.Profile.Level,
                    pitch = diver.Motor.Pitch, movement = diver.Motor.MovementAmount, grounded = diver.Motor.IsGrounded,
                    swimming = diver.Motor.IsSwimming, oxygen = diver.Vitals.Oxygen, depth = diver.Vitals.DepthMeters,
                    activeAttractor = diver.Profile.ActiveAttractor,
                    health = diver.Health.CurrentHealth };
            }
            return state;
        }

        private void PublishWorld()
        {
            var state=CaptureWorld();
            if (server)
            {
                // The cloud gateway forwards this disposable packet as text. Keep
                // snapshots compact and independent of reliable inventory messages.
                string payload = CoopSocket.WorldPrefix + Convert.ToBase64String(SteamWorld.Pack(SteamWorld.Encode(state)));
                string envelope = JsonUtility.ToJson(new CoopEnvelope { peer = 0, message = payload });
                if (socket is CoopSocket cloud) cloud.SendWorld(envelope);
                else socket.Send(envelope);
                return;
            }
            if (!steam && lan==null) { SendTo(0, state); return; }
            var snapshot = SteamWorld.Pack(SteamWorld.Encode(state));
            if (!steam)
            {
                // The LAN client already decodes the compact, independent
                // world frame. Keep harbor receipts on the reliable channel.
                string wire=CoopSocket.WorldPrefix+Convert.ToBase64String(snapshot);
                foreach(var entry in lan.Guests)
                    if(peers.ContainsKey(entry.Key))entry.Value.SendWorld(wire);
                return;
            }
            foreach (var entry in steam.Guests)
                if (peers.ContainsKey(entry.Key)) entry.Value.Send(snapshot, true);
        }

        private static Boats.BoatPrefab.Hold PublicGear(Boats.BoatPrefab.Hold gear) =>
            new Boats.BoatPrefab.Hold
                {
                    deckLit = gear.deckLit, floodLit = gear.floodLit, chillLevel = gear.chillLevel,
                    crownfin = gear.crownfin, fleetTier = gear.fleetTier, hullTier = gear.hullTier,
                    pressureHull = gear.pressureHull, bellGlow = gear.bellGlow, propellers = gear.propellers,
                    bellPressure = gear.bellPressure, bellLowering = gear.bellLowering, bellRetrieval = gear.bellRetrieval,
                    divingBell = gear.divingBell, revision = gear.revision, rescueLevel = gear.rescueLevel,
                    dropLevel = gear.dropLevel, reelLevel = gear.reelLevel
                };

        // The host can query old per-site receipts without loading a prefab.
        // Never send the entire saved ledger or another diver's salvage claims.
        internal static void SurveyReceipts(Inventory.FishingProfile profile,List<Ocean.Seafloor.Site> sites,
            HashSet<string> sent,Action<string> send)
        {
            void Publish(string key)
            {
                if(sent.Contains(key) || !profile.Surveyed(key))return;
                sent.Add(key);
                send(key);
            }
            foreach(var site in sites)
            {
                string key=site.Key;
                Publish(key);
                if(Ocean.MermaidCourt.IsCastle(site))
                    for(int i=0;i<Ocean.MermaidCourt.PearlCount;i++)Publish(Ocean.MermaidCourt.PearlKey(key,i));
            }
        }

        // Same two fields the guest already reads. A full CoopState would
        // serialize empty boat and inventory state for every restored site.
        [Serializable] sealed class SiteReceipt
        {
            public string type="surveyed",surveyedKey;
        }
        void SendSurvey(int id,string key)=>SendMessageToPeer(id,JsonUtility.ToJson(new SiteReceipt{surveyedKey=key}));
        readonly List<Ocean.Seafloor.Site> sonarSites=new();
        private void PublishInventory(int id, Peer peer)
        {
            var diver = peer.Diver;
            // Sonar reaches beyond the 26 m interaction stream. Preload its
            // range on join and before the next two-second HUD scan.
            if(diver.Profile.Expedition.sonar>0 && Time.unscaledTime>=peer.NextSurveyScan)
            {
                peer.NextSurveyScan=Time.unscaledTime+1;
                var sea=Ocean.OceanRenderer.Active;
                if(sea && sea.HasFloor && Ocean.DiscoveryCatalog.Current)
                {
                    sonarSites.Clear();
                    Ocean.Seafloor.Nearby(sea,diver.Body.position,diver.Profile.Stat(Inventory.Gear.Sonar)+8,
                        sonarSites,Ocean.MermaidCourt.Radius);
                    SurveyReceipts(diver.Profile,sonarSites,peer.SentSurveys,key=>SendSurvey(id,key));
                }
            }
            if (peer.SurveyPass != pass)
            {
                peer.SurveyPass = pass;
                if (peer.SentSurveys.Count > 512) peer.SentSurveys.Clear();
                foreach (var mark in landmarks.Values)
                {
                    float range=mark.seal!=null ? 40 : 26;
                    if ((mark.site.position - diver.Motor.View.position).sqrMagnitude > range * range) continue;
                    if(mark.seal!=null)
                        foreach(string key in mark.seal.keys)
                            if(!peer.SentSurveys.Contains(key) && diver.Profile.Surveyed(key))
                            {
                                peer.SentSurveys.Add(key);
                                SendSurvey(id,key);
                            }
                    if(mark.court!=null && (!peer.SentCourts.TryGetValue(mark.key,out int revision) ||
                        revision!=mark.court.revision))
                    {
                        if(peer.SentCourts.Count>=128)peer.SentCourts.Clear();
                        peer.SentCourts[mark.key]=mark.court.revision;
                        SendTo(id,new CoopState {type="court",court=mark.court.order});
                    }
                    if (mark.herb && !peer.SentSurveys.Contains(mark.herbKey) && diver.Profile.Surveyed(mark.herbKey))
                    {
                        peer.SentSurveys.Add(mark.herbKey);
                        SendSurvey(id,mark.herbKey);
                    }
                    if (
                        peer.SentSurveys.Contains(mark.key) || !diver.Profile.Surveyed(mark.key)) continue;
                    peer.SentSurveys.Add(mark.key);
                    SendSurvey(id,mark.key);
                }
            }
            var cargo = diver.Profile.Cargo;
            var gear = diver.Profile.Boat.Storage;
            for(int n=0;n<=LastBoat;n++)
            {
                if(n==peer.Seat/Seats)continue;
                var other=CrewFor(n).boat.Storage;
                if(peer.FleetRevision[n]==other.revision)continue;
                SendTo(id,new CoopState {type="fleet",seat=n,boatGear=PublicGear(other)});
                peer.FleetRevision[n]=other.revision;
            }
            if (peer.SentCargo != cargo.revision || peer.SentBoatGear != gear.revision)
            {
                SendTo(id, new CoopState { type = "cargo", cargo = cargo, boatGear = PublicGear(gear) });
                peer.SentCargo = cargo.revision;
                peer.SentBoatGear = gear.revision;
            }
            if (peer.SentGuide != diver.Profile.Guide || peer.SentReef != diver.Profile.Run || peer.SentCount != diver.Profile.RunCount || peer.SentBand != diver.Profile.RunBand ||
                peer.SentStep != diver.Profile.NextStep)
            {
                peer.SentGuide = diver.Profile.Guide;
                peer.SentReef = diver.Profile.Run;
                peer.SentCount = diver.Profile.RunCount;
                peer.SentBand = diver.Profile.RunBand;
                peer.SentStep = diver.Profile.NextStep;
                SendTo(id, new CoopState { type = "guide", guide = peer.SentGuide, reefRun = peer.SentReef, reefCount = peer.SentCount, reefBand = peer.SentBand, reefStep = peer.SentStep });
            }
            if (peer.SentRevision == peer.Revision) return;
            SendTo(id, new CoopState { type = "inventory", selected = diver.Inventory.SelectedIndex, revision = peer.Revision,
                slots = diver.Inventory.Slots.Select(slot => new CoopSlot { item = slot.Item ? slot.Item.ItemId : null,
                    count = slot.Quantity, catches = slot.Catches.ToArray() }).ToArray(),
                suitId = diver.Profile.Suit.id, storyRewards=diver.Profile.StoryRewards, supportsGear = true, finLevel = diver.Profile.FinLevel, tankLevel = diver.Profile.TankLevel, hasVacuum = diver.Profile.HasVacuum,
                attractorLevel = diver.Profile.AttractorLevel, foodPack = diver.Profile.FoodPack, baitSpeed = diver.Profile.BaitSpeed,
                expedition = diver.Profile.Expedition,
                netLevel = diver.Profile.NetLevel, weightLevel = diver.Profile.WeightLevel,
                devSwimStep = diver.Motor.DevSwimStep, devGod = diver.Profile.GodMode, devAir = diver.Vitals.UnlimitedOxygen,
                optic = diver.Profile.Optic, opticOn = diver.Profile.OpticOn,
                lampLevel = diver.Profile.LampLevel, visionLevel = diver.Profile.VisionLevel,
                silentLevel = diver.Profile.SilentLevel, rescueDisabled = !diver.Profile.AutoRescue, chamberRescue = diver.Profile.ChamberRescue,
                levelOffset = diver.Profile.LevelOffset,
                catchPoints = peer.CatchPoints.Count > 1 ? peer.CatchPoints.ToArray() : null,
                catchPoint = diver.Profile.CatchPoint,
                packLevel = diver.Profile.PackLevel, balance = diver.Profile.Balance, fishLedger = CoopState.PackJournal(diver.Profile.Journal),
                relics = diver.Profile.Relics, giants = diver.Profile.Giants.ToArray(), surveys = diver.Profile.Surveys.ToArray() });
            peer.SentRevision = peer.Revision;
            peer.CatchPoints.Clear();
        }

        private void SendTo(int peer, WorldState state)=>SendMessageToPeer(peer,JsonUtility.ToJson(state));

        private void SendMessageToPeer(int peer,string message)
        {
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
