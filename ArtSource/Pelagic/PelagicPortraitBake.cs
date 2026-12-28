#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Collections.Generic;
using BelowTheSurface.Ocean;

public class PelagicPortraitBake : MonoBehaviour
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool("Portraits",true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod]
    static void Boot()
    {
        if(!SessionState.GetBool("Portraits",false))return;
        SessionState.EraseBool("Portraits");
        new GameObject().AddComponent<PelagicPortraitBake>();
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
            cam.allowMSAA=true;
            cam.nearClipPlane=.05f;
            cam.farClipPlane=4;
            const int w=128,h=96;
            var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            cam.targetTexture=rt;
            var atlas=new Texture2D(w*32,h*32,TextureFormat.RGBA32,false);
            var clear=new Color32[atlas.width*atlas.height];
            atlas.SetPixels32(clear);
            if(PelagicCatalog.All.Count!=2*PelagicCatalog.Edition || PelagicCatalog.Edition>1024)
                throw new System.Exception("Check atlas page count before baking.");
            Shader.SetGlobalFloat("_PelagicPortrait",1);
            var body=PelagicBody.Create(1,null).GetComponent<PelagicBody>();
            var filter=body.GetComponent<MeshFilter>();
            var ids=new HashSet<string>();
            var names=new HashSet<string>();
            int horror=0,peak=0;
            for(int i=0;i<PelagicCatalog.All.Count;i++)
            {
                var item=PelagicCatalog.All[i];
                if(!ids.Add(item.ItemId)||!names.Add(item.DisplayName))throw new System.Exception("Duplicate "+i);
                var kind=PelagicCatalog.Families[i/PelagicCatalog.Variants];
                if(kind.Horror)horror++;
                body.Bind(i+1);
                var mesh=filter.sharedMesh;
                peak=Mathf.Max(peak,mesh.triangles.Length/3);
                if(peak>3600 || mesh.vertexCount<300 || !float.IsFinite(mesh.bounds.size.sqrMagnitude))throw new System.Exception("Mesh "+i);
                cam.transform.rotation=Quaternion.Euler(kind.Has('R')?46:9,-102,0);
                var bounds=new Bounds(Vector3.zero,Vector3.zero);
                foreach(var p in mesh.vertices)bounds.Encapsulate(Quaternion.Inverse(cam.transform.rotation)*p);
                cam.orthographicSize=1.10f*Mathf.Max(bounds.extents.y,bounds.extents.x*h/w);
                cam.transform.position=cam.transform.rotation*(bounds.center-Vector3.forward);
                cam.Render();
                RenderTexture.active=rt;
                atlas.ReadPixels(new Rect(0,0,w,h),(i%PelagicCatalog.Edition)%32*w,(i%PelagicCatalog.Edition)/32*h,false);
                RenderTexture.active=null;
                if((i+1)%PelagicCatalog.Edition==0)
                {
                    atlas.Apply(false);
                    string file=i<PelagicCatalog.Edition?"PelagicPortraits":"PelagicVoyages";
                    File.WriteAllBytes("Logs/"+file+".png",atlas.EncodeToPNG());
                    atlas.SetPixels32(clear);
                }
            }
            Shader.SetGlobalFloat("_PelagicPortrait",0);
            cam.targetTexture=null;
            rt.Release();
            Debug.Log("MAJOR DONE "+ids.Count+" horror "+horror+" max tris "+peak);
            EditorApplication.Exit(0);
        }
        catch(System.Exception e){Debug.LogError("MAJOR ERROR "+e);EditorApplication.Exit(2);}
    }
}
#endif
