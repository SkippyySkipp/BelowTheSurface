using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // The voyage owns what is still buried. The diver owns what they brought back.
    [Serializable] internal sealed class PetrelSurvey
    {
        internal const int Count=6, Full=(1<<Count)-1;
        // Keep the entire thermal band clear of a neighbouring arch. The
        // landing footprint itself has a stricter, smaller slope check.
        internal const float SpringReach=3.8f;
        public int depleted,pass;
        public Vector3 spring;
        public Vector3[] marks;
        public bool heater;
        internal bool Live(int i)=>(uint)i<Count && marks?.Length==Count && (depleted&(1<<i))==0 &&
            float.IsFinite(marks[i].sqrMagnitude);
        internal bool HasHeat=>heater && float.IsFinite(spring.sqrMagnitude);
        internal int Temperature(Vector3 eye)
        {
            var p=eye-spring;
            if(!HasHeat || !float.IsFinite(p.sqrMagnitude) || p.y<-.13f || p.y>3.25f)return 0;
            float r=p.x*p.x+p.z*p.z;
            return r<2.25f?3:r<4?2:r<SpringReach*SpringReach?1:0;
        }
        internal static readonly string[] Names={"Bronze valve","Steel ram","Copper winding"};
        internal static readonly string[] Parts={"Valve","Cylinder","Cable"};
        internal static readonly int[] Grams={1750,2400,1250};
        internal static int Grade(int seed,int i,int pass)=>55+(int)(unchecked((uint)seed+137u*(uint)i+163u*(uint)pass)%46u);
        internal static int Value(int grade,int part)=>grade*(part==0?2:part==1?3:4);
        internal static PetrelSurvey Plot(TideVault v,int pass=0)
        {
            var sea=OceanRenderer.Active;
            var result=new PetrelSurvey{marks=new Vector3[Count],pass=pass};
            var rng=new System.Random(v.seed^pass);
            var sites=new System.Collections.Generic.List<Seafloor.Site>();
            Seafloor.Nearby(sea,v.origin,46,sites,28);
            bool Locate(Vector3 at,float radius,out Vector3 found)
            {
                found=default;
                float h=Seafloor.Height(at);
                if(!float.IsFinite(h) || sea.Settings.waterLevel-h>14.3f || sea.Settings.waterLevel-h<5)return false;
                at.y=h;
                foreach(var site in sites)
                    if((site.position-at).sqrMagnitude<Mathf.Pow(site.Radius+radius+1,2))return false;
                if(sea.ReefAt(at,radius,out var reef) && reef.crown.y>h ||
                    DeepWater.ClearStone(at+Vector3.up,radius)!=at+Vector3.up)return false;
                for(int k=0;k<4;k++)
                {
                    float sample=Seafloor.Height(at+(k==0?Vector3.right:k==1?Vector3.left:k==2?Vector3.forward:Vector3.back)*radius);
                    if(!float.IsFinite(sample) || Mathf.Abs(sample-h)>radius*.36f)return false;
                }
                found=at;
                return true;
            }
            for(int i=0;i<Count;i++)
            {
                bool placed=false;
                for(int j=0;j<122;j++)
                {
                    float angle=(i+.17f+.52f*(float)rng.NextDouble())*Mathf.PI*2/Count;
                    // A ridge can obstruct a whole sector. Search around the ring, leaving
                    // enough space between marks for two independent dig prompts.
                    if(j>=22)angle+=j*2.39996f;
                    float reach=7.8f+(float)rng.NextDouble()*(j<10?3.6f:j<22?7.4f:10.1f);
                    var at=v.origin+TideVault.Center+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*reach;
                    if(!Locate(at,.42f,out var p))continue;
                    bool clear=true;
                    for(int prior=0;prior<i;prior++)
                        if((p-result.marks[prior]).sqrMagnitude<4.84f){clear=false;break;}
                    if(!clear || v.survey?.HasHeat==true && (p-v.survey.spring).sqrMagnitude<20.25f)continue;
                    result.marks[i]=p;
                    placed=true;
                    break;
                }
                if(!placed)return null;
            }
            if(v.survey?.HasHeat==true)
            {
                result.spring=v.survey.spring;
                result.heater=true;
                return result;
            }
            var floor=sea.GetComponent<Seafloor>();
            for(int i=0;i<92;i++)
            {
                float angle=(i+1)*2.4f;
                var at=v.origin+TideVault.Center+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*(i<20?18:17.5f+i%7);
                if(!Locate(at,2.6f,out result.spring) || floor && floor.OverlapsArch(result.spring,SpringReach))continue;
                bool clear=true;
                foreach(var mark in result.marks)
                    if((mark-result.spring).sqrMagnitude<20.25f){clear=false;break;}
                if(!clear)continue;
                result.heater=true;
                break;
            }
            return result;
        }

        internal Vector3 PickupPoint(int index)=>marks[index]+Vector3.up*.12f;
        internal int Signal(Transform eye,FishSchool school,bool extended,bool tuned,out float strength,int adjustment=0,bool precise=false)
        {
            strength=0;
            int best=-1;
            float radius=(extended?16:10)+Mathf.Clamp(adjustment,-2,2);
            for(int i=0;i<Count;i++)
            {
                if(!Live(i))continue;
                Vector3 d=PickupPoint(i)-eye.position;
                if(d.sqrMagnitude>radius*radius)continue;
                float focus=Vector3.Dot(d.normalized,eye.forward);
                if(focus<(precise?.884f:.22f))continue;
                float pulse=Mathf.InverseLerp(radius,.71f,d.magnitude)*Mathf.Pow(focus,tuned?1.9f:3.4f);
                if(pulse<=strength || school.Obstructed(eye,d))continue;
                best=i;
                strength=pulse;
            }
            return best;
        }
    }
}
