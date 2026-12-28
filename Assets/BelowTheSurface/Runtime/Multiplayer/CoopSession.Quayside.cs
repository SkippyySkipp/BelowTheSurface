using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int pressPage,journeyPage;
        CourierBoat pressCourier;
        CircuitView circuit;

        // The courier is private to the reader. Its visitor and cargo are derived
        // from the verified story, never a photograph or another player's save.
        sealed class CourierBoat
        {
            internal readonly Transform root;
            internal readonly int issue,dock;
            readonly Transform lamp,visitor;
            readonly float began;
            internal bool Alongside=>Time.time-began>3.8f;
            internal static Vector3 Stop=>new Vector3(3.82f,-1.32f,-12.62f);
            internal static Vector3 Target(int step)=>step==0?new Vector3(0,1.82f,0):new Vector3(0,.92f,1.397f);
            internal CourierBoat(Transform parent,Berth shore,SaltLoft log)
            {
                issue=log.pressIssue;dock=shore.id;began=Time.time;
                root=NewPart("Gazette dispatch",parent,Vector3.zero);
                var boat=FoundryPart("WayfarerSkiff",root,Vector3.down*.424f);
                boat.localScale=Vector3.one*5.1f;
                visitor=NewPart(SaltLoft.GuestsBySea[log.pressLead],root,new Vector3(0,.55f,.041f));
                visitor.localScale=Vector3.one*.915f;
                FoundryPart("StillwaterKeeper",visitor,Vector3.zero);
                FoundryPart("StillwaterHelmet",visitor,Vector3.up*1.47f);
                var letter=FoundryPart("VaultScroll",visitor,new Vector3(0,1.04f,-.469f));
                letter.localScale=Vector3.one*.68f;
                letter.localRotation=Quaternion.Euler(0,90,0);
                var tray=FoundryPart("VesperTile",root,new Vector3(0,.55f,1.397f));
                tray.localScale=Vector3.one*.986f;
                var cargo=FoundryPart(log.pressLead==0?"VaultWheel":log.pressLead==1?"SupperFluke":"SupperBottle",
                    root,new Vector3(0,log.pressLead==0?1.13f:.797f,1.397f));
                cargo.localRotation=Quaternion.Euler(0,90,0);
                cargo.localScale=Vector3.one*(log.pressLead==0?.931f:1.72f);
                FoundryPart("PuffinCase",root,new Vector3(0,.555f,-1.717f)).localScale=Vector3.one*.76f;
                lamp=FoundryPart("SwallowFloat",root,Vector3.zero);
                lamp.localScale=Vector3.one*.66f;
                var glow=NewPart("Amber signal",lamp,Vector3.up*.36f).gameObject.AddComponent<Light>();
                glow.range=2.67f;glow.color=new Color(1,.53f,.19f);glow.intensity=2.74f;
            }
            internal void Pose(Berth shore,SaltLoft log)
            {
                float t=Mathf.SmoothStep(0,1,(Time.time-began)/4);
                var pt=shore.World(Stop+new Vector3(6.7f,0,-1.3f)*(1-t));
                pt.y=WaterHeightSampler.Sample(pt).height;
                root.SetPositionAndRotation(pt,shore.Rotation*Quaternion.Euler(1.37f*Mathf.Sin(Time.time),
                    -56*(1-t),1.68f*Mathf.Sin(Time.time*.743f)));
                visitor.localRotation=Quaternion.Euler(0,log.pressSeen==0?90:126,0);
                lamp.localPosition=new Vector3(-.67f,.71f,log.pressSeen==0?.04f:1.397f);
            }
        }
        bool CanInterview(Berth b,Diver reader)
        {
            if(Race || b==null || reader==null || b.pilot || b.book?.loft is not {HasCourier:true} log ||
                !berths.TryGetValue(b.dock,out var shore) || !shore.planted || !reader.Motor.IsGrounded ||
                reader.Motor.IsSwimming || reader.Motor.Climbing)return false;
            var p=shore.Local(reader.Body.position);
            if(Mathf.Abs(p.x)>2.2f || Mathf.Abs(p.z+12.62f)>2.62f || Mathf.Abs(p.y)>.92f)return false;
            var target=shore.World(CourierBoat.Stop);
            target.y=WaterHeightSampler.Sample(target).height;
            return Aimed(reader.Motor.View,target+shore.Rotation*CourierBoat.Target(log.pressSeen),6,.903f);
        }
        string CourierPrompt(Berth b)
        {
            if(pressCourier==null || !pressCourier.Alongside || !CanInterview(b,local) ||
                pressCourier.issue!=b.book.loft.pressIssue || pressCourier.dock!=b.dock)return null;
            var h=b.book.loft;
            return h.pressSeen==0?"Meet the "+SaltLoft.GuestsBySea[h.pressLead]:"Inspect "+SaltLoft.CargoBySea[h.pressLead];
        }
        bool QuaysideOrder(Peer captain,Berth b,CoopInput input,out string note)
        {
            note=null;
            var h=b.book.Loft;
            if(input.specimen is 0 or 1)
            {
                if(!CanInterview(b,captain.Diver))return false;
                note=h.Interview(input.aquarium,input.specimen);
                if(note==null)return false;
                captain.Diver.Profile.SaveHarbor();
                return true;
            }
            if(input.specimen is not (2 or 3) || b.pilot || b.dock!=input.aquarium || !berths.TryGetValue(b.dock,out var shore) ||
                !shore.planted || !captain.Diver.Motor.IsGrounded || captain.Diver.Motor.IsSwimming ||
                !captain.Diver.Profile.AtHarbor || h.visit is <1 or >27)return false;
            foreach(var pair in peers)
            {
                var other=pair.Value.Harbor.card;
                if(other.dock!=b.dock || !other.pilot)continue;
                Tell(b.id,"The harbor launch is in use. Wait for its return.");
                return false;
            }
            var route=SurveyCircuit(shore,h,input.specimen==3);
            if(route==null){Tell(b.id,"The channel is blocked. Try the loft crossing or a different harbor.");return false;}
            ToggleLaunch(b,true);
            var launch=launches[b.id];
            launch.point=route.start;launch.yaw=route.heading;launch.exhibition=route;
            note=ExhibitionPlan.Piers[route.key%3]+(route.journey?"   ·   Three piers ahead.":"   ·   Outdoor circuit connected.");
            return true;
        }
        static QuayTour SurveyCircuit(Berth shore,SaltLoft h,bool extended)
        {
            var sea=OceanRenderer.Active;
            if(!sea)return null;
            var basePoint=Dock(shore);
            basePoint.y=sea.Settings.waterLevel;
            for(int pass=0;pass<2;pass++)
            for(int k=0;k<13;k++)
            {
                float yaw=shore.heading+103+(k%2==1?-1:1)*((k+1)/2)*9;
                var axis=Quaternion.Euler(0,yaw,0);
                float length=pass==0?(extended?48:35+(h.visit-1)%3*4):extended?30:24;
                var start=basePoint+axis*Vector3.forward*10;
                bool clear=true;
                // Survey the whole beam of both berths and their landing pontoons,
                // including four metres behind the starting transom.
                int width=extended?10:8;
                for(int z=-4;z<=length+(extended?6:11) && clear;z+=3)for(int x=-width;x<=width;x+=2)
                {
                    var p=start+axis*new Vector3(x,0,z);
                    if((p-shore.coast).sqrMagnitude>104*104 || Seafloor.Height(p)>p.y-2.2f ||
                        sea.ReefAt(p,1.62f,out _) || Physics.CheckSphere(p+Vector3.up*.53f,1.26f,
                        BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore)){clear=false;break;}
                }
                if(clear)return QuayTour.Begin(h,shore.id,start,yaw,length,extended);
            }
            return null;
        }
        bool CircuitCrew(Berth b,Peer captain,QuayTour route)=>!Race && b.dock==route.dock &&
            captain.Diver.Profile.AtHarbor && b.book?.loft?.visit==route.key+1 &&
            berths.TryGetValue(route.dock,out var island) && OnShore(island,captain.Diver.Body.position);
        void CircuitStep(Peer p,Launch launch,float dt)
        {
            var route=launch.exhibition;
            int previous=route.stage;
            route.Advance(dt,launch.throttle,launch.rudder,launch.brake);
            if(route.stage!=previous)launch.send=0;
            launch.point=route.start+Quaternion.Euler(0,route.heading,0)*new Vector3(route.across,0,route.distance);
            if(previous!=3 && route.Complete && p.Diver.Profile.Harbor.Loft.FileCircuit(route))
            {
                p.Diver.Profile.SaveHarbor();nextHarbor=0;
            }
        }
        sealed partial class CircuitView
        {
            internal readonly Transform root;
            internal readonly int captain,layout,dock;
            internal readonly bool journey;
            internal readonly Vector3 origin;
            internal readonly ExhibitionLaunch exhibit;
            readonly LineRenderer home;
            readonly Material signal;
            internal CircuitView(Transform parent,Launch launch)
            {
                var route=launch.exhibition;
                captain=launch.id;layout=route.key;dock=route.dock;origin=route.start;journey=route.journey;
                root=NewPart("Visiting exhibition launch",parent,Vector3.zero);
                var rot=Quaternion.Euler(0,route.heading,0);
                root.SetPositionAndRotation(origin+rot*Vector3.forward*route.length+Vector3.up*.663f,rot);
                exhibit=new ExhibitionLaunch(root,null,new SaltLoft{tourArrival=route.demo},route.key);
                signal=ThreadColor(new Color(1,.713f,.221f,1.86f));
                home=FineLine(root,signal,.127f,49);
                for(int i=0;i<=48;i++)
                {
                    float angle=i*Mathf.PI/24;
                    home.SetPosition(i,new Vector3(Mathf.Cos(angle)*1.12f,-.524f,-route.length+Mathf.Sin(angle)*1.12f));
                }
                if(journey){BuildTour(route);return;}
                for(int i=0;i<3;i++)for(int side=-1;side<=1;side+=2)
                {
                    var buoy=FoundryPart("SwallowFloat",root,new Vector3(side*8.16f,-.692f,-route.length*(i+1)/4));
                    buoy.localScale=Vector3.one*1.8f;
                }
            }
            internal void Display(Launch launch)
            {
                var trip=launch.exhibition;
                home.gameObject.SetActive(trip.stage==2);
                home.transform.localPosition=Vector3.up*(WaterHeightSampler.Sample(origin).height-origin.y);
                exhibit.AtSea(trip,launch.point,OceanRenderer.Active.WaveTime);
                if(journey)FloatTour(trip);
            }
            internal void Dispose()
            {
                exhibit.Dispose();
                if(journey)ReleaseTour();
                if(root){root.gameObject.SetActive(false);Destroy(root.gameObject);}
                if(signal)Destroy(signal);
            }
        }
        void ShowQuayside(Berth own)
        {
            if(server || Race || own==null || own.dock==0 || !berths.TryGetValue(own.dock,out var shore) || !shore.planted)
            {ReleaseQuayside();return;}
            var log=own.book?.loft;
            if(pressCourier!=null && (log?.HasCourier!=true || pressCourier.dock!=own.dock || pressCourier.issue!=log.pressIssue))
                RemoveCourier();
            if(log?.HasCourier==true)
            {
                pressCourier??=new CourierBoat(transform,shore,log);
                pressCourier.Pose(shore,log);
            }
            Launch live=null;
            foreach(var entry in launches)
                if(entry.Value.exhibition is {Valid:true} r && r.dock==own.dock &&
                    berths.TryGetValue(entry.Key,out var skipper) && skipper.pilot && skipper.dock==r.dock)
                {live=entry.Value;break;}
            if(circuit!=null && (live==null || circuit.captain!=live.id || circuit.dock!=own.dock ||
                circuit.layout!=live.exhibition.key || circuit.origin!=live.exhibition.start || circuit.journey!=live.exhibition.journey))
            {circuit.Dispose();circuit=null;}
            if(live==null)return;
            circuit??=new CircuitView(transform,live);
            circuit.Display(live);
        }
        void RemoveCourier()
        {
            if(pressCourier?.root){pressCourier.root.gameObject.SetActive(false);Destroy(pressCourier.root.gameObject);}
            pressCourier=null;
        }
        void ReleaseQuayside()
        {
            circuit?.Dispose();circuit=null;
            if(pressCourier!=null)RemoveCourier();
        }
        Transform CircuitDeck(int id)=>circuit!=null && circuit.captain==id?circuit.exhibit.Vessel:null;
        void CircuitCamera(Launch launch)
        {
            var r=launch.exhibition;
            var vessel=circuit.exhibit.Vessel;
            bool visit=r.stage==1;
            float focus=visit?(r.Active-1)*2.21f:0;
            Vector3 view=visit?new Vector3(focus*.66f+.49f,3.53f,-5.03f):new Vector3(r.stage==2?10:-10,7.5f,-2.1f);
            Vector3 point=visit?new Vector3(focus*.71f,.72f,0):new Vector3(r.stage==2?-4:4,0,0);
            float fov=visit?44:61;
            if(r.journey && visit && r.leg==1)
                view=new Vector3(focus*.66f+.49f,4.73f,-3.47f);
            if(r.journey && (r.stage==4 || visit && r.stop==0 && r.clock<r.Walk))
            {
                float side=r.leg==1?-1:1;
                float close=visit?Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.35f,r.Walk,r.clock)):0;
                view=Vector3.Lerp(new Vector3(-6.83f,6.93f,-2.76f*side),view,close);
                point=Vector3.Lerp(new Vector3(.4f,.72f,2.2f*side),point,close);
                fov=Mathf.Lerp(61,fov,close);
            }
            helmCamera.transform.position=vessel.TransformPoint(view);
            helmCamera.transform.LookAt(vessel.TransformPoint(point));
            helmCamera.fieldOfView=fov;
            instruments.text=CircuitText(r);
        }
        static string CircuitText(QuayTour r)
        {
            if(r.journey && r.stage!=2)return TourCaption(r);
            if(r.Complete)return (r.filed?"Filed   ·   ":"Back in port   ·   ")+r.Plan.Comment+
                "   ·   "+HarborLog.Bits(r.lights)+"/3 demonstrations   ·   K Recall";
            if(r.stage==1)return SaltLoft.Audience[r.Plan.Group]+"   ·   "+SaltLoft.Models[r.Plan.Item(r.Active)]+
                (r.Cue?"   ·   E   Demonstrate now":r.Lit?"   ·   Demonstration seen":r.Watch<0?"   ·   Visitors moving":"   ·   Watching")+
                "   ·   "+(r.stop+1)+"/3   ·   K Recall";
            if(r.stage==2)return "S Reverse   ·   A / D Align with gold ring   ·   "+Mathf.CeilToInt(r.distance)+" m   ·   Q Tow home   ·   K Cancel";
            return ExhibitionPlan.Piers[r.key%3]+"   ·   "+Mathf.CeilToInt(r.length-r.distance)+
                " m   ·   W Go   A/D Steer   B Brake   ·   Q / R Tow left / right   ·   K Cancel";
        }
    }
}
