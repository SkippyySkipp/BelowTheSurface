using UnityEngine;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        Transform scanner,indicator,sweepHead;
        bool rareMeter;
        StarlingRig starling;
        bool sweeping;
        float swing,targetNeedle,needle;
        internal void Sweep(bool enabled,float signal,bool precise=false)
        {
            rareMeter=precise;
            sweeping=enabled;
            targetNeedle=Mathf.Clamp01(signal);
        }
        void CoilPose(Vector3 eye,Quaternion sight,bool blocked)
        {
            bool active=sweeping && !blocked && !equipped && movement.IsSwimming && !movement.InGuardianAttack;
            if(!active && !scanner)return;
            if(!scanner)
            {
                scanner=new GameObject("Breakwater detector").transform;
                scanner.SetParent(transform,false);
                sweepHead=Multiplayer.CoopSession.SoundingPart("Coil",scanner,Vector3.zero);
                indicator=new GameObject("Galvanometer").transform;
                indicator.SetParent(scanner,false);
                indicator.localPosition=new Vector3(0,.151f,-.056f);
                Multiplayer.CoopSession.SoundingPart("Needle",indicator,Vector3.zero);
                if(!ThirdPerson)ShadeGear(scanner);
            }
            swing=Mathf.MoveTowards(swing,active?1:0,Time.deltaTime*5);
            bool shown=swing>.001f && !blocked && !equipped;
            if(shown!=scanner.gameObject.activeSelf)scanner.gameObject.SetActive(shown);
            if(!shown)return;
            if(rareMeter && starling==null)
            {
                starling=new StarlingRig(scanner);
                if(!ThirdPerson)ShadeGear(starling.root);
            }
            if(starling!=null)
            {
                starling.root.gameObject.SetActive(rareMeter);
                sweepHead.gameObject.SetActive(!rareMeter);
                indicator.gameObject.SetActive(!rareMeter);
                if(rareMeter)starling.Pose(swing,needle);
            }
            float phase=Time.time*1.97f;
            float side=Mathf.Sin(phase);
            float lift=Mathf.SmoothStep(0,1,swing);
            Vector3 handle=eye+sight*new Vector3(.209f+.039f*side,-.248f-.25f*(1-lift)+.009f*Mathf.Cos(2*phase),.448f);
            var orientation=sight*Quaternion.Euler(-6,side*13-9,4*side);
            Reach(right,handle,orientation*Quaternion.Euler(-72,4,-8),lift,.84f);
            scanner.SetPositionAndRotation(right.glove.TransformPoint(Palm(1)),orientation);
            needle=Mathf.Lerp(needle,targetNeedle,1-Mathf.Exp(-Time.deltaTime*13));
            indicator.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(74,-74,needle));
        }
    }
}
