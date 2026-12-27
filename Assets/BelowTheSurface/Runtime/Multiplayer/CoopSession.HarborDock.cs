using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const float PierEnd=18.38f;
        static float MooringX(Berth b)=>b.pierWidth*.245f;
        static bool OnShore(Berth b,Vector3 point)
        {
            if(!b.planted)return false;
            var offset=b.Local(point);
            var house=b.book?.Plan;
            return house!=null && house.tier>1 && Mathf.Abs(offset.x)<=house.width+.61f && offset.y>=0 && offset.y<12 &&
                offset.z>=-8.1f && offset.z<house.back+.6f || offset.sqrMagnitude<21*21 || (Mathf.Abs(offset.y)<3 && offset.z<=-PierEnd &&
                offset.z>=-PierEnd-b.pierDepth-.4f && Mathf.Abs(offset.x)<=b.pierWidth*.5f+.35f);
        }

        // The host sends the footprint with the island, so visitors use the same
        // walking surface even before their copy of the owner's hull has loaded.
        void SizePier(Berth b,BoatPrefab boat)
        {
            var scale=boat.transform.lossyScale;
            float width=0,depth=0;
            if(boat.HasWorkDeck)
            {
                // Keep more frontage at the bow for the winches, plus a metre of
                // working room at either end. Round to centimetres for replication.
                float bow=boat.BowLength*scale.z,stern=boat.SternLength*scale.z;
                float beam=boat.HalfBeam*scale.x;
                float span=2+.5f*bow+.25f*stern+beam;
                width=Mathf.Round(100*Mathf.Clamp(span,7,32))*.01f;
                depth=Mathf.Round(100*Mathf.Clamp(2.4f+.68f*beam,3.5f,8))*.01f;
            }
            if(b.pierWidth==width && b.pierDepth==depth)return;
            b.pierWidth=width;b.pierDepth=depth;
            var crew=CrewFor(b.seat/Seats);
            if(crew.mooredAt==b.id)TieUp(crew,b);
        }

        // The last two metres of deck are the boarding point. The host and HUD use
        // the same local bounds, independent of how far the saved route has advanced.
        bool AtPier(Berth b,Diver d)
        {
            if(b==null || b.dock==0 || !berths.TryGetValue(b.dock,out var island) ||
                !island.planted || !d.Motor.IsGrounded || d.Motor.IsSwimming || d.Motor.Climbing)return false;
            var point=island.Local(d.Body.position);
            float end=PierEnd+island.pierDepth;
            float approach=island.pierWidth>0?MooringX(island):1.92f;
            return Mathf.Abs(point.x)<=approach && point.z<=-end+2.13f && point.z>=-end-.27f && Mathf.Abs(point.y)<.75f;
        }

        // Skiffs tie up along the port side. Longer hulls need the open water
        // across the pier head to keep their stern clear of the island.
        static bool Alongside(BoatPrefab boat)=>!boat.HasWorkDeck;
        static float Rail(BoatPrefab boat)=>boat.HasWorkDeck?boat.HalfBeam:.94f;
        static Vector3 Slip(Berth shore,BoatPrefab boat)
        {
            float beam=Rail(boat)*boat.transform.lossyScale.x;
            if(Alongside(boat))return shore.World(new Vector3(-2.62f-beam,-1.32f,-18.02f));
            return shore.World(new Vector3(0,-1.32f,-PierEnd-shore.pierDepth-beam-.58f));
        }
        static void ShiftHull(Crew crew,Vector3 point,Quaternion rotation)
        {
            var boat=crew.boat;
            boat.WinchDirection=0;
            boat.AutoDrop=false;
            boat.AnchorDown=1;
            boat.Underway=false;
            crew.controller.PlaceMoored(point,rotation);
            crew.Moor();
        }

        void MoorFishingBoat(Peer owner)
        {
            int slot=owner.Seat/Seats;
            var crew=CrewFor(slot);
            var boat=crew.boat;
            var shore=LodgeOwner(owner).Harbor.card;
            if(!shore.planted || crew.mooredAt!=0)return;
            SizePier(shore,boat);
            foreach(var other in peers.Values)
            {
                if(other.Diver.Profile.Boat==boat && !other.Diver.Profile.AtHarbor)return;
                if(other.Diver.Motor.VisitSlot==slot+1)return;
            }
            if(authority)authority.HandOver(slot,1);
            boat.PassagePoint=crew.hull.position;
            crew.passageHeading=Quaternion.Euler(0,crew.hull.rotation.eulerAngles.y,0);
            crew.mooredAt=shore.id;
            boat.Uncrewed=true;
            boat.AllAboard=false;
            TieUp(crew,shore);
            PublishMooring(crew);
        }
        static void TieUp(Crew crew,Berth shore)
        {
            var point=Slip(shore,crew.boat);
            point.y=crew.hull.position.y;
            ShiftHull(crew,point,shore.Rotation*Quaternion.Euler(0,Alongside(crew.boat)?180:90,0));
        }
        void LeavePier(Crew crew)
        {
            if(crew.mooredAt==0)return;
            var boat=crew.boat;
            var passage=boat.PassagePoint.Value;
            boat.PassagePoint=null;
            crew.mooredAt=0;
            ShiftHull(crew,passage,crew.passageHeading);
            PublishMooring(crew);
        }
        void PublishMooring(Crew crew)
        {
            foreach(var other in peers.Values)
                if(other.Diver.Profile.Boat==crew.boat)other.Harbor.card.shipDock=crew.mooredAt;
            nextHarbor=0;
        }

        string BoardAtPier(Peer peer)
        {
            var b=peer.Harbor.card;
            if(!AtPier(b,peer.Diver))return "Walk to the end of the pier to board.";
            if(Race && b.dock!=b.id)
                return DockAt(peer,peer)?"Back home. Walk to your boat to set sail.":"Your home pier is unavailable.";
            var crew=CrewFor(peer.Seat/Seats);
            if(crew.mooredAt!=0)
            {
                if(crew.mooredAt!=b.dock)
                {
                    if(peers.TryGetValue(crew.mooredAt,out var captain))DockAt(peer,captain);
                    return "Your boat is at the crew pier. Walk to the end to set sail.";
                }
                var target=Slip(berths[b.dock],crew.boat);
                if(Vector3.ProjectOnPlane(crew.hull.position-target,Vector3.up).sqrMagnitude>4)
                    return "Wait for the boat to reach the pier.";
                LeavePier(crew);
            }
            SetSail(peer);
            return "Back aboard · Hold K to return to harbor.";
        }

        void DisplayMoorings()
        {
            for(int slot=0;slot<=LastBoat;slot++)
            {
                var crew=CrewFor(slot);
                var boat=crew.boat;
                if(!ViewingHarbor || !berths.TryGetValue(crew.mooredAt,out var berth) ||
                    Vector3.ProjectOnPlane(crew.hull.position-Slip(berth,boat),Vector3.up).sqrMagnitude>4)
                {
                    crew.aftSpring?.Hide();
                    crew.foreSpring?.Hide();
                    continue;
                }
                crew.foreSpring??=new RescueLine(boat.transform);
                crew.aftSpring??=new RescueLine(boat.transform);
                for(int side=-1;side<=1;side+=2)
                {
                    var post=berth.World(Alongside(boat)?new Vector3(-1.71f,.46f,side>0?-18.2f:-15.24f):
                        new Vector3(MooringX(berth)*side,.46f,-PierEnd-berth.pierDepth+.18f));
                    float length=boat.HasWorkDeck?(side>0?boat.BowLength:boat.SternLength):2.75f;
                    var rail=boat.transform.TransformPoint(-Rail(boat)*.94f,boat.HasWorkDeck?.49f:.47f,
                        side*Mathf.Min(length*.44f,boat.HasWorkDeck?MooringX(berth)*1.18f/boat.transform.lossyScale.z:3.5f));
                    (side>0?crew.foreSpring:crew.aftSpring).Moor(boat,post,rail);
                }
            }
        }
    }
}
