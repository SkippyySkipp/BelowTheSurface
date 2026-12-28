using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class TideVault
    {
        public int seed, tumblers, combination, revision;
        public Vector3 origin;
        public bool open;
        public PetrelSurvey survey;
        public GannetCut gannet;
        public HarpReef reef;
        public MorrowCut morrow;
        public FarSound sound;
        internal static readonly Vector3 Center=new(0,0,-1.57f);
        internal static readonly Vector3 Wheel=new(0,1.02f,-.44f);
        internal static readonly Vector3 Scroll=new(0,1,-.075f);
        internal static readonly Vector3 Entry=new(0,1.53f,-6);
        internal static Vector3 Dial(int i)=>new((i-1)*.36f,.19f,-.31f);
        internal const float Waterline=2.85f,BellRadius=2.1f;
        // The lowest ripple in the first rock cap is just above 4.15 m.
        internal const float BellRoof=4.15f;
        internal int Digit(int index,bool answer=false)
        {
            int place=index==0?1:index==1?5:25;
            return 1+(answer?combination:tumblers)/place%5;
        }
        internal string Read(bool answer=false)=>$"{Digit(0,answer)}  ·  {Digit(1,answer)}  ·  {Digit(2,answer)}";
        internal bool Turn(int which,int expected)
        {
            if(open || expected!=revision || (uint)which>3)return false;
            if(which==3)
            {
                if(tumblers!=combination)return false;
                open=true;
            }
            else tumblers+=(Digit(which)==5?-4:1)*(which==0?1:which==1?5:25);
            revision++;
            return true;
        }
        internal float Air(Vector3 eye)=>sound?.gorge?.Inside(eye)==true?1:Bell(eye);
        // A dry tunnel also supplies air. It has no view of the wreck's studs.
        internal float Bell(Vector3 eye)
        {
            var centre=origin+Center;
            // Compare the head with the actual world plane. Subtracting a
            // deep origin first can round the exact meniscus into dry air.
            float rise=eye.y-(centre.y+Waterline),roof=centre.y+BellRoof-eye.y;
            float x=eye.x-centre.x,z=eye.z-centre.z;
            float wall=BellRadius*BellRadius-x*x-z*z;
            // Mono may keep a plane sum in a wider register than the
            // Vector3 coming from the camera. The boundary stays submerged.
            const float seam=.0001f;
            if(!(rise>seam && roof>seam && wall>seam))return 0;
            return Mathf.Clamp01(Mathf.Min(Mathf.Min(rise,roof)*6,wall*1.4f));
        }

        // Find a clear strip away from existing spires, monuments and the centreline.
        // Save the resulting world position once. Loading never moves an occupied site.
        internal static TideVault Survey(OceanRenderer sea,Vector3 boat)
        {
            var sites=new List<Seafloor.Site>();
            float best=float.PositiveInfinity;
            TideVault result=null;
            int key=sea.FloorSeed;
            var rng=new System.Random(key);
            int answer=rng.Next(1,125);
            int side=rng.Next(2)==1?1:-1;
            for(int k=0;k<48;k++)
            {
                float x=boat.x+(k%2==0?side:-side)*(17+(k/2%4)*6);
                float z=boat.z+11+k/8*7;
                var p=new Vector3(x,0,z);
                if(Seafloor.Reserved(sea,x,z,0,9))continue;
                float low=float.PositiveInfinity,high=float.NegativeInfinity;
                bool clear=true;
                for(int a=-4;a<=4 && clear;a+=2)
                    for(int b=-4;b<=4;b+=2)
                    {
                        var sample=p+new Vector3(a,0,b);
                        float h=Seafloor.Height(sample);
                        high=Mathf.Max(high,h);low=Mathf.Min(low,h);
                        sample.y=h+2;
                        if(sea.ReefAt(sample,1,out var rose) && rose.crown.y>h+.4f ||
                            DeepWater.ClearStone(sample,1)!=sample){clear=false;break;}
                    }
                if(!clear || !float.IsFinite(high) || high-low>2.5f || sea.Settings.waterLevel-high<7)continue;
                p.y=high+.18f;
                sites.Clear();
                Seafloor.Nearby(sea,p,22,sites,24);
                foreach(var site in sites)
                    if((p-site.position).sqrMagnitude<Mathf.Pow(site.Radius+7.4f,2)){clear=false;break;}
                if(!clear)continue;
                float score=high-low+.025f*(p-boat).magnitude;
                if(score>=best)continue;
                best=score;
                result=new TideVault{seed=key,combination=answer,origin=p-Center};
                if(best<1.3f)break;
            }
            return result;
        }
    }

    public sealed partial class OceanRenderer
    {
        internal TideVault vault;
        internal static float Pocket(Vector3 eye)=>Active && Active.HasFloor && Active.vault!=null?
            Active.vault.Air(eye):0;
    }
}
