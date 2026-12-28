// Standalone PhysX check. Include this script only in the disposable QA copy.
using System;
using UnityEngine;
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
    void Start()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedGuestQA")return;
        try
        {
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
            Debug.Log("COLLISION PASS "+passed);
            Application.Quit(0);
        }
        catch(Exception e){Debug.LogException(e);Application.Quit(1);}
    }
}
