#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Drop into the Assets root of a disposable imported project and run
// -batchmode -executeMethod ModelAudit.Run -quit. No import settings change.
public static class ModelAudit
{
    static bool Finite(Vector3 p)=>float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
    public static void Run()
    {
        if(!Application.isBatchMode || !(PlayerSettings.companyName is "UnchartedIsolatedQA" or "UnchartedGuestQA"))
            throw new InvalidOperationException("Scratch copy required");
        var paths=AssetDatabase.GetAllAssetPaths().Where(path=>path.StartsWith("Assets/",StringComparison.Ordinal)
            && Path.GetExtension(path).ToLowerInvariant() is ".fbx" or ".obj" or ".dae" or ".blend" or ".gltf" or ".glb")
            .OrderBy(path=>path,StringComparer.Ordinal).ToArray();
        var shaders=new HashSet<Shader>();
        var flagged=new HashSet<string>();
        long vertices=0,triangles=0;
        int meshes=0,bad=0,empty=0,noNormal=0,noUV=0,noTangent=0,shortNormals=0,unbound=0;
        using var report=new StreamWriter("ModelAudit.tsv");
        report.WriteLine("Asset\tMesh\tVertices\tTriangles\tNormals\tUV\tTangents\tShort normals\tInvalid values");
        int file=0;
        foreach(string path in paths)
        {
            if(++file%100==0)Debug.Log($"SURVEY {file}/{paths.Length}");
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!model)
            {
                Debug.LogError("SURVEY UNREADABLE "+path);
                bad++;
                continue;
            }
            foreach(var r in model.GetComponentsInChildren<Renderer>(true))
            foreach(var mat in r.sharedMaterials)
            {
                if(!mat || !mat.shader){unbound++;flagged.Add(path);continue;}
                if(shaders.Add(mat.shader) && ShaderUtil.ShaderHasError(mat.shader))
                {
                    Debug.LogError("SURVEY SHADER "+mat.shader.name);
                    bad++;
                }
            }
            var parts=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
            if(parts.Length==0){empty++;flagged.Add(path);}
            foreach(var m in parts)
            {
                meshes++;
                int count=m.vertexCount;
                long faces=0;
                for(int i=0;i<m.subMeshCount;i++)
                    if(m.GetTopology(i)==MeshTopology.Triangles)faces+=m.GetIndexCount(i)/3;
                vertices+=count;triangles+=faces;
                bool hasNormal=m.HasVertexAttribute(VertexAttribute.Normal);
                bool uv=m.HasVertexAttribute(VertexAttribute.TexCoord0);
                bool tangent=m.HasVertexAttribute(VertexAttribute.Tangent);
                if(!hasNormal)noNormal++;
                if(!uv)noUV++;
                if(!tangent)noTangent++;
                int tiny=0,invalid=0;
                if(count==0 || !Finite(m.bounds.center) || !Finite(m.bounds.size) || m.bounds.size.sqrMagnitude<1e-12f)invalid++;
                using var data=MeshUtility.AcquireReadOnlyMeshData(m);
                using var temp=new NativeArray<Vector3>(count,Allocator.TempJob);
                if(count>0)
                {
                    data[0].GetVertices(temp);
                    for(int j=0;j<count;j++)if(!Finite(temp[j]))invalid++;
                    if(hasNormal)
                    {
                        data[0].GetNormals(temp);
                        for(int j=0;j<count;j++)
                        {
                            Vector3 n=temp[j];
                            if(!Finite(n))invalid++;
                            else if(n.sqrMagnitude<.01f)tiny++;
                        }
                    }
                }
                if(tiny>0)shortNormals++;
                if(invalid>0){bad++;Debug.LogError($"SURVEY BAD {path} {m.name} {invalid}");}
                if(!hasNormal || !uv || !tangent || tiny>0 || invalid>0)flagged.Add(path);
                report.WriteLine($"{path}\t{m.name}\t{count}\t{faces}\t{hasNormal}\t{uv}\t{tangent}\t{tiny}\t{invalid}");
            }
            if(file%120==0)EditorUtility.UnloadUnusedAssetsImmediate();
        }
        report.Flush();
        Debug.Log($"SURVEY DONE assets={paths.Length} meshes={meshes} vertices={vertices} triangles={triangles} shaders={shaders.Count} empty={empty} missingNormals={noNormal} missingUV={noUV} missingTangents={noTangent} shortNormals={shortNormals} unbound={unbound} review={flagged.Count} invalid={bad}");
        if(paths.Length==0 || bad>0)throw new InvalidOperationException("See ModelAudit.tsv");
    }
}
#endif
