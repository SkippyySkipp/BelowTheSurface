using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private const float BoatInviteLifetime = 45f;
        private const float BoatInviteRange = 50f;
        private struct BoatInvitation
        {
            public int sender, token, crew;
            public float expires;
        }

        private readonly Dictionary<int, BoatInvitation> boatInvitations = new();
        private readonly Dictionary<int, float> nextBoatInvitation = new();
        private int boatInvitationToken, receivedBoatToken;
        private float receivedBoatExpiry;
        private string receivedBoatMessage;
        private bool boatInvitationPage;
        private bool HasBoatInvitation => receivedBoatToken != 0 && Time.unscaledTime < receivedBoatExpiry;

        private void BoatCommand(string type, int target = 0, int token = 0)
        {
            var order = new CoopInput { type = type, slot = target, revision = token };
            if (PlayerHost) HandleBoatInvitation(1, order);
            else if (myId != 0) Send(order);
        }

        private void DeliverBoatMessage(int id, CoopState message)
        {
            if (id == 1 && PlayerHost) Receive(message);
            else SendTo(id, message);
        }

        private void BoatNotice(int id, string message) =>
            DeliverBoatMessage(id, new CoopState { type = "boatNotice", feedback = message });

        private void HandleBoatInvitation(int id, CoopInput order)
        {
            if (!peers.TryGetValue(id, out var participant)) return;
            if (order.type == "boatInvite")
            {
                float now = Time.unscaledTime;
                if (nextBoatInvitation.TryGetValue(id, out float next) && now < next) return;
                nextBoatInvitation[id] = now + 2f;
                if (id == order.slot || !peers.TryGetValue(order.slot, out var recipient) ||
                    participant.Diver.Health.IsDead || recipient.Diver.Health.IsDead) return;

                int crew = participant.Seat / Seats;
                var invite = new BoatInvitation
                {
                    sender = id, crew = crew, token = ++boatInvitationToken,
                    expires = now + BoatInviteLifetime
                };
                boatInvitations[order.slot] = invite;
                string message = $"{participant.Diver.Nickname} invited you aboard Boat {crew + 1}.";
                DeliverBoatMessage(order.slot, new CoopState
                {
                    type = "boatInvite", guide = invite.token, peer = id, seat = crew, feedback = message
                });
                BoatNotice(id, $"Boat invitation sent to {recipient.Diver.Nickname}.");
                return;
            }

            if (!boatInvitations.TryGetValue(id, out var pending) || order.revision != pending.token) return;
            boatInvitations.Remove(id);
            if (Time.unscaledTime >= pending.expires ||
                !peers.TryGetValue(pending.sender, out var captain) || captain.Seat / Seats != pending.crew)
            {
                BoatNotice(id, "That invitation expired. Ask for a new one.");
                return;
            }
            if (order.type == "boatDecline")
            {
                BoatNotice(pending.sender, $"{participant.Diver.Nickname} declined the boat invitation.");
                BoatNotice(id, "Boat invitation declined.");
                return;
            }

            var destination = CrewFor(pending.crew);
            var origin = CrewFor(participant.Seat / Seats);
            if (!CanBoardFromInvitation(participant, origin, destination) ||
                !CanBoardFromInvitation(captain, destination, destination))
            {
                BoatNotice(id, "Both divers must be nearby and at the surface with their boats anchored. Ask for a new invite.");
                BoatNotice(pending.sender, "The boats must be nearby and anchored before boarding.");
                return;
            }

            // Competitive boats and the host's home berth retain their own progression.
            // A guest may join an available permanent cooperative crew berth.
            int seat = participant.Seat;
            if (!Race && !(PlayerHost && id == 1) && origin != destination)
            {
                int first = pending.crew * Seats;
                for (int n = first; n < first + Seats; n++)
                {
                    if (peers.Values.Any(peer => peer.Seat == n)) continue;
                    seat = n;
                    break;
                }
            }

            bool transfer = seat != participant.Seat;
            int berth = transfer ? seat % Seats : Race ? 1 : Seats;
            var spawn = CrewSpawn(destination.boat, berth);
            if (transfer)
            {
                // Revoke any stale lease and refresh both personal and vessel data.
                authority?.Vehicles[participant.Seat / Seats]?.Reclaim();
                participant.Seat = seat;
                participant.Diver.Profile.AssignVessel(destination.boat);
                participant.Diver.Interaction.SetBoardingPoint(spawn);
                participant.Diver.Root.GetComponent<Player.PlayerDeathController>().SetSpawn(spawn);
                participant.SentCargo = participant.SentBoatGear = -1;
                for (int n = 0; n < participant.FleetRevision.Length; n++) participant.FleetRevision[n] = -1;
                DeliverBoatMessage(id, new CoopState { type = "boatAssignment", seat = seat });
                if (authority)
                    foreach (int other in steam.Guests.Keys)
                        if (other != id && peers.ContainsKey(other))
                            SendTo(other, new CoopState { type = "linkSeat", peer = id, seat = seat });
            }

            MoveDiver(participant, spawn, false);
            participant.OwnerDistance = 3;
            participant.LastMoveAt = Time.unscaledTime;
            string detail = transfer ? "You joined the crew." : "You are visiting. Your home boat stays assigned.";
            BoatNotice(id, $"Aboard Boat {pending.crew + 1}. {detail}");
            BoatNotice(pending.sender, $"{participant.Diver.Nickname} is aboard your boat.");
        }

        private bool CanBoardFromInvitation(Peer peer, Crew origin, Crew destination)
        {
            if (origin == null || destination == null) return false;
            var diver = peer.Diver;
            var motor = diver.Motor;
            return !diver.Health.IsDead && !motor.Carrying && !motor.Carried && !motor.Climbing &&
                !motor.Hooked && !motor.Pulling && !motor.Struggling && !diver.Profile.InCabin &&
                !diver.Vitals.HeadUnderwater &&
                origin.boat.AnchorDown >= 1 && destination.boat.AnchorDown >= 1 &&
                origin.boat.WinchDirection == 0 && destination.boat.WinchDirection == 0 &&
                !origin.boat.Underway && !destination.boat.Underway &&
                (destination.hull.position - origin.hull.position).sqrMagnitude <= BoatInviteRange * BoatInviteRange &&
                (motor.PhysicsPoint - destination.hull.position).sqrMagnitude <= BoatInviteRange * BoatInviteRange;
        }

        private void ClearBoatInvitations(int id)
        {
            boatInvitations.Remove(id);
            nextBoatInvitation.Remove(id);
            foreach (var pair in boatInvitations.Where(pair => pair.Value.sender == id).ToArray())
            {
                boatInvitations.Remove(pair.Key);
                BoatNotice(pair.Key, "The boat invitation was cancelled because the player left.");
            }
        }

        private void ReceiveBoatInvitation(CoopState state)
        {
            if (state.guide <= 0 || string.IsNullOrEmpty(state.feedback)) return;
            receivedBoatToken = state.guide;
            receivedBoatExpiry = Time.unscaledTime + BoatInviteLifetime;
            receivedBoatMessage = state.feedback;
            local.Interaction.ReceiveFeedback(state.feedback + " Open Esc → Boat Invitations.");
            if (panel && boatInvitationPage) ShowBoatInvitations();
            else if (panel && !subPage) ShowPauseHome();
        }

        private void ReceiveBoatNotice(string message)
        {
            local.Interaction.ReceiveFeedback(message);
            if (panel && boatInvitationPage && sessionInfo != null) sessionInfo.text = message;
        }

        private void AnswerBoatInvitation(bool accept)
        {
            if (!HasBoatInvitation) { ShowBoatInvitations(); return; }
            int token = receivedBoatToken;
            receivedBoatToken = 0;
            ShowBoatInvitations();
            BoatCommand(accept ? "boatAccept" : "boatDecline", token: token);
        }

        private void ShowBoatInvitations()
        {
            subPage = boatInvitationPage = true;
            actions.Clear();
            sessionInfo.text = "Invite players aboard • Both boats anchored, within 50 m";
            if (HasBoatInvitation)
            {
                var notice = new Label(receivedBoatMessage) { enableRichText = false };
                notice.style.whiteSpace = WhiteSpace.Normal;
                actions.Add(notice);
                AddAction(actions, "Accept invitation", () => AnswerBoatInvitation(true));
                AddAction(actions, "Decline invitation", () => AnswerBoatInvitation(false));
            }

            var list = new ScrollView(ScrollViewMode.Vertical);
            list.style.maxHeight = 220;
            actions.Add(list);
            if (PlayerHost)
            {
                foreach (var pair in peers)
                    if (pair.Key != 1)
                    {
                        int id = pair.Key;
                        AddAction(list, $"Invite {pair.Value.Diver.Nickname} aboard", () => BoatCommand("boatInvite", id));
                    }
            }
            else if (world?.divers != null)
            {
                foreach (var diver in world.divers)
                    if (diver.id != myId)
                    {
                        int id = diver.id;
                        AddAction(list, $"Invite {diver.nickname} aboard", () => BoatCommand("boatInvite", id));
                    }
            }
            AddAction(actions, "Refresh", ShowBoatInvitations);
            AddAction(actions, "Back", ShowPauseHome);
        }
    }
}
