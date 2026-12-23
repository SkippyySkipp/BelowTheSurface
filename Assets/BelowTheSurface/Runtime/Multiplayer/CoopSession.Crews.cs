using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private Crew third,fourth;
        private BoatPrefab extraTemplate;
        // Manta spans 18.7 m with its wings. Leave space for two fully upgraded
        // boats to pass without having to move an anchored crew after an upgrade.
        private const float LaunchSpacing = 20f;
        private static Vector3 LaunchOffset(int index) =>
            Vector3.right * (((index + 1) / 2) * (index % 2 == 0 ? -1 : 1) * LaunchSpacing);
        private int LastBoat => fourth!=null?3:third!=null?2:secondary!=null?1:0;
        private Crew CrewFor(int index) => index switch {1=>secondary,2=>third,3=>fourth,_=>primary};
        private void EnsureFleet(int index,bool replica)
        {
            if(index<1)return;
            LaunchSecond(replica);
            if(!Race || index>3)return;
            while(LastBoat<index)
            {
                int n=LastBoat+1;
                var extra=Instantiate(extraTemplate,inactiveRoot,true);
                extra.name="Boat "+(n+1);
                extra.transform.SetPositionAndRotation(extraTemplate.transform.position + LaunchOffset(n),Quaternion.identity);
                extra.transform.SetParent(null,true);
                var crew=new Crew(extra);
                if(n==2)third=crew;else fourth=crew;
                extra.Resolve=Resolve;
                extra.Divers=1;
                extra.GetComponent<BoatController>().EnableDrift(extra);
                if(replica)ReplicaHull(crew);else crew.Moor();
                if(!server)extra.gameObject.AddComponent<BoatLighting>().Setup(extra,local.Motor.View);
                RegisterViews();
            }
        }
        private void RegisterViews()
        {
            var sea=OceanRenderer.Active;
            if(!sea)return;
            sea.Vessel=current.boat;
            sea.OtherVessel=primary==current?secondary?.boat:primary.boat;
            sea.ThirdVessel=current==third || current==fourth ? secondary.boat : third?.boat;
            sea.FourthVessel=current==fourth ? third?.boat : fourth?.boat;
        }

        private static void ReplicaHull(Crew crew)
        {
            crew.hull.GetComponent<BoatController>().enabled = false;
            crew.hull.interpolation = RigidbodyInterpolation.None;
            crew.hull.isKinematic = true;
        }

        private void LaunchSecond(bool replica)
        {
            if (secondary != null) return;
            if(Race)extraTemplate=Instantiate(reserve,inactiveRoot,true);
            reserve.transform.SetPositionAndRotation(reserve.transform.position + LaunchOffset(1), Quaternion.identity);
            reserve.transform.SetParent(null, true);
            secondary = new Crew(reserve);
            if (OceanRenderer.Active) OceanRenderer.Active.OtherVessel = reserve;
            reserve.Resolve = Resolve;
            reserve.Divers = primary.boat.Divers;
            reserve.GetComponent<BoatController>().EnableDrift(reserve);
            if (replica) ReplicaHull(secondary);
            else
            {
                if (PlayerHost && !Race) reserve.LoadHold(InventoryKey + ".second");
                secondary.Moor();
            }
            if (!server) reserve.gameObject.AddComponent<BoatLighting>().Setup(reserve,local.Motor.View);
        }

        private static Transform CrewSpawn(BoatPrefab vessel,int seat)
        {
            if(seat<vessel.PlayerSpawns.Length)return vessel.PlayerSpawns[seat];
            var spare=vessel.transform.Find("Fourth diver");
            if(spare)return spare;
            spare=new GameObject("Fourth diver").transform;
            spare.SetParent(vessel.transform,false);
            spare.localPosition=new Vector3(.54f,.16f,-.63f);
            return spare;
        }

        private void JoinCrew(int seat)
        {
            ReplicaHull(primary);
            if (seat >= Seats)
            {
                EnsureFleet(seat/Seats,true);
                current=CrewFor(seat/Seats);
                RegisterViews();
            }
            var spawn = CrewSpawn(boat,seat%Seats);
            local.Profile.AssignVessel(boat);
            local.Interaction.SetBoardingPoint(spawn);
            local.Root.GetComponent<Player.PlayerDeathController>().SetSpawn(spawn);
        }

        private void PopulationChanged(int count)
        {
            count = Mathf.Clamp(count,1,Capacity);
            for(int n=0;n<=LastBoat;n++)CrewFor(n).boat.Divers=Race?1:count;
            school.SetPopulation(count);
            if (!server) local.Root.GetComponent<Inventory.FishingHUD>().RefreshOnline();
        }

        private static bool SharedPurchase(CoopInput order) =>
            order.type is "hull" or "supply" or "bellBuy" or "bellOptics" or "propeller" or "bellUpgrade" or "refrigerate"
            || order.type == "pump" && order.slot >= 3;

        private void UpdateCrews()
        {
            if (secondary == null) { UpdateRescue(); return; }
            for(int n=0;n<=LastBoat;n++)CrewFor(n).members.Clear();
            foreach (var pair in peers) CrewFor(pair.Value.Seat / Seats).members.Add(pair.Key,pair.Value);
            try
            {
                for(int n=0;n<=LastBoat;n++){current=CrewFor(n);UpdateRescue();}
            }
            finally { current = primary; }
        }

        private static void CaptureVessel(Crew crew, VesselState state)
        {
            var vessel = crew.boat;
            var bell = vessel.Bell;
            state.boatPoint = crew.hull.position;
            state.boatRotation = crew.hull.rotation;
            state.manualTarget = crew.target;
            state.lights = vessel.HasBell ? bell.Lights : null;
            state.bellWreck = bell.Wreck;
            state.draining = bell.Pumping;
            state.shallow = bell.shallow;
            state.repairer = bell.Repairer;
            state.repairWindow = bell.RepairWindow;
            state.ingress = bell.Ingress;
            state.progress = bell.Progress;
            state.bellLock = bell.Lock;
            state.bellOccupants = bell.Occupants;
            state.bellTarget = bell.Target;
            state.bellDepth = bell.Depth;
            state.bellDirection = bell.Direction;
            state.bellBlocked = bell.Blocked;
            state.anchorDown = vessel.AnchorDown;
            state.anchorBottom = crew.anchorBottom;
            state.direction = vessel.WinchDirection;
            state.winchFlags=(byte)((vessel.AutoDrop?1:0)|(vessel.WinchLock==BoatPrefab.SuitLock?2:0)|
                (vessel.WinchLock==BoatPrefab.CrewLock?4:0)|(vessel.Underway?8:0));
        }

        private static void InterpolateHull(Crew crew, VesselState from, VesselState to, float t)
        {
            from ??= to;
            // Show the winch at the same buffered instant as the guest's hull.
            crew.playbackAnchor = Mathf.Lerp(from.anchorDown,to.anchorDown,t);
            crew.hull.position = Vector3.Lerp(from.boatPoint, to.boatPoint, t);
            crew.hull.rotation = Quaternion.Slerp(from.boatRotation, to.boatRotation, t);
        }
    }
}
