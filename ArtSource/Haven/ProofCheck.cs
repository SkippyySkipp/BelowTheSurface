#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor;
using System.Linq;
using BelowTheSurface.Ocean;
using System.Collections.Generic;
public static class ProofCheck
{
    public static void Run()
    {
        ModelAudit.Run();
        FoundryCheck.Run();
        var product=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BelowTheSurface/Models/FieldGear/AirReserve.fbx");
        var mat=product.GetComponentInChildren<Renderer>().sharedMaterial;
        Debug.Log("FIELD bottle "+mat.name+" normal="+mat.GetTexture("_BumpMap")?.name);
        if(mat.name!="DiveTools" || mat.GetTexture("_BumpMap")==null)throw new Exception("Missing dive gear finish");
        var ids=AssetDatabase.FindAssets("OxygenTank t:ItemDefinition");
        if(ids.Length!=1)throw new Exception("Oxygen definition count "+ids.Length);
        var asset=AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(ids[0]));
        var serialized=new SerializedObject(asset);
        if(serialized.FindProperty("heldModel").objectReferenceValue!=product || serialized.FindProperty("icon").objectReferenceValue==null)
            throw new Exception("Lost air reserve bindings");
        var unique=new HashSet<string>();
        var outer=new HashSet<string>(new[]{"Shoals","Abyss","Seafloor"}.SelectMany(b=>Resources.Load<GameObject>(b+"/Outer").GetComponentsInChildren<MeshFilter>(true).Select(f=>f.name)));
        foreach(var band in BiomeCatalog.Current.levels)
        foreach(var table in new[]{band.structures,band.landmarks,band.groundCover,band.vegetation,band.details})
        foreach(var e in table){
            if(!e.mesh || !outer.Contains(e.mesh.name+"_Far"))throw new Exception("No LOD at "+band.title+" "+e.mesh?.name);
            unique.Add(e.mesh.name);
        }
        Debug.Log("FIELD PASS patches "+unique.Count+" LODs "+outer.Count+" oxygen model, icon and normal");
        var mid=new HashSet<string>();
        foreach(var folder in new[]{"Shoals","Abyss","Seafloor"})
        foreach(var f in Resources.Load<GameObject>(folder+"/Midwater").GetComponentsInChildren<MeshFilter>(true))
        {
            if(!f.name.EndsWith("_Mid") || !unique.Contains(f.name[..^4]) || !mid.Add(f.name) ||
               !f.sharedMesh || !f.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) ||
               f.transform.localPosition.sqrMagnitude>.0001f)throw new Exception("Invalid middle model "+f.name);
        }
        if(mid.Count!=67)throw new Exception("Intermediate library incomplete "+mid.Count);
        Debug.Log("MIDDLE PASS "+mid.Count);
        StudioProof.Run();
    }
}
#endif
