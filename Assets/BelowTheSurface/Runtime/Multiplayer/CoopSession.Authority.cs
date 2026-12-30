using BelowTheSurface.Boats;
using BelowTheSurface.Player;
using UnityEngine;
using PoseFrame = BelowTheSurface.Multiplayer.ClientAuthPlayerController.Frame;
using static BelowTheSurface.Multiplayer.ClientAuthPlayerController;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        SteamLobbyManager authority;
        bool scriptedMotion;

        internal void NetworkFailure(string reason)
        {
            if (enabled && !leaving) Disconnect(reason);
        }

        void StopAuthority()
        {
            if (!authority) return;
            authority.StopSession();
            authority = null;
            // SteamDiveLobby restores the pre-lobby background setting on End().
        }

        internal Rigidbody SharedHull(int slot) =>
            slot >= 0 && slot <= LastBoat ? CrewFor(slot)?.hull : null;

        internal bool MayDrive(int id, int slot)
        {
            if (!peers.TryGetValue(id, out var peer) || peer.Seat / Seats != slot || peer.Diver.Health.IsDead)
                return false;
            var vessel = CrewFor(slot).boat;
            return !vessel.Manual && !peer.Diver.Profile.AtHarbor && !vessel.Uncrewed && (vessel.Underway || vessel.WinchDirection != 0);
        }

        readonly byte[] directPose = new byte[DirectView.Size];
        internal void SendDirect(PoseFrame frame)
        {
            if (!steam || steam.Hosting || steam.Links.Count == 0) return;
            DirectView.Pack(directPose, frame);
            var bytes = new System.ArraySegment<byte>(directPose);
            foreach (var link in steam.Links.Values)
                if (link.channel is { Connected:true } && avatars.TryGetValue(link.id, out var remote) &&
                    (remote.Body.position - local.Body.position).sqrMagnitude < 110 * 110)
                    link.channel.SendNet(bytes, true);
        }

        void SendOwnedMovement(bool input)
        {
            var player = authority.Player;
            var motor = local.Motor;
            motor.Replica = !placed || !player || !player.IsOwner || scriptedMotion || local.Health.IsDead;
            if (motor.Replica) return;

            byte visitSlot=motor.VisitSlot;
            var deck=visitSlot!=0 ? CrewFor(visitSlot-1).hull : hull;
            bool aboard = motor.DeckFrame == deck.transform;
            var flags = (byte)((aboard ? Riding : 0) | (motor.IsSwimming ? Swimming : 0) |
                (motor.IsGrounded ? Grounded : 0) | (motor.Climbing ? Climbing : 0));
            if (input)
            {
                if (WinchKey) flags |= Winch;
                if (RescueKey) flags |= Rescue;
                if (Interacting) flags |= Airlock;
                if (ReleaseKey) flags |= ClientAuthPlayerController.Release;
            }
            var point = motor.PhysicsPoint;
            if (aboard || motor.Climbing)
                point = Quaternion.Inverse(deck.rotation) * (point - deck.position);
            player.SendPose(new PoseFrame {
                revision = boardingRevision, flags = flags, visitSlot = visitSlot, rescue = rescueTarget,
                point = point, velocity = motor.Velocity, fall = motor.FallSpeed,
                yaw = local.Body.eulerAngles.y, pitch = motor.Pitch, move = motor.MovementAmount,
                grip = motor.GripLocal, phase = motor.ClimbPhase
            });
        }

        void ReceiveOwnerState(DiverPose pose, CoopState state)
        {
            var motor = local.Motor;
            bool forced = pose.carried || pose.health <= 0 || CapturedBy(state,pose.id);
            // Only an explicit warp, spawn, death or assisted carry displaces the
            // local controller. Ordinary echoes never replay an owner's input.
            if (!placed || boardingRevision != pose.boardingRevision || forced || scriptedMotion)
            {
                if (motor.Climbing) motor.SetReplicaClimb(null, default, 1);
                motor.RestoreMotion(RenderPoint(pose, state), pose.velocity, pose.fallSpeed,
                    pose.groundedAge, pose.jumpAge, pose.onDeck ? CrewFor(pose.Deck).hull : null);
                if (!placed || boardingRevision != pose.boardingRevision)
                    motor.RestoreLook(Quaternion.Euler(0, pose.yaw, 0), pose.pitch);
                motor.SetNetworkState(pose.swimming, pose.grounded, pose.movement);
            }
            scriptedMotion = forced;
            boardingRevision = pose.boardingRevision;
            local.Visuals.ObserveAction(pose.actionSequence, (DiveInteraction.Motion)pose.motion, Resolve(pose.intake),
                pose.grip, pose.intakeLength, pose.intakeAppearance);
            local.Vitals.ApplyNetworkState(pose.oxygen, pose.depth);
            local.Health.ApplyNetworkState(pose.health);
            placed = true;
        }

        internal void AcceptOwnerPose(int id, PoseFrame frame)
        {
            if (id <= 1 || !peers.TryGetValue(id, out var peer) || !frame.Valid ||
                frame.sequence <= peer.Acknowledged || peer.Diver.Health.IsDead) return;
            var diver = peer.Diver;
            var motor = diver.Motor;
            if (!motor.Replica || motor.RaftSeat || motor.InGuardianAttack || motor.Carried || frame.revision != motor.BoardingRevision) return;
            int home=peer.Seat/Seats;
            int slot=frame.visitSlot==0 ? home : frame.visitSlot-1;
            if(frame.visitSlot!=0 && (!Race || slot==home || slot>LastBoat ||
                !BoatTestPlayer.AcceptsVisitors(CrewFor(slot).boat)))
            {
                if(!motor.VisitingDeck)motor.CorrectOwner();
                return;
            }
            var crew=CrewFor(slot);
            var vessel = crew.boat;
            bool riding = frame.Has(Riding), climbing = frame.Has(Climbing);
            if(motor.HelmBoat)
            {
                // A piloting client may look around but cannot drive a second
                // avatar or alter their deck-space position through pose input.
                peer.Acknowledged=frame.sequence;
                motor.RestoreLook(Quaternion.Euler(0,frame.yaw,0),frame.pitch);
                motor.HoldWheel();
                return;
            }
            // The dock never grants a ride on the voyage hull. Only the
            // confirmed Set Sail transition changes the boarding revision.
            if (diver.Profile.AtHarbor && (riding || climbing))
            {
                motor.CorrectOwner();
                return;
            }
            Vector3 prior = motor.PhysicsPoint;
            Vector3 point = riding || climbing ? crew.hull.position + crew.hull.rotation * frame.point : frame.point;
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - peer.LastMoveAt, 0, .6f);
            // Spend elapsed distance, never grant a fresh allowance per packet.
            // Deck-relative offsets cancel hull motion even during guarded jumps.
            float rate = Mathf.Max(10, 6 * motor.FinMultiplier * (1 + motor.DevSwimStep * .25f))
                + motor.Current.magnitude + motor.LegendFlow.magnitude;
            if(motor.PoweredGrip || motor.LifeVest)rate+=motor.LifeVest?2.85f:2.45f;
            if (motor.Pulling || motor.Struggling || motor.Seating) rate = Mathf.Max(rate, 32);
            float available = Mathf.Min(4 + rate * .6f, peer.OwnerDistance + rate * dt);
            float distance = Vector3.Distance(prior, point);
            bool outside = (riding || climbing) && (
                Mathf.Abs(frame.point.x) > (vessel.HasWorkDeck ? vessel.HalfBeam : 1.6f) + 2 ||
                frame.point.z > (vessel.HasWorkDeck ? vessel.BowLength : 3.4f) + 2 ||
                frame.point.z < -(vessel.HasWorkDeck ? vessel.SternLength : 3.4f) - 2 ||
                frame.point.y < (climbing ? -4 : -1) || frame.point.y > 4);
            if (outside || distance > available || (DivingBell.Reconcile(prior, point, id) - point).sqrMagnitude > .01f)
            {
                motor.CorrectOwner();
                return;
            }
            peer.LastMoveAt = now;
            peer.OwnerDistance = available - distance;
            peer.Acknowledged = frame.sequence;
            peer.RescueUntil = frame.Has(Rescue) ? now + .45f : 0;
            peer.PullTarget = frame.rescue;
            if (!frame.Has(Rescue)) peer.ReleaseRequired = false;
            peer.LetGo = frame.Has(ClientAuthPlayerController.Release);
            peer.RecallUntil = peer.LetGo ? now + .26f : 0;
            peer.ZipUntil = frame.Has(Airlock) ? now + .22f : 0;
            peer.WinchUntil = BoatPrefab.AnchorsEnabled && frame.Has(Winch) ? now + .45f : 0;

            if (climbing || motor.Climbing)
                motor.SetReplicaClimb(climbing ? crew.hull.transform : null, frame.grip, frame.phase);
            if (riding && motor.OnDeck && frame.move > 0)
                diver.Profile.WalkDeck(Mathf.Min(distance, dt * 5));
            motor.SetNetworkState(frame.Has(Swimming), frame.Has(Grounded), frame.move);
            if(motor.PoweredGrip && CanDrive(diver,peer.Harbor.card))
            {
                float use=ThrustSeconds(frame,dt,motor.View.forward,motor.Velocity,point-prior,motor.Current+motor.LegendFlow);
                if(use>0 && motor.ScooterClear(Quaternion.Euler(frame.pitch,frame.yaw,0)*Vector3.forward,0))
                    motor.PoweredStroke+=use;
            }
            motor.AcceptReplicaPose(point, frame.velocity, frame.fall, riding ? crew.hull : null);
            if (riding) diver.Profile.CheckBoarding();
            motor.RestoreLook(Quaternion.Euler(0, frame.yaw, 0), frame.pitch);
        }
    }
}
