using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const float PierEnd=18.38f;
        const float GangwayGap=1.84f;
        static float MooringX(Berth b)=>b.pierWidth>0?b.pierWidth*.245f:1.71f;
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

        // The pier shortcut and the walk-on route share a prompt and one host
        // action. A swimming or jumping player cannot launch by proximity.
        bool AtPier(Berth b,Diver d)
        {
            if(b==null || b.dock==0 || !berths.TryGetValue(b.dock,out var island) ||
                !island.planted || !d.Motor.IsGrounded || d.Motor.IsSwimming || d.Motor.Climbing)return false;
            var point=island.Local(d.Body.position);
            float end=PierEnd+island.pierDepth;
            float approach=island.pierWidth>0?MooringX(island):1.92f;
            if(Mathf.Abs(point.x)<=approach && point.z<=-end+2.13f && point.z>=-end-.27f && Mathf.Abs(point.y)<.75f)
                return true;
            if(point.z>=-end || !homesArt.TryGetValue(island.id,out var home) ||
                !Physics.Raycast(d.Body.position+Vector3.up*.22f,Vector3.down,out var hit,.62f,
                    Player.BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))return false;
            if(home.gangway && hit.transform.IsChildOf(home.gangway))return true;
            if(home.boardingHull && hit.transform.IsChildOf(home.boardingHull))return true;
            var resident=CrewFor(island.seat/Seats);
            return resident!=null && resident.mooredAt==island.id && hit.rigidbody==resident.hull;
        }

        // The sides of the starter pier have fixed hawsers. Bring every hull
        // across the open head. The skiff boards just forward of its port oar.
        // The workboats' float points sit .26 hull units higher in still water.
        const float SkiffOffset=.79f;
        static float Rail(BoatPrefab boat)=>boat.HasWorkDeck?boat.HalfBeam:.94f;
        static Vector3 Slip(Berth shore,BoatPrefab boat)
        {
            float beam=Rail(boat)*boat.transform.lossyScale.x;
            return shore.World(new Vector3(boat.HasWorkDeck?0:-SkiffOffset,
                boat.HasWorkDeck?-.982f:-1.32f,-PierEnd-shore.pierDepth-beam-GangwayGap));
        }
        static Quaternion BerthHeading(Berth shore)=>shore.Rotation*Quaternion.Euler(0,90,0);

        // See ArtSource/Haven/gangway.py. A single plane under the planks
        // keeps the capsule clear of seam edges and the skiff's fixed rail.
        void FitGangway(Island home,Berth b)
        {
            if(home.gangway && home.gangwayDepth==b.pierDepth)return;
            if(home.gangway)
            {
                home.gangway.gameObject.SetActive(false);
                Destroy(home.gangway.gameObject);
            }
            home.gangwayDepth=b.pierDepth;
            home.visibilityVersion=null;
            bool skiff=b.pierDepth==0;
            var root=home.gangway=NewPart("Boarding ramp",home.root,Vector3.back*(PierEnd+b.pierDepth-.04f));
            if(!server)Haven(skiff?"SkiffGangway":"WorkGangway",root,Vector3.zero);
            void Span(float start,float end,float top,float bottom,bool rails)
            {
                var a=new Vector3(0,top,-start);
                var c=new Vector3(0,bottom,-end);
                var plank=NewPart("Gangway",root,(a+c)*.5f);
                plank.localRotation=Quaternion.LookRotation(a-c,Vector3.up);
                float run=Vector3.Distance(a,c);
                Block(plank,Vector3.down*.052f,new Vector3(rails?1.58f:1.17f,.104f,run+.015f));
                if(rails)for(int side=-1;side<=1;side+=2)
                    Block(plank,new Vector3(side*.75f,.33f,.09f),new Vector3(.105f,.74f,run*.8f));
            }
            Span(0,2.22f,.15f,skiff?-.488f:-.86f,true);
            if(skiff)Span(2.22f,3.16f,-.488f,-1.198f,false);
        }

        // The voyage owns exactly one controller, hold and route. When that
        // boat is away, leave its fitted hull and walking surfaces at the pier
        // for the next sailor. Never clone components that run gameplay.
        void FitBoardingHull(Island home,Berth b)
        {
            var crew=CrewFor(b.seat/Seats);
            if(crew==null)return;
            var boat=crew.boat;
            var slip=Slip(b,boat);
            bool present=(crew.hull.position-slip).sqrMagnitude<.16f;
            int finish=System.HashCode.Combine(boat.HullTier,b.keelDesign,b.book.paint,b.pierDepth);
            if(home.boardingHull && home.boardingFinish!=finish)
            {
                home.boardingHull.gameObject.SetActive(false);
                Destroy(home.boardingHull.gameObject);
                home.boardingHull=null;
            }
            if(home.boardingHull)
            {
                bool needed=!present;
                if(home.boardingHull.gameObject.activeSelf!=needed)home.boardingHull.gameObject.SetActive(needed);
                boat.HarborWaterMask=ViewingHarbor && !present?home.boardingHull:null;
                return;
            }
            if(present || !ViewingHarbor && (school.Replica || !OccupiedPier(b.id)))return;
            var docked=home.boardingHull=NewPart("Moored crew boat",home.root,b.Local(slip));
            docked.rotation=BerthHeading(b);
            docked.localScale=boat.transform.lossyScale;
            boat.HarborWaterMask=ViewingHarbor?docked:null;
            home.boardingFinish=finish;
            home.visibilityVersion=null;
            foreach(var source in boat.GetComponentsInChildren<BoxCollider>())
            {
                if(!source.enabled || source.isTrigger || source.attachedRigidbody!=crew.hull)continue;
                var part=NewPart(source.name,docked,boat.transform.InverseTransformPoint(source.transform.position));
                part.localRotation=Quaternion.Inverse(boat.transform.rotation)*source.transform.rotation;
                part.localScale=source.transform.lossyScale/boat.transform.lossyScale.x;
                Block(part,source.center,source.size);
            }
            if(!server && boat.RiggingSource)
            {
                var art=boat.RiggingSource.transform.parent;
                var copy=Instantiate(art,docked,false);
                var block=new MaterialPropertyBlock();
                foreach(var src in art.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var target=copy.Find(src.name)?.GetComponent<MeshRenderer>();
                    if(!target)continue;
                    src.GetPropertyBlock(block);
                    target.SetPropertyBlock(block);
                    for(int slot=0;slot<src.sharedMaterials.Length;slot++)
                    {
                        src.GetPropertyBlock(block,slot);
                        if(!block.isEmpty)target.SetPropertyBlock(block,slot);
                    }
                }
            }
        }

        bool OccupiedPier(int id)
        {
            foreach(var peer in peers.Values)if(peer.Harbor.card.dock==id)return true;
            return false;
        }

        bool ClearToRefit(Berth shore)
        {
            // A larger berth moves the gangway and hull seaward. Never pull
            // either out from under someone waiting to sail.
            foreach(var peer in peers.Values)
            {
                if(peer.Harbor.card.dock!=shore.id)continue;
                var feet=shore.Local(peer.Diver.Body.position);
                if(feet.z<=-PierEnd-shore.pierDepth+.28f && feet.z>=-52 &&
                    Mathf.Abs(feet.x)<25 && Mathf.Abs(feet.y)<5)return false;
            }
            return true;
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
            ShiftHull(crew,Slip(shore,crew.boat),BerthHeading(shore));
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
            if(!AtPier(b,peer.Diver))return "Set sail from the pier or walk onto the boat.";
            if(Race && b.dock!=b.id)
                return DockAt(peer,peer)?"Back home. Walk to your boat to set sail.":"Your home pier is unavailable.";
            var crew=CrewFor(peer.Seat/Seats);
            var d=peer.Diver;
            var shore=berths[b.dock];
            var target=Slip(shore,crew.boat);
            var feet=Quaternion.Inverse(BerthHeading(shore))*(d.Body.position-target);
            float facing=d.Body.eulerAngles.y-shore.heading-90,look=d.Motor.Pitch;
            bool onDeck=feet.y>.01f && feet.y<.26f && !crew.boat.Underway &&
                Mathf.Abs(feet.x)<Rail(crew.boat)*crew.boat.transform.lossyScale.x-.25f;
            if(crew.mooredAt!=0)
            {
                if(crew.mooredAt!=b.dock)
                {
                    if(peers.TryGetValue(crew.mooredAt,out var captain))DockAt(peer,captain);
                    return "Your boat is at the crew pier. Walk to the end to set sail.";
                }
                if(Vector3.ProjectOnPlane(crew.hull.position-target,Vector3.up).sqrMagnitude>4)
                    return "Wait for the boat to reach the pier.";
                LeavePier(crew);
            }
            SetSail(peer);
            // An explicit launch from the deck keeps the sailor over the same
            // plank, looking the same way. The pier and moving-ship shortcut
            // still use the assigned safe crew spawn.
            if(onDeck)
            {
                d.Motor.RestoreMotion(crew.hull.position+crew.hull.rotation*feet,Vector3.zero,0,0,10,crew.hull);
                d.Motor.RestoreLook(Quaternion.Euler(0,crew.hull.rotation.eulerAngles.y+facing,0),look);
            }
            return "Back aboard · Hold K to return to harbor.";
        }

        void DisplayMoorings()
        {
            for(int slot=0;slot<=LastBoat;slot++)
            {
                var crew=CrewFor(slot);
                var boat=crew.boat;
                berths.TryGetValue(crew.mooredAt,out var berth);
                if(ViewingHarbor && berth==null)
                    foreach(var shore in berths.Values)
                        if(shore.planted && shore.seat/Seats==slot){berth=shore;break;}
                if(!ViewingHarbor || berth==null || !homesArt.TryGetValue(berth.id,out var home))
                {
                    crew.aftSpring?.Hide();
                    crew.foreSpring?.Hide();
                    continue;
                }
                crew.foreSpring??=new RescueLine(boat.transform);
                crew.aftSpring??=new RescueLine(boat.transform);
                for(int side=-1;side<=1;side+=2)
                {
                    var post=berth.World(new Vector3(MooringX(berth)*side,.46f,-PierEnd-berth.pierDepth+.18f));
                    float length=boat.HasWorkDeck?(side>0?boat.BowLength:boat.SternLength):0;
                    var frame=home.boardingHull && home.boardingHull.gameObject.activeSelf?home.boardingHull:boat.transform;
                    float station=boat.HasWorkDeck?Mathf.Min(length*.44f,MooringX(berth)*1.18f/frame.lossyScale.z):
                        side>0?1.46f:1.03f;
                    var rail=frame.TransformPoint(-Rail(boat)*.94f,boat.HasWorkDeck?.49f:.47f,
                        side*station);
                    (side>0?crew.foreSpring:crew.aftSpring).Moor(boat,post,rail);
                }
            }
        }
    }
}
