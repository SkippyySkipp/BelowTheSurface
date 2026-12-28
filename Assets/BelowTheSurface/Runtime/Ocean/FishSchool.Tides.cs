using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class FishSchool
    {
        OceanEvent regional;
        OceanEvents.Definition modifiers;
        int tideOffset;
        HarpReef harpGround;
        float harpSeen;
        readonly float[] harpReturn=new float[4];

        // Borrow only unused seasonal swimmers, from the high end. Fixed
        // pose indices, ordinary bands and full event capacity never change.
        // Negative slots are ordinary catches, never part of a premium shoal.
        internal void VisitHarp(HarpReef reef)
        {
            if(Replica)return;
            harpGround=reef;
            harpSeen=Time.time;
        }

        void SwimHarp(Fish f,float time,float sea)
        {
            int n=f.tideSlot<0?-f.tideSlot-1:24-f.tideSlot;
            var r=harpGround;
            int species=r!=null && time-harpSeen<1?r.Resident(n):-1;
            if(species<0)
            {
                if(f.body.gameObject.activeSelf)f.body.gameObject.SetActive(false);
                return;
            }
            if(f.tideSlot>0)
            {
                f.tideSlot=-n-1;
                f.zone=zones[0];
                f.pelagicBand=0;
                f.returnAt=harpReturn[n];
                f.rolledLength=.27f+.018f*n;
                BindSpecies(f,PelagicCatalog.All[species]);
                ApplyLength(f);
            }
            if(time<f.returnAt)return;
            f.returnAt=0;
            var point=r.Forage(n,time);
            var heading=r.Forage(n,time+.05f)-point;
            float floor=Seafloor.Height(point)+.46f;
            if(!float.IsFinite(floor) || floor>sea-1)
            {
                f.body.gameObject.SetActive(false);
                return;
            }
            point.y=Mathf.Clamp(point.y,floor,sea-1);
            SwimTo(f,point,heading.normalized,1.4f);
            if(!f.body.gameObject.activeSelf)f.body.gameObject.SetActive(true);
        }

        // The same fixed indices on hosts and replicas, before any optional crew bands.
        void ReserveTide()
        {
            tideOffset=school.Count;
            for(int i=0;i<24;i++)
            {
                var body=new GameObject("Seasonal swimmer").transform;
                body.SetParent(transform,false);
                body.gameObject.SetActive(false);
                school.Add(new Fish{body=body,zone=zones[0],pelagicBand=0,shoalSlot=school.Count,
                    tideSlot=i+1,angle=i*2.39996f});
            }
        }

        internal void SetTide(OceanEvent region,OceanEvents.Definition def)
        {
            regional=region;
            modifiers=def;
            for(int i=0;i<24;i++)
            {
                var f=school[tideOffset+i];
                if(f.tideSlot<0)
                {
                    if(def==null || i>=def.fish)continue;
                    harpReturn[-f.tideSlot-1]=f.returnAt;
                    f.tideSlot=i+1;
                }
                f.body.gameObject.SetActive(false);
                f.returnAt=0;
                f.feedingUntil=f.dazed=f.surprised=0;
                f.returning=false;
                f.dart=Vector3.zero;
                f.wary=null;
                if(def==null || i>=def.fish) continue;
                int band=Mathf.Clamp(region.band,0,7);
                f.zone=zones[Mathf.Min(band,zones.Length-1)];
                f.pelagicBand=band;
                // Bloom includes a guaranteed top variant. The rest use normal band odds.
                int family=(region.serial+region.season+i/7)%5;
                bool rare=(def.glow>0 || def.id is Passages.Bloom or Passages.Eclipse) && i==0 || random.NextDouble()<def.rare;
                int variant=rare ? PelagicCatalog.Variants-1 : random.Next(0,10);
                BindSpecies(f,PelagicCatalog.All[band*PelagicCatalog.PerBand+family*PelagicCatalog.Variants+variant]);
                Resize(f);
            }
        }

        internal bool RustTarget(int index,OceanEvent e,OceanEvents.Definition def)
        {
            return e.id==Passages.Bloom && def?.id==e.id && (uint)(index-tideOffset)<(uint)def.fish &&
                (uint)index<(uint)school.Count && school[index].body.gameObject.activeSelf &&
                Passages.InBloom(e,def,school[index].body.position);
        }

        internal bool RustNearest(Transform eye,OceanEvent e,OceanEvents.Definition def,out Vector3 point)
        {
            float best=float.PositiveInfinity;
            point=default;
            for(int i=tideOffset;i<tideOffset+def.fish;i++)
            {
                if(!RustTarget(i,e,def))continue;
                var p=school[i].body.position;
                float distance=(p-eye.position).sqrMagnitude;
                if(distance>=best)continue;
                point=p;
                best=distance;
            }
            return float.IsFinite(best);
        }

        void SwimTide(Fish f,float time,float sea)
        {
            if(f.tideSlot<0 || f.tideSlot>20 && (modifiers==null || f.tideSlot>modifiers.fish))
            {
                SwimHarp(f,time,sea);
                return;
            }
            if(modifiers==null || f.tideSlot>modifiers.fish || f.returnAt>time) return;
            if(!Passages.Swimming(regional,time))
            {
                if(f.body.gameObject.activeSelf) f.body.gameObject.SetActive(false);
                return;
            }
            float t=(time-regional.start)*(.24f+modifiers.flow*.067f)+f.tideSlot*.073f;
            float a=f.angle, width=modifiers.radius*.46f;
            // A travelling, staggered shoal bends around the centre of the patch.
            Vector3 forward=regional.Course, side=Vector3.Cross(Vector3.up,forward);
            Vector3 Path(float phase)=>regional.id==Passages.Bloom
                ?Passages.RustTrail(regional.season,phase,f.tideSlot,modifiers.radius)
                :Passages.Trail(regional.season,phase,a,width);
            var path=Path(t);
            var tangent=Path(t+.06f)-path;
            Vector3 point=regional.center+forward*path.z+side*path.x+Vector3.up*path.y;
            var course=(forward*tangent.z+side*tangent.x+Vector3.up*tangent.y).normalized;
            if(regional.id==Passages.Eclipse)
            {
                if(f.tideSlot==1)point.y=sea-1.26f+.23f*Mathf.Sin(3*t);
                else point.y-=.76f;
            }
            else LunarPass(f,time,Time.deltaTime,ref point,ref course);
            float bottom=Seafloor.Height(point)+f.length*.55f+.23f;
            if(bottom>sea-1 || !float.IsFinite(bottom))
            {
                f.body.gameObject.SetActive(false);
                return;
            }
            point.y=Mathf.Clamp(point.y,bottom,sea-1);
            SwimTo(f,point,course,5);
            if(regional.id==Passages.Bloom && !Passages.InBloom(regional,modifiers,f.body.position))
            {
                f.body.gameObject.SetActive(false);
                return;
            }
            if(!f.body.gameObject.activeSelf) f.body.gameObject.SetActive(true);
        }
    }
}
