using UnityEngine;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Player
{
    // One indexed surface for all reserve bottles or induction coils on a piece of gear.
    internal sealed class PressureTrim : MonoBehaviour
    {
        Mesh shell;
        Material alloy;
        readonly List<Vector3> vertices=new();
        readonly List<Color> paint=new();
        readonly List<int> faces=new();
        readonly List<Vector2> coordinates=new();

        static PressureTrim Make(Transform mount,string label)
        {
            var go=new GameObject(label);
            go.transform.SetParent(mount,false);
            go.layer=mount.gameObject.layer;
            return go.AddComponent<PressureTrim>();
        }
        void Finish(Color tint,int rank)
        {
            shell=new Mesh{name=name};
            shell.SetVertices(vertices);
            shell.SetColors(paint);
            shell.SetUVs(0,coordinates);
            shell.SetTriangles(faces,0);
            shell.RecalculateNormals();
            shell.UploadMeshData(true);
            vertices.Clear();paint.Clear();faces.Clear();coordinates.Clear();
            gameObject.AddComponent<MeshFilter>().sharedMesh=shell;
            alloy=new Material(Resources.Load<Shader>("Pressure/Trim"));
            alloy.SetColor("_Light",tint);
            alloy.SetFloat("_Phase",rank);
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=alloy;
        }
        void OnDestroy(){if(shell) Destroy(shell);if(alloy)Destroy(alloy);}
        void Turn(Vector3 origin,Quaternion axis,float radius,float length,float bevel,Color surface)
        {
            int first=vertices.Count;
            const int segments=28;
            for(int layer=0;layer<4;layer++)
            {
                float h=layer switch {0=>-.5f,1=>-.37f,2=>.37f,_=>.5f};
                float r=radius*(layer==0 || layer==3 ? 1-bevel : 1);
                for(int j=0;j<=segments;j++)
                {
                    float u=(float)j/segments,a=u*2*PI;
                    vertices.Add(origin+axis*new Vector3(r*Cos(a),length*h,r*Sin(a)));
                    coordinates.Add(new(u,h+.5f));
                    paint.Add(surface);
                    if(layer==3 || j==segments)continue;
                    int i=first+layer*(segments+1)+j,b=i+segments+1;
                    faces.Add(i);faces.Add(b);faces.Add(i+1);
                    faces.Add(i+1);faces.Add(b);faces.Add(b+1);
                }
            }
        }
        static Color brass=>new(.51f,.24f,.062f,0);
        static Color enamel=>new(.032f,.066f,.083f,0);
        static Color coil=>new(.13f,.16f,.18f,1);
        internal static GameObject Bottles(Transform mount,Vector3 center,SuitCatalog.Suit suit)
        {
            if(suit.tier<=8 || !mount)return null;
            var kit=Make(mount,"Reserve manifold");
            int tier=suit.tier;
            int count=2+(tier-9)/10;
            for(int i=0;i<count;i++)
            {
                int sign=i%2==0?-1:1;
                var q=Quaternion.Euler(-7,0,-sign*(4+tier%8));
                var at=center+new Vector3(sign*(i<2?.209f:.086f),.04f,-.294f);
                void Band(float y,float r,float len,float b,Color c)=>kit.Turn(at+q*Vector3.up*y,q,r,len,b,c);
                Band(0,.061f,.4f,.53f,enamel);
                Band(.205f,.026f,.036f,.12f,brass);
                Band(.23f,.032f,.018f,1,coil);
                Band(-.193f,.041f,.023f,1,brass);
                for(int side=-1;side<=1;side+=2)Band(side*.128f,.066f,.032f,.11f,brass);
                for(int j=0;j<2+tier%5;j++)Band(-.084f+j*.032f,.063f,.014f,.07f,coil);
            }
            kit.Finish(suit.finish.GetColor("_EmissionColor")/(3.5f+(tier-9)*.21f),tier);
            return kit.gameObject;
        }
        internal static void Enhance(GameObject item,int rank,bool intake=false)
        {
            if(!item || rank<(intake?7:6))return;
            var tint=intake ? TackleCatalog.Current.lights[rank] : rank switch
            {
                7 or 10 or 14=>new Color(1,.48f,.16f),
                9 or 11=>new Color(.81f,.43f,1),
                12 or 15=>new Color(.36f,.75f,1),
                _=>new Color(.32f,1,.9f)
            };
            var props=new MaterialPropertyBlock();
            foreach(var r in item.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(props);
                props.SetColor("_BaseColor",Color.Lerp(Color.white,tint,.21f));
                props.SetColor("_EmissionColor",tint*(1.1f+.08f*rank));
                r.SetPropertyBlock(props);
            }
            if(!intake)return;
            var kit=Make(item.transform,"Induction crown");
            for(int i=0;i<3+rank%5;i++)
            {
                var p=new Vector3(0,.106f,.212f+i*.023f);
                kit.Turn(p,Quaternion.Euler(90,0,0),.108f+i*.006f,.02f,.08f,i%2==0?brass:coil);
            }
            kit.Finish(tint,rank);
        }
    }
}
