using UnityEngine;
using System.Collections.Generic;

namespace BelowTheSurface.Ocean
{
    internal sealed class SirenVisual
    {
        internal readonly Transform root;
        readonly Material skin,veil;
        readonly List<(Transform joint,string name,Quaternion rest,Quaternion axis,int sign)> bones=new();
        readonly SkinnedMeshRenderer[] meshes;
        float beat,reach;
        Quaternion heading;

        internal SirenVisual(Transform parent)
        {
            root=Object.Instantiate(Resources.Load<GameObject>("Abyss/Siren"),parent,false).transform;
            skin=new Material(Resources.Load<Shader>("Abyss/Siren"));
            skin.SetTexture("_Paint",Resources.Load<Texture2D>("Abyss/SirenPaint"));
            skin.SetTexture("_Relief",Resources.Load<Texture2D>("Abyss/SirenRelief"));
            skin.renderQueue=2980;
            veil=new Material(skin){renderQueue=2990};
            veil.SetFloat("_Write",0);
            meshes=root.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach(var m in meshes)
            {
                m.sharedMaterials=new[]{skin,veil};
                m.localBounds=new Bounds(m.localBounds.center,m.localBounds.size*1.8f);
                m.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                m.skinnedMotionVectors=false;
            }
            foreach(var t in root.GetComponentsInChildren<Transform>())
                if(t!=root) bones.Add((t,t.name,t.localRotation,Quaternion.Inverse(t.rotation)*root.rotation,root.InverseTransformPoint(t.position).x<0?-1:1));
        }

        internal void Pose(Vector3 pos,Vector3 facing,float distance,float opacity,bool attack,bool lit,float deltaTime=-1)
        {
            if(deltaTime<0)deltaTime=Time.deltaTime;
            root.gameObject.SetActive(true);
            if(facing.sqrMagnitude>.01f)
            {
                var target=Quaternion.LookRotation(facing);
                heading=beat==0 || (pos-root.position).sqrMagnitude>25 ? target :
                    Quaternion.Slerp(heading,target,1-Mathf.Exp(-deltaTime*(attack?19:7)));
                root.SetPositionAndRotation(pos,heading);
            }
            foreach(var m in meshes) m.enabled=m.name.EndsWith("Close")== (distance<13);
            skin.SetFloat("_Opacity",opacity);
            veil.SetFloat("_Opacity",opacity);
            skin.SetFloat("_Lit",lit?1:0);
            veil.SetFloat("_Lit",lit?1:0);
            reach=Mathf.MoveTowards(reach,attack?1:0,deltaTime*(attack?3.8f:1.95f));
            beat+=deltaTime*(2.6f+reach*4.2f);
            float wave=Mathf.Sin(beat);
            float lunge=reach*reach*(3-2*reach);
            float curl=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,reach));
            foreach(var b in bones)
            {
                Vector3 turn;
                if(b.name.StartsWith("Tail",System.StringComparison.Ordinal))
                {
                    int i=b.name[^1]-'0';
                    turn=new Vector3(3*Mathf.Cos(beat-i*.75f),(7+i+reach*5)*Mathf.Sin(beat-i*.77f),1.4f*wave);
                }
                else turn=b.name switch {
                    "Base"=>new(2*wave,0,4*wave),
                    "Skull"=>new(-6-5*lunge,4*wave,6*Mathf.Cos(beat*.5f)),
                    "Mantle"=>new(1.5f*wave,2*Mathf.Cos(beat),1.6f*Mathf.Sin(beat*.83f)),
                    "Veils"=>new(6*Mathf.Cos(beat),9*Mathf.Sin(beat-1),5*Mathf.Cos(beat*.49f)),
                    "Jaw"=>new(2+1.4f*wave+lunge*(16+3*Mathf.Sin(beat*2)),0,0),
                    "ArmL" or "ArmR"=>new(7*wave+26*lunge,-b.sign*(4-5*wave+109*lunge),
                        b.sign*(9*wave+8*lunge)+7*Mathf.Cos(beat*.49f)) ,
                    "HandL" or "HandR"=>new(6*wave,-b.sign*(8+39*lunge),4*Mathf.Cos(beat)),
                    "ClawsL" or "ClawsR"=>new(-6+4*wave-34*curl,-b.sign*15*curl,b.sign*7*wave),
                    _=>Vector3.zero };
                b.joint.localRotation=b.rest*b.axis*Quaternion.Euler(turn)*Quaternion.Inverse(b.axis);
            }
        }

        internal void Dispose()
        {
            Object.Destroy(root.gameObject);
            Object.Destroy(skin);
            Object.Destroy(veil);
        }
    }
}
