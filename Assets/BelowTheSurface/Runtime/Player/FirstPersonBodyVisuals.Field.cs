using UnityEngine;
using System.Collections.Generic;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        internal Transform Costume=>body;
        internal Transform CarriedModel=>field==0 ? held : field<3 ? weapon : null;
        internal Transform MissingHand=>left.glove;
        byte field,lastCut;
        float cutAt=-10;
        Vector3 spearAim,point;
        Transform weapon;
        MeshFilter weaponMesh;
        Mesh blade,harpoon;
        Material[] steel;
        ParticleSystem arcs;

        internal void SetField(byte state,byte swing,Vector3 tip,Vector3 axis)
        {
            if(swing!=lastCut)
            {
                lastCut=swing;
                cutAt=Time.time;
                DiveAudio.Play("Edge",.56f,transform.position);
            }
            if(state==5 && field!=5) DiveAudio.Play("ReelSteel",.63f,transform.position);
            point=field>=3 && state>=3 ? Vector3.Lerp(point,tip,1-Mathf.Exp(-34*Time.deltaTime)) : tip;
            spearAim=axis;
            field=state;
            if(weapon && state==0 && weapon.gameObject.activeSelf) weapon.gameObject.SetActive(false);
            if(!ThirdPerson && inventory) ChargeEffect();
        }

        void ChargeEffect()
        {
            var slot=inventory.SelectedSlot;
            bool spark=field==0 && held && slot!=null && slot.Catches.Count>0 && slot.Catches[0].electrified;
            if(!spark)
            {
                if(arcs && arcs.isPlaying) arcs.Stop();
                return;
            }
            if(!arcs)
            {
                arcs=new GameObject("Static discharge").AddComponent<ParticleSystem>();
                arcs.transform.SetParent(body,false);
                var m=arcs.main;
                m.startColor=new Color(.32f,.85f,1);
                m.startSize=.013f; m.startLifetime=.16f; m.maxParticles=12; m.startSpeed=.44f;
                var shape=arcs.shape; shape.shapeType=ParticleSystemShapeType.Sphere; shape.radius=.075f;
                var emit=arcs.emission; emit.rateOverTime=21;
                var draw=arcs.GetComponent<ParticleSystemRenderer>();
                draw.renderMode=ParticleSystemRenderMode.Stretch;
                draw.lengthScale=3;
                draw.sharedMaterial=new Material(Resources.Load<Shader>("DiveBubbles"));
            }
            arcs.transform.position=held.position;
            if(!arcs.isPlaying) arcs.Play();
        }

        void FieldPose(Vector3 eye,Quaternion sight,bool hide)
        {
            if(!weapon)
            {
                weapon=new GameObject("Tide cutter").transform;
                weapon.SetParent(transform,false);
                weaponMesh=weapon.gameObject.AddComponent<MeshFilter>();
                steel=new Material[4];
                Color[] tones={new Color32(33,65,78,255),new Color32(221,143,52,255),
                    new Color32(181,222,233,255),new Color32(37,181,172,255)};
                for(int i=0;i<4;i++)
                {
                    steel[i]=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=tones[i]};
                    steel[i].SetFloat("_Smoothness",.39f);
                    steel[i].SetFloat("_Metallic",i==2?.52f:.14f);
                }
                weapon.gameObject.AddComponent<MeshRenderer>().sharedMaterials=steel;
                if(!ThirdPerson) ShadeGear(weapon);
            }
            bool knife=field==1;
            if(knife && !blade) blade=Forge(false);
            if(!knife && !harpoon) harpoon=Forge(true);
            var model=knife?blade:harpoon;
            if(weaponMesh.sharedMesh!=model) weaponMesh.sharedMesh=model;
            weapon.gameObject.SetActive(!hide || field>=3);
            float cut=Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.time-cutAt)/.43f));
            Vector3 grip=eye+sight*Framed(new Vector3(.274f-cut*(knife?.34f:.15f),-.245f+.086f*cut,.39f+.28f*cut));
            if(field<3 || cut>0)
                Reach(right,grip,sight*Quaternion.Euler(-84,-12,-35),1,field>=3?.12f:.9f);
            if(field>=3)
            {
                if(spearAim.sqrMagnitude<.1f) return;
                weapon.SetPositionAndRotation(point-spearAim*1.04f,Quaternion.LookRotation(spearAim));
                return;
            }
            if(!knife) Reach(left,grip+sight*new Vector3(-.15f,-.012f,.29f),sight*Quaternion.Euler(-84,12,55),.93f,.8f);
            var rot=sight*(knife?Quaternion.Euler(-56+46*cut,-18-32*cut,-22):Quaternion.Euler(-9,-19+11*cut,12));
            weapon.SetPositionAndRotation(right.glove.TransformPoint(Palm(1)),rot);
        }

        // Swept steel bevels, diamond-section fuller, guard, cord wraps and brass ferrules.
        static Mesh Forge(bool longShaft)
        {
            var v=new List<Vector3>();
            var tris=new[]{new List<int>(),new List<int>(),new List<int>(),new List<int>()};
            void Shape(int surface,int n,params (float z,float x,float y,float shift)[] rings)
            {
                int first=v.Count;
                for(int j=0;j<rings.Length;j++)
                {
                    var r=rings[j];
                    for(int i=0;i<n;i++)
                    {
                        float a=i*Mathf.PI*2/n;
                        v.Add(new Vector3(r.shift+r.x*Mathf.Cos(a),r.y*Mathf.Sin(a),r.z));
                        if(j==0) continue;
                        int l=first+(j-1)*n+i,h=first+(j-1)*n+(i+1)%n;
                        tris[surface].AddRange(new[]{l,h,h+n,l,h+n,l+n});
                    }
                }
            }
            void Band(int m,float z,float w,float radius)
            {
                Shape(m,14,(z,0,0,0),(z+.002f,radius,radius,0),(z+w-.002f,radius,radius,0),(z+w,0,0,0));
            }
            float back=longShaft?-.57f:-.112f, guard=longShaft?.71f:.114f;
            Band(0,back,guard-back+.035f,.018f);
            Band(1,back-.009f,.033f,.023f);
            for(int j=0;j<13;j++) Band(j%4==0?1:3,-.086f+.014f*j,.011f,.021f);
            if(longShaft) { Band(3,.238f,.17f,.02f); Band(1,.232f,.014f,.023f); Band(1,.407f,.016f,.023f); }
            float g=guard;
            Shape(1,12,(g-.02f,.023f,.023f,0),(g,.076f,.025f,0),(g+.016f,.065f,.021f,0),(g+.026f,.025f,.016f,0));
            Shape(2,4,(g+.01f,.023f,.009f,0),(g+.034f,.038f,.013f,0),
                (g+.18f,.031f,.009f,.006f),(g+.25f,.02f,.006f,.009f),(g+.33f,0,0,longShaft?0:.029f));
            Shape(3,4,(g+.02f,.009f,.014f,0),(g+.16f,.006f,.011f,.005f),(g+.24f,0,.006f,.009f));
            for(int sign=-1;sign<=1;sign+=2)
                if(longShaft) Shape(2,5,(g+.03f,0,0,sign*.078f),(g+.092f,.012f,.006f,sign*.045f),(g+.175f,.009f,.007f,sign*.019f));
            var mesh=new Mesh{name=longShaft?"Tide lance":"Reef knife"};
            mesh.SetVertices(v);
            mesh.subMeshCount=4;
            for(int i=0;i<4;i++) mesh.SetTriangles(tris[i],i);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
