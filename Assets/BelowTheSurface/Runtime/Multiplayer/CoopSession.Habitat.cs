using UnityEngine;
using BelowTheSurface.Boats;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        void Warn(Peer peer, int id, string message)
        {
            if (Time.unscaledTime < peer.NextWarning) return;
            peer.NextWarning = Time.unscaledTime + 3;
            if (peer.Diver == local) peer.Diver.Interaction.ReceiveFeedback(message);
            else SendTo(id,new CoopState { type = "feedback", feedback = message });
        }

        // Rebuild the waiting order from live divers. Never preempt someone in the doorway.
        void PlanRetrieval()
        {
            var bell = boat.Bell;
            int chosen = 0;
            float first = float.PositiveInfinity;
            foreach (var pair in crewPeers)
            {
                var peer = pair.Value;
                var diver = peer.Diver;
                var m = diver.Motor;
                var air = diver.Vitals;
                var p = bell.Local(boat,m.transform.position);
                bool inLock = bell.Ready && CabinLock.InLock(p);
                bool reserved = pair.Key == reservedSeat;
                bool inside=boat.HasBell && bell.Ready && (inLock || DivingBell.Room(p));
                if (inside || DivingBell.Sheltered(m.transform.position+Vector3.up*.8f))
                {
                    // Hand a low-air arrival to the lock controller. The diver is no
                    // longer a winch target while the vestibule finishes draining.
                    m.Seating=inLock && reserved && bell.Lock.owner==pair.Key && bell.Lock.water>0 &&
                        (m.ChamberEmergency || m.Seating) && !diver.Health.IsDead && !m.Carried;
                    if (m.Hooked || m.ChamberLine || m.Pulling)
                    {
                        m.Hooked=m.ChamberLine=m.ChamberEmergency=false;
                        m.SetRescue(boat,0,0,false);
                        peer.RescueUntil=0;
                        foreach (var helper in crewPeers.Values)
                            if (helper.PullTarget==pair.Key)
                            {
                                if (helper.Signalling) helper.ReleaseRequired=true;
                                helper.PullTarget=0;
                                helper.RescueUntil=0;
                            }
                    }
                    peer.ToBoat=false;
                    m.ChamberEmergency=false;
                    if (m.Seating) { chosen=pair.Key; first=-1; }
                    continue;
                }
                m.Seating=false;
                bool canUse = !m.Carried && !m.Carrying && boat.HasBell && bell.Ready && m.ChamberLine && m.Hooked &&
                    !diver.Health.IsDead && !m.Climbing && diver.Profile.ChamberRescue;
                peer.ToBoat = false;
                if (!canUse || inLock || !m.IsSwimming || !air.HeadUnderwater || air.UnlimitedOxygen || air.DrainRate <= 0)
                {
                    m.ChamberEmergency = false;
                    continue;
                }
                float remaining = air.Oxygen / air.DrainRate;
                float speed = m.RetrievalSpeed(boat, Mathf.Max(1,m.Helpers));
                float arrival = bell.RescueDistance(boat,p) / speed;
                float preparation = (1-bell.Lock.water)*boat.pumpSeconds + (1-bell.Lock.outer)*boat.unzipSeconds;
                bool waiting = bell.Lock.Busy && bell.Lock.owner != pair.Key;
                float wait = waiting ? (bell.Lock.pump < 0 ? bell.Lock.water : 1)*boat.pumpSeconds + 3*boat.unzipSeconds + 2 : 0;
                float required = Mathf.Max(arrival,wait+preparation) + Vector3.Distance(bell.Approach(boat),bell.Point(boat,new(0,-1.18f,5.75f)))/speed + boat.unzipSeconds + boat.pumpSeconds;
                if (!m.ChamberEmergency && remaining > required + m.RescueMargin) continue;
                float surface = Vector3.Distance(m.transform.position,boat.RescuePoint(1))/speed;
                if (m.EmergencyPull && !m.ChamberEmergency || !reserved && remaining < required && surface < remaining && surface < required)
                {
                    peer.ToBoat = true;
                    m.ChamberEmergency = false;
                    Warn(peer,pair.Key,"Airlock delayed  ·  Pulling to boat");
                    continue;
                }
                if (remaining < required) Warn(peer,pair.Key,"Low air  ·  Safe arrival uncertain");
                m.ChamberEmergency = true;
                if (waiting || remaining >= first) continue;
                first = remaining;
                chosen = pair.Key;
            }
            reservedSeat = chosen;
        }

        void PrepareRescue(ref int actor, ref Vector3 waist, ref bool held)
        {
            if (reservedSeat == 0 || !crewPeers.TryGetValue(reservedSeat,out var peer)) return;
            var bell = boat.Bell;
            actor = reservedSeat;
            var p = bell.Local(boat,peer.Diver.Motor.transform.position);
            // Request the outer seal remotely. Do not close on a partially crossed capsule.
            waist = CabinLock.InLock(p) ? p : new Vector3(0,-.38f,8.35f);
            held = !CabinLock.InLock(p) || p.z < 6.15f;
        }
    }
}
