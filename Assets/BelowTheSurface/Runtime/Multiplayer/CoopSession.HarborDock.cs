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
            var resident=CrewFor(island.seat/Seats);
            return resident!=null && resident.mooredAt==island.id && hit.rigidbody==resident.hull;
        }

        // The sides of the starter pier have fixed hawsers. Bring every hull
        // across the open head. The skiff boards just forward of its port oar.
        // The workboats' float points sit .26 hull units higher in still water.
        const float SkiffOffset=.79f;
        static float Rail(BoatPrefab boat)=>boat.HasWorkDeck?boat.HalfBeam:boat.SkiffWidth;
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

        // Only the live boat can be boarded. When the crew departs, draw
        // the gangway in rather than creating a second copy of their ship.
        void SetGangway(Island home,Berth shore)
        {
            if(!home.gangway)return;
            bool ready=CrewFor(shore.seat/Seats)?.mooredAt==shore.id;
            if(home.gangway.gameObject.activeSelf!=ready)home.gangway.gameObject.SetActive(ready);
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
            crew.castingOff=crew.poweredWinch=false;
            boat.WinchDirection=0;
            boat.AutoDrop=false;
            crew.controller.PlaceMoored(point,rotation);
            crew.Moor();
        }

        void MoorFishingBoat(Peer owner)
        {
            int slot=owner.Seat/Seats;
            var crew=CrewFor(slot);
            var boat=crew.boat;
            var shore=LodgeOwner(owner).Harbor.card;
            if(!shore.planted || crew.mooredAt!=0 || crew.approachDuration>0)return;
            SizePier(shore,boat);
            foreach(var other in peers.Values)
            {
                if(other.Diver.Profile.Boat==boat && !other.Diver.Profile.AtHarbor)return;
                if(other.Diver.Motor.VisitSlot==slot+1)return;
            }
            if(authority)authority.HandOver(slot,1);
            boat.Manual=false;
            boat.FirstDiveSite=ChartFirstDive(crew,shore);
            boat.FirstDiveMoored=false;
            crew.harborOrigin=crew.hull.position;
            boat.PassagePoint=crew.harborOrigin;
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
        // A dedicated co-op crew can outlive its first member. The surviving
        // skipper keeps the same map location, never the previous owner's save.
        void PassHomePort(Crew crew,Berth former)
        {
            if(Race || !former.planted)return;
            Berth next=null;
            foreach(var member in peers.Values)
            {
                var berth=member.Harbor.card;
                if(member.Diver.Profile.Boat==crew.boat && member.Harbor.arrived && (next==null || berth.seat<next.seat))next=berth;
            }
            if(next==null)return;
            next.coast=former.coast;
            next.approach=former.approach;
            next.heading=former.heading;
            next.pierWidth=former.pierWidth;
            next.pierDepth=former.pierDepth;
            next.shoreSeed=former.shoreSeed;
            next.planted=true;
            former.planted=false;
            if(crew.mooredAt==former.id)crew.mooredAt=next.id;
            foreach(var member in peers.Values)
                if(member.Harbor.card.dock==former.id)member.Harbor.card.dock=next.id;
            berths[next.id]=next;
            if(homesArt.TryGetValue(former.id,out var old))old.root.gameObject.SetActive(false);
            PublishMooring(crew);
        }

        void PublishMooring(Crew crew)
        {
            foreach(var other in peers.Values)
                if(other.Diver.Profile.Boat==crew.boat)other.Harbor.card.shipDock=crew.mooredAt;
            nextHarbor=0;
        }

        const int DiveStep=2;
        const float DiveLipMargin=1.5f;
        // Include the north chart room, south ramps and visiting boat, with
        // room left for the largest workboat to stop and turn at the light.
        const float QuayClearance=48, RigClearance=36, StackClearance=26;

        internal readonly struct DiveApproach
        {
            readonly Vector3 start,forward;
            readonly float length;

            internal DiveApproach(int seed,Vector3 coast,Quaternion heading)
            {
                start=coast;
                forward=heading*Vector3.back;
                // Reserve the lane before departure and across refits. Include
                // the longest pier and the short return-voyage route.
                length=64;
                if(forward.z<=.35f)return;
                for(int d=20;d<=200;d+=DiveStep)
                {
                    var point=start+forward*d;
                    if(point.z>Ocean.Seafloor.FirstShelfLip(seed,point.x)-DiveLipMargin)break;
                    length=Mathf.Max(length,d);
                }
            }

            internal bool Near(Vector3 point,float clearance)
            {
                var offset=point-start;
                offset.y=0;
                float along=Mathf.Clamp(Vector3.Dot(offset,forward),0,length);
                return (offset-forward*along).sqrMagnitude<clearance*clearance;
            }

            internal bool Blocked(Ocean.FarSound sites)
            {
                if(Near(sites.quay,QuayClearance) ||
                   sites.derrick!=default && Near(sites.derrick,RigClearance))return true;
                if(sites.teeth!=default)
                    for(int n=0;n<3;n++)if(Near(sites.Stack(n),StackClearance))return true;
                return false;
            }
        }

        // The boat is tied broadside. Follow the centre of the pier out from
        // the house, independent of which end of the boat faces the helm.
        Vector3? ChartFirstDive(Crew crew,Berth shore)
        {
            var sea=Ocean.OceanRenderer.Active;
            if(Race || !sea || !sea.HasFloor)return null;
            var boat=crew.boat;
            var forward=shore.Rotation*Vector3.back;
            var facing=Quaternion.LookRotation(forward);
            var origin=shore.coast;
            origin.y=sea.Settings.waterLevel;
            float berthDistance=Vector3.Dot(Slip(shore,boat)-origin,forward);
            boat.SailingSize(out float beam,out _,out float stern);
            var previous=origin+forward*berthDistance;
            Vector3? best=null;
            // Keep a safe short route for a returning crew with a home facing
            // away from the nursery. Never send them down the length of the dock.
            bool towardDrop=forward.z>.35f && previous.z<Ocean.Seafloor.FirstShelfLip(sea.FloorSeed,previous.x);
            int range=towardDrop?160:28;
            // Sample at fixed distances from the house so refitting the hull
            // or extending the pier doesn't move the light along the shelf.
            int first=(Mathf.FloorToInt(berthDistance/DiveStep)+1)*DiveStep;
            for(int distance=first;distance<=berthDistance+range;distance+=DiveStep)
            {
                var point=origin+forward*distance;
                float metres=distance-berthDistance;
                if(towardDrop && point.z>Ocean.Seafloor.FirstShelfLip(sea.FloorSeed,point.x)-DiveLipMargin)break;
                if(Ocean.ReturnCurrent.Radius(point)>=Ocean.ReturnCurrent.Warning ||
                    !crew.controller.ClearOfStacks(previous,point,facing))break;
                previous=point;
                // Allow room to swing the stern away from the pier before
                // checking a hull turned squarely onto the outbound course.
                if(metres<stern+beam)continue;
                if(SafeCourse(boat,point,facing).Blocked || crew.controller.UnderKeel(point,facing,out _)<=0)break;
                if(metres<12)continue;
                float depth=sea.Settings.waterLevel-Ocean.Seafloor.Height(point);
                if(depth is >=7 and <=14)best=point;
            }
            return best;
        }

        const string WalkToOars = "Face the oars and press [E] to row.";
        const string WalkToWheel = "Face the wheel and press [E] to steer.";
        bool CanJoinVoyage(Berth b)=>!Race && b.shipDock==0 && TryLodge(b,out _);

        string BoardAtPier(Peer peer)
        {
            var b=peer.Harbor.card;
            if(!AtPier(b,peer.Diver))return "Set sail from the pier or walk onto the boat.";
            var crew=CrewFor(peer.Seat/Seats);
            var vessel=crew.boat;
            if(crew.mooredAt==0)
            {
                if(!CanJoinVoyage(b) || !peer.Harbor.arrived || b.seat!=peer.Seat ||
                    !peers.TryGetValue(b.id,out var member) || member!=peer ||
                    !peer.Diver.Profile.AtHarbor || peer.Diver.Profile.Boat!=vessel)
                    return "Return to your crew's pier.";
                if(crew.approachDuration>0 || vessel.Berthing)return "Wait for the boat to reach the pier.";
                BoardVoyage(crew,peer);
                return null;
            }
            // At another captain's pier, the explicit Return action moves only
            // the visitor to their own landing. Neither ship casts off.
            if(Race && b.dock!=b.id)
            {
                if(crew.mooredAt!=b.id || !b.planted || !DockAt(peer,peer))
                    return "Walk across the bridge to your own pier.";
                return null;
            }
            if(crew.mooredAt!=b.dock)return "Walk across the bridge to your own pier.";
            var port=berths[b.dock];
            if((crew.hull.position-Slip(port,vessel)).sqrMagnitude>.32f)return "Wait for the boat to reach the pier.";
            // Validate before touching the mooring. Don't retract the ramp
            // under someone who hasn't reached the deck yet.
            foreach(var other in peers.Values)
            {
                if(other==peer || other.Harbor.card.dock!=port.id)continue;
                var feet=port.Local(other.Diver.Body.position);
                if(feet.z>-PierEnd-port.pierDepth+.12f)continue;
                if(other.Diver.Profile.Boat!=vessel || !vessel.OnMooredDeck(other.Diver.Motor))
                    return "Wait for everyone to clear the gangway.";
            }
            bool takeHelm=!vessel.OnMooredDeck(peer.Diver.Motor) || AtWheel(peer.Diver,vessel);
            vessel.FirstDiveSite=ChartFirstDive(crew,port);
            vessel.FirstDiveMoored=false;
            vessel.PassagePoint=null;
            crew.mooredAt=0;
            vessel.Manual=true;
            vessel.RecordCourse=!Race;
            vessel.ClearCourse=SafeCourse;
            vessel.Uncrewed=false;
            vessel.AllAboard=true;
            if(authority)authority.HandOver(peer.Seat/Seats,1);
            foreach(var other in peers.Values)
            {
                var diver=other.Diver;
                if(other.Harbor.card.dock!=port.id || diver.Profile.Boat!=vessel ||
                    other!=peer && !vessel.OnMooredDeck(diver.Motor))continue;
                other.Harbor.card.dock=0;
                diver.Profile.AtHarbor=false;
                if(other==peer && takeHelm)TakeWheel(crew,b.id,peer);
                else PlacePassenger(crew,other,diver.Body.position,false);
            }
            // Both launch routes release the mooring. Walking aboard first
            // leaves the helm free and the throttle idle until somebody takes it.
            if(BoatPrefab.AnchorsEnabled)
            {
                vessel.WinchDirection=-1;
                crew.castingOff=crew.poweredWinch=true;
            }
            else vessel.Underway=vessel.Driver!=0;
            PublishMooring(crew);
            if(homesArt.TryGetValue(port.id,out var home))SetGangway(home,port);
            // The live control hint replaces the departure message at the helm.
            return takeHelm ? null : vessel.HasWorkDeck ? WalkToWheel : WalkToOars;
        }

        static void PlacePassenger(Crew crew,Peer peer,Vector3 point,bool ashore)
        {
            var motor=peer.Diver.Motor;
            motor.RestoreMotion(point,Vector3.zero,0,0,10,ashore?null:crew.hull);
            motor.SetNetworkState(false,true,0);
            motor.CorrectOwner();
            peer.OwnerDistance=3;
            peer.LastMoveAt=Time.unscaledTime;
        }

        // Keep the turn in open water. Each leg eases in and out, at a
        // docking pace rather than squeezing any distance into a one-second snap.
        internal readonly struct BerthApproach
        {
            readonly Vector3 start, staging;
            internal readonly Vector3 slip;
            readonly Quaternion startHeading;
            internal readonly Quaternion heading;
            readonly float approachSeconds,turnSeconds,tieSeconds;
            internal float Duration=>Mathf.Max(3.2f,approachSeconds+turnSeconds+tieSeconds);

            internal BerthApproach(Vector3 from,Quaternion facing,Vector3 destination,Quaternion alongside,
                Vector3 offshore,float reach,float beam)
            {
                start=from;startHeading=facing;slip=destination;heading=alongside;
                float yaw=Mathf.Abs(Mathf.DeltaAngle(facing.eulerAngles.y,alongside.eulerAngles.y));
                float clearance=Mathf.Max(0,Mathf.Sqrt(reach*reach+beam*beam)-beam-GangwayGap+.5f);
                staging=yaw<3?start:slip+offshore*(clearance*Mathf.Clamp01(yaw/45));
                float first=Vector3.Distance(start,staging),last=Vector3.Distance(staging,slip);
                float angle=Quaternion.Angle(facing,alongside);
                // Workboats cover more world metres than a skiff in the
                // same hull-length-relative maneuver; scale the travel pace.
                float pace=Mathf.Max(1,reach/5.5f);
                float approach=first>.02f?Mathf.Max(.85f,first*.64f/pace):0;
                // SmoothStep reaches 1.5 times the average velocity. Bound
                // that peak too, so assisted docking never whips a stern round.
                float turnRate=Mathf.Lerp(32,10,Mathf.InverseLerp(2.25f,16,reach));
                float turn=angle>.5f?Mathf.Max(.75f,1.5f*angle/turnRate):0;
                float tie=last>.02f?Mathf.Max(1.2f,last*.83f/pace):1;
                float stretch=Mathf.Max(1,3.2f/(approach+turn+tie));
                approachSeconds=approach*stretch;
                turnSeconds=turn*stretch;
                tieSeconds=tie*stretch;
            }
            internal void Pose(float elapsed,out Vector3 point,out Quaternion rotation,out float thrust,out float rudder)
            {
                float t;
                thrust=rudder=0;
                if(elapsed<approachSeconds && approachSeconds>0)
                {
                    t=Mathf.Clamp01(elapsed/approachSeconds);
                    point=Vector3.Lerp(start,staging,Mathf.SmoothStep(0,1,t));
                    rotation=startHeading;
                    thrust=.42f*Mathf.Sin(t*Mathf.PI)*Mathf.Sign(Vector3.Dot(staging-start,startHeading*Vector3.forward));
                    return;
                }
                elapsed-=approachSeconds;
                if(elapsed<turnSeconds && turnSeconds>0)
                {
                    t=Mathf.Clamp01(elapsed/turnSeconds);
                    point=staging;
                    rotation=Quaternion.Slerp(startHeading,heading,Mathf.SmoothStep(0,1,t));
                    rudder=.55f*Mathf.Sin(t*Mathf.PI)*Mathf.Sign(Mathf.DeltaAngle(startHeading.eulerAngles.y,heading.eulerAngles.y));
                    return;
                }
                elapsed-=turnSeconds;
                t=Mathf.Clamp01(elapsed/tieSeconds);
                point=Vector3.Lerp(staging,slip,Mathf.SmoothStep(0,1,t));
                rotation=heading;
                thrust=(slip-staging).sqrMagnitude>.0025f?.24f*Mathf.Sin(t*Mathf.PI):0;
            }
        }

        bool DockPoseClear(Crew crew,Vector3 from,Quaternion before,Vector3 point,Quaternion facing)
        {
            if((point-from).sqrMagnitude<.000001f && Quaternion.Angle(before,facing)<.02f)return true;
            if(!crew.controller.ClearOfStacks(from,point,facing) || SafeCourse(crew.boat,point,facing).Blocked)return false;
            float space=crew.controller.UnderKeel(point,facing,out _);
            return space>0 || space>crew.controller.UnderKeel(from,before,out _);
        }
        bool DockRouteClear(Crew crew,BerthApproach path)
        {
            var point=crew.hull.position;
            var facing=crew.hull.rotation;
            int count=Mathf.Clamp(Mathf.CeilToInt(path.Duration*8),24,160);
            for(int i=1;i<=count;i++)
            {
                path.Pose(path.Duration*i/count,out var next,out var heading,out _,out _);
                if(!DockPoseClear(crew,point,facing,next,heading))return false;
                point=next;facing=heading;
            }
            return true;
        }

        void StartApproach(Crew crew,Peer skipper,Berth shore)
        {
            var vessel=crew.boat;
            vessel.SailingSize(out float beam,out _,out _);
            var path=new BerthApproach(crew.hull.position,crew.hull.rotation,Slip(shore,vessel),BerthHeading(shore),
                shore.Rotation*Vector3.back,BoatReach(vessel),beam);
            if(!DockRouteClear(crew,path))
            {
                vessel.Throttle=vessel.Rudder=0;
                Tell(skipper.Harbor.card.id,"Docking lane blocked. Steer into clear water and try again.");
                return;
            }
            // Keep the pilot at the oars/wheel until the boat is actually tied
            // up. The berthing sentinel prevents new helm commands meanwhile.
            crew.castingOff=crew.poweredWinch=false;
            vessel.Throttle=vessel.Rudder=0;
            vessel.AutoDrop=false;
            vessel.WinchDirection=0;
            crew.Moor();
            vessel.Berthing=true;
            crew.hull.isKinematic=true;
            crew.approach=crew.hull.position;
            crew.approachHeading=crew.hull.rotation;
            crew.docking=path;
            crew.approachTime=0;
            crew.approachDuration=path.Duration;
            vessel.PassagePoint=crew.approach;
        }

        void AbortDocking(Crew crew,string reason)
        {
            var vessel=crew.boat;
            crew.approachDuration=0;
            vessel.Berthing=false;
            vessel.PassagePoint=null;
            vessel.Throttle=vessel.Rudder=0;
            peers.TryGetValue(vessel.Driver,out var skipper);
            if(skipper!=null && !skipper.Diver.Health.IsDead && !skipper.Diver.Profile.AtHarbor &&
                skipper.Diver.Motor.DeckFrame==vessel.transform)
            {
                crew.lastHelmInput=Time.unscaledTime;
                vessel.Underway=true;
                Tell(vessel.Driver,reason);
            }
            else
            {
                ReleaseWheel(crew,skipper);
                vessel.Underway=false;
            }
        }

        void DockingStep(Crew crew,float dt)
        {
            var shore=HomePort(crew);
            var vessel=crew.boat;
            if(shore==null || (Slip(shore,vessel)-crew.docking.slip).sqrMagnitude>.01f ||
                Quaternion.Angle(BerthHeading(shore),crew.docking.heading)>1)
            {
                AbortDocking(crew,"Berth moved. Steer back toward the new dock.");
                return;
            }
            // A long frame must not turn an assisted landing into a teleport.
            float step=Mathf.Clamp(dt,0,.08f);
            crew.approachTime=Mathf.Min(crew.approachDuration,crew.approachTime+step);
            bool secured=crew.approachTime>=crew.approachDuration;
            crew.docking.Pose(crew.approachTime,out var point,out var next,out float drive,out float turn);
            if(!DockPoseClear(crew,crew.hull.position,crew.hull.rotation,point,next))
            {
                AbortDocking(crew,"Docking lane blocked. Steer into clear water and try again.");
                return;
            }
            crew.controller.PlaceMoored(point,next);
            // These values animate the oars/wheel only; the host owns this
            // kinematic, checked approach and the physics controller is paused.
            vessel.Throttle=drive;
            vessel.Rudder=turn;
            vessel.Stroke=Mathf.Repeat(vessel.Stroke+step*Mathf.Max(Mathf.Abs(drive),Mathf.Abs(turn))*.86f,1);
            foreach(var member in peers.Values)
            {
                var d=member.Diver;
                if(d.Profile.Boat!=vessel || d.Profile.AtHarbor || d.Motor.DeckFrame!=vessel.transform)continue;
                var motor=d.Motor;
                motor.HoldDockingPose();
                if(!secured)continue;
                var feet=motor.PhysicsPoint;
                float yaw=d.Body.eulerAngles.y;
                d.Profile.AtHarbor=true;
                member.Harbor.card.dock=shore.id;
                PlacePassenger(crew,member,feet,true);
                motor.RestoreLook(Quaternion.Euler(0,yaw,0),motor.Pitch);
            }
            if(!secured)return;
            peers.TryGetValue(vessel.Driver,out var skipper);
            ReleaseWheel(crew,skipper);
            crew.approachDuration=0;
            vessel.Berthing=false;
            crew.mooredAt=shore.id;
            // Keep the voyage seed point from which this lodge was placed.
            // Saving the slip itself would move the house on every reload.
            vessel.PassagePoint=crew.harborOrigin;
            vessel.FirstDiveSite=ChartFirstDive(crew,shore);
            vessel.FirstDiveMoored=false;
            vessel.Manual=false;
            vessel.Uncrewed=true;
            vessel.AllAboard=false;
            crew.Moor();
            if(homesArt.TryGetValue(shore.id,out var home))SetGangway(home,shore);
            PublishMooring(crew);
        }

        // A shipwright upgrade can also be bought at the onboard counter.
        // Preserve every valid foothold, correcting only the changed contour
        // or the helmsman's seat. Don't reset the deck velocity or the hold.
        void RefitRiders(Crew crew)
        {
            var vessel=crew.boat;
            var scale=vessel.transform.lossyScale;
            foreach(var peer in peers.Values)
            {
                var motor=peer.Diver.Motor;
                motor.InvalidateBoardingRails();
                if(motor.DeckFrame!=vessel.transform || !motor.IsGrounded)continue;
                var at=motor.RiderPoint/scale.x;
                var mapped=motor.HelmBoat?vessel.HelmSeat:vessel.SafeDeckPoint(at,.31f/scale.x);
                if((mapped-at).sqrMagnitude<.000001f)continue;
                PlacePassenger(crew,peer,crew.hull.position+crew.hull.rotation*Vector3.Scale(mapped,scale),false);
            }
            var lodge=HomePort(crew);
            if(lodge!=null)SizePier(lodge,vessel);
        }

        // Refit the existing root only when crew size crosses a hull boundary.
        // Seat locations and rails are authored before the prefab's uniform scale.
        void FitPassengers(Crew crew,int count)
        {
            var vessel=crew.boat;
            if(vessel.Expanded==(count>=3 && !vessel.HasWorkDeck))return;
            var before=crew.hull.position;
            var rotation=crew.hull.rotation;
            float width=Rail(vessel);
            var scale=vessel.transform.lossyScale;
            vessel.FitCrew(count);
            if(!server)local?.Motor.InvalidateBoardingRails();
            if(school && school.Replica)return;
            if(crew.mooredAt!=0 && berths.TryGetValue(crew.mooredAt,out var berth))TieUp(crew,berth);
            foreach(var peer in peers.Values)
            {
                var d=peer.Diver;
                if(d.Profile.Boat!=vessel)continue;
                var motor=d.Motor;
                motor.InvalidateBoardingRails();
                var offset=Quaternion.Inverse(rotation)*(motor.PhysicsPoint-before)/scale.x;
                bool ashore=d.Profile.AtHarbor;
                if(ashore ? crew.mooredAt==0 || peer.Harbor.card.dock!=crew.mooredAt || !motor.IsGrounded ||
                    Mathf.Abs(offset.x)>width-.09f || Mathf.Abs(offset.z)>2.35f || Mathf.Abs(offset.y)>.63f :
                    motor.DeckFrame!=vessel.transform)continue;
                offset.x*=Rail(vessel)/width;
                offset=motor.HelmBoat?vessel.HelmSeat:vessel.SafeDeckPoint(offset,.31f/scale.x);
                PlacePassenger(crew,peer,crew.hull.position+crew.hull.rotation*Vector3.Scale(offset,scale),ashore);
            }
        }

        void DisplayMoorings()
        {
            for(int slot=0;slot<=LastBoat;slot++)
            {
                var crew=CrewFor(slot);
                var boat=crew.boat;
                berths.TryGetValue(crew.mooredAt,out var berth);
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
                    var frame=boat.transform;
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
