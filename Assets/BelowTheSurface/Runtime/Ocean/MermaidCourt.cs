using UnityEngine;

namespace BelowTheSurface.Ocean
{
    internal static class MermaidCourt
    {
        internal const float FloorHeight = 6.4f;
        internal const float VaultY = 2 * FloorHeight;
        internal const float Radius = 27.5f;
        internal const float Skirt = 35.5f;
        internal const float Roof = 29f;
        internal const float MinimumDepth = Roof + 2;

        internal static bool IsCastle(Seafloor.Site site) => site.variation==0 && (site.entry?.id is "portico" or "sanctum");

        // Match the square curtain, the four round donjons and the sand apron
        // outside them. The last vertices fade before the three-tile search edge.
        internal static float Foundation(Seafloor.Site site, Vector3 point, float bed)
        {
            Vector3 p=Quaternion.Inverse(site.rotation)*(point-site.position);
            float x=Mathf.Abs(p.x), z=Mathf.Abs(p.z);
            float wall=Mathf.Max(x,z)-18.4f;
            float tower=new Vector2(x-15.76f,z-15.76f).magnitude-4.7f;
            float apron=Mathf.Min(wall,tower);
            float fade=Mathf.Max(apron/13f,(new Vector2(x,z).magnitude-27)/(Skirt-27));
            return Mathf.SmoothStep(site.position.y,bed,fade);
        }

        internal const int PearlCount=5;
        internal static string PearlKey(string site,int index) => site+".siren."+index;
        static Vector3 AltarOffset(int index) => index switch {
            0 => new(-6,0,-22.5f), 1 => new(8,0,-22.5f),
            2 => new(22.5f,0,6), 3 => new(2,0,22.5f), _ => new(-22.5f,0,4)
        };

        internal static bool AllowCover(Seafloor.Site site,Vector3 p,float radius)
        {
            if(!IsCastle(site) || radius>.82f)return false;
            var local=Quaternion.Inverse(site.rotation)*(p-site.position);
            local.y=0;
            float x=Mathf.Abs(local.x),z=Mathf.Abs(local.z);
            if(Mathf.Max(x,z)<19+radius || Mathf.Min(x,z)<3.7f+radius)return false;
            for(int i=0;i<PearlCount;i++)
                if((local-AltarOffset(i)).sqrMagnitude<(radius+1.7f)*(radius+1.7f))return false;
            return true;
        }

        internal static Vector3 Shell(Seafloor.Site site,int index)
        {
            // Stay clear of the central passages, corner reefs and herb on +X.
            var p=site.position+site.rotation*AltarOffset(index);
            p.y=Seafloor.Height(p);
            return p;
        }

        internal static Vector3 Gem(Vector3 shell) => shell+Vector3.up*1.12f;

        // Test individual movement on both the predicting client and the host.
        // A shared collider would also lock out a diver who finished the seal.
        internal static Vector3 Passage(Inventory.FishingProfile diver,Vector3 feet,Vector3 step)
        {
            var ocean=OceanRenderer.Active;
            if(!diver || !ocean || !ocean.HasFloor)return step;
            var end=feet+step;
            var site=Seafloor.At(ocean,end.x,end.z,0);
            if(!IsCastle(site))return step;
            var inverse=Quaternion.Inverse(site.rotation);
            var a=inverse*(feet-site.position);
            var b=inverse*(end-site.position);
            const float edge=18.05f, top=20;
            if(Mathf.Abs(b.x)>=edge || Mathf.Abs(b.z)>=edge || b.y>=top || b.y< -2)return step;
            // Allow escape after a teleport or a late join inside the walls.
            if(Mathf.Abs(a.x)<edge && Mathf.Abs(a.z)<edge && a.y<top)return step;
            if(diver.CourtOpen(site.Key))return step;
            if(a.y>=top)b.y=top+.001f;
            else if(Mathf.Abs(a.x)>=edge)b.x=Mathf.Sign(a.x)*(edge+.001f);
            else b.z=Mathf.Sign(a.z)*(edge+.001f);
            return site.rotation*(b-a);
        }

        internal static GameObject Create(string asset, Transform parent)
        {
            var obj = Object.Instantiate(Resources.Load<GameObject>("Nacre/"+asset),parent,false);
            var finish = Resources.Load<Material>(asset is "Hoard" or "Airleaf" or "Shadebud" ? "Nacre/Patina" : "Nacre/Palace");
            foreach (var renderer in obj.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterial=finish;
                if(asset=="Court" && renderer.name.EndsWith("Solid",System.StringComparison.Ordinal))
                    renderer.gameObject.AddComponent<MeshCollider>().sharedMesh=renderer.GetComponent<MeshFilter>().sharedMesh;
            }
            return obj;
        }
    }
}
