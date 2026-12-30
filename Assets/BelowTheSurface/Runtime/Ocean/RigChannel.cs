using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // The deck is six metres above the datum. Pump access is from the south.
    // Both outcrops stay in the original 36 m rig reservation.
    internal sealed class RigChannel : MonoBehaviour
    {
        Mesh roots, lightBatch;
        Material paint, lightMaterial;
        internal static readonly Vector3 Mine=new(-24,0,5);
        internal static float Clearance(Vector3 d,bool boat)
        {
            float a=d.x+24,b=d.z-5;
            float left=Sqrt(a*a+b*b)-7.98f;
            float rear=Max(Abs(d.x)-7.13f,Abs(d.z-5.66f)-3.62f);
            if(!boat)return Min(left,rear);
            float deck=Max(Abs(d.x+25.05f)-1.49f,Abs(d.z+2.31f)-2.79f);
            float rig=Max(Abs(d.x)-7.13f,Abs(d.z-.88f)-8.54f);
            return Min(Min(left,deck),rig);
        }

        internal static RigChannel Spawn(Transform parent,Vector3 rig,bool headless)
        {
            var obj=new GameObject("Kestrel | salt workings");
            obj.transform.SetParent(parent,false);
            obj.transform.position=rig-6*Vector3.up;
            var channel=obj.AddComponent<RigChannel>();
            channel.Assemble(headless);
            return channel;
        }

        void Assemble(bool headless)
        {
            var at=transform.position;
            // An inexpensive solid volume under the mine, a separate landing
            // floor and open water around both ladders and the pump gauges.
            void Box(Vector3 center,Vector3 size)
            {
                var collider=gameObject.AddComponent<BoxCollider>();
                collider.center=center;collider.size=size;
            }
            Box(new(-25.05f,.91f,-2.27f),new(2.93f,.28f,5.58f));
            Box(new(-25.05f,2.03f,1.21f),new(3.26f,2.52f,.48f));
            Box(new(0,.26f,5.68f),new(12.41f,3.22f,5.89f));
            var back=gameObject.AddComponent<SphereCollider>();
            back.center=Mine+new Vector3(0,-2.14f,2.37f);
            back.radius=4.93f;

            if(headless)return;
            paint=CoastMesh.Surface();
            paint.SetVector("_BTS_Landfall",new Vector4(at.x,at.y+6,at.z,229));
            void Fit(Mesh model,Transform part)
            {
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=model;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
            }
            Fit(CoastMesh.Load("KestrelChannel"),transform);
            roots=Instantiate(CoastMesh.Load("ReefRoots"));
            var points=roots.vertices;
            for(int j=0;j<points.Length;j++)
            {
                var v=points[j];
                float fraction=Clamp01(-v.y-.96f);
                float bed=Seafloor.Height(at+v)-at.y;
                if(!float.IsFinite(bed))bed=-22;
                points[j].y=Lerp(-.96f,Min(-2.32f,bed-1.27f),fraction);
            }
            roots.vertices=points;
            roots.RecalculateNormals();
            roots.RecalculateBounds();
            roots.UploadMeshData(true);
            var foot=new GameObject("Waterline to bed").transform;
            foot.SetParent(transform,false);
            Fit(roots,foot);
            lightMaterial=new Material(Resources.Load<Shader>("Haven/LanternGlow"));
            lightBatch=LanternBatch.Build(new[]{new Vector4(-26.47f,3.59f,-.05f,1)});
            LanternBatch.Attach(transform,lightBatch,lightMaterial);
        }

        void OnDestroy()
        {
            if(roots)Destroy(roots);
            if(paint)Destroy(paint);
            if(lightBatch)Destroy(lightBatch);
            if(lightMaterial)Destroy(lightMaterial);
        }
    }
}
