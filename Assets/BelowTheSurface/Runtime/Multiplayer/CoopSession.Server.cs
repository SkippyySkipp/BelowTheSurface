using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private sealed class Peer
        {
            public Diver Diver;
            public int Seat, Revision, SentRevision = -1;
            public string Identity;
            public int SentCargo = -1, PullTarget;
            public float RescueUntil, WinchUntil;
            public bool FinishedStroke;
            public bool Signalling => Time.unscaledTime < RescueUntil && !Diver.Health.IsDead && !Diver.Motor.Climbing;
            public int Acknowledged;
            public float MovementCredit = MovementStep * 2, LastMoveAt;
        }

        // One line per boat. Retain its diver until release, death or disconnect.
        private int rescueTarget;
        private void UpdateRescue()
        {
            if (!server && peers.TryGetValue(1, out var host))
            {
                host.RescueUntil = RescueKey ? Time.unscaledTime + .25f : 0;
                host.PullTarget = rescueTarget;
                host.WinchUntil = WinchKey ? Time.unscaledTime + .2f : 0;
                if (HookKey) ToggleHook(host);
            }
            UpdateWinch();
            if (!peers.TryGetValue(rescueTarget, out var target) || !target.Diver.Motor.Hooked || !target.Signalling || !target.Diver.Motor.IsSwimming)
            {
                rescueTarget = 0;
                foreach (var pair in peers)
                    if (pair.Value.Diver.Motor.Hooked && pair.Value.Signalling && pair.Value.Diver.Motor.IsSwimming)
                    {
                        rescueTarget = pair.Key;
                        target = pair.Value;
                        break;
                    }
            }
            int helpers = 0;
            foreach (var peer in peers.Values)
<<<<<<< HEAD
                if (peer.Signalling && peer.PullTarget == rescueTarget && peer.Diver.Motor.OnDeck && !peer.Diver.Motor.WorkingAnchor) helpers++;
=======
                if (rescueTarget != 0 && peer.Signalling && peer.PullTarget == rescueTarget &&
                    peer.Diver.Motor.DeckWork == 0 && boat.AtBow(peer.Diver.Motor, true))
                {
                    peer.Diver.Motor.DeckWork = 2;
                    helpers++;
                }
>>>>>>> 3f43d60f0bfb6cf3ee10ae4fdee152a701ada236
            foreach (var pair in peers)
            {
                var motor = pair.Value.Diver.Motor;
                int side = 0;
                if (pair.Key == rescueTarget)
<<<<<<< HEAD
                    side = 1; // The rescue winch is fixed on the starboard rail.
                motor.SetRescue(hull.transform, side, helpers);
=======
                    side = motor.RopeSide != 0 ? motor.RopeSide : hull.transform.InverseTransformPoint(motor.transform.position).x < 0 ? -1 : 1;
                motor.SetRescue(boat, side, helpers);
>>>>>>> 3f43d60f0bfb6cf3ee10ae4fdee152a701ada236
            }
            if (!server) ShowRescue(1, helpers);
        }

        private bool BowInput => Application.isFocused && !panel && !local.Motor.MenuOpen && !local.Inventory.IsOpen && !local.Health.IsDead;
        private bool RescueKey => BowInput && UnityEngine.InputSystem.Keyboard.current?.rKey.isPressed == true;
        private bool WinchKey => BowInput && UnityEngine.InputSystem.Keyboard.current?.gKey.isPressed == true;
        private bool HookKey => BowInput && UnityEngine.InputSystem.Keyboard.current?.tKey.wasPressedThisFrame == true;

        private void ToggleHook(Peer peer)
        {
            var motor = peer.Diver.Motor;
            if (boat.AtBow(motor, true) && !peer.Diver.Health.IsDead) motor.Hooked = !motor.Hooked;
        }

        private void UpdateWinch()
        {
            int hands = 0;
            foreach (var peer in peers.Values)
            {
                var motor = peer.Diver.Motor;
                motor.DeckWork = 0;
                if (peer.Diver.Health.IsDead) motor.Hooked = false;
                if (peer.WinchUntil <= Time.unscaledTime || peer.Diver.Health.IsDead || !boat.AtBow(motor, false))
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
            boat.WinchDirection = 0;
            foreach (var peer in peers.Values)
                if (peer.Diver.Motor.DeckWork != 0) peer.FinishedStroke = true;
        }

        private void ShowRescue(int id, int helpers)
        {
<<<<<<< HEAD
            local.Interaction.RescueHint = rescueTarget == 0 ? null :
                id == rescueTarget ? $"Rescue: {helpers}/3 pulling   /   Release R to detach" :
                local.Motor.OnDeck ? $"Hold R to winch diver aboard   /   {helpers}/3" : null;
=======
            var m = local.Motor;
            string hint = null;
            if (id == rescueTarget) hint = $"Rescue: {helpers}/3 pulling   /   Release R to stop";
            else if (m.IsSwimming && m.Hooked) hint = rescueTarget == 0 ? "Hold R to request rescue" : "Rescue line busy";
            else if (boat.AtBow(m, true) && rescueTarget != 0) hint = $"Hold R to pull diver   /   {helpers}/3";
            else if (boat.AtBow(m, true) && (!boat.AtBow(m, false) || Vector3.Dot(m.View.forward, hull.transform.right) > 0))
                hint = m.Hooked ? "[T] Unclip rescue rope" : "[T] Clip on rescue rope";
            else if (boat.AtBow(m, false)) hint = boat.AnchorDown >= 1 || boat.WinchDirection < 0 ? "Hold G to raise anchor" : "Hold G to drop anchor";
            else if (m.OnDeck && rescueTarget != 0) hint = "Diver needs help at bow ropes";
            local.Interaction.RescueHint = hint;
>>>>>>> 3f43d60f0bfb6cf3ee10ae4fdee152a701ada236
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
            nextSnapshot=Time.unscaledTime+SnapshotInterval;
            PublishWorld();
            foreach(var pair in peers) if(pair.Key!=1) {
                var diver=pair.Value.Diver;
                diver.Visuals.DisplayHeld(diver.Inventory.SelectedSlot?.Item);
                diver.Visuals.NetworkVacuum=diver.Profile.UsingVacuum;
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
            if (diver.Health.IsDead) return;
            switch (input.type)
            {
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
                        peer.WinchUntil = input.winch ? now + .45f : 0;
                        diver.Motor.StepNetworkInput(new Vector2(Mathf.Clamp(input.x, -1, 1), Mathf.Clamp(input.z, -1, 1)),
                            input.vertical, input.yaw % 360, input.pitch, input.jump, MovementStep);
                    }
                    break;
                case "hook": ToggleHook(peer); break;
                case "select": diver.Inventory.ToggleSlot(input.slot); break;
                case "swap":
                    if (input.revision == peer.Revision) diver.Inventory.SwapSlots(input.slot, input.specimen);
                    break;
                case "deposit":
                case "withdraw":
                case "pump":
                    if (input.revision != peer.Revision || input.cargoRevision != boat.Storage.revision ||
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
                case "interact":
                case "drop":
                    string feedback = diver.Interaction.ExecuteNetworkAction(input.type == "drop");
                    if (feedback != null) SendTo(id, new CoopState { type = "feedback", feedback = feedback });
                    break;
                case "sell":
                    if (input.revision != peer.Revision) break;
                    if (input.slot == -1 && input.cargoRevision == boat.Storage.revision) diver.Profile.Sell();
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
            diver.Nickname = SteamDiveLobby.CleanName(input.nickname);
            diver.Profile.Load("coop." + key);
            if(PlayerHost) RestoreInventory(diver,InventoryKey+"."+key);
            var peer = new Peer { Diver = diver, Seat = seat, Identity = key, LastMoveAt = Time.unscaledTime };
            diver.Inventory.Changed += () => peer.Revision++;
            diver.Profile.Sold += () => peer.Revision++;
            peers.Add(id, peer);
            observers.Add(diver.Motor.View);
            SendTo(id, new CoopState { type = "joined", peer = id });
            PublishInventory(id, peer);
        }

        private void RemovePeer(int id)
        {
            if (!peers.Remove(id, out var peer)) return;
            peer.Diver.Speech?.Release();
            observers.Remove(peer.Diver.Motor.View);
            peer.Diver.Root.SetActive(false);
            Destroy(peer.Diver.Root);
        }

        private void PublishWorld()
        {
            var state = new CoopState { type = "world", time = Time.time, boatPoint = hull.position, boatRotation = hull.rotation,
                anchorDown = boat.AnchorDown, direction = boat.WinchDirection,
                fish = school.CaptureFish(), drops = school.CaptureDrops(), divers = new DiverPose[peers.Count] };
            if (bowAnchor)
            {
                state.anchorPhase = (int)bowAnchor.State;
                state.anchorElapsed = bowAnchor.Elapsed;
                state.anchorBottom = bowAnchor.Bottom;
            }
            int index = 0;
            foreach (var pair in peers)
            {
                var diver = pair.Value.Diver;
                if (bowAnchor && bowAnchor.Operator == diver.Motor) state.anchorOperator = pair.Key;
                state.divers[index++] = new DiverPose { id = pair.Key, point = diver.Body.position, yaw = diver.Body.eulerAngles.y,
                    boardingRevision = diver.Motor.BoardingRevision, acknowledged = pair.Value.Acknowledged, velocity = diver.Motor.Velocity, fallSpeed = diver.Motor.FallSpeed,
                    groundedAge = diver.Motor.GroundedAge, jumpAge = diver.Motor.JumpAge,
                    heldItem = diver.Inventory.SelectedSlot is { IsEmpty: false } held ? held.Item.ItemId : null,
                    work = diver.Motor.DeckWork, hooked = diver.Motor.Hooked,
                    helpers = diver.Motor.Helpers, ropeSide = diver.Motor.RopeSide,
                    intake = diver.Interaction.LastMotion == Player.DiveInteraction.Motion.Vacuum ? diver.Interaction.Intake?.ItemId : null,
                    onDeck = diver.Motor.OnDeck, vacuum = diver.Profile.UsingVacuum,
                    actionSequence = diver.Interaction.ActionSequence, climb = diver.Motor.Climbing, climbPhase = diver.Motor.ClimbPhase,
                    motion = (int)diver.Interaction.LastMotion, grip = diver.Motor.GripLocal,
                    nickname = diver.Nickname, level = diver.Profile.Level,
                    pitch = diver.Motor.Pitch, movement = diver.Motor.MovementAmount, grounded = diver.Motor.IsGrounded,
                    swimming = diver.Motor.IsSwimming, oxygen = diver.Vitals.Oxygen, depth = diver.Vitals.DepthMeters,
                    health = diver.Health.CurrentHealth };
            }
            SendTo(0, state);
        }

        private void PublishInventory(int id, Peer peer)
        {
            if (peer.SentCargo != boat.Storage.revision)
            {
                SendTo(id, new CoopState { type = "cargo", cargo = boat.Storage });
                peer.SentCargo = boat.Storage.revision;
            }
            if (peer.SentRevision == peer.Revision) return;
            var diver = peer.Diver;
            SendTo(id, new CoopState { type = "inventory", selected = diver.Inventory.SelectedIndex, revision = peer.Revision,
                slots = diver.Inventory.Slots.Select(slot => new CoopSlot { item = slot.Item ? slot.Item.ItemId : null,
                    count = slot.Quantity, catches = slot.Catches.ToArray() }).ToArray(),
                supportsGear = true, tankLevel = diver.Profile.TankLevel, hasVacuum = diver.Profile.HasVacuum,
                packLevel = diver.Profile.PackLevel, balance = diver.Profile.Balance, journal = diver.Profile.Journal.ToArray() });
            peer.SentRevision = peer.Revision;
        }

        private void SendTo(int peer, CoopState state)
        {
            string message=JsonUtility.ToJson(state);
            if (steam)
            {
                if (peer == 0)
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(message);
                    foreach (var entry in steam.Guests)
                        if (peers.ContainsKey(entry.Key)) entry.Value.Send(bytes, true);
                }
                else if (steam.Guests.TryGetValue(peer, out var relay)) relay.Send(message);
            }
            else if(lan==null) socket.Send(JsonUtility.ToJson(new CoopEnvelope {peer=peer,message=message}));
            else if(peer==0) {
                foreach(var entry in lan.Guests) if(peers.ContainsKey(entry.Key)) entry.Value.Send(message);
            } else if(lan.Guests.TryGetValue(peer,out var guest)) guest.Send(message);
        }
    }
}
