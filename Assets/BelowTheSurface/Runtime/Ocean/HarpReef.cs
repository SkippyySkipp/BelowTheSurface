using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class HarpReef
    {
        public int revision,landed,tended;
        public Vector3 origin,footY;
        public float age;
        public bool fractured;
        // Travel time only. A stopped game never finishes the garden in the background.
        internal float Seasoned => Mathf.Max(0,age);
        internal const float Tremor=54;
        internal bool Warning=>landed==7 && !fractured && age>=Tremor-9;
        internal float SecondsToMaturity(int bed)=>Mathf.Max(0,126+bed*31-Seasoned-((tended&(1<<bed))!=0?71:0));
        internal int Stage(int bed)
        {
            if((uint)bed>=2)return 0;
            if((landed&(1<<bed))==0)return 0;
            float growth=Seasoned+((tended&(1<<bed))!=0?71:0);
            if(landed!=7 || growth<25+bed*14)return 1;
            return SecondsToMaturity(bed)<=0?3:2;
        }
        // The fan shelters pennants, then sunfins. Flutes attract butterflies
        // and skippers. The two paths leave the central arch lane open.
        internal int Resident(int slot)
        {
            if((uint)slot>=4 || landed!=7 || Stage(slot&1)<2+slot/2)return -1;
            int family=slot switch{0=>1,1=>3,2=>0,_=>2};
            return family*PelagicCatalog.Variants+(slot*3+3)%11;
        }
        internal Vector3 Forage(int slot,float time)
        {
            float phase=time*(.69f+.045f*slot)+slot*1.71f;
            float wave=.5f+.5f*Mathf.Sin(phase*1.43f+slot);
            return Target(4+(slot&1),time)+new Vector3(.84f*Mathf.Sin(phase),.31f+.56f*(slot/2)+.39f*wave,
                -1.12f+.29f*Mathf.Cos(phase));
        }
        internal bool Recover(int item)
        {
            if((uint)item>2 || (landed&(1<<item))!=0)return false;
            landed|=1<<item;
            revision++;
            return true;
        }
        internal bool Tend(int bed)
        {
            if((uint)bed>1 || Stage(bed) is 0 or 3 || (tended&(1<<bed))!=0)return false;
            tended|=1<<bed;
            revision++;
            return true;
        }
        internal bool Advance(float dt,bool clear)
        {
            if(landed!=7 || dt<=0 || !float.IsFinite(dt))return false;
            int step=Stage(0)*10+Stage(1);
            bool warn=Warning;
            age=Mathf.Min(160,Seasoned+Mathf.Min(1,dt));
            bool opened=!fractured && age>=Tremor && clear;
            if(opened)fractured=true;
            if(!opened && step==Stage(0)*10+Stage(1) && warn==Warning)return false;
            revision++;
            return true;
        }
        internal static readonly string[] Work={"Untangle the drift net","Free the fluted coral","Recover the fuel flask",
            "Stow in the salvage pot","Prune the broken fan","Brush the flutes clean","Read the fault line"};
        internal static Vector3 Bed(int slot)=>new(slot==0?-3.14f:3.14f,0,-4.23f);
        internal static Vector3 Hamper=>new(0,.7f,-7.26f);
        internal static Vector3 Float(float t)=>new(2.11f+.91f*Mathf.Cos(t*.46f),1.67f+.24f*Mathf.Sin(t*1.42f),-7.34f+.63f*Mathf.Sin(t*.61f));
        internal Vector3 Target(int i,float now)=>origin+Vector3.up*(i is 0 or 4?footY.x:i is 1 or 5?footY.y:i==3?footY.z:0)+(i switch
        {
            0 or 1=>Bed(i)+Vector3.up*.52f,2=>Float(now),3=>Hamper,
            4 or 5=>Bed(i-4)+Vector3.up*.45f,_=>new Vector3(0,1.33f,1.76f)
        });
        internal bool UnderReef(Vector3 p,float r)
        {
            var local=p-origin;
            return Mathf.Abs(local.x)<4.6f+r && local.z>=-8.4f-r && local.z<=2.1f+r;
        }
        internal static HarpReef Plot(TideVault wreck,Predicate<Vector3> reserved)
        {
            var sea=OceanRenderer.Active;
            if(!sea)return null;
            var sites=new List<Seafloor.Site>();
            // The two planted outcrops never occupy the central swim lane.
            for(int n=0;n<144;n++)
            {
                float a=(wreck.seed&15)*.3927f+n*2.399963f;
                var p=wreck.origin+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(34+n%5*4);
                if(p.z<9 || reserved(p) || Seafloor.Reserved(sea,p.x,p.z,0,8) ||
                    wreck.morrow is {revision:>0} cut && cut.Within(p,10) ||
                    wreck.gannet is {revision:>0} g && g.UnderTrack(p,10))continue;
                bool clear=true;
                float low=float.PositiveInfinity,high=float.NegativeInfinity;
                for(int x=-4;x<=4 && clear;x+=2)
                    for(int z=-8;z<=2;z+=2)
                    {
                        var sample=p+new Vector3(x,0,z);
                        float h=Seafloor.Height(sample);
                        high=Mathf.Max(high,h);low=Mathf.Min(low,h);
                        sample.y=h+1;
                        if(!float.IsFinite(h) || high-low>.81f || sea.Settings.waterLevel-h<6.87f ||
                            sea.Settings.waterLevel-h>14.74f || sea.ReefAt(sample,1.59f,out var reef) &&
                            reef.crown.y>h+.1f || DeepWater.ClearStone(sample,1.38f)!=sample){clear=false;break;}
                    }
                if(!clear)continue;
                p.y=high+.07f;
                if(Boats.DivingBell.Intersects(p,10))continue;
                sites.Clear();
                Seafloor.Nearby(sea,p,30,sites,30);
                foreach(var s in sites)if((p-s.position).sqrMagnitude<Mathf.Pow(s.Radius+10,2)){clear=false;break;}
                if(!clear)continue;
                float Height(Vector3 relative)=>Seafloor.Height(p+relative)-p.y;
                var floor=new Vector3(Height(Bed(0)),Height(Bed(1)),Height(Hamper));
                if(float.IsFinite(floor.sqrMagnitude))return new HarpReef{origin=p,revision=1,footY=floor};
            }
            return null;
        }
    }
}
