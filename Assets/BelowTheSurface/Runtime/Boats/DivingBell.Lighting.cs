using UnityEngine;
using BelowTheSurface.Player;
using BelowTheSurface.Ocean;

namespace BelowTheSurface.Boats
{
    internal sealed partial class DivingBell
    {
        [System.Serializable]
        internal class LightBank
        {
            public int[] aim={120070,120070,120070,120070};
            public int[] beam=new int[4];
            public bool dark, under;
        }
        internal LightBank Lights=new();
        readonly Transform[] heads=new Transform[4];
        readonly Light[] spots=new Light[4];
        Light warm,porch,below;

        internal bool SetLight(BoatPrefab boat,int command)
        {
            if(!Ready) return false;
            if(command==0) Lights.dark=!Lights.dark;
            else if(command==1 && boat.UnderLevel>0) Lights.under=!Lights.under;
            else if(command>=2 && command<=5 && boat.UnderLevel==3)
                Lights.beam[command-2]=(Lights.beam[command-2]+1)%3;
            else if(command>=10 && command<26 && boat.UnderLevel==3)
            {
                int i=(command-10)/4, step=(command-10)%4;
                int pos=Lights.aim[i];
                int yaw=Mathf.Clamp(pos/1000+(step==0?-10:step==1?10:0),0,240);
                int pitch=Mathf.Clamp(pos%1000+(step==2?-10:step==3?10:0),0,140);
                Lights.aim[i]=yaw*1000+pitch;
            }
            else return false;
            return true;
        }

        Light Lamp(Transform parent,Vector3 at,Color tint,float reach,float gain,float angle=0)
        {
            var light = new GameObject("Nautilus luminaire").AddComponent<Light>();
            light.transform.SetParent(parent,false);
            light.transform.localPosition = at;
            light.color = tint;
            light.type = angle == 0 ? LightType.Point : LightType.Spot;
            if (angle>0) light.spotAngle = angle;
            light.range = reach;
            light.intensity = gain;
            light.shadows = LightShadows.None;
            return light;
        }

        Mesh beamMesh;
        readonly Transform[] cones=new Transform[4];
        void MakeBeams()
        {
            const int sides=14;
            var points=new Vector3[sides*2];
            var uv=new Vector2[sides*2];
            var tris=new int[sides*6];
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                var v=Quaternion.Euler(0,0,i*360f/sides)*Vector3.right;
                points[i]=v*.018f;
                points[i+sides]=v+Vector3.forward;
                uv[i+sides]=Vector2.up;
                int k=i*6;
                tris[k]=i; tris[k+1]=j; tris[k+2]=j+sides;
                tris[k+3]=i; tris[k+4]=j+sides; tris[k+5]=i+sides;
            }
            beamMesh=new Mesh { name="Scattering volume",vertices=points,uv=uv,triangles=tris };
            beamMesh.RecalculateNormals();
            var mat=Finish("Glass_87DFFF");
            mat.SetFloat("_Beam",1);
            for(int i=0;i<4;i++)
            {
                var cone=cones[i]=new GameObject("Shaft",typeof(MeshFilter),typeof(MeshRenderer)).transform;
                cone.SetParent(spots[i].transform,false);
                cone.GetComponent<MeshFilter>().sharedMesh=beamMesh;
                cone.GetComponent<MeshRenderer>().sharedMaterial=mat;
            }
        }

        void InstallLighting()
        {
            var t=model.transform;
            var source=t.Find("GEO-Projector");
            for(int i=0;i<4;i++)
            {
                var h=heads[i]=i==0 ? source : Object.Instantiate(source,t,false);
                h.GetComponent<Renderer>().ResetLocalBounds();
                h.localPosition=Quaternion.Euler(0,45+90*i,0)*Vector3.forward*4.39f+Vector3.up*2.24f;
                spots[i]=Lamp(h,Vector3.forward*.29f,new(.72f,.92f,1),20,5,43);
            }
            MakeBeams();
            warm=Lamp(t,new(0,2.8f,0),new(1,.82f,.59f),6,2.8f);
            porch=Lamp(t,new(0,.84f,7.53f),new(.48f,.94f,1),4,1.3f);
            below=Lamp(t,new(0,-4.82f,0),new(.37f,.86f,1),14,5,107);
            below.transform.localRotation=Quaternion.Euler(90,0,0);
        }

        void UpdateLighting(BoatPrefab boat)
        {
            int level=boat.UnderLevel;
            for(int i=0;i<heads.Length;i++)
            {
                bool installed=Ready && level==3;
                var head=heads[i];
                if(installed!=head.gameObject.activeSelf) head.gameObject.SetActive(installed);
                if(!installed) continue;
                int aim=Lights.aim[i];
                head.localRotation=Quaternion.Euler(28+aim%1000-70,45+90*i+aim/1000-120,0);
                int mode=Lights.beam[i];
                var lamp=spots[i];
                lamp.enabled=mode>0;
                cones[i].gameObject.SetActive(mode>0 && (!DiveDisplay.Active || DiveDisplay.Active.GraphicsQuality>0));
                cones[i].localScale=mode==2 ? new(5.1f,5.1f,24) : new(6.09f,6.09f,14);
                lamp.range=mode==2 ? 39 : 23;
                lamp.spotAngle=mode==2 ? 24 : 47;
                lamp.intensity=boat.searchIntensity*(mode==2 ? 2 : 1);
            }
            warm.enabled=Ready && !Lights.dark;
            warm.intensity=boat.cabinIntensity;
            porch.enabled=Ready;
            below.enabled=Ready && Lights.under && level>0;
            below.intensity=boat.searchIntensity*(1+.6f*level);
            below.range=10+6*level;
            below.spotAngle=85+17*level;
            float glow=Lights.dark ? .05f : 1.32f;
            Finish("Glow_FFF2BA").SetFloat("_Glow",glow);
        }

    }
}
