using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class TideVaultView
        {
            internal readonly Vector3 origin;
            readonly Transform root;
            readonly ExcavationBuild work;
            Transform hinge,handle,latch,plan;
            LostCamera camera;
            internal bool HasCamera=>camera?.Visible==true;
            readonly Transform[] dials=new Transform[3];
            MeshRenderer[] trim;
            Material lens,foam;
            readonly Quaternion[] angles=new Quaternion[3];
            float stroke;
            int revision;
            bool close=true;
            internal bool Exposed=>stroke>=1.55f;

            internal TideVaultView(TideVault v,Transform parent)
            {
                origin=v.origin;
                root=NewPart("The Petrel",parent,Vector3.zero);
                root.position=origin;
                root.rotation=Quaternion.identity;
                root.gameObject.SetActive(false);
                work=new ExcavationBuild(Build(v));
            }
            internal bool Prepare(bool immediate)=>work.Prepare(immediate);
            System.Collections.Generic.IEnumerator<int> Build(TideVault v)
            {
                void Part(string name,Transform on,Vector3 at,bool solid=false)=>
                    Haven("MarineVault"+name,on,at,1,solid);
                Part("Grotto",root,TideVault.Center,true);
                yield return 0;
                var deck=Haven("MarineVaultRibs",root,Vector3.zero,1,true);
                Part("Drum",root,Vector3.zero,true);
                work.CookSolids(root);
                yield return 0;
                hinge=NewPart("Port hinge",root,new Vector3(-.688f,1.02f,-.06f));
                var door=NewPart("Escutcheon",hinge,new Vector3(.688f,0,.06f));
                var plate=Haven("MarineVaultHatch",door,Vector3.zero);
                handle=NewPart("Capstan",door,new Vector3(0,0,-.258f));
                Part("Wheel",handle,Vector3.zero);
                latch=NewPart("Dogs",door,new Vector3(0,0,-.017f));
                Part("Lock",latch,Vector3.zero);
                plan=Haven("MarineVaultScroll",root,new Vector3(0,.96f,.13f));
                Part("Tally",root,new Vector3(0,3,-.53f));
                for(int i=0;i<3;i++)
                {
                    dials[i]=NewPart(dialLabels[i],root,new Vector3((i-1)*.36f,.187f,-.214f));
                    Part("Dial",dials[i],Vector3.zero);
                    angles[i]=dials[i].localRotation=Angle(v,i);
                    for(int j=0;j<v.Digit(i,true);j++)
                        Part("Stud",root,new Vector3(.45f*(i-1),3.09f+j*.122f,-.59f));
                }
                yield return 0;
                var block=new MaterialPropertyBlock();
                var renderers=root.GetComponentsInChildren<MeshRenderer>(true);
                foreach(var target in renderers)
                {
                    target.GetPropertyBlock(block);
                    block.SetVector("_Petrel",new Vector4(origin.x,origin.y,origin.z,target.transform.IsChildOf(plate)?1.25f:1));
                    target.SetPropertyBlock(block);
                }
                trim=System.Array.FindAll(renderers,
                    r=>r.name.EndsWith("Trim",System.StringComparison.Ordinal));
                camera=new LostCamera(root,PetrelLens,new Vector3(-9,-155,4),deck,new Vector3(1.19f,1.48f,.13f));
                yield return 0;
                SeabedApron.Petrel(root);
                yield return 0;
                var surface=GameObject.CreatePrimitive(PrimitiveType.Quad);
                surface.name="Meniscus";
                var col=surface.GetComponent<Collider>();
                col.enabled=false;
                Destroy(col);
                surface.transform.SetParent(root,false);
                surface.transform.localPosition=TideVault.Center+Vector3.up*TideVault.Waterline;
                surface.transform.localRotation=Quaternion.Euler(90,0,0);
                surface.transform.localScale=new Vector3(TideVault.BellRadius*2,TideVault.BellRadius*2,1);
                lens=new Material(Resources.Load<Shader>("Haven/VaultWater"));
                var r=surface.GetComponent<MeshRenderer>();
                r.sharedMaterial=lens;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                foam=new Material(Resources.Load<Shader>("Haven/VaultFoam"));
                Breathe(new Vector3(-.94f,.41f,-5.46f),8,.68f,2.77f);
                Breathe(new Vector3(.87f,.18f,-2.64f),6,.63f,3.9f);
                Breathe(new Vector3(-.8f,4.16f,-1.36f),2,-1.65f,.77f);
                revision=v.revision;
                stroke=v.open?1.8f:0;
                Pose();
            }

            void Breathe(Vector3 at,float rate,float speed,float duration)
            {
                var t=NewPart(speed>0?"Pearl stream":"Condensation",root,at);
                var fx=t.gameObject.AddComponent<ParticleSystem>();
                fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=fx.main;
                main.simulationSpace=ParticleSystemSimulationSpace.Local;
                main.maxParticles=32;
                main.startLifetime=new ParticleSystem.MinMaxCurve(duration*.78f,duration);
                main.startSize=new ParticleSystem.MinMaxCurve(.014f,speed<0?.033f:.073f);
                main.startSpeed=0;
                var emit=fx.emission;emit.rateOverTime=rate;
                var shape=fx.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.15f;
                var drift=fx.velocityOverLifetime;
                drift.enabled=true;
                drift.x=new ParticleSystem.MinMaxCurve(-.045f,.045f);
                drift.y=new ParticleSystem.MinMaxCurve(.95f*speed,1.04f*speed);
                drift.z=new ParticleSystem.MinMaxCurve(-.04f,.04f);
                var fade=fx.sizeOverLifetime;fade.enabled=true;
                fade.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,0),
                    new Keyframe(.21f,.79f),new Keyframe(.83f,1),new Keyframe(1,0)));
                fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=foam;
                // Start only once the entire wreck and its solids are ready.
                main.playOnAwake=true;
            }

            static Quaternion Angle(TideVault v,int i)=>Quaternion.Euler(0,0,72*(v.Digit(i)-1));
            void Pose()
            {
                handle.localRotation=Quaternion.Euler(0,0,Mathf.SmoothStep(0,-114,stroke/.48f));
                latch.localPosition=new Vector3(Mathf.SmoothStep(0,-.126f,(stroke-.27f)/.31f),0,-.017f);
                hinge.localRotation=Quaternion.Euler(0,Mathf.SmoothStep(0,103,(stroke-.56f)/1.21f),0);
            }
            internal void Refresh(TideVault v,bool claimed,Transform eye,int film)
            {
                if(!root.gameObject.activeSelf)root.gameObject.SetActive(true);
                camera.Refresh(eye,(film&2)!=0,Time.time);
                bool detail=eye && (eye.position-origin).sqrMagnitude<(close?784:625);
                if(detail!=close)
                {
                    close=detail;
                    foreach(var r in trim)r.enabled=detail;
                }
                if(revision!=v.revision)
                {
                    if(detail)DiveAudio.Play(v.open?"LiftRatchet":"Click",v.open?.53f:.39f,origin+TideVault.Wheel);
                    for(int i=0;i<3;i++)angles[i]=Angle(v,i);
                    revision=v.revision;
                }
                if(plan.gameObject.activeSelf==claimed)plan.gameObject.SetActive(!claimed);
                for(int i=0;i<3;i++)
                    if(dials[i].localRotation!=angles[i])
                        dials[i].localRotation=Quaternion.RotateTowards(dials[i].localRotation,angles[i],Time.deltaTime*510);
                if(!v.open || stroke>=1.8f)return;
                float old=stroke;
                stroke=Mathf.Min(1.8f,stroke+Time.deltaTime);
                if(detail && old<.56f && stroke>=.56f)DiveAudio.Play("KeelKnock",.42f,origin+TideVault.Wheel);
                Pose();
            }
            internal void Sleep(){if(root.gameObject.activeSelf)root.gameObject.SetActive(false);}
            internal void Release()
            {
                work.Cancel();
                if(root)Destroy(root.gameObject);
                Destroy(lens);Destroy(foam);
            }
        }
    }
}
