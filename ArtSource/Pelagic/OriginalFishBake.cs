#if UNITY_EDITOR
// Run this file from Assets in a disposable project copy. See README.md.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Model the original species with the same scale, fin and jaw tools as
    // the offshore school. Bake once so the fixed shoals instance six meshes.
    internal sealed partial class PelagicBody
    {
        internal static Mesh Original(int index) => new Sculpt().Carve(index);

        private sealed partial class Sculpt
        {
            static Color Pigment(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            int species;

            public Mesh Carve(int index)
            {
                species = index;
                void Form(float high, float wide, float sail, float fork, float wing, string traits,
                    float brow, float shine, int pattern, int variant, int ridge, int flank, int baseTint, int trim, int lens)
                {
                    kind = new PelagicCatalog.Family(OriginalFishBake.Names[index],high,wide,sail,fork,wing,traits);
                    h=high; w=wide; height=sail; span=fork; tip=.204f; forehead=brow; glow=shine;
                    bend=h*.115f; id=pattern-1; v=variant;
                    back=Pigment(ridge); side=Pigment(flank); belly=Pigment(baseTint);
                    accent=Pigment(trim); light=Pigment(lens); ink=Color.Lerp(back,shadow,.43f);
                }

                switch (index)
                {
                    case 0: Form(.075f,.046f,.047f,.078f,.065f,"F",1.53f,.19f,3,2,
                        0x073B56,0x159FA0,0xFFF2C8,0xF48D16,0xFFDA58); break;
                    case 1: Form(.089f,.059f,.043f,.069f,.082f,"P",1.71f,.32f,1,4,
                        0x651C30,0xF36125,0xFFD291,0xBB2622,0xFFC440); break;
                    case 2: Form(.066f,.032f,.123f,.081f,.062f,"ST",1.42f,.28f,2,3,
                        0x0B3354,0x1BA4C3,0xB0F7F7,0x0875B0,0xFFCE55); break;
                    case 3: Form(.049f,.043f,.029f,.071f,.068f,"E",1.24f,.21f,7,5,
                        0x0A4657,0x15C49A,0xDCFFCF,0x127491,0x54FFE0); break;
                    case 4: Form(.032f,.087f,.012f,.021f,.257f,"R",1.38f,.88f,8,2,
                        0x201448,0x53368F,0xA1C1EF,0x4426A3,0x40EEED); break;
                    default: Form(.091f,.08f,.043f,.066f,.075f,"!L",1.87f,1.04f,3,4,
                        0x0C1432,0x323F72,0x586D8D,0x4E70A3,0x54FFDE); break;
                }
                Trunk();
                if (index==4) Manta();
                else Fins();
                for(int s=-1;s<=1;s+=2)
                {
                    Face(s);
                    Details(s);
                }
                if(index==5)
                {
                    var basePoint=Skin(.71f,0);
                    var reach=new Vector3(0,.052f,.145f);
                    Filament(basePoint,new Vector3(0,.156f,.023f),reach,true);
                    var p=basePoint+reach;
                    Rod(p+Vector3.up*.025f,p,.006f,.014f,ink,light,.4f,8);
                    Bead(p-Vector3.up*.013f,.018f,light,1.6f);
                    Bead(p-Vector3.up*.022f,.012f,Color.white,1.25f);
                }
                var mesh=new Mesh{name=kind.name};
                mesh.SetVertices(points); mesh.SetTriangles(tris,0); mesh.SetColors(colors);
                mesh.SetUVs(0,detail); mesh.RecalculateNormals();
                var bounds=mesh.bounds;
                bounds.Expand(new Vector3(.13f,.045f,.01f));
                mesh.bounds=bounds;
                return mesh;
            }

            // Follow the flank instead of running a straight stripe through the belly.
            void Pinstripe(int sign, float angle, float start, float end, float size, Color pigment, float intensity)
            {
                for(int i=0;i<=21;i++)
                {
                    float u=i/21f, t=Lerp(start,end,u);
                    float a=angle+.092f*Sin(6*u);
                    float r=size*Pow(Max(.01f,Sin(u*PI)),.41f);
                    for(int j=-1;j<=1;j+=2)
                        Vertex(Skin(t,sign*(a+r*j))+Vector3.right*(sign*.0012f),pigment,intensity);
                    int k=points.Count;
                    if(i>0) Quad(k-4,k-3,k-1,k-2);
                }
            }

            void Details(int sign)
            {
                if(species==0)
                {
                    Pinstripe(sign,1.52f,.02f,.805f,.17f,light,.21f);
                    Pinstripe(sign,1.79f,.06f,.68f,.032f,ivory,0);
                    for(int i=0;i<6;i++) Bead(Skin(.23f+.074f*i,sign*.89f),.0038f,accent,.16f);
                    var p=Skin(.57f,sign*.42f);
                    Filament(p,new Vector3(sign*.013f,.087f,-.031f),new Vector3(sign*.016f,.05f,-.15f),false);
                }
                else if(species==1)
                {
                    // A comb of graduated, gold-tipped spines above the vermilion bars.
                    if(sign==1) for(int i=0;i<10;i++)
                    {
                        float t=.165f+i*.065f;
                        var p=Skin(t,0);
                        var q=p+new Vector3(0,.018f+.046f*Sin(t*PI),-.032f);
                        Rod(p,q,.007f,.001f,back,light,.38f,6);
                    }
                    for(int i=0;i<5;i++)
                    {
                        var p=Skin(.22f+i*.086f,sign*1.38f);
                        Bead(p,.008f,ink); Bead(p+Vector3.right*sign*.005f,.005f,light,.32f);
                    }
                    Pinstripe(sign,2.13f,.27f,.88f,.048f,ivory,.07f);
                }
                else if(species==2)
                {
                    Pinstripe(sign,1.68f,.15f,.75f,.085f,light,.14f);
                    for(int i=0;i<7;i++)
                    {
                        float u=.18f+i*.103f, t=Lerp(.08f,.79f,u);
                        var p=Skin(t,0);
                        float r=height*Pow(Sin(PI*u),.58f)*(.53f+u*.65f);
                        Rod(p,p+new Vector3(.002f*sign,r,-r*.49f),.0026f,.001f,back,light,.24f,4);
                    }
                    Filament(Skin(.59f,sign*2.28f),new Vector3(sign*.046f,-.05f,-.063f),
                        new Vector3(sign*.019f,-.095f,-.236f),false);
                }
                else if(species==3)
                {
                    Pinstripe(sign,1.39f,.03f,.885f,.14f,back,0);
                    Pinstripe(sign,1.57f,.025f,.8f,.045f,light,.28f);
                    for(int i=0;i<5;i++)
                    {
                        float t=.14f+i*.08f;
                        var p=Skin(t,sign*.64f);
                        var q=Skin(t+.083f,sign*1.3f);
                        Rod(p,q,.002f,.004f,ink,light,.24f);
                        var r=Skin(t,sign*2.23f);
                        Rod(r,q,.002f,.004f,ink,light,.24f);
                    }
                    Rod(Skin(.72f,sign*2.29f),new Vector3(sign*.021f,-.045f,-.145f),.008f,.001f,side,accent,.23f);
                }
                else if(species==4)
                {
                    var cheek=Skin(.81f,sign*1.44f);
                    Rod(cheek,cheek+new Vector3(sign*.029f,.019f,.061f),.017f,.004f,side,light,.75f,7);
                    for(int i=0;i<9;i++) Bead(Skin(.17f+.079f*i,sign*.71f),.0043f,light,.96f);
                }
                else
                {
                    for(int j=0;j<4;j++)
                    {
                        var p=Skin(.28f+j*.103f,sign*.94f);
                        Rod(p,p+new Vector3(sign*.015f,.04f,-.036f),.008f,.001f,ink,accent,.5f);
                    }
                    Filament(Skin(.64f,sign*2.4f),new Vector3(sign*.05f,-.061f,.02f),
                        new Vector3(sign*.025f,-.11f,-.058f),true);
                }
            }

            void Manta()
            {
                for(int s=-1;s<=1;s+=2)
                {
                    var spots=new Vector3[13];
                    for(int i=0;i<=26;i++)
                    {
                        float u=i/26f;
                        var root=Skin(.09f+.855f*u,s*1.38f);
                        root.x*=.71f;
                        float arc=Pow(Max(.001f,Sin(PI*u)),1.55f);
                        var edge=root+new Vector3(s*arc*kind.wing,.062f*arc+.014f*Sin(u*2*PI),-.092f*arc);
                        Web(root,edge,i,u,1.1f);
                        if(i%2==1)
                        {
                            float f=i%4==1?.74f:.48f;
                            spots[i/2]=Vector3.Lerp(root,edge,f)+Vector3.up*.002f;
                        }
                    }
                    // Keep web vertices contiguous until the membrane is closed.
                    for(int i=0;i<spots.Length;i++) Bead(spots[i],.003f+.003f*Sin(PI*i/12f),light,.99f);
                }
                var tail=Skin(.035f,0);
                for(int i=0;i<12;i++)
                {
                    var next=tail+new Vector3(0,.008f*Cos(i*.5f),-.018f);
                    Rod(tail,next,.012f-.00086f*i,.011f-.00086f*i,side,i%2==0 ? light : accent,.55f,7);
                    tail=next;
                }
                Bead(tail,.006f,light,1);
            }
        }
    }

    public sealed class OriginalFishBake : MonoBehaviour
    {
        internal static readonly string[] Names={"Goldfin","EmberPerch","Sailfin","ReefRunner","TwilightRay","LanternJaw"};
        const string Dir="Assets/BelowTheSurface/Models/CoastalSchool/";
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            var mat=Resources.Load<Material>("PelagicSkin");
            if (!mat) throw new System.Exception("Missing PelagicSkin");
            for(int i=0;i<Names.Length;i++)
            {
                string file=Dir+Names[i];
                var mesh=PelagicBody.Original(i);
                var asset=AssetDatabase.LoadAssetAtPath<Mesh>(file+".asset");
                if(asset) {EditorUtility.CopySerialized(mesh,asset); EditorUtility.SetDirty(asset);}
                else {asset=mesh; AssetDatabase.CreateAsset(asset,file+".asset");}
                var obj=new GameObject(Names[i]);
                obj.AddComponent<MeshFilter>().sharedMesh=asset;
                var r=obj.AddComponent<MeshRenderer>();
                r.sharedMaterial=mat; r.shadowCastingMode=ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(obj,file+".prefab");
                DestroyImmediate(obj);
                Debug.Log("COAST "+Names[i]+" triangles "+mesh.triangles.Length/3);
            }
            AssetDatabase.SaveAssets();
            SessionState.SetBool("CoastBake",true);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod]
        static void Boot()
        {
            if(!SessionState.GetBool("CoastBake",false))return;
            SessionState.EraseBool("CoastBake");
            new GameObject("Portraits").AddComponent<OriginalFishBake>();
        }

        void Start()
        {
            try
            {
                var cam=gameObject.AddComponent<Camera>();
                cam.enabled=false;
                cam.orthographic=true;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=Color.clear;
                cam.allowHDR=false;
                cam.allowMSAA=false;
                cam.nearClipPlane=.05f;
                cam.farClipPlane=5;
                var rt=new RenderTexture(384,384,24,RenderTextureFormat.ARGB32);
                rt.antiAliasing=4;
                cam.targetTexture=rt;
                var pic=new Texture2D(384,384,TextureFormat.RGBA32,false);
                Shader.SetGlobalFloat("_PelagicPortrait",1);
                for(int i=0;i<Names.Length;i++)
                {
                    var model=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir+Names[i]+".prefab"));
                    var mesh=model.GetComponent<MeshFilter>().sharedMesh;
                    cam.transform.rotation=Quaternion.Euler(i==4?54:11,-102,0);
                    var bounds=new Bounds(Vector3.zero,Vector3.zero);
                    foreach(var p in mesh.vertices)bounds.Encapsulate(Quaternion.Inverse(cam.transform.rotation)*p);
                    cam.orthographicSize=1.064f*Max(bounds.extents.y,bounds.extents.x);
                    cam.transform.position=cam.transform.rotation*(bounds.center-Vector3.forward*1.4f);
                    cam.Render();
                    RenderTexture.active=rt;
                    pic.ReadPixels(new Rect(0,0,384,384),0,0);pic.Apply();
                    RenderTexture.active=null;
                    File.WriteAllBytes("Logs/"+Names[i]+".png",pic.EncodeToPNG());
                    model.SetActive(false);
                    Destroy(model);
                }
                Debug.Log("COAST DONE");
                EditorApplication.Exit(0);
            }
            catch(System.Exception e){Debug.LogError("COAST ERROR "+e);EditorApplication.Exit(2);}
        }
    }
}
#endif
