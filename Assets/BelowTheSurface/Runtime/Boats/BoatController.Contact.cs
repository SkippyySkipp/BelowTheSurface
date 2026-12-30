using BelowTheSurface.Ocean;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Boats
{
    internal readonly struct HullContact
    {
        internal readonly Vector3 normal;
        internal readonly bool timber;
        internal bool Blocked=>normal.sqrMagnitude>.5f;
        internal HullContact(Vector3 away,bool dock=false)
        {
            away.y=0;
            normal=away.sqrMagnitude<.000001f ? Vector3.right : away.normalized;
            timber=dock;
        }

        // Signed nearest face, in the pier's local horizontal frame.
        internal static Vector3 BoxFace(Vector3 p,float half,float low,float high)
        {
            float side=half-Abs(p.x),end=Min(p.z-low,high-p.z);
            if(side<=0 || end<=0)return default;
            if(side<end)return Vector3.right*Sign(p.x);
            return p.z-low<high-p.z?Vector3.back:Vector3.forward;
        }
    }

    public sealed partial class BoatController
    {
        ReturnCurrent tide;
        Vector3 cushion;
        float cushionTime;
        void ResetContact()
        {
            tide=default;
            cushion=default;
            cushionTime=0;
        }

        // The same measurements drive shore drag, grounding and yaw clearance.
        // Test the whole waterline, including reverse travel on the longest hull.
        internal float UnderKeel(Vector3 centre,Quaternion heading,out Vector3 away)
        {
            away=default;
            var sea=OceanRenderer.Active;
            if(!sea || !sea.HasFloor)return float.PositiveInfinity;
            var bank=OffshoreBank.At(sea.FloorSeed,centre);
            var rig=sea.vault?.sound?.derrick??default;
            bool nearRig=rig!=default && (centre-rig).sqrMagnitude<80*80;
            bool nearBank=bank.Exposed && bank.BeachDistance(centre)<=50;
            bool nearIsle=PassageAtlas.Distance(centre)<60;
            if(!nearBank && !nearRig && !nearIsle)return float.PositiveInfinity;
            float Room(Vector3 p,float beam)
            {
                float distance=nearBank?bank.BeachDistance(p):float.PositiveInfinity;
                if(nearIsle)distance=Min(distance,PassageAtlas.Distance(p));
                // Subtract the beam in world metres before comparing the
                // mine's 39% grade with the gentler 30% landing beaches.
                distance-=beam;
                if(nearRig)return Min(distance,(RigChannel.Clearance(p-rig,true)-beam)*1.30f);
                return distance;
            }
            expedition.SailingSize(out float width,out float bow,out float aft);
            var fore=heading*Vector3.forward;
            int steps=Clamp(CeilToInt((bow+aft)/Max(1,width)),3,14);
            float clearance=float.PositiveInfinity;
            var nearest=centre;
            float nearestBeam=0;
            for(int i=0;i<=steps;i++)
            {
                float beam=i==steps ? width*.58f : width;
                var sample=centre+fore*Lerp(-aft+width*.72f,bow-width*.58f,(float)i/steps);
                float distance=Room(sample,beam);
                if(distance>=clearance)continue;
                clearance=distance;
                nearest=sample;
                nearestBeam=beam;
            }
            // The bank falls away at 30 cm per metre from the exposed reef.
            float draft=Lerp(.55f,1.6f,HullWeight);
            if(clearance<6)
            {
                const float e=.2f;
                away=new Vector3(Room(nearest+Vector3.right*e,nearestBeam)-Room(nearest-Vector3.right*e,nearestBeam),
                    0,Room(nearest+Vector3.forward*e,nearestBeam)-Room(nearest-Vector3.forward*e,nearestBeam));
            }
            return clearance-(draft-.24f)/.30f;
        }

        // Older saves can predate a fixed landmass. Recover only a grounded
        // checkpoint, leaving a legal stop in the shallows exactly as saved.
        internal Vector3 ResumeOffshore(Vector3 saved,Quaternion heading)
        {
            if(!expedition || PassageAtlas.Distance(saved)>=60 ||
                UnderKeel(saved,heading,out _)>=0)return saved;
            // Search outwards, testing the same hull and heading used for sailing.
            // This runs only on load. No writes to the hold or world are needed.
            for(int radius=4;radius<=512;radius+=4)
            for(int i=0;i<32;i++)
            {
                float a=i*(PI/16);
                var at=saved+new Vector3(Cos(a),0,Sin(a))*radius;
                if(PassageAtlas.Distance(at)<3 || UnderKeel(at,heading,out _)<3)continue;
                if(ClearOfStacks(at,at,heading))return at;
            }
            return saved;
        }

        HullContact Contact(Vector3 from,Vector3 to,Quaternion heading)
        {
            if(!ClearOfStacks(from,to,heading,out var normal))return new HullContact(normal);
            var obstacle=expedition.ClearCourse?.Invoke(expedition,to,heading)??default;
            if(obstacle.Blocked)return obstacle;
            float room=UnderKeel(to,heading,out normal);
            // An old checkpoint or a refit may leave the keel touching sand.
            // Always allow a move that increases clearance.
            if(room<=0 && room<=UnderKeel(from,restRotation,out _))return new HullContact(normal);
            return default;
        }

        Vector3 TurnHull(Vector3 point,float degrees,float drive,float top,float dt)
        {
            var heading=(Quaternion.AngleAxis(degrees,Vector3.up)*restRotation).normalized;
            var hit=Contact(point,point,heading);
            if(!hit.Blocked)
            {
                restRotation=heading;
                return default;
            }
            // When pulling away alongside a pier, pivot against the fender.
            // Long sterns can otherwise catch the pier every other step.
            if(!hit.timber || drive*Vector3.Dot(heading*Vector3.forward,hit.normal)<=0)return default;
            var shift=hit.normal*Min(.24f,Min(2.8f,top*.42f)*Abs(drive)*dt);
            if(Contact(point,point+shift,restRotation).Blocked)return default;

            // Use the smallest sideways push that allows the turn. If the
            // rudder demands more, limit yaw to the clearance gained this step.
            bool limitYaw=Contact(point,point+shift,heading).Blocked;
            float low=0,high=1;
            for(int i=0;i<6;i++)
            {
                float t=(low+high)*.5f;
                var trial=limitYaw?Quaternion.Slerp(restRotation,heading,t):heading;
                var offset=limitYaw?shift:shift*t;
                if(Contact(point,point+offset,trial).Blocked==limitYaw)high=t;
                else low=t;
            }
            if(limitYaw && low==0)return default;
            restRotation=limitYaw?Quaternion.Slerp(restRotation,heading,low):heading;
            return limitYaw?shift:shift*high;
        }

        Vector3 Sail(Vector3 from,Vector3 velocity,float dt)
        {
            bool free=expedition.Underway && !expedition.Uncrewed && expedition.AllAboard &&
                !expedition.Bell.Out && expedition.WinchDirection>=0 && !expedition.AtRest;
            if(!free)ResetContact();
            else
            {
                float afloat=1-expedition.AnchorDown;
                velocity=tide.Apply(from,velocity,expedition.SpeedAt(expedition.Installed),dt,afloat*afloat);
                if(cushionTime>0)
                {
                    velocity+=cushion*(Clamp01(cushionTime/.32f)*afloat);
                    cushionTime=Max(0,cushionTime-dt);
                }
            }
            if(velocity.sqrMagnitude<.00000001f)return default;
            float depth=UnderKeel(from,restRotation,out var bank);
            if(depth<4 && Vector3.Dot(velocity,bank)<0)
                velocity*=Lerp(.16f,1,SmoothStep(0,1,depth/4));
            // Sweep even during a long tick. Recheck the slide against the
            // other faces so a corner never pushes the stern through a pier.
            int steps=Max(1,CeilToInt(velocity.magnitude*dt/.38f));
            var stride=velocity*(dt/steps);
            var delta=Vector3.zero;
            for(int i=0;i<steps;i++)
            {
                var point=from+delta;
                var hit=Contact(point,point+stride,restRotation);
                if(!hit.Blocked){delta+=stride;continue;}
                float into=Max(0,-Vector3.Dot(velocity,hit.normal));
                float impact=into/Max(.001f,velocity.magnitude);
                float slip=Clamp01(1-impact*impact);
                forwardSpeed=slip<.035f?0:forwardSpeed*Exp(-impact*impact*4*dt);
                var slide=(stride-hit.normal*Vector3.Dot(stride,hit.normal))*.89f;
                if(free && hit.timber && into>.7f && cushionTime<=0)
                {
                    cushionTime=.32f;
                    cushion=hit.normal*Min(1.9f,into*.32f);
                    slide+=cushion*(dt/steps);
                }
                if(slide.sqrMagnitude<1e-10f || Contact(point,point+slide,restRotation).Blocked)break;
                delta+=slide;
            }
            return delta;
        }
    }
}
