using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class FishSchool
    {
        [Header("Pressure shelf catches")]
        [SerializeField,Range(0,.5f)] float falseBaitChance=.16f;
        [SerializeField,Min(15)] float prizeRespawn=54;
        internal System.Func<FishingProfile,Vector3,bool> BiteLure;
        internal System.Action<FishingProfile,Vector3> Distress;
        internal System.Action<FishingProfile,ItemDefinition,FishCatch> Landing;
        internal bool LureSprung { get; private set; }
        Fish[] prizes;

        // One shared, reusable slot per stratum, after the original school and event IDs.
        void ReservePrizes()
        {
            prizes=new Fish[zones.Length];
            for(int i=0;i<zones.Length;i++)
            {
                var root=new GameObject("Pressure shelf").transform;
                root.SetParent(transform,false);
                root.gameObject.SetActive(false);
                var f=new Fish {body=root,zone=zones[i],pelagicBand=0,prize=true,shoalSlot=school.Count,
                    zoneEnd=i+1<zones.Length ? zones[i+1].startsAt : float.PositiveInfinity};
                prizes[i]=f;
                school.Add(f);
            }
        }

        internal bool OfferPrize(FishingProfile diver,Transform eye,float now)
        {
            if(Replica || prizes==null || diver.PressureDepth<12) return false;
            float limit=diver.DepthLimit;
            // The final closed-circuit suit has no crush limit. Its next shelf
            // replaces the pressure boundary, without changing survey permissions.
            if(!float.IsFinite(limit)) limit=Mathf.Ceil((diver.PressureDepth+1)/36)*36;
            float depth=limit-1.05f;
            if(Mathf.Abs(depth-diver.PressureDepth)>13 || diver.OverLimit) return false;
            int i=prizes.Length-1;
            while(i>0 && depth<zones[i].startsAt) i--;
            var fish=prizes[i];
            if(fish.body.gameObject.activeSelf || now<fish.returnAt) return false;
            var start=Vector3.ProjectOnPlane(eye.forward,Vector3.up).normalized;
            if(start.sqrMagnitude<.1f) start=Vector3.forward;
            fish.returnAt=now+3;
            var levels=BiomeCatalog.Current;
            int band=Mathf.Clamp(System.Array.IndexOf(levels.levels,levels.At(depth)),0,7);
            int species=random.Next(2)*PelagicCatalog.Edition+band*PelagicCatalog.PerBand+
                (random.Next(5)+1)*PelagicCatalog.Variants-1;
            float length=AdultLength(fish.zone.length.y,band,species+1);
            for(int n=0;n<7;n++)
            {
                Vector3 point=eye.position+Quaternion.Euler(0,(n%2==0?1:-1)*(16+n*24),0)*start*8;
                point.y=diver.SeaLevel-depth;
                if(DeepWater.Surface(point)>point.y-length-1.4f || Boats.DivingBell.Intersects(point,length+2) ||
                    Obstructed(eye,point-eye.position) || (ClearWater(point,length)-point).sqrMagnitude>.04f) continue;
                var centre=point-Vector3.right;
                if ((DeepWater.FreeWater(centre,length+1)-centre).sqrMagnitude>.01f) continue;
                BindSpecies(fish,PelagicCatalog.All[species]);
                fish.pelagicBand=band;
                fish.length=length;
                fish.body.localScale=Vector3.one*ModelScale(length);
                // Start on the near side of the orbit to avoid a first-frame jump.
                fish.angle=-now*.82f;
                fish.centre=centre;
                fish.depth=depth;
                fish.falseBait=depth>=30 && random.NextDouble()<falseBaitChance;
                fish.dazed=fish.returnAt=0;
                fish.lastScare=now;
                fish.body.SetPositionAndRotation(point,Quaternion.LookRotation(Vector3.forward));
                fish.body.gameObject.SetActive(true);
                return true;
            }
            return false;
        }

        void DriftPrize(Fish f,float time)
        {
            if(!f.body.gameObject.activeSelf) return;
            if(time>=f.retryAt)
            {
                f.retryAt=time+1;
                if((ClosestObserver(f,OceanRenderer.Active.Settings.waterLevel)-f.centre).sqrMagnitude>34*34)
                {
                    f.body.gameObject.SetActive(false);
                    f.returnAt=time+5;
                    return;
                }
            }
            if(f.dazed>time) return;
            float phase=time*.82f+f.angle;
            var lap=new Vector3(Mathf.Cos(phase),.21f*Mathf.Sin(phase*2),Mathf.Sin(phase));
            var tangent=new Vector3(-lap.z,.22f*Mathf.Cos(phase*2),lap.x);
            SwimTo(f,f.centre+lap,tangent,1.25f);
        }

        // Apply a rim only to swimmers in the water. Held specimens and journal models
        // share the same materials and must never show a sonar return.
        static readonly int EchoGrade=Shader.PropertyToID("_EchoGrade");
        static void Soundable(Renderer mesh,ItemDefinition species,bool prize=false)
        {
            if((int)species.Rarity<(int)FishRarity.Rare) { mesh.SetPropertyBlock(null); return; }
            var block=new MaterialPropertyBlock();
            block.SetFloat(EchoGrade,prize?2:1);
            mesh.SetPropertyBlock(block);
        }
    }
}
