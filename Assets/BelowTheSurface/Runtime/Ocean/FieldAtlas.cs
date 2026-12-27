using System;
using UnityEngine;
using BelowTheSurface.Inventory;

namespace BelowTheSurface.Ocean
{
    // Chart coordinates belong to one voyage. Samples and the last binding survive
    // building another book. Charts are compact enough to accompany a late join.
    [Serializable] internal sealed class FieldAtlas
    {
        internal static readonly Vector3 Board=Charter.Hall+new Vector3(-2.747f,1.723f,2.747f);
        internal static readonly Quaternion Facing=Quaternion.Euler(0,-45,0);
        internal static readonly string[] Ports={"Stillwater","Kestrel","Brine End","Halcyon","Oriel","Petrel"};
        internal static readonly string[] Lines={"Port sweep","Direct","Starboard sweep"};
        internal static readonly string[] Beds={"Drowned river","Shell ridge","Cold seep"};
        internal static readonly string[] Margins={
            "I kept drawing the light. Look down. There's a whole street of piling holes under it.",
            "See the little marks on the leg of the rig? A crab climbed higher every tide.",
            "Both rails vanish into the sand. Only one comes out again.",
            "Follow the little dents aft of the wing. I think something slept there.",
            "One of the carvings keeps going below the edge of the slab.",
            "Two sets of tracks lead under the keel. Only one comes back."
        };
        internal const int Steps=5;
        public int revision,world,first,middle,last,bow,second,readings,bound,archive,plate,reveals;
        public bool seam,witnessed;
        public Vector3 target;
        public int[] depths;
        public int cover,previous;
        internal bool Started=>world!=0;
        internal bool Active=>Started && readings<Steps*(second==0?1:2);
        internal bool Joined=>Started && readings==Steps*2;
        internal bool AtSeam=>Joined && seam && !witnessed;
        internal int Start=>second==0?first:middle;
        internal int End=>second==0?middle:last;
        internal int Bend=>second==0?bow:second-1;
        internal string Leg=>Ports[Start]+" → "+Ports[End];
        internal static Vector3 Fix(TideVault v,int site)=>site switch
        {
            0=>v.sound.quay,1=>v.sound.derrick,2=>v.sound.railway,3=>v.sound.strip,4=>v.sound.oriel,5=>v.origin,_=>default
        };
        internal static bool Known(TideVault v,HarborLog h,int i)=>v?.sound is {revision:>0} && Fix(v,i)!=default &&
            i switch{0=>h.wick>0 || h.commissions>0,1=>h.recorder>0,2=>h.railPass>0,3=>h.mail>0,
                4=>h.rubbings!=0 || h.litany>0,5=>h.Charted(v),_=>false};
        internal static Vector3 Plot(Vector3 a,Vector3 b,int bend,float t)
        {
            var q=Vector3.Lerp(a,b,t);
            var turn=new Vector3(b.z-a.z,0,a.x-b.x);
            q+=turn.normalized*((bend-1)*Mathf.Min(34,turn.magnitude*.236f)*4*t*(1-t));
            return q;
        }
        internal bool Point(TideVault v,float sea,int which,out Vector3 where)
        {
            float t=(which%Steps+1f)/(Steps+1);
            var a=Fix(v,Start);var b=Fix(v,End);
            if(which==Steps*2)
            {
                a=Fix(v,first);b=Fix(v,last);
                t=.39f+.05f*plate;
            }
            where=Plot(a,b,which==Steps*2?(plate+1)%3:Bend,t);
            where.y=sea;
            var original=where;
            for(int i=0;i<40;i++)
            {
                if(i>0)where=original+new Vector3(Mathf.Cos(i*2.4f),0,Mathf.Sin(i*2.4f))*(1.6f+Mathf.Sqrt(i)*2.03f);
                float floor=Seafloor.Height(where);
                if(!float.IsFinite(floor) || sea-floor<2.95f || WinterLead.Overhead(where) ||
                   (where-v.sound.quay).sqrMagnitude<14*14 || (where-v.sound.quay-Charter.Hall).sqrMagnitude<7*7 ||
                   (where-v.sound.derrick).sqrMagnitude<8.5f*8.5f || OceanRenderer.Active.ReefAt(where,2,out _))continue;
                return true;
            }
            return false;
        }
        internal int Layer(int start)
        {
            if(depths==null || depths.Length<start+Steps || readings<start+Steps)return -1;
            int mid=depths[start+2]*2-(depths[start]+depths[start+4]);
            return mid>16?0:mid< -16?1:2;
        }
        internal bool Next(TideVault v,HarborLog h,int from,int to,int curve,float sea)
        {
            if(Active || Joined || from==to || curve is <0 or >2 || !Known(v,h,from) || !Known(v,h,to) ||
                Started && (v.seed!=world || from!=middle || to==first) || v.seed==0)return false;
            if(Started){last=to;second=curve+1;}
            else{first=from;middle=to;bow=curve;world=v.seed;depths=new int[10];}
            for(int i=readings;i<readings+Steps;i++)
                if(!Point(v,sea,i,out var point))
                {
                    if(readings==0)world=0;
                    second=0;
                    return false;
                }
                else if(i==readings)target=point;
            return true;
        }
        internal bool Ping(TideVault v,float sea,Vector3 from,int number)
        {
            if(world!=v.seed || number!=readings || Mathf.Abs(from.y-sea)>6 ||
               (from-target).sqrMagnitude>6.3f*6.3f)return false;
            if(AtSeam){witnessed=true;reveals|=1<<plate;return true;}
            if(!Active || depths==null || depths.Length!=10 || (uint)readings>=10)return false;
            float depth=sea-Seafloor.Height(target);
            if(depth<1 || !float.IsFinite(depth))return false;
            bool more=(readings+1)%Steps!=0;
            Vector3 next=default;
            if(more && !Point(v,sea,readings+1,out next))return false;
            depths[readings++]=Mathf.Clamp(Mathf.RoundToInt(depth*10),1,9999);
            target=next;
            if(!more)
            {
                int bit=Start*5+(End<Start?End:End-1);
                archive|=1<<bit;
                if(Joined)plate=(Layer(0)+Layer(Steps)+middle)%3;
            }
            return true;
        }
        internal bool Join(TideVault v,float sea)
        {
            if(!Joined || seam || v.seed!=world || !Point(v,sea,10,out var tie))return false;
            seam=true;target=tie;
            return true;
        }
        internal bool Close(bool bind)
        {
            if(!Started || bind && (!witnessed || !Joined))return false;
            if(bind)
            {
                if(bound<int.MaxValue)bound++;
                previous=cover;
                cover=(100*first+10*middle+last)*100+Layer(0)*10+Layer(Steps);
            }
            world=first=middle=last=bow=second=readings=plate=0;
            witnessed=seam=false;
            target=default;
            depths=null;
            return true;
        }
        internal static string Title(int value)=>value==0?"Unbound":Ports[value/10000%10]+"  /  "+Ports[value/1000%10]+"  /  "+Ports[value/100%10];
    }
}

namespace BelowTheSurface.Inventory
{
    internal sealed partial class HarborLog
    {
        public Ocean.FieldAtlas atlas;
        internal Ocean.FieldAtlas Atlas=>atlas??=new Ocean.FieldAtlas();
    }
}
