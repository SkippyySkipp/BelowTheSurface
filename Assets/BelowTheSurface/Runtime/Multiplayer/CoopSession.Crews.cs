using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float nextRouteSave;
        void CheckpointFleet()
        {
            // Only host-owned boats have a bound hold key. A guest must never
            // save replicated positions into their own world.
            if (primary == null) return;
            if(local?.Profile)local.Profile.FlushOrder();
            for (int n=0; n<=LastBoat; n++)
            {
                var crew=CrewFor(n);
                if (crew?.boat && crew.hull) crew.boat.CheckpointRoute(crew.hull.position.z);
            }
        }

        void OnApplicationQuit() => CheckpointFleet();

        private Crew third,fourth,fifth,sixth;
        private BoatPrefab extraTemplate;
        // Manta spans 18.7 m with its wings. Leave space for two fully upgraded
        // boats to pass without having to move an anchored crew after an upgrade.
        private const float LaunchSpacing = 20f;
        private static Vector3 LaunchOffset(int index) =>
            Vector3.right * (((index + 1) / 2) * (index % 2 == 0 ? -1 : 1) * LaunchSpacing);
        private int LastBoat => sixth!=null?5:fifth!=null?4:fourth!=null?3:third!=null?2:secondary!=null?1:0;
        private Crew CrewFor(int index) => index switch {1=>secondary,2=>third,3=>fourth,4=>fifth,5=>sixth,_=>primary};
        private void EnsureFleet(int index,bool replica)
        {
            if(!Race || index<1 || index>=Capacity)return;
            LaunchSecond(replica);

            while(LastBoat<index)
            {
                int n=LastBoat+1;
                var extra=Instantiate(extraTemplate,inactiveRoot,true);
                extra.name="Boat "+(n+1);
                extra.transform.SetPositionAndRotation(extraTemplate.transform.position + LaunchOffset(n),Quaternion.identity);
                extra.transform.SetParent(null,true);
                var crew=new Crew(extra);
                if(n==2)third=crew;else if(n==3)fourth=crew;else if(n==4)fifth=crew;else sixth=crew;
                extra.Resolve=Resolve;
                extra.Divers=1;
                extra.GetComponent<BoatController>().EnableDrift(extra);
                if(replica)ReplicaHull(crew);else crew.Moor();
                if(!server)extra.gameObject.AddComponent<BoatLighting>().Setup(extra,local.Motor.View);
                raceBoats[n]=extra;
                RegisterViews();
            }
        }
        private void RegisterViews()
        {
            var sea=OceanRenderer.Active;
            if(!sea)return;
            sea.Vessel=current.boat;
            sea.ViewCrew=myCrew;
            int slot=0;
            for(int n=0;n<=LastBoat;n++)
            {
                var crew=CrewFor(n);
                if(crew==current)continue;
                switch(++slot)
                {
                    case 1:sea.OtherVessel=crew.boat;break;
                    case 2:sea.ThirdVessel=crew.boat;break;
                    case 3:sea.FourthVessel=crew.boat;break;
                    case 4:sea.FifthVessel=crew.boat;break;
                    case 5:sea.SixthVessel=crew.boat;break;
                }
            }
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
            extraTemplate=Instantiate(reserve,inactiveRoot,true);
            reserve.transform.SetPositionAndRotation(reserve.transform.position + LaunchOffset(1), Quaternion.identity);
            reserve.transform.SetParent(null, true);
            secondary = new Crew(reserve);
            raceBoats[0]=primary.boat;
            raceBoats[1]=reserve;
            BindOtherDeck(local);
            foreach (var peer in peers.Values) BindOtherDeck(peer.Diver);
            if (OceanRenderer.Active) OceanRenderer.Active.OtherVessel = reserve;
            reserve.Resolve = Resolve;
            reserve.Divers = primary.boat.Divers;
            reserve.GetComponent<BoatController>().EnableDrift(reserve);
            if (replica) ReplicaHull(secondary);
            else secondary.Moor();
            if (!server) reserve.gameObject.AddComponent<BoatLighting>().Setup(reserve,local.Motor.View);
        }

        private static Transform CrewSpawn(BoatPrefab vessel,int seat)
        {
            if(seat<vessel.PlayerSpawns.Length)return vessel.PlayerSpawns[seat];
            string label="Crew berth "+(seat+1);
            var spare=vessel.transform.Find(label);
            if(spare)return spare;
            spare=new GameObject(label).transform;
            spare.SetParent(vessel.transform,false);
            var opposite=vessel.PlayerSpawns[seat%3];
            spare.position=opposite.position+vessel.transform.right*.72f;
            spare.rotation=opposite.rotation;
            return spare;
        }

        private void JoinCrew(int seat)
        {
            ReplicaHull(primary);
            EnsureFleet(seat / Seats, true);
            current = CrewFor(seat / Seats);
            RegisterViews();
            var spawn = CrewSpawn(boat,seat%Seats);
            local.Profile.AssignVessel(boat);
            local.Interaction.SetBoardingPoint(spawn);
            BindOtherDeck(local);
            local.Root.GetComponent<Player.PlayerDeathController>().SetSpawn(spawn);
        }

        readonly BoatPrefab[] raceBoats=new BoatPrefab[Capacity];

        void BindOtherDeck(Diver diver)
        {
            if(diver!=null)diver.Motor.VisitableBoats=Race ? raceBoats : null;
        }

        int OpenSeat()
        {
            int occupied=0;
            foreach(var peer in peers.Values)occupied|=1<<peer.Seat;
            for(int seat=0;seat<SessionLimit;seat++)
                if((occupied & (1<<seat))==0)return seat;
            throw new System.InvalidOperationException("No open crew seat");
        }

        // The highest unlocked suit in this world follows the crew, including late joins.
        // Ordinary equipment, money, relics and appearance still belong to the individual.
        void ShareSuit()
        {
            if(Race || peers.Count<2 || (steam && !steam.Hosting))return;
            int tier=1;
            foreach(var peer in peers.Values)tier=Mathf.Max(tier,peer.Diver.Profile.Suit.tier);
            foreach(var peer in peers.Values)peer.Diver.Profile.ReceiveCrewSuit(tier);
            if(steam && steam.Archive)steam.Archive.Soon();
        }

        void ReturnVisitors()
        {
            if(!Race)return;
            foreach(var pair in peers)
            {
                var peer=pair.Value;
                var d=peer.Diver;
                int visit=d.Motor.VisitSlot;
                if(visit==0 || d.Health.IsDead || d.Motor.InGuardianAttack)continue;
                var vessel=raceBoats[visit-1];
                if(Player.BoatTestPlayer.AcceptsVisitors(vessel))continue;
                MoveDiver(peer,CrewSpawn(d.Profile.Boat,0),false);
                peer.OwnerDistance=3;
                peer.LastMoveAt=Time.unscaledTime;
                BoatNotice(pair.Key,"Visit ended. You're back on your own boat.");
            }
        }

        private void PopulationChanged(int count)
        {
            count = Mathf.Clamp(count,1,Capacity);
            for(int n=0;n<=LastBoat;n++)
            {
                var crew=CrewFor(n);
                // Work decks never widen. Their shop still quotes the full crew.
                crew.boat.Divers=Race?1:count;
                FitPassengers(crew,crew.boat.Divers);
            }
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
            ReturnVisitors();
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
            state.driver=vessel.Berthing?VesselState.Berthing:vessel.Driver;
            state.throttle=(sbyte)Mathf.RoundToInt(vessel.Throttle*127);
            state.rudder=(sbyte)Mathf.RoundToInt(vessel.Rudder*127);
            state.stroke=(byte)Mathf.RoundToInt(vessel.Stroke*255);
            state.winchFlags=(byte)((vessel.Manual?64:0)|(vessel.Expanded?128:0)|(vessel.AutoDrop?1:0)|(vessel.WinchLock==BoatPrefab.SuitLock?2:0)|
                (vessel.WinchLock==BoatPrefab.CrewLock?4:0)|(vessel.Underway?8:0)|(vessel.AllAboard?16:0)|(vessel.Uncrewed?32:0));
        }

        private static void InterpolateHull(Crew crew, VesselState from, VesselState to, float t)
        {
            from ??= to;
            // Show the winch at the same buffered instant as the guest's hull.
            crew.playbackAnchor = Mathf.Lerp(from.anchorDown,to.anchorDown,t);
            if (crew.controller && crew.controller.enabled) return;
            if((crew.boat.Driver>0 && crew.boat.Driver==to.driver || to.driver==VesselState.Berthing) && from.driver==to.driver)
            {
                // Use the same buffered time as the hull. Interpolate through
                // stroke phase zero instead of rowing backwards at each wrap.
                crew.boat.Stroke=Mathf.Repeat(Mathf.LerpAngle(from.stroke*(360f/255),to.stroke*(360f/255),t)/360,1);
                crew.boat.Rudder=Mathf.Lerp(from.rudder,to.rudder,t)/127;
                crew.boat.Throttle=Mathf.Lerp(from.throttle,to.throttle,t)/127;
            }
            // A harbor transfer is instantaneous. Never interpolate through the intervening reefs.
            if((to.boatPoint-from.boatPoint).sqrMagnitude>12*12)t=1;
            crew.hull.position = Vector3.Lerp(from.boatPoint, to.boatPoint, t);
            crew.hull.rotation = Quaternion.Slerp(from.boatRotation, to.boatRotation, t);
            // This replica is driven once per rendered frame. On frames without
            // a physics step the deck and camera still need the new pose now.
            crew.hull.PublishTransform();
        }
    }
}
