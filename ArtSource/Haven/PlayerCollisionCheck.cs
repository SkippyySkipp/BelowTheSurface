// Standalone PhysX check. Include this script only in the disposable QA copy.
using System;
using UnityEngine;
using BelowTheSurface.Inventory;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
#endif

public sealed class PlayerCollisionCheck : MonoBehaviour
{
#if UNITY_EDITOR
    public static void Build()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!="UnchartedGuestQA")
            throw new InvalidOperationException("Isolated visitor copy only");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Standalone collision test").AddComponent<PlayerCollisionCheck>();
        const string file="Assets/PlayerCollisionCheck.unity";
        if(!EditorSceneManager.SaveScene(scene,file))throw new InvalidOperationException("Cannot save collision test");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{file},
            target=BuildTarget.StandaloneWindows64,locationPathName="Builds/Collision/Check.exe",options=BuildOptions.StrictMode});
        if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Player check build failed");
    }
#endif
    // A private Windows player exercises the same dispatch, HarborLog serializer
    // and visitor projection across two processes. Never target a real save key.
    System.Collections.IEnumerator Start()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedGuestQA")yield break;
        Debug.Log("PIER BOOT");
        var args=Environment.GetCommandLineArgs();
        int test=Array.IndexOf(args,"-pierTest");
        if(test<0){RunCollisions();yield break;}
        if(test+1>=args.Length || !Guid.TryParseExact(args[test+1],"N",out var token))
        {Debug.LogError("Missing pier test ID");Application.Quit(1);yield break;}
        string key="IsolatedLantern."+token.ToString("N");
        if(Array.IndexOf(args,"-pierRestore")>=0)
        {
            try
            {
                var harbor=JsonUtility.FromJson<HarborLog>(PlayerPrefs.GetString(key));
                var visitor=harbor?.ForNetwork(false)?.loft;
                if(harbor?.loft?.regatta!=27 || harbor.loft.gleam!=(1<<27)-1 ||
                    visitor?.regatta!=27 || visitor.gleam!=0 || visitor.kit!=0 || harbor.loft.kit!=8)
                    throw new Exception("Regatta or owner privacy changed on cold restore");
                harbor.Arrange();
                var publicBook=harbor.ForNetwork(false);
                var catchCopy=publicBook.tank[0];
                if(harbor.ReefAt(1)!=3 || publicBook.ReefAt(1)!=3 || harbor.reefRevision!=7 ||
                    harbor.Room(1)!=5 || harbor.Fitting(1,1.21f)!=0 || harbor.tank[1].aquarium!=0 ||
                    harbor.tank[1].fish.length!=5.4f || harbor.tank[1].fish.exhibitId!=42 ||
                    !catchCopy.CrewDisplay || !string.IsNullOrEmpty(catchCopy.lender) ||
                    harbor.tank[0].lender!=token.ToString("N") || catchCopy.fish.SalePrice!=0)
                    throw new Exception("Lost aquarium state or exposed the contributor on reload");
                Debug.Log("PIER AQUARIUM "+token.ToString("N"));
                Debug.Log("PIER LOAD "+token.ToString("N"));
                PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();
                Application.Quit(0);
            }
            catch(Exception e){Debug.LogException(e);Application.Quit(1);}
            yield break;
        }
        if(PlayerPrefs.HasKey(key)){Debug.LogError("Pier ID already exists");Application.Quit(1);yield break;}
        // Synthetic input is local to this test device. No OS keyboard events.
        var pad=InputSystem.AddDevice<Keyboard>();
        InputSystem.QueueStateEvent(pad,new KeyboardState(Key.E));
        for(int n=0;n<30 && !pad.eKey.isPressed;n++)yield return null;
        try
        {
            if(!pad.eKey.isPressed)throw new Exception("Test keyboard did not confirm");
            Debug.Log("PIER INPUT confirm");
            var harbor=new HarborLog{reefOwned=1<<3,reefLayout=3,reefRevision=7};
            harbor.tank.Add(new Exhibit("emberperch",new FishCatch{length=.73f,exhibitId=41,origin=Exhibit.CrewOrigin})
                {replica=true,aquarium=1,lender=token.ToString("N")});
            // Legacy save with a full-grown catch in the starter tank. Only
            // the second process performs reconciliation at its first load.
            harbor.tank.Add(new Exhibit("goldfin",new FishCatch{length=5.4f,exhibitId=42}){aquarium=1});
            harbor.Loft.kit=8;
            for(int i=0;i<27;i++)if(harbor.Loft.Dispatch(harbor,0,6,i,0)==null)
                throw new Exception("Failed to save regatta pattern "+i);
            if(harbor.Loft.Dispatch(harbor,0,6,27,0)!=null)throw new Exception("Accepted invalid pattern");
            PlayerPrefs.SetString(key,JsonUtility.ToJson(harbor));PlayerPrefs.Save();
            Debug.Log("PIER SAVE "+token.ToString("N"));
        }
        catch(Exception e){Debug.LogException(e);Application.Quit(1);yield break;}
        finally{InputSystem.RemoveDevice(pad);}
        RunCollisions();
    }

    // Query the actual cooked surface. These prefabs intentionally keep
    // CPU mesh readback off, so the player cannot inspect their vertices.
    static bool Probe(MeshCollider surface)
    {
        if(!surface.enabled || surface.convex || !surface.sharedMesh || !surface.gameObject.activeInHierarchy)return false;
        var box=surface.bounds;
        const int samples=19;
        for(int axis=0;axis<3;axis++)
        {
            int u=(axis+1)%3,v=(axis+2)%3;
            var half=box.extents;
            float reach=half[axis]+.2f;
            for(int a=0;a<samples;a++)
            for(int b=0;b<samples;b++)
            {
                var origin=box.center;
                origin[u]+=half[u]*((2*a+1f)/samples-1);
                origin[v]+=half[v]*((2*b+1f)/samples-1);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var direction=Vector3.zero;
                    direction[axis]=sign;
                    var ray=new Ray(origin-direction*reach,direction);
                    if(surface.Raycast(ray,out var hit,reach*2) && hit.collider==surface && hit.triangleIndex>=0 &&
                        hit.normal.sqrMagnitude>.9f)return true;
                }
            }
        }
        return false;
    }

    static void CheckDiscoveries()
    {
        int count=0;
        foreach(var prefab in Resources.LoadAll<GameObject>("Discoveries"))
        {
            if(!prefab.GetComponentInChildren<MeshCollider>(true))continue;
            var site=Instantiate(prefab,Vector3.zero,Quaternion.Euler(0,137,0));
            Physics.SyncTransforms();
            foreach(var collider in site.GetComponentsInChildren<MeshCollider>(true))
            {
                if(!Probe(collider))throw new Exception("No baked triangle hit on "+prefab.name);
                Debug.Log("SITE OK "+collider.sharedMesh.name);
                count++;
            }
            site.SetActive(false);
            Destroy(site);
        }
        if(count!=24)throw new Exception("Expected 24 discovery surfaces, found "+count);
        Debug.Log("SITE PASS "+count);
    }

    void RunCollisions()
    {
        try
        {
            CheckDiscoveries();
            int passed=0;
            string[] assets={"Outcrop","Cove","Skirt","Gallery","Beacon","Grove","Annex","Table","Floes","MarineVaultGrotto","MarineVaultRibs","MarineVaultDrum","MarineSoundingSpring","MarineGannetGallery","MarineGannetCart","MarineGannetCrossing","MarineGannetRubble","MarineMorrowCut","MarineHarpSeal","MarineHarpSpan","Nacre/Court"};
            foreach(string name in assets)
            {
                var obj=Instantiate(Resources.Load<GameObject>(name.Contains("/")?name:"Haven/"+name));
                obj.transform.rotation=Quaternion.Euler(0,137,0);
                if(name=="Skirt")obj.transform.localScale=new Vector3(1.32f,4,1.32f);
                int hits=0;
                foreach(var filter in obj.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!filter.name.EndsWith("Solid",StringComparison.Ordinal))continue;
                    Mesh mesh=filter.sharedMesh;
                    var solid=filter.gameObject.AddComponent<MeshCollider>();
                    solid.sharedMesh=mesh;
                    Physics.SyncTransforms();
                    if(!mesh.isReadable)throw new Exception(mesh.name+" is not readable");
                    var points=mesh.vertices;
                    var faces=mesh.triangles;
                    bool live=false;
                    for(int v=0;v+2<faces.Length;v+=3)
                    {
                        Vector3 a=filter.transform.TransformPoint(points[faces[v]]);
                        Vector3 b=filter.transform.TransformPoint(points[faces[v+1]]);
                        Vector3 c=filter.transform.TransformPoint(points[faces[v+2]]);
                        var n=Vector3.Cross(b-a,c-a);
                        if(n.sqrMagnitude<.0000001f)continue;
                        n.Normalize();
                        if(!solid.Raycast(new Ray((a+b+c)/3+n*.03f,-n),out var hit,.06f))continue;
                        live=hit.collider==solid;
                        if(live)break;
                    }
                    if(!live)throw new Exception("Collider failed "+mesh.name);
                    hits++;
                }
                if(hits==0)throw new Exception("Missing solid "+name);
                obj.SetActive(false);
                Destroy(obj);
                Debug.Log("COLLISION OK "+name);
                passed++;
            }
            foreach(var name in new[]{"MarineNightwatchWick","MarineSwallowFloat"})
            {
                var obj=Resources.Load<GameObject>("Haven/"+name);
                if(!obj || obj.GetComponentInChildren<Collider>(true))
                    throw new Exception("Missing or blocking display "+name);
                var meshes=obj.GetComponentsInChildren<MeshFilter>(true);
                if(meshes.Length!=2)throw new Exception("Missing burner or mount "+name);
                foreach(var part in meshes)
                    if(!part.sharedMesh || part.sharedMesh.vertexCount<100 ||
                       !part.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal) ||
                       !part.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent))
                        throw new Exception("Missing display mesh or tangent space "+name);
            }
            Debug.Log("PIER DISPLAY PASS 2");
            Debug.Log("COLLISION PASS "+passed);
            Application.Quit(0);
        }
        catch(Exception e){Debug.LogException(e);Application.Quit(1);}
    }
}
