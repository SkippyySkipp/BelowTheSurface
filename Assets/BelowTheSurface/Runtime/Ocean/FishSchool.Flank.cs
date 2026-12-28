using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class FishSchool
    {
        // Only occasional, ordinary wild fish remember a missed net. The host
        // owns the reaction. Its positions already travel with normal fish poses.
        internal bool netTrials;
        internal static int Temper(int slot)=>(slot%13) switch {2=>1,7=>2,_=>0};
        static bool Wild(Fish f)=>!f.prize && !f.escort && f.tideSlot==0 && f.summonedUntil<=0;
        internal int NearMiss(Transform eye,FishingProfile p,float reach,float dot)
        {
            if(!netTrials || Replica || !eye || !p || p.Learning || p.AtHarbor || p.UsingVacuum)return -1;
            int index=FindTarget(eye,reach+.84f,Mathf.Max(.683f,dot-.23f),p);
            if(index<0)return -1;
            var f=school[index];
            if(!Wild(f) || f.dazed>Time.time || Temper(index)==0)return -1;
            f.wary=p;f.surprised=Time.time;
            return index;
        }
        internal static Vector3 Dodge(int habit,float elapsed,bool light,Vector3 toEye,Vector3 heading)
        {
            if(elapsed<0 || elapsed>=24 || toEye.sqrMagnitude>6.5f*6.5f || habit==0 || habit==2 && !light)return default;
            float close=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,6.5f,toEye.magnitude));
            float strength=close*Mathf.SmoothStep(0,1,elapsed*2.71f)*Mathf.Clamp01((24-elapsed)*.3f);
            var forward=Vector3.ProjectOnPlane(heading,Vector3.up).normalized;
            var flank=Vector3.Cross(Vector3.up,forward);
            float beat=elapsed*1.724f;
            return strength*(habit==1?flank*(1.17f*Mathf.Sin(beat))+forward*(.771f*Mathf.Cos(beat)-.94f):
                Vector3.ProjectOnPlane(-toEye.normalized,Vector3.up)*1.667f+flank*(.42f*Mathf.Sin(beat)));
        }
        static bool Recent(FishingProfile source,float age)=>source && source.isActiveAndEnabled &&
            !source.AtHarbor && age>=0 && age<24;
        static void Remember(Fish f,float time,ref Vector3 at,ref Vector3 heading)
        {
            if(!f.wary)return;
            float age=time-f.surprised;
            if(!Recent(f.wary,age) || f.reroll || !Wild(f)){f.wary=null;return;}
            if(f.dazed>time || f.returning)return;
            var observer=f.wary.transform;
            var offset=Dodge(Temper(f.shoalSlot),age,f.wary.OpticOn && f.wary.Optic>0,observer.position-at,observer.forward);
            if(offset==default)return;
            var target=at+offset;
            var next=Vector3.MoveTowards(f.body.position,target,Time.deltaTime*2.918f);
            if((target-f.body.position).sqrMagnitude>16)return;
            if((next-f.body.position).sqrMagnitude>.000001f)heading=(next-f.body.position).normalized;
            at=next;
        }
        internal static bool Lead(Vector3 point,Vector3 heading,float length,Vector3 eye,Vector3 aim)
        {
            var sight=point-eye;
            if(sight.sqrMagnitude<.36f || Vector3.Dot(sight,aim)<=0)return false;
            var lateral=Vector3.ProjectOnPlane(heading,sight.normalized);
            if(lateral.sqrMagnitude<.31f)return false;
            float lead=Mathf.Clamp(length*.328f,.116f,.442f);
            var tip=point+lateral.normalized*lead;
            var d=tip-eye;
            return Vector3.Cross(aim,d).sqrMagnitude<lead*lead*.286f;
        }
        internal bool Fold(int index,Transform eye,FishingProfile p)
        {
            if(!netTrials || !p || p.Learning || p.UsingVacuum || p.AtHarbor || index<0 || index>=school.Count)return false;
            var f=school[index];
            return Wild(f) && f.dazed<=Time.time && f.body.gameObject.activeSelf &&
                Lead(f.body.position,f.body.forward,f.length,eye.position,eye.forward);
        }
        internal static string Recognition(int temper,FishingProfile p,FishingProfile source,float age)
        {
            if(!p || p.AtHarbor || p.Learning || temper==0)return null;
            if(Recent(source,age))
            {
                if(p!=source)return temper==1?"Circling another net":"Watching another lamp";
                return temper==1?"Circling your net":"Shy of the lamp";
            }
            return temper==1?"Hook turn":"Lamp shy";
        }
        internal string Habit(int index,FishingProfile p)
        {
            if(!netTrials || (uint)index>=school.Count)return null;
            var f=school[index];
            if(!Wild(f))return null;
            return Recognition(Temper(index),p,f.reroll?null:f.wary,Time.time-f.surprised);
        }
    }
}
