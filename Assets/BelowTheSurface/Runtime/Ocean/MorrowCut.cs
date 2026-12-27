using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class MorrowCut
    {
        public int revision,seat;
        public Vector3 center,feet;
        internal static readonly Vector3 Witness=new(1.17f,1.34f,2.61f);
        internal static readonly Vector3 Cluster=new(-1.51f,1.56f,-2.84f);
        internal static Vector3 Pupil(int i)=>Cluster+new Vector3(.069f*(i==3?1:i),i==1?.21f:i==3?-.26f:0,
            i==3?0:(i-1)*.229f);

        // The eye and photograph remain personal observations. These linked
        // eyelids live on the reef, so a second diver can finish a pattern.
        // Zeroed legacy fields mean that no pattern has been attempted.
        public int eyePage,eyeMask,eyeTurns,eyeStories,eyePerfect;
        static readonly string[] Sacs={"Left","Top","Right"};
        static readonly string[] Signals={"Blood","Glass","Salt"};
        static readonly string[] Marks={"---","1--","-2-","12-","--3","1-3","-23","123"};
        static readonly string[] Secrets={
            "The pulse is a distress call, slowed to one beat a day.",
            "A red loop stitches the stone beneath the suit.",
            "Two heartbeats. One is coming from the gloves.",
            "The smallest eye remembers a sky full of gulls.",
            "The glove seam opens. A finger points out to sea.",
            "A vein runs from this arch to the camera cradle.",
            "The reef held its breath until the photographer left.",
            "A silver grain of film slips behind the iris.",
            "The empty suit appears in the reflection standing up.",
            "Backwards on the glass, someone has written HOME.",
            "The first flash came from inside the cave.",
            "The lens cap carries a perfect print of a child's thumb.",
            "The glass shows the far mouth before there was a cave.",
            "In the reflection the camera is pointing at itself.",
            "Salt seals the cut end of a second hose.",
            "The eye carries a tiny white scar in the shape of a ladder.",
            "A cuff button is buried in a ring of new growth.",
            "The tide once ran through here in the other direction.",
            "There are boot prints on the inside of the stone.",
            "Seven grains of salt settle in the shape of a small boat.",
            "The oldest layer encloses the outline of a closed eye."
        };
        // Bit order follows the sockets from the near mouth to the far one.
        // Every set has three independent switches. Repeat any switch to undo.
        static readonly int[,] Links={{3,7,6},{5,3,4},{1,6,5}};
        internal static bool KnowsEyes(int records)=>(records&6)==6;
        internal int EyeGroup=>eyePage is >=1 and <=21?(eyePage-1)/7:-1;
        internal int EyeGoal=>EyeGroup>=0?(eyePage-1)%7+1:0;
        internal bool EyeAnswer=>EyeGoal!=0 && eyeMask==EyeGoal;
        internal string EyeStory=>EyeAnswer?Secrets[eyePage-1]:null;
        internal int EyeLink(int i)=>EyeGroup>=0 && i is >=0 and <3?Links[EyeGroup,i]:0;
        internal int EyeLeast
        {
            get
            {
                if(EyeGroup<0)return 0;
                for(int i=0;i<3;i++)if(EyeLink(i)==EyeGoal)return 1;
                for(int i=0;i<3;i++)if((EyeLink(i)^EyeLink((i+1)%3))==EyeGoal)return 2;
                return 3;
            }
        }
        internal int EyeCount(int group,bool perfect)
        {
            int total=0,bits=perfect?eyePerfect:eyeStories;
            for(int i=0;i<7;i++)if((bits&(1<<(7*group+i)))!=0)total++;
            return total;
        }
        int NextEyePage(int group)
        {
            int start=EyeGroup==group?EyeGoal-1:(group+2)%7;
            for(int pass=0;pass<2;pass++)
            for(int k=1;k<=7;k++)
            {
                int index=group*7+(start+k*3)%7;
                if((((pass==0?eyeStories:eyePerfect)>>index)&1)==0)return index+1;
            }
            return group*7+(start+3)%7+1;
        }
        internal string EyeHint(int i)
        {
            if(i==3)return EyeStory;
            if(EyeGroup<0 || EyeAnswer)return Sacs[i]+"   ·   "+Signals[i]+"   ·   "+EyeCount(i,false)+
                "/7 found   ·   "+EyeCount(i,true)+" perfect";
            return Sacs[i]+"   ·   Flip "+Marks[EyeLink(i)]+"   ·   Open "+Marks[eyeMask&7]+"   ·   Match "+Marks[EyeGoal];
        }
        internal string EyeNote=>EyeAnswer?(eyeTurns==EyeLeast?"Perfect   ·   ":"")+EyeStory:
            eyeTurns==0?"Match the amber buds. Left 1, top 2, right 3. A second press reverses a change.":
            "Open "+Marks[eyeMask&7]+"   ·   Match "+Marks[EyeGoal]+"   ·   "+eyeTurns+" turns";
        internal bool TouchEye(int pupil,int serial,int records,bool lamp)
        {
            if(revision<=0 || revision!=serial || !KnowsEyes(records) || !lamp || pupil is <0 or >2)return false;
            if(EyeGroup<0 || EyeAnswer)
            {
                eyePage=NextEyePage(pupil);
                eyeMask=eyeTurns=0;
            }
            else
            {
                eyeMask=(eyeMask^EyeLink(pupil))&7;
                eyeTurns=Math.Min(9999,eyeTurns+1);
                if(EyeAnswer)
                {
                    int bit=1<<(eyePage-1);
                    eyeStories|=bit;
                    if(eyeTurns==EyeLeast)eyePerfect|=bit;
                }
            }
            revision++;
            return true;
        }
        // A neutral mid-stroke target keeps the same aim under reduced motion.
        // Select the closest socket to the sight line, not the whole cluster.
        internal Vector3 EyePoint(int i)=>center+Pupil(i)+Vector3.right*.092f;
        internal int SightEye(Vector3 eye,Vector3 aim)
        {
            float best=.151f*.151f;
            int hit=-1;
            for(int i=0;i<(EyeAnswer?4:3);i++)
            {
                var ray=EyePoint(i)-eye;
                float along=Vector3.Dot(aim,ray);
                if(along<.1f || ray.sqrMagnitude>2.17f*2.17f)continue;
                float offset=(ray-aim*along).sqrMagnitude;
                if(offset>=best)continue;
                hit=i;best=offset;
            }
            return hit;
        }
        internal static Vector3 Pose(int which)=>which switch
        {
            0=>new Vector3(-1.37f,0,-6.62f),
            1=>new Vector3(1.31f,0,-5.74f),
            _=>new Vector3(-1.11f,0,5.9f)
        };
        internal Vector3 Suit(int which)=>center+Pose(which)+Vector3.up*feet[which];
        internal static float Phase(float time)=>Mathf.Repeat(time,12);
        internal static float Breath(float time)
        {
            float u=Phase(time);
            return Mathf.SmoothStep(0,1,(u-3.5f)/3)*Mathf.SmoothStep(0,1,(10.6f-u)/2.58f);
        }
        internal static bool Watches(Vector3 eye,Vector3 facing,Vector3 point,bool stale)
        {
            var offset=point+Vector3.up*.57f-eye;
            if(offset.sqrMagnitude>42*42)return false;
            // Count even occluded or wide-FOV sightings. A packet gap only delays a shift.
            return stale || offset.sqrMagnitude<3.1f*3.1f || Vector3.Dot(facing,offset.normalized)>-.18f;
        }
        internal bool Within(Vector3 p,float pad=0)
        {
            var d=p-center;
            return Mathf.Abs(d.x)<6+pad && Mathf.Abs(d.z)<9.3f+pad;
        }
        internal static MorrowCut Locate(TideVault v,Predicate<Vector3> reserved)
        {
            var sea=OceanRenderer.Active;
            if(!sea)return null;
            var sites=new List<Seafloor.Site>();
            for(int k=0;k<248;k++)
            {
                float a=(v.seed&255)*.0245437f+k*2.39996f;
                var p=v.origin+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(37+7*(k%9));
                if(p.z<9 || reserved(p) || Seafloor.Reserved(sea,p.x,p.z,0,9) ||
                    v.gannet is {revision:>0} g && g.UnderTrack(p,9) || v.reef is {revision:>0} r && r.UnderReef(p,10))continue;
                float high=float.NegativeInfinity,low=float.PositiveInfinity;
                bool clear=true;
                for(int z=-8;z<=8 && clear;z+=2)
                    for(int x=-6;x<=6;x+=2)
                    {
                        var q=p+new Vector3(x,0,z);
                        float h=Seafloor.Height(q);
                        high=Mathf.Max(high,h);low=Mathf.Min(low,h);
                        q.y=h+1.6f;
                        if(!float.IsFinite(h) || high-low>1.25f || sea.Settings.waterLevel-h<7.38f ||
                            sea.Settings.waterLevel-h>14.71f || DeepWater.ClearStone(q,1.5f)!=q ||
                            sea.ReefAt(q,1.56f,out var ridge) && ridge.crown.y>h+.32f){clear=false;break;}
                    }
                if(!clear)continue;
                p.y=high+.03f;
                if(Boats.DivingBell.Intersects(p,11))continue;
                sites.Clear();Seafloor.Nearby(sea,p,33,sites,30);
                foreach(var site in sites)if((p-site.position).sqrMagnitude<Mathf.Pow(11+site.Radius,2)){clear=false;break;}
                if(!clear)continue;
                var result=new MorrowCut{revision=1,center=p};
                for(int i=0;i<3;i++)result.feet[i]=Seafloor.Height(p+Pose(i))-high;
                if(float.IsFinite(result.feet.sqrMagnitude))return result;
            }
            return null;
        }
    }
}
