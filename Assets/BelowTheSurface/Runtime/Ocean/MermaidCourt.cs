using UnityEngine;

namespace BelowTheSurface.Ocean
{
    internal static class MermaidCourt
    {
        internal const float FloorHeight = 6.4f;
        internal const float VaultY = 2 * FloorHeight;
        internal const float Radius = 27.5f;
        internal const float Skirt = 32f;
        internal const float Roof = 29f;
        internal const float MinimumDepth = Roof + 2;

        internal static bool IsCastle(Seafloor.Site site) => site.variation==0 && (site.entry?.id is "portico" or "sanctum");

        internal static GameObject Create(string asset, Transform parent)
        {
            var obj = Object.Instantiate(Resources.Load<GameObject>("Nacre/"+asset),parent,false);
            var finish = Resources.Load<Material>(asset=="Court" ? "Nacre/Palace" : "Nacre/Patina");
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
