using UnityEngine;
using BelowTheSurface.Multiplayer;

namespace BelowTheSurface.Player
{
    internal static class Thermocline
    {
        // A 12 m shear layer above each counter-current. The plume is fixed in world
        // space so a drifter and a diver at the same coordinates read the same tide.
        internal static Vector3 Sample(Vector3 p,float water)
        {
            float depth=water-p.y;
            float bearing=p.x*.046f+p.z*.074f;
            float slope=Mathf.Sin(depth*.262f+.41f*Mathf.Cos(bearing));
            float up=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.51f,.97f,Mathf.Sin(p.x*.22f+.91f*Mathf.Sin(p.z*.18f))));
            return new Vector3(.708f*slope,1.316f*up,.407f*Mathf.Cos(bearing)*slope);
        }
        internal static Vector3 Cruise(Vector3 face,Vector3 at,float water,float mass,float bank,float trim)
        {
            float pitch=Mathf.Clamp(-face.y+trim*.36f,-.743f,.748f);
            float drag=1-Mathf.Clamp01(mass);
            float speed=(2.17f+3.116f*pitch)*(.72f+.28f*drag);
            var lead=Quaternion.Euler(0,bank*31*drag,0)*Vector3.ProjectOnPlane(face,Vector3.up).normalized;
            var foil=lead*Mathf.Max(.64f,speed);
            // Lift is supplied by the water. Looking up consumes forward speed and
            // softens the descent, without offering unlimited free ascent.
            foil.y=-.44f-.52f*mass-.16f*Mathf.Abs(bank)-1.83f*Mathf.Max(0,pitch)+.38f*Mathf.Max(0,-pitch);
            foil+=Sample(at,water);
            if(foil.y>0)foil.y*=drag;
            return foil;
        }
    }

    public sealed partial class BoatTestPlayer
    {
        internal bool SailOpen;
        internal float Incidence;
        internal bool FoilClear=>!RaftSeat && !Pressurized && !ChamberLine && !ChamberEmergency && !HasPanel;
        internal bool Soaring=>SailOpen && IsSwimming && FoilClear && !LifeVest && !PoweredGrip && !Hooked && !Pulling &&
            !HaulingRam && !Struggling && !Carrying && !Carried && !Seating && !InGuardianAttack && !menuOpen;
        internal Vector3 FoilMotion(Vector3 face,Vector2 controls,float dt)
        {
            float mass=pressure?pressure.CatchDrag:0;
            Incidence=Mathf.MoveTowards(Incidence,Mathf.Clamp(controls.x,-1,1),dt*(3.3f-3*mass));
            return Thermocline.Cruise(face,transform.position,pressure?pressure.SeaLevel:0,mass,Incidence,controls.y);
        }
    }

    public sealed partial class FirstPersonBodyVisuals
    {
        Transform hydroplane,portPlane,starboardPlane,compassHand;
        float opening;
        internal void WingPose(bool flying,float lean,float seconds)
        {
            if(!harness || !view || !flying && !hydroplane)return;
            if(!hydroplane)
            {
                hydroplane=new GameObject("Stormbird").transform;
                hydroplane.SetParent(ThirdPerson?harness:view,false);
                hydroplane.localPosition=ThirdPerson?chestCenter+new Vector3(0,-.182f,.392f):new Vector3(0,-.43f,.738f);
                CoopSession.FoundryPart("StormbirdSpine",hydroplane,Vector3.zero);
                compassHand=CoopSession.FoundryPart("StormbirdCard",hydroplane,Vector3.up*.128f);
                Transform Mount(float side)
                {
                    var hinge=new GameObject("Incidence").transform;
                    hinge.SetParent(hydroplane,false);
                    hinge.localScale=new Vector3(side,1,1);
                    hinge.localPosition=new Vector3(.131f*side,0,0);
                    var panel=CoopSession.FoundryPart("StormbirdWing",hinge,Vector3.zero);
                    var block=new MaterialPropertyBlock();
                    foreach(var r in panel.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.GetPropertyBlock(block);
                        block.SetVector("_Petrel",new Vector4(0,0,0,38));
                        SaltglassFinish.Apply(r,block);
                    }
                    return hinge;
                }
                portPlane=Mount(-1);starboardPlane=Mount(1);
            }
            opening=Mathf.MoveTowards(opening,flying?1:0,seconds*2.82f);
            hydroplane.gameObject.SetActive(opening>0);
            float span=Mathf.SmoothStep(0,1,opening);
            hydroplane.localRotation=Quaternion.Euler(-9+4*span,0,-14*lean);
            compassHand.localRotation=Quaternion.Euler(0,180-hydroplane.eulerAngles.y,0);
            portPlane.localRotation=Quaternion.Euler(6*lean,0,-72*(1-span));
            starboardPlane.localRotation=Quaternion.Euler(-6*lean,0,72*(1-span));
        }
    }
}
