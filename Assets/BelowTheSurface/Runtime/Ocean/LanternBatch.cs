using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // Local xyz is the wick, w is the scale of the Saltglass fixture. The
    // shader expands each centre in the view plane, keeping one draw per rig.
    internal static class LanternBatch
    {
        internal static Mesh Build(Vector4[] wicks)
        {
            var vertices=new Vector3[wicks.Length*4];
            var offsets=new Vector3[vertices.Length];
            var indices=new int[wicks.Length*6];
            for(int i=0;i<wicks.Length;i++)
            {
                var p=wicks[i];
                int v=i*4,j=i*6;
                for(int k=0;k<4;k++)
                {
                    vertices[v+k]=new Vector3(p.x,p.y,p.z);
                    offsets[v+k]=new Vector3((k&1)==0?-1:1,k<2?-1:1,p.w);
                }
                indices[j]=v;indices[j+1]=v+2;indices[j+2]=v+1;
                indices[j+3]=v+1;indices[j+4]=v+2;indices[j+5]=v+3;
            }
            var lanternMesh=new Mesh{name="Saltglass lamp centres",vertices=vertices,triangles=indices};
            lanternMesh.SetUVs(0,offsets);
            var bounds=lanternMesh.bounds;
            bounds.Expand(2.6f);
            lanternMesh.bounds=bounds;
            lanternMesh.UploadMeshData(true);
            return lanternMesh;
        }

        internal static MeshRenderer Attach(Transform parent,Mesh mesh,Material shared)
        {
            var root=new GameObject("Lantern glow");
            root.transform.SetParent(parent,false);
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.sharedMaterial=shared;
            return renderer;
        }
    }
}
