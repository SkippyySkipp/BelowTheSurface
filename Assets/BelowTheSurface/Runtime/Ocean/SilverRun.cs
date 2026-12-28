using System;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // A reserve contains only observation models. No wild slot, income or brood ID is allocated.
    [Serializable] internal sealed class SilverRun
    {
        internal const int Count=18;
        public int sail,shade,quiet,cover,season,west,east,passed,best,flashes,result,choice,branch;
        public long start;
        public float turn;
        public bool counted;
        public string founder,ancestor;
        public int launched,offspring,notes,zone,skin;
        public ushort markings;
        [NonSerialized] long updated;
        internal bool Grown=>season%4>=2;
        internal bool Current(long ms)=>start>0 && ms>=start && ms-start<62000;
        internal float Age(long ms)=>start>0?Mathf.Clamp((ms-start)*.001f,0,62):0;
        internal float Flow(long ms)=>Mathf.Clamp01((Age(ms)-4)/25);
        internal float SailX(long ms)=>2.61f*(sail-2)+1.361f*Mathf.Sin(Age(ms)*.363f);
        internal float Layer=>Grown?1.89f:3.641f;
        internal Vector3 Bowl=>new(branch*4.36f,Layer,6.27f);
        internal Vector3 ShadeAt(long ms)=>new(SailX(ms),Layer+.65f,-1.734f);
        internal int Left(float bias)=>Mathf.Clamp(Mathf.RoundToInt(9-.273f*branch-3.139f*bias),0,Count);
        internal int Split=>counted?west:Left(turn);
        internal bool Whole=>counted && (branch<0?west:east)==Count;
        internal bool Marked=>counted && (west==1 || east==1);
        internal Vector3 Track(int n,long ms)
        {
            float t=Flow(ms);
            float x=(n-8.5f)*.266f;
            int direction=n<Split?-1:1;
            float bend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.281f,.592f,t));
            float gather=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.793f,1,t));
            float steer=Mathf.Sin(t*3.14159f);
            float phase=Age(ms)*1.67f+n*1.549f;
            float bank=direction*(3.716f+.652f*gather);
            float lane=Mathf.Lerp(x+turn*steer,bank+(n%6-2.5f)*.413f,bend);
            return new Vector3(lane+.109f*Mathf.Cos(phase),Layer+(n/6-1)*.438f+.131f*Mathf.Sin(phase),-8.348f+t*14.62f+.349f*Mathf.Sin(n*3.51f+phase*.3f));
        }
        internal float Force(Vector3 relative,long ms)
        {
            var offset=relative-new Vector3(turn,Layer,Flow(ms)*14.62f-8.348f);
            float pressure=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,4.381f,offset.magnitude));
            return -Mathf.Clamp(offset.x*1.43f,-1,1)*pressure*2.514f;
        }
        internal bool Step(float push,long ms)
        {
            // A frame after loading an expired crossing cannot award an
            // unattended migration or change the result of the next season.
            if(counted || !Current(ms) || ms<updated || !float.IsFinite(push))return false;
            float elapsed=Mathf.Clamp((ms-updated)*.001f,0,.33f);
            updated=ms;
            if(Flow(ms)<.529f)
            {
                float force=push+.06f*branch;
                if(sail>0 && Flow(ms)>.117f)
                    force-=Mathf.Clamp(SailX(ms)*1.058f,-1,1)*1.932f;
                turn=Mathf.Clamp(Mathf.MoveTowards(turn,0,elapsed*.081f)+force*elapsed,-3,3);
                return false;
            }
            counted=true;west=Left(turn);east=Count-west;
            int Safe(int lane,int number)
            {
                int shield=(quiet==lane?5:0)+(cover==lane?(Grown?9:3):0)+(shade==lane?(Grown?2:9):0);
                return Mathf.Min(number,shield+(lane==branch?4:1));
            }
            passed=Safe(-1,west)+Safe(1,east);
            best=Math.Max(best,passed);
            return true;
        }
        internal int Stage(long ms)
        {
            if(!Current(ms))return 0;
            float age=Age(ms);
            if(age<16)return 1;
            if(age<33)return 2;
            if(age<43)return 3;
            return counted && choice==0 && passed>=9?4:5;
        }
        internal Vector3 Bloom(float height,long ms)
        {
            float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(29,48,Age(ms)));
            return Bowl+new Vector3(-1.7f*branch*rise,(height-Layer-1.69f)*rise,0);
        }
        internal bool Act(int op,int n,long ms,int seed)
        {
            if(op==60)
            {
                if(n!=0 || Current(ms) || ms<=0)return false;
                season=season%10000+1;
                branch=((seed^season)&1)==0?-1:1;
                start=updated=ms;counted=false;turn=0;choice=0;result=0;
                west=east=passed=0;
                return true;
            }
            if(op==61 && n is >=0 and <=3 && (!Current(ms) || !counted && Flow(ms)<.48f))
            {sail=n;return true;}
            if(Current(ms) || n is <-1 or >1)return false;
            if(op==62)shade=n;
            else if(op==63)quiet=n;
            else if(op==64)cover=n;
            else return false;
            return true;
        }
        internal bool Intercept(long ms)
        {
            int stage=Stage(ms);
            if(stage is <1 or >3 || choice!=0)return false;
            choice=stage;
            result|=1<<(stage+2);
            return true;
        }
        internal bool Frame(long ms,int kind)
        {
            if(!Current(ms) || kind is <0 or >2 || (kind==0 && (!Whole || Age(ms)<29 || Age(ms)>36)) ||
                kind==1 && (!Marked || Age(ms)<27 || Age(ms)>36) || kind==2 && Stage(ms)!=4 ||
                (result&(1<<kind))!=0)return false;
            flashes=Math.Min(99999,flashes+1);result|=1<<kind;
            return true;
        }
        internal static bool Fry(Exhibit e)=>e!=null && !e.replica && !e.outdoors && e.fish.origin==2 && !e.fish.parent &&
            e.fish.exhibitId>0 && !string.IsNullOrEmpty(e.species) && !string.IsNullOrEmpty(e.fish.specimenId) &&
            e.fish.length>0 && float.IsFinite(e.fish.length) && e.fish.depth>=0 && float.IsFinite(e.fish.depth) &&
            !e.fish.corrupted && e.fish.condition is 0 or 3;
        internal bool Release(HarborLog h,int id,int voyage,int depth)
        {
            if(!string.IsNullOrEmpty(founder) || !string.IsNullOrEmpty(ancestor) || h?.kept==null || h.tank==null ||
                id<=0 || voyage<0 || (uint)depth>3 || offspring!=0 || notes!=0)return false;
            var fry=h.kept.Find(e=>e?.fish.exhibitId==id);
            if(!Fry(fry) || h.Lab.Nursing(id) || MarineLog.HomeZone(fry.fish)>depth)return false;
            string key=fry.fish.specimenId;
            // Both the local slot and the travelling specimen tag must be
            // unambiguous. A previous founder can never be released again.
            bool Conflict(Exhibit e)=>e!=null && (e.fish.exhibitId==id || e.fish.specimenId==key);
            if(h.kept.FindIndex(Conflict)!=h.kept.FindLastIndex(Conflict) || h.tank.Exists(Conflict) ||
                h.Lab.Broods.Exists(b=>b?.fry?.fish.specimenId==key) ||
                h.coves?.Exists(plot=>plot?.run?.ancestor==key)==true)return false;
            zone=MarineLog.HomeZone(fry.fish);
            founder=fry.species;ancestor=key;launched=voyage;
            markings=fry.fish.Appearance;
            skin=1+(id%7);
            h.kept.Remove(fry);
            return true;
        }
        internal bool Grow(int voyage)
        {
            if(string.IsNullOrEmpty(founder) || voyage-launched<2)return false;
            int n=Mathf.Clamp(voyage-launched-1,1,3);
            if(n<=offspring)return false;
            offspring=n;return true;
        }
        internal Vector3 Kin(int i,float height,float t)
        {
            float phase=t*.571f+i*2.13f;
            float depth=zone switch {0=>6,1=>17,2=>38,_=>61};
            return new Vector3(-5.12f+2.16f*i+1.36f*Mathf.Sin(phase),
                Mathf.Clamp(height-depth+i*1.21f,1.61f,height-1.53f)+.218f*Mathf.Cos(phase*2),
                -4.62f+1.219f*Mathf.Cos(phase));
        }
    }
}

namespace BelowTheSurface.Inventory
{
    using BelowTheSurface.Ocean;

    public sealed partial class FishingProfile
    {
        internal bool ReleaseFry(DivePlot plot,int id,string tag,float depth,out string note)
        {
            note=null;
            var h=Harbor;
            if(FixedMarket || OnlineGearPurchase!=null || OnlineCargo!=null || plot?.kind!=2 ||
                h.coves?.Contains(plot)!=true || !float.IsFinite(depth) || depth<1 || h.kept==null)return false;
            int index=h.kept.FindIndex(e=>e?.fish.exhibitId==id);
            if(index<0 || h.kept[index].fish.specimenId!=tag)return false;
            var child=h.kept[index];
            var run=plot.Silver;
            var before=(run.zone,run.founder,run.ancestor,run.launched,run.markings,run.skin);
            if(!run.Release(h,id,Expedition.voyages,MarineLog.Zone(depth-1)))return false;
            plot.revision++;
            h.Lab.revision++;
            if(!CommitVoyage(()=>
            {
                h.kept.Insert(index,child);
                (run.zone,run.founder,run.ancestor,run.launched,run.markings,run.skin)=before;
                plot.revision--;h.Lab.revision--;
            }))
            {
                note="Could not save the release. Your fish is still in Kept.";
                return false;
            }
            note="Released. Look west after two more voyages.";
            return true;
        }
    }
}
