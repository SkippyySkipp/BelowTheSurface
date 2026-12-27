using BelowTheSurface.Multiplayer;
using UnityEngine;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        Transform scooterShell,rotor,batteryHand,folded,bladders;
        Material wakeMaterial;
        ParticleSystem scooterTrail;
        bool rotating,inflated;
        float scooterDraw,rev,charge;

        internal void Propulsion(float level,bool spin,bool jacket,bool lift)
        {
            charge=Mathf.Clamp01(level);
            rotating=spin;
            if(!harness)return;
            if(lift!=inflated && jacket)
                DiveAudio.Play("PressureVent",lift?.49f:.21f,harness.position);
            inflated=lift;
            // The local neck ring stays below the camera. Crew see the full collar on the harness.
            if(!ThirdPerson)return;
            if(jacket && !folded)folded=CoopSession.SoundingPart("Vest",harness,chestCenter);
            if(lift && !bladders)bladders=CoopSession.SoundingPart("Bladder",harness,chestCenter);
            if(folded && folded.gameObject.activeSelf!=(jacket && !lift))folded.gameObject.SetActive(jacket && !lift);
            if(bladders && bladders.gameObject.activeSelf!=lift)bladders.gameObject.SetActive(lift);
        }

        Transform pump,otherEye;
        internal void SupportPump(Transform partner)=>otherEye=partner;
        internal static Vector3 RamCenter(Transform head)=>head.position+head.rotation*RamOffset;
        static Vector3 RamOffset=>new(0,-.28f+.013f*Mathf.Sin(Time.time*2),.472f);
        internal static Transform FitRail(Transform part)
        {
            var collar=CoopSession.FoundryPart("DavitFrame",part,Vector3.zero);
            collar.localRotation=Quaternion.identity;
            return collar;
        }
        bool liftingPump;
        internal void HoldPump(bool active)
        {
            liftingPump=active;
            if(!active && pump && pump.gameObject.activeSelf)pump.gameObject.SetActive(false);
        }

        void PumpPose(Vector3 eye,Quaternion sight,bool blocked)
        {
            if(!blocked && !liftingPump && otherEye)
            {
                var grip=RamCenter(otherEye)+otherEye.forward*.196f;
                var side=Vector3.Dot(grip-eye,sight*Vector3.right);
                Reach(side>0?right:left,grip,sight*Quaternion.Euler(-76,side>0?-16:16,side>0?-45:45),1,.91f);
            }
            if(!liftingPump || blocked)
            {
                if(pump && pump.gameObject.activeSelf)pump.gameObject.SetActive(false);
                return;
            }
            if(!pump)
            {
                pump=CoopSession.SoundingPart("Cylinder",transform,Vector3.zero);
                FitRail(pump);
                if(!ThirdPerson)ShadeGear(pump);
            }
            if(!pump.gameObject.activeSelf)pump.gameObject.SetActive(true);
            var centre=eye+sight*RamOffset;
            Reach(left,centre-sight*new Vector3(.062f,0,.115f),sight*Quaternion.Euler(-81,9,54),1,.88f);
            Reach(right,centre+sight*new Vector3(.064f,0,-.115f),sight*Quaternion.Euler(-87,-9,-49),1,.88f);
            pump.SetPositionAndRotation(centre-sight*Vector3.right*.19f,sight*Quaternion.Euler(0,180,90));
        }

        void PrepareScooter()
        {
            scooterShell=new GameObject("Breakwater").transform;
            scooterShell.SetParent(transform,false);
            CoopSession.SoundingPart("Pod",scooterShell,Vector3.zero);
            rotor=new GameObject("Impeller").transform;
            rotor.SetParent(scooterShell,false);
            CoopSession.SoundingPart("Rotor",rotor,new Vector3(0,0,-.039f));
            batteryHand=new GameObject("Battery").transform;
            batteryHand.SetParent(scooterShell,false);
            batteryHand.localPosition=new Vector3(0,.159f,-.087f);
            batteryHand.localScale=Vector3.one*.65f;
            CoopSession.SoundingPart("Needle",batteryHand,Vector3.zero);
            if(!ThirdPerson)ShadeGear(scooterShell);
            var wash=new GameObject("Jet wash").transform;
            wash.SetParent(scooterShell,false);
            wash.localPosition=new Vector3(0,-.021f,-.12f);
            wash.localRotation=Quaternion.Euler(34,180,0);
            scooterTrail=wash.gameObject.AddComponent<ParticleSystem>();
            scooterTrail.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=scooterTrail.main;
            main.maxParticles=42;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=1.1f;
            main.startSize=new ParticleSystem.MinMaxCurve(.003f,.018f);
            main.startLifetime=new ParticleSystem.MinMaxCurve(.11f,.34f);
            var flow=scooterTrail.emission;
            flow.rateOverTime=78;
            var nozzle=scooterTrail.shape;
            nozzle.shapeType=ParticleSystemShapeType.Cone;
            nozzle.angle=12;
            nozzle.radius=.085f;
            wakeMaterial=new Material(Resources.Load<Shader>("Haven/VaultFoam"));
            wash.GetComponent<ParticleSystemRenderer>().sharedMaterial=wakeMaterial;
        }

        void ScooterPose(Vector3 eye,Quaternion sight,bool blocked)
        {
            bool shown=equipped && equipped.IsScooter && !blocked && !movement.Carried && !movement.Carrying &&
                !movement.InGuardianAttack && !movement.Climbing && !movement.Pulling && !movement.Struggling;
            if(!shown && !scooterShell)return;
            if(!scooterShell)PrepareScooter();
            if(shown!=scooterShell.gameObject.activeSelf)scooterShell.gameObject.SetActive(shown);
            if(!shown){scooterDraw=rev=0;return;}
            scooterDraw=Mathf.MoveTowards(scooterDraw,1,Time.deltaTime*4.7f);
            rev=Mathf.MoveTowards(rev,rotating?1:0,Time.deltaTime*5.3f);
            float draw=Mathf.SmoothStep(0,1,scooterDraw);
            var centre=eye+sight*new Vector3(0,-.274f-(1-draw)*.33f+.007f*Mathf.Sin(Time.time*2.1f),
                .502f+.033f*rev);
            var bearing=sight*Quaternion.Euler(-7+rev*3,0,1.4f*Mathf.Sin(Time.time*1.7f));
            Vector3 grip=bearing*Vector3.right*.223f;
            Reach(left,centre-grip,bearing*Quaternion.Euler(-84,8,17),draw,.76f+.18f*rev);
            Reach(right,centre+grip,bearing*Quaternion.Euler(-84,-8,-17),draw,.76f+.18f*rev);
            scooterShell.SetPositionAndRotation(centre,bearing);
            rotor.Rotate(Vector3.forward,rev*921*Time.deltaTime,Space.Self);
            batteryHand.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(73,-73,charge));
            if(rotating && !scooterTrail.isPlaying)
            {
                scooterTrail.Play();
                DiveAudio.Play("Bubbles",.21f,centre);
            }
            if(!rotating && scooterTrail.isPlaying)scooterTrail.Stop();
        }
    }
}
