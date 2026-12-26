using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // One faceted mesh for the whole school. No per-fish materials, lights or colliders.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal static partial class ReefIce
    {
        static Mesh cluster;
        static Material finish;

        internal static void Display(Transform body, ref GameObject ice, bool visible, bool firstPerson=false)
        {
            if (!body || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (ice)
            {
                if (ice.activeSelf != visible) ice.SetActive(visible);
                return;
            }
            if (!visible) return;
            if (!cluster) cluster = Build();
            if (!finish)
            {
                var shader = Resources.Load<Shader>("ReefIce");
                if (!shader) return;
                finish = new Material(shader) {name="Painted rime", enableInstancing=true};
            }
            var skin = body.GetComponentInChildren<MeshRenderer>();
            ice = new GameObject("Rime", typeof(MeshFilter),typeof(MeshRenderer));
            ice.layer = skin ? skin.gameObject.layer : body.gameObject.layer;
            ice.transform.SetParent(body,false);
            // Keep the widest ridge embedded even on narrow-bodied species.
            ice.transform.localScale = new Vector3(.86f,.86f,1);
            ice.transform.localPosition = new Vector3(0,.004f,.009f);
            var renderer = ice.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = finish;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (skin && firstPerson) renderer.renderingLayerMask = skin.renderingLayerMask;
            ice.GetComponent<MeshFilter>().sharedMesh = cluster;
        }

        static Mesh Build()
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            void Spike(float z,float x,float length,float radius,float tilt,int sides)
            {
                // Buried roots, snow lip, stepped crystal, then a narrow offset tip.
                int first = vertices.Count;
                float[] widths = { .68f,1.13f,.86f,.56f,.04f };
                float[] heights = { 0,.36f,.48f,.70f,1 };
                for(int k=0;k<heights.Length;k++)
                {
                    float t = heights[k];
                    for(int j=0;j<=sides;j++)
                    {
                        float a = 2*Mathf.PI*j/sides + z*38 + t*.24f;
                        float r = radius * widths[k] * (1+.115f*Mathf.Cos(a*3+z*9));
                        vertices.Add(new Vector3(x*t+Mathf.Cos(a)*r, .008f-length*t,
                            z+Mathf.Sin(a)*r*.84f+tilt*t*t));
                        uv.Add(new Vector2(j/(float)sides,t));
                        if(k==0 || j==0) continue;
                        int n=vertices.Count-1, b=n-sides-1;
                        tris.Add(b-1);tris.Add(b);tris.Add(n);
                        tris.Add(b-1);tris.Add(n);tris.Add(n-1);
                    }
                }
                for(int j=1;j<sides-1;j++)
                {
                    int end=first+4*(sides+1);
                    tris.Add(first); tris.Add(first+j+1); tris.Add(first+j);
                    tris.Add(end); tris.Add(end+j); tris.Add(end+j+1);
                }
            }
            Spike(-.084f,-.005f,.099f,.017f,-.011f,5);
            Spike(-.056f,.011f,.142f,.027f,-.014f,6);
            Spike(-.021f,-.031f,.119f,.023f,-.004f,5);
            Spike(.009f,.002f,.188f,.029f,-.009f,6);
            Spike(.043f,.035f,.124f,.022f,.007f,5);
            Spike(.067f,-.013f,.147f,.027f,-.006f,6);
            Spike(.099f,.006f,.124f,.020f,.004f,5);
            var mesh=new Mesh {name="Reef icicles"};
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
