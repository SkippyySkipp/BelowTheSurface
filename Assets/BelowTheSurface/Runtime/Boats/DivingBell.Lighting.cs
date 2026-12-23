using UnityEngine;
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
        readonly DiveBeam[] spots=new DiveBeam[4];
        Light warm;
        readonly Renderer[] lenses=new Renderer[4], relays=new Renderer[4];
        static readonly int Power=Shader.PropertyToID("_Power"), House=Shader.PropertyToID("_House");
        float lastHouse,lastWash;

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

        // Share the fleet's light budget and scattering with the painted
        // seabed, kelp and fish instead of a second set of decorative cones.
        static readonly BeamSettings Wide = new(23,47,2.5f,new Color(.67f,.9f,1));
        static readonly BeamSettings Spot = new(39,24,5.2f,new Color(.75f,.92f,1));
        readonly BeamSettings wash = new(16,102,1,new Color(.37f,.86f,1));
        readonly BeamSettings entry = new(4.6f,105,2.45f,new Color(.5f,.93f,1));
        DiveBeam porch,below;

        void InstallLighting()
        {
            var t=model.transform;
            lastHouse=lastWash=-10;
            var source=t.Find("GEO-Projector");
            // Clone the bare housing before attaching a live light and scattering mesh.
            heads[0]=source;
            for(int i=1;i<4;i++) heads[i]=Object.Instantiate(source,t,false);
            for(int i=0;i<4;i++)
            {
                var h=heads[i];
                lenses[i]=h.GetComponent<Renderer>();
                lenses[i].ResetLocalBounds();
                relays[i]=t.Find("GEO-Relay"+i).GetComponent<Renderer>();
                h.localPosition=Quaternion.Euler(0,45+90*i,0)*Vector3.forward*4.39f+Vector3.up*2.24f;
                spots[i]=DiveBeam.Mount(h,"Pressure searchlight",true);
                spots[i].transform.localPosition=Vector3.forward*.317f;
            }
            warm = new GameObject("Ceiling lantern").AddComponent<Light>();
            warm.type=LightType.Point;
            warm.transform.SetParent(t,false);
            warm.transform.localPosition=new(0,3.14f,0);
            warm.shadows=LightShadows.None;
            porch=DiveBeam.Mount(t,"Airlock downlight",false,false);
            porch.transform.localPosition=new(0,1.09f,7.63f);
            porch.transform.localRotation=Quaternion.Euler(63,0,0);
            below=DiveBeam.Mount(t,"Keel wash",false);
            below.transform.localPosition=new(0,-4.88f,0);
            below.transform.localRotation=Quaternion.Euler(90,0,0);
        }

        void UpdateLighting(BoatPrefab boat)
        {
            int level=boat.UnderLevel;
            bool alert=Wreck || boat.Condition.Worst>=75 || Time.time<shockUntil;
            float house=alert ? -1 : Ready && !Lights.dark ? boat.cabinIntensity/2.8f : 0;
            bool keel=Ready && Lights.under && level>0;
            float washPower=keel ? .5f+.22f*level : 0;
            if (lastHouse!=house || lastWash!=washPower)
            {
                foreach (var mat in palette.Values)
                {
                    mat.SetFloat(House,house);
                    mat.SetFloat("_Wash",washPower);
                }
                lastWash=washPower;
                lastHouse=house;
            }
            for(int i=0;i<heads.Length;i++)
            {
                bool installed=Ready && level==3;
                var head=heads[i];
                if(installed!=head.gameObject.activeSelf) head.gameObject.SetActive(installed);
                int mode=installed ? Lights.beam[i] : 0;
                if(Ready)
                {
                    block.Clear();
                    block.SetFloat(Power,mode==0 ? .024f : mode==1 ? .73f : 1.28f);
                    relays[i].SetPropertyBlock(block);
                    lenses[i].SetPropertyBlock(block);
                    block.Clear();
                }
                if(!installed) continue;
                int aim=Lights.aim[i];
                head.localRotation=Quaternion.Euler(28+aim%1000-70,45+90*i+aim/1000-120,0);
                spots[i].Aim(mode==2 ? Spot : Wide,mode>0,boat.searchIntensity);
            }
            warm.enabled=Ready && !Lights.dark;
            warm.intensity=boat.cabinIntensity*2.8f;
            warm.range=6.6f*Span(boat,Depth);
            porch.Aim(entry,Ready);
            wash.range=10+6*level;
            wash.angle=85+17*level;
            below.Aim(wash,keel,boat.searchIntensity*(1+.6f*level));
            Finish("Glow_FFF2BA").SetFloat("_Glow",house>0 ? 1.87f : .025f);
            Finish("Keel_68ECFF").SetFloat("_Glow",keel ? 1.2f+.44f*level : .025f);
        }

    }
}
