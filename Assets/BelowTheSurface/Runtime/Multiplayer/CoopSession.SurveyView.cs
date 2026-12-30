using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        internal static Transform SoundingPart(string id,Transform root,Vector3 at,bool solid=false)
        {
            var obj=Haven("MarineSounding"+id,root,at,1,solid);
            var block=new MaterialPropertyBlock();
            foreach(var r in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.GetPropertyBlock(block);
                var p=obj.position;
                block.SetVector("_Petrel",id=="Spring"?new Vector4(p.x,p.y,p.z,2):
                    id is "Coil" or "Needle" or "Vest" or "Bladder" or "Pod" or "Rotor"?new Vector4(0,0,0,3):new Vector4(p.x,p.y-.45f,p.z+2,1));
                r.SetPropertyBlock(block);
            }
            return obj;
        }

        sealed class SurveyView
        {
            readonly Transform root;
            readonly Material steam;
            readonly MeshRenderer[] detail;
            readonly Transform[] finds=new Transform[PetrelSurvey.Count];
            readonly SeabedApron[] deposits=new SeabedApron[PetrelSurvey.Count];
            readonly Vector3?[] settled=new Vector3?[PetrelSurvey.Count];
            bool full=true;
            readonly bool heated;
            internal bool Matches(PetrelSurvey a)=>a?.marks?.Length==PetrelSurvey.Count && root &&
                heated==a.HasHeat && (!heated || root.position==a.spring);
            internal SurveyView(Transform parent,Vector3 point,bool heating)
            {
                heated=heating;
                root=NewPart("Amber spring",parent,Vector3.zero);
                root.position=point;
                root.rotation=Quaternion.identity;
                if(!heating){detail=System.Array.Empty<MeshRenderer>();return;}
                var vent=SoundingPart("Spring",root,Vector3.zero,true);
                SeabedApron.Spring(root);
                detail=System.Array.FindAll(vent.GetComponentsInChildren<MeshRenderer>(true),r=>r.name.EndsWith("Trim",System.StringComparison.Ordinal));
                steam=new Material(Resources.Load<Shader>("Haven/VaultFoam"));
                // Core at z=1 in soundings.py leans 11 cm to the east.
                var plume=NewPart("Mineral bubbles",root,new Vector3(.112f,1.81f,-.007f)).gameObject.AddComponent<ParticleSystem>();
                plume.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=plume.main;main.maxParticles=96;
                main.startSpeed=0;main.startSize=new ParticleSystem.MinMaxCurve(.023f,.108f);
                main.startLifetime=new ParticleSystem.MinMaxCurve(1.4f,2.39f);
                var emission=plume.emission;emission.rateOverTime=25;
                var drift=plume.velocityOverLifetime;drift.enabled=true;drift.y=1.53f;
                var shape=plume.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.125f;
                var noise=plume.noise;noise.enabled=true;noise.strength=.34f;noise.frequency=.74f;
                plume.GetComponent<ParticleSystemRenderer>().sharedMaterial=steam;
                plume.Play();
            }
            internal void Update(PetrelSurvey a,Transform eye,bool near)
            {
                if(root.gameObject.activeSelf!=near)root.gameObject.SetActive(near);
                if(!near || !eye)return;
                bool high=(eye.position-a.spring).sqrMagnitude<(full?400:324);
                if(high!=full)
                {
                    full=high;
                    foreach(var mesh in detail)mesh.enabled=high;
                }
                for(int i=0;i<finds.Length;i++)
                {
                    bool visible=a.Live(i) && (a.marks[i]-eye.position).sqrMagnitude<81;
                    if(!finds[i] && visible)finds[i]=SoundingPart(PetrelSurvey.Parts[i%3],root,Vector3.zero);
                    var part=finds[i];
                    if(!part)continue;
                    if(visible!=part.gameObject.activeSelf)part.gameObject.SetActive(visible);
                    var bed=deposits[i];
                    if(visible && settled[i]!=a.marks[i])
                    {
                        if(bed){bed.gameObject.SetActive(false);Destroy(bed.gameObject);}
                        bed=deposits[i]=SeabedApron.Find(root,a.marks[i]);
                        settled[i]=a.marks[i];
                    }
                    if(!visible && !bed)settled[i]=null;
                    if(bed && visible!=bed.gameObject.activeSelf)bed.gameObject.SetActive(visible);
                    if(visible)
                    {
                        var rot=Quaternion.Euler(i%3==1?72:11,52*i+19*a.pass,8);
                        part.SetPositionAndRotation(a.marks[i]+Vector3.up*.006f,rot*Quaternion.Euler(0,180,0));
                    }
                }
            }
            internal void Release()
            {
                if(root){root.gameObject.SetActive(false);Destroy(root.gameObject);}
                if(steam)Destroy(steam);
            }
        }
    }
}
