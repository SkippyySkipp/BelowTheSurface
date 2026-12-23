using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int strikePort;
        bool flanking;
        bool WitnessedEntry(Diver d)
        {
            var boat=d.Profile.Boat;
            var bell=boat.Bell;
            if (!boat.HasBell || !bell.Ready || bell.Lock.owner!=dive.target || bell.Lock.outer!=1 ||
                bell.Lock.openingFromLock || !CabinLock.InLock(bell.Local(boat,d.Body.position))) return false;
            Vector3 sight=d.Body.position+Vector3.up-dive.shark;
            if (sight.sqrMagnitude>144 || Vector3.Dot(sight.normalized,dive.direction)<.2f ||
                bell.Local(boat,dive.shark).z<7.3f) return false;
            return !Physics.Raycast(dive.shark,sight.normalized,sight.magnitude,Physics.DefaultRaycastLayers & ~(1<<d.Root.layer),QueryTriggerInteraction.Ignore);
        }

        void DriveStrike(float dt)
        {
            if (!peers.TryGetValue(dive.target,out var victim)) { Retreat(-dive.direction); return; }
            var boat=victim.Diver.Profile.Boat;
            var bell=boat.Bell;
            if (!bell.Ready || Time.time>phaseUntil) { Retreat(-dive.direction); return; }
            Vector3 window=bell.Window(boat,strikePort);
            Vector3 normal=(window-bell.Point(boat,Vector3.zero)).normalized;
            Vector3 point=flanking ? bell.Point(boat,new Vector3(strikePort==0 ? 7 : -7,0,8.2f)) : DivingBell.Outside(window+normal*.57f,PredatorReach(dive.hunter));
            dive.direction=Vector3.RotateTowards(dive.direction,(point-dive.shark).normalized,dt*5,0);
            dive.shark=Vector3.MoveTowards(dive.shark,point,dt*(flanking?4.5f:7.4f));
            if ((dive.shark-point).sqrMagnitude>.04f) return;
            if (flanking) { flanking=false; return; }
            if (bell.Impact(boat,strikePort))
            {
                foreach(var peer in peers.Values)
                {
                    var diver=peer.Diver;
                    if (!diver.Health.IsDead && DivingBell.Room(bell.Local(boat,diver.Body.position)))
                        diver.Health.ApplyDamage(diver.Health.MaximumHealth);
                }
            }
            Retreat(normal);
        }

        void UpdateMaintenance()
        {
            var bell=boat.Bell;
            bell.OccupiedSeal=false;
            int id=0, port=-1;
            Player.BoatTestPlayer worker=null;
            foreach(var pair in crewPeers)
            {
                var peer=pair.Value;
                var motor=peer.Diver.Motor;
                if (bell.Wreck && !peer.Diver.Health.IsDead)
                {
                    var p=bell.Local(boat,motor.transform.position);
                    if (Mathf.Abs(p.x)<1.36f && Mathf.Abs(p.y)<1.63f && p.z>3.66f && p.z<7.86f)
                        bell.OccupiedSeal=true;
                }
                if (peer.Diver.Health.IsDead || !boat.Condition.Flooded) motor.HasPanel=false;
                if (peer.Diver.Health.IsDead || peer.ZipUntil<=Time.unscaledTime ||
                    peer.MustRelease || peer.GripTarget!=0) continue;
                int site=bell.RepairSite(boat,motor);
                if (site<0 || id!=0 && pair.Key!=bell.Repairer) continue;
                id=pair.Key;
                port=site;
                worker=motor;
            }
            bell.Service(boat,id,port,worker,Mathf.Min(.1f,Time.deltaTime));
        }
    }
}
