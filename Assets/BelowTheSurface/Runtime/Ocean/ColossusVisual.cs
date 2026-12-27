using System;
using UnityEngine;
using BelowTheSurface.Player;
using Object = UnityEngine.Object;
using Species = BelowTheSurface.Ocean.ColossusCatalog.Species;
using Motion = BelowTheSurface.Ocean.ColossusCatalog.Motion;

namespace BelowTheSurface.Ocean
{
    // The host only needs the course. Each observing machine skins one visible LOD.
    internal sealed class ColossusVisual : IDisposable
    {
        internal readonly Transform root;
        internal readonly Species species;
        private readonly SkinnedMeshRenderer near, far;
        private readonly Material skin, glass;
        private readonly Mesh crest;
        private readonly AudioSource calls;
        private readonly Light aura;
        private readonly ParticleSystem wake;
        private readonly Material plankton;
        private float moteClock;
        private readonly Joint[] joints;
        private float nextCall, arrival;
        private enum Part { Head, Arm, Wrist, Foot, Bell, Strand, Spine, Fin }
        private struct Joint
        {
            public Transform node;
            public Quaternion rest, axes;
            public Part part;
            public float sign, phase, index;
        }

        internal ColossusVisual(Species entry)
        {
            species=entry;
            string path="Colossi/"+entry.Rig;
            root=Object.Instantiate(Resources.Load<GameObject>(path)).transform;
            root.name=entry.title;
            root.gameObject.SetActive(false);
            bool jelly=entry.motion==Motion.Pulse;
            skin=new Material(Resources.Load<Shader>("Colossi/Mantle")) { mainTexture=Resources.Load<Texture2D>(path) };
            skin.SetFloat("_Mode",(int)entry.motion);
            skin.SetColor("_Crest",entry.crest);
            skin.SetFloat("_Pattern",entry.pattern);
            if (jelly)
            {
                skin.SetFloat("_Side",0);
                glass=new Material(skin) { renderQueue=3000 };
                glass.SetFloat("_Glass",1);
                glass.SetFloat("_Write",0);
                var lantern = new GameObject("Diffuse mantle").transform;
                lantern.SetParent(root,false);
                lantern.localPosition=Vector3.up;
                aura=lantern.gameObject.AddComponent<Light>();
                aura.type=LightType.Point;
                aura.color=new Color(.24f,.68f,1);
                aura.range=9;
                aura.shadows=LightShadows.None;

            }
            var parts=new System.Collections.Generic.List<Joint>();
            foreach (var mesh in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (mesh.name.EndsWith("_Distant",StringComparison.Ordinal)) far=mesh;
                else near=mesh;
                mesh.sharedMaterials=jelly ? new[]{glass,skin} : new[]{skin};
                mesh.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                mesh.receiveShadows=false;
                mesh.skinnedMotionVectors=false;
                mesh.localBounds=new Bounds(mesh.localBounds.center,mesh.localBounds.size*1.45f);
            }
            foreach(var node in root.GetComponentsInChildren<Transform>(true))
            {
                string name=node.name;
                var joint=new Joint { node=node,rest=node.localRotation,
                    axes=Quaternion.Inverse(node.rotation)*root.rotation, sign=node.position.x<0?-1:1 };
                if(name=="Neck") joint.part=Part.Head;
                else if(name.StartsWith("Oar")) joint.part=name.EndsWith("Tip")?Part.Wrist:Part.Arm;
                else if(name.StartsWith("Heel")) joint.part=Part.Foot;
                else if(name=="Crown") joint.part=Part.Bell;
                else if(name.StartsWith("Silk"))
                {
                    joint.part=Part.Strand;
                    joint.phase=(name[4]-'0')*.7854f;
                    joint.index=name[^1]-'0';
                }
                else if(name.StartsWith("Wake")) { joint.part=Part.Spine; joint.index=name[^1]-'0'; }
                else if(name.StartsWith("Glide")) { joint.part=Part.Fin; joint.index=name[^1]-'0'; }
                else continue;
                parts.Add(joint);
            }
            joints=parts.ToArray();
            if(entry.pattern>0)
            {
                Transform mount=Array.Find(joints,j=>j.part==Part.Bell || j.part==Part.Spine && j.index==0).node;
                crest=ColossusCrest.Attach(entry,root,mount,skin);
                skin.SetFloat("_Side",0);
                if(aura)aura.color=Color.Lerp(aura.color,entry.crest,.54f);
            }
            var volume=root.gameObject.AddComponent<CapsuleCollider>();
            volume.isTrigger=true;
            volume.center=entry.center;
            volume.direction=2;
            volume.radius=.44f*Mathf.Min(entry.body.x,entry.body.y);
            volume.height=entry.body.z;
            root.gameObject.layer=2; // Never intercept aim, nets or rescue line raycasts.
            // Small bursts of the same plankton as the surrounding water drift behind each stroke.
            var trail=new GameObject("Displaced plankton");
            trail.transform.SetParent(root,false);
            wake=trail.AddComponent<ParticleSystem>();
            var main=wake.main;
            main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=52;
            main.startLifetime=3.4f;
            var emission=wake.emission;
            emission.enabled=false;
            var shape=wake.shape;
            shape.enabled=false;
            plankton=new Material(Resources.Load<Shader>("Plankton"));
            trail.GetComponent<ParticleSystemRenderer>().sharedMaterial=plankton;
            calls=root.gameObject.AddComponent<AudioSource>();
            calls.playOnAwake=false;
            calls.spatialBlend=.88f;
            calls.minDistance=7;
            calls.maxDistance=52;
            calls.rolloffMode=AudioRolloffMode.Linear;
            calls.dopplerLevel=.15f;
            calls.clip=Resources.Load<AudioClip>(path);
        }

        internal void Sample(Migration route,float clock,Vector3 viewer,bool wet)
        {
            ApplyMotion(route,clock,viewer,wet,null,Quaternion.identity);
        }
        internal void Visit(Vector3 point,Quaternion facing,float clock,Vector3 viewer)
        {
            ApplyMotion(new Migration{start=clock-species.duration*.43f},clock,viewer,true,point,facing);
        }
        void ApplyMotion(Migration route,float clock,Vector3 viewer,bool wet,Vector3? visit,Quaternion rotation)
        {
            float elapsed=clock-route.start;
            float t=Mathf.Clamp01(elapsed/species.duration);
            var p=visit??route.Point(species,t);
            float distance=Vector3.Distance(viewer,p);
            if (distance>75 || elapsed<0 || t>=1)
            {
                if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
                arrival=0;
                return;
            }
            float theta=(visit.HasValue?clock:elapsed)*(species.motion switch { Motion.Row=>.91f,Motion.Pulse=>1.28f,_=>.56f });
            float beat=Mathf.Sin(theta);
            float drift=Mathf.SmoothStep(0,1,Mathf.Clamp01(1-Mathf.Abs(t-.5f)*9));
            float bank=route.curl*Mathf.Sin(t*Mathf.PI)*5;
            Quaternion facing=visit.HasValue?rotation:route.Facing(species,t);
            if(species.motion==Motion.Pulse) p.y+=.27f*beat;
            root.SetPositionAndRotation(p,facing*Quaternion.Euler(1.4f*beat,0,bank+1.6f*Mathf.Sin(theta*.58f)));
            arrival=visit.HasValue?1:Mathf.Min(1,arrival+Time.deltaTime*.55f);
            float life=Mathf.Min(arrival,Mathf.Clamp01(Mathf.Min(elapsed,species.duration-elapsed)/8f))*
                Mathf.InverseLerp(75,53,distance);
            if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            float cutoff=species.motion==Motion.Undulate?37:24;
            near.enabled=distance<cutoff+(near.enabled?2:0);
            far.enabled=!near.enabled;
            skin.SetFloat("_Life",life);
            skin.SetFloat("_Beat",theta);
            if (glass)
            {
                glass.SetFloat("_Life",life);
                glass.SetFloat("_Beat",theta);
                aura.enabled=wet && distance<19;
                aura.intensity=life*(.68f+.24f*beat);
            }
            calls.volume=(wet ? .39f : .035f)*life*DiveAudio.Effects;
            if (distance<24 && wet && life>.6f && clock>=moteClock)
            {
                bool pulse=species.motion==Motion.Pulse;
                moteClock=clock+(pulse ? .19f : .24f);
                if (!wake.isPlaying) wake.Play();
                for (int side=-1;side<=1;side+=2)
                {
                    var offset=new Vector3(side*species.halfSpan*.81f,pulse ? -.6f : -.84f+beat,Mathf.Cos(theta)*2-1);
                    var mote=new ParticleSystem.EmitParams
                    {
                        position=p+facing*offset,
                        velocity=facing*new Vector3(.28f*side,pulse ? -.65f : .22f,-.4f),
                        startColor=pulse ? new Color(.63f,.59f,1,.7f) : new Color(.38f,.96f,.92f,.56f),
                        startSize=.14f+.06f*beat
                    };
                    wake.Emit(mote,1);
                }
            }
            if (wet && distance<43 && life>.5f && clock>=nextCall)
            {
                calls.Play();
                nextCall=clock+24;
            }
            // A glide at closest approach, followed by a slow head turn and recovery stroke.
            float power=1-.68f*drift;
            foreach(var j in joints)
            {
                float lag=theta-j.index*.67f;
                float side=j.sign, turn=route.curl;
                Vector3 angle=j.part switch
                {
                    Part.Head => new(-6*drift+3*beat,turn*drift*18+4*Mathf.Sin(theta*.4f),-3*beat),
                    Part.Arm => new(0,side*12*Mathf.Cos(theta)*power,side*(26*beat*power-6+turn*side*3)),
                    Part.Wrist => new(0,0,side*19*Mathf.Sin(theta-1.28f)*power),
                    Part.Foot => new(0,side*(5*beat+4*turn),side*4*Mathf.Sin(theta+1)),
                    Part.Strand => new(5+5*Mathf.Sin(lag+j.phase),0,6*Mathf.Cos(lag*.8f+j.phase)),
                    Part.Spine => new(1.6f*Mathf.Sin(lag),turn*(j.index==0?drift*12:-1.7f)+
                        (2+j.index*.62f)*power*Mathf.Sin(lag),.68f*Mathf.Sin(lag)),
                    Part.Fin => new(0,side*4*Mathf.Sin(lag),side*(9*Mathf.Cos(lag)*power+drift*6)),
                    _ => Vector3.zero
                };
                if (j.part==Part.Bell)
                    j.node.localScale=new Vector3(1-.092f*beat,1+.104f*beat,1-.092f*beat);
                else j.node.localRotation=j.rest*j.axes*Quaternion.Euler(angle)*Quaternion.Inverse(j.axes);
            }
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root.gameObject);
            if (crest) Object.Destroy(crest);
            if (plankton) Object.Destroy(plankton);
            if (skin) Object.Destroy(skin);
            if (glass) Object.Destroy(glass);
        }
    }
}
