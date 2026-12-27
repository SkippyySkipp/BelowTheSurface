using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // A course is chosen by the authority once. No world position,
        // turn duration, lease or terrain sample comes from a player.
        const float MarketScale=1.41f, StepLength=1.097f, StrideTime=1.64f;
        PackVista seaMarket;
        Transform marketFrame;
        Vector3 marketStart;
        bool AtChartDesk(Diver d)
        {
            if(d?.Profile==null || !d.Profile.Boat || !CanTakeSeat(d) || d.Motor.RaftSeat ||
                d.Motor.VisitingDeck || d.Health.Critical)return false;
            var boat=d.Profile.Boat;
            return d.Motor.DeckFrame==boat.transform && !boat.Underway && boat.AnchorDown>=.99f && !boat.Bell.Out;
        }
        bool MarketDesk(Berth card,Diver sailor,out Berth host)
        {
            host=null;
            if(card==null || Race || sailor?.Body==null)return false;
            if(card.dock!=0)return AtHomePier(card,sailor.Body.position) && berths.TryGetValue(card.dock,out host);
            return AtChartDesk(sailor) && berths.TryGetValue(1,out host) && host.dock==0;
        }
        static bool TrySounding(Vector3 boat,float heading,out Vector3 site,out float yaw)
        {
            site=default;yaw=0;
            var sea=OceanRenderer.Active;
            if(!sea || !sea.HasFloor)return false;
            for(int i=0;i<24;i++)
            {
                var ray=Quaternion.Euler(0,heading+i*30,0);
                var center=boat+ray*Vector3.forward*(i<12?22:33);
                float bed=Seafloor.Height(center),depth=sea.Settings.waterLevel-bed;
                if(!float.IsFinite(bed) || depth<7.96f || depth>56 || WinterLead.Edge(sea.packIce,center)<14 ||
                    sea.ReefAt(center,12,out _))continue;
                yaw=heading+i*30+90;
                var axis=Quaternion.Euler(0,yaw,0);
                center.y=bed;
                if(Physics.CheckBox(center+Vector3.up*4.6f,new Vector3(8.4f,4.17f,11.4f),axis,
                    BoatTestPlayer.EnvironmentMask,QueryTriggerInteraction.Ignore))continue;
                bool clear=true;
                for(int across=-2;across<=2 && clear;across++)
                for(int step=-4;step<=4;step++)
                {
                    var point=center+axis*new Vector3(across*3,0,step*2.44f);
                    if(Mathf.Abs(Seafloor.Height(point)-bed)>1.17f){clear=false;break;}
                }
                if(!clear)continue;
                site=center-axis*Vector3.forward*(StepLength*MarketScale*3);
                site.y+=1.762f*MarketScale;
                return true;
            }
            return false;
        }
        void ScuttleMarket()
        {
            if(marketFrame)RemoveWatchPart(marketFrame);
            marketFrame=null;seaMarket=null;marketStart=default;
        }
        void RenderMarket()
        {
            if(Race || !OceanRenderer.Active || !berths.TryGetValue(1,out var host) || !host.offshoreMarket ||
                host.pack is not {game:0,Sane:true} r || !float.IsFinite(host.marketPoint.sqrMagnitude+host.marketYaw) ||
                (!server && (local==null || (local.Body.position-host.marketPoint).sqrMagnitude>100*100)))
            {
                if(marketFrame)ScuttleMarket();
                return;
            }
            if(!marketFrame || marketStart!=host.marketPoint || seaMarket.design!=r.model)
            {
                ScuttleMarket();
                marketFrame=NewPart("The Walking Harbor",transform,Vector3.zero);
                marketStart=host.marketPoint;
                marketFrame.SetPositionAndRotation(marketStart,Quaternion.Euler(0,host.marketYaw,0));
                marketFrame.localScale=Vector3.one*MarketScale;
                seaMarket=new PackVista(marketFrame,null,r);
                seaMarket.FitDeckColliders();
            }
            seaMarket.deskOpen=production?.game==0;
            seaMarket.WorldStride(r,marketStart,host.stepUntil-TideClock,Mathf.Min(.1f,Time.deltaTime));
        }
        internal sealed partial class PackVista
        {
            internal void FitDeckColliders()
            {
                // A single kinematic frame carries the deck and machinery.
                // No collider is added to the stationary menu models.
                var body=space.gameObject.AddComponent<Rigidbody>();
                body.isKinematic=true;body.useGravity=false;
                void Box(Transform t,Vector3 p,Vector3 dims)
                {
                    var box=t.gameObject.AddComponent<BoxCollider>();
                    box.center=p;box.size=dims;
                }
                for(int i=-4;i<=4;i++)
                {
                    float z=i*.832f;
                    float beam=2.762f*Mathf.Sqrt(1-z*z/(3.91f*3.91f));
                    Box(crown,new Vector3(0,-.277f,z),new Vector3(beam*2,.591f,.834f));
                }
                foreach(var booth in stands)Box(booth,Vector3.up*.74f,new Vector3(1.4f,1.47f,.91f));
                var tower=pilot.gameObject.AddComponent<CapsuleCollider>();
                tower.center=Vector3.up*.88f;tower.radius=.73f;tower.height=1.91f;
                for(int i=0;i<6;i++)
                {
                    Box(joint[i],Vector3.up*1.021f,new Vector3(.37f,2.042f,.37f));
                    Box(piston[i],Vector3.up*1.088f,new Vector3(.326f,2.176f,.326f));
                    var pad=toe[i].gameObject.AddComponent<SphereCollider>();
                    pad.radius=.48f;
                }
            }
            internal void WorldStride(PackRun r,Vector3 mark,float remaining,float dt)
            {
                float destination=r.leg+(r.phase>0?1:0);
                reach=walk=Mathf.Max(0,destination-Mathf.Clamp01(remaining/StrideTime));
                prior=r.leg;travelState=r.phase;
                space.position=mark+space.forward*(StepLength*MarketScale*reach);
                Stride(r,dt);
            }
        }
    }
}
