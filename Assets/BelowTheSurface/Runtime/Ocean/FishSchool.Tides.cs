using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class FishSchool
    {
        OceanEvent regional;
        OceanEvents.Definition modifiers;
        int tideOffset;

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
                f.body.gameObject.SetActive(false);
                f.returnAt=0;
                if(def==null || i>=def.fish) continue;
                int band=Mathf.Clamp(region.band,0,7);
                f.zone=zones[Mathf.Min(band,zones.Length-1)];
                f.pelagicBand=band;
                // Bloom includes a guaranteed top variant. The rest use normal band odds.
                int family=(region.serial+i/7)%5;
                bool rare=def.glow>0 && i==0 || random.NextDouble()<def.rare;
                int variant=rare ? PelagicCatalog.Variants-1 : random.Next(0,10);
                BindSpecies(f,PelagicCatalog.All[band*PelagicCatalog.PerBand+family*PelagicCatalog.Variants+variant]);
                Resize(f);
            }
        }

        void SwimTide(Fish f,float time,float sea)
        {
            if(modifiers==null || f.tideSlot>modifiers.fish || f.returnAt>time) return;
            if(!regional.Active(time))
            {
                if(f.body.gameObject.activeSelf) f.body.gameObject.SetActive(false);
                return;
            }
            float t=(time-regional.start)*(.24f+modifiers.flow*.067f)+f.tideSlot*.073f;
            float a=f.angle, width=modifiers.radius*.46f;
            // A travelling, staggered shoal bends around the centre of the patch.
            Vector3 forward=regional.Course, side=Vector3.Cross(Vector3.up,forward);
            Vector3 point=regional.center+forward*(width*Mathf.Sin(t)+2*Mathf.Sin(a))+
                side*(width*.53f*Mathf.Cos(t)+2.5f*Mathf.Cos(a));
            point.y+=Mathf.Sin(a+t*2)*1.12f+Mathf.Sin(t*.75f);
            var course=forward*Mathf.Cos(t)-side*(.53f*Mathf.Sin(t));
            LunarPass(f,time,Time.deltaTime,ref point,ref course);
            float bottom=Seafloor.Height(point)+f.length*.55f+.23f;
            if(bottom>sea-1 || !float.IsFinite(bottom))
            {
                f.body.gameObject.SetActive(false);
                return;
            }
            point.y=Mathf.Clamp(point.y,bottom,sea-1);
            SwimTo(f,point,course,5);
            if(!f.body.gameObject.activeSelf) f.body.gameObject.SetActive(true);
        }
    }
}
