#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Include the matching PETREL.md as Library/PetrelManifest.md, not a runtime asset.
public static class FoundryCheck
{
    const string Folder="Assets/BelowTheSurface/Resources/Haven/";
    static readonly VertexAttribute[] Streams={VertexAttribute.Position,VertexAttribute.Normal,
        VertexAttribute.Tangent,VertexAttribute.Color,VertexAttribute.TexCoord0,VertexAttribute.TexCoord1,VertexAttribute.TexCoord2};
    static int errors;
    static void Require(bool ok,string context)
    {
        if(ok)return;
        errors++;
        if(errors<=24)Debug.LogError("FOUNDRY FAIL "+context);
    }
    // ShaderHasError alone misses variants which the editor hasn't drawn.
    // Warm the default passes and fog variants on the active graphics API.
    // The strict client builds still own the full cross-backend check.
    static void CompileHaven()
    {
        int shaders=0,variants=0;
        foreach(string file in Directory.GetFiles(Folder,"*.shader",SearchOption.AllDirectories))
        {
            var path=file.Replace('\\','/');
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
            if(!shader){Require(false,path);continue;}
            var material=new Material(shader);
            try
            {
                string[] modes=File.ReadAllText(path).Contains("multi_compile_fog")?
                    new[]{"","FOG_LINEAR","FOG_EXP","FOG_EXP2"}:new[]{""};
                string[] families=shader.name=="BelowTheSurface/Saltglass"?
                    new[]{"","BTS_CASTINGS","BTS_NATURAL","BTS_VISTAS"}:new[]{""};
                foreach(string family in families)
                foreach(string mode in modes)
                {
                    if(family.Length>0)material.EnableKeyword(family);
                    if(mode.Length>0)material.EnableKeyword(mode);
                    for(int i=0;i<material.passCount;i++)
                    {
                        ShaderUtil.CompilePass(material,i,true);
                        Require(ShaderUtil.IsPassCompiled(material,i) && !ShaderUtil.ShaderHasError(shader),
                            path+" "+family+" "+mode+" pass "+i);
                        variants++;
                    }
                    if(mode.Length>0)material.DisableKeyword(mode);
                    if(family.Length>0)material.DisableKeyword(family);
                }
                Require(material.passCount>0 && shader.isSupported,path+" unavailable");
                shaders++;
            }
            finally{UnityEngine.Object.DestroyImmediate(material);}
        }
        Debug.Log($"FOUNDRY SHADERS {shaders} passes requested={variants} graphics={SystemInfo.graphicsDeviceType}");
    }
    static void CheckBedding()
    {
        // Read the catalog's actual references. A good file on disk can
        // still have an obsolete mesh reference in an existing biome.
        var targets=new HashSet<Mesh>();
        int bands=0,triangles=0;
        foreach(var level in BelowTheSurface.Ocean.BiomeCatalog.Current.levels)
        {
            bool rock=false;
            foreach(var table in new[]{level.structures,level.landmarks})
            foreach(var entry in table)
            {
                var mesh=entry.mesh;
                Require(mesh,"missing patch in "+level.title);
                if(!mesh)continue;
                bool arch=mesh.name.Contains("Vault");
                if(!arch && !mesh.name.Contains("Crag"))continue;
                rock=true;
                if(!targets.Add(mesh))continue;
                string name=mesh.name;
                Require(mesh.HasVertexAttribute(VertexAttribute.Color) &&
                    mesh.HasVertexAttribute(VertexAttribute.Normal) && mesh.HasVertexAttribute(VertexAttribute.Tangent) &&
                    mesh.HasVertexAttribute(VertexAttribute.TexCoord0) && mesh.HasVertexAttribute(VertexAttribute.TexCoord1),
                    name+" missing relief data");
                using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var mask=new NativeArray<Vector2>(mesh.vertexCount,Allocator.Temp);
                using var normals=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
                data[0].GetUVs(1,mask);
                data[0].GetNormals(normals);
                int stone=0,free=0,pockets=0,chips=0,cups=0;
                for(int j=0;j<mesh.vertexCount;j++)
                {
                    Vector2 sample=mask[j];
                    float length=normals[j].sqrMagnitude;
                    Require(length>.96f && length<1.04f,name+" invalid normal");
                    if(sample.x==0)continue;
                    if(sample.x==3){chips++;continue;}
                    if(sample.x==4){cups++;continue;}
                    Require(Mathf.Abs(sample.x-2)<.001f && sample.y>=0 && sample.y<=1,name+" mineral exposure");
                    stone++;
                    if(sample.y>.9f)free++;
                    if(sample.y<.7f)pockets++;
                }
                Require(free>0 && pockets>0 && (arch?stone<mesh.vertexCount && chips+cups==0:
                    chips>0 && cups>0 && stone+chips+cups==mesh.vertexCount),
                    name+" distinct sheltered stone and exposed ledges");
                triangles+=(int)mesh.GetIndexCount(0)/3;
            }
            if(rock)bands++;
        }
        Require(targets.Count==17 && bands==8,"rock library references");
        Debug.Log($"FOUNDRY STONE habitats={bands} rocks={targets.Count} triangles={triangles}");
    }
    public static void Run()
    {
        if(!Application.isBatchMode || PlayerSettings.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Isolated batch only");
        errors=0;
        // These surfaces receive MeshColliders after loading. Editor access to
        // mesh data is more permissive than the standalone PhysX cooking path.
        foreach(string asset in new[]{
            "Outcrop","Cove","Skirt","Gallery","Beacon","Grove","Annex","Table","Floes",
            "MarineVaultGrotto","MarineVaultRibs","MarineVaultDrum","MarineSoundingSpring",
            "MarineGannetGallery","MarineGannetCart","MarineGannetCrossing","MarineGannetRubble",
            "MarineMorrowCut","MarineHarpSeal","MarineHarpSpan"})
        {
            var importer=AssetImporter.GetAtPath(Folder+asset+".fbx") as ModelImporter;
            Require(importer && importer.isReadable,asset+" must be readable for player collision cooking");
        }
        int meshes=0,vertices=0;
        long triangles=0;
        var paths=new HashSet<string>();
        foreach(string line in File.ReadLines("Library/PetrelManifest.md"))
        {
            if(!line.StartsWith("| ") || !line.Contains(".blend |"))continue;
            foreach(var piece in line.Split('|')[3].Split(','))
            {
                string path=Folder+"Marine"+piece.Trim()+".fbx";
                Require(paths.Add(path),"duplicate in manifest "+path);
                var art=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Require(art,path);
                if(!art)continue;
                var pieces=art.GetComponentsInChildren<MeshFilter>(true);
                Require(pieces.Length>0,"no surfaces "+path);
                foreach(var filter in pieces)
                {
                    var mesh=filter.sharedMesh;
                    string label=path+" / "+filter.name;
                    Require(mesh && mesh.vertexCount>=3 && mesh.bounds.size.sqrMagnitude>0,label+" geometry");
                    if(!mesh || mesh.vertexCount<3)continue;
                    foreach(var stream in Streams)Require(mesh.HasVertexAttribute(stream),label+" "+stream);
                    var renderer=filter.GetComponent<MeshRenderer>();
                    Require(renderer && renderer.sharedMaterials.Length==mesh.subMeshCount,label+" material slots");
                    for(int m=0;m<mesh.subMeshCount;m++)
                    {
                        uint size=mesh.GetIndexCount(m);
                        Require(mesh.GetTopology(m)==MeshTopology.Triangles && size>=3 && size%3==0,label+" topology");
                        triangles+=size/3;
                    }
                    vertices+=mesh.vertexCount;meshes++;
                    if(!mesh.HasVertexAttribute(VertexAttribute.Normal))continue;
                    // Editor-only readback also works for non-readable shipping meshes.
                    using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
                    using var positions=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
                    using var normals=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
                    data[0].GetVertices(positions);
                    data[0].GetNormals(normals);
                    for(int j=0;j<positions.Length;j++)
                    {
                        float sq=normals[j].sqrMagnitude;
                        if(float.IsFinite(positions[j].sqrMagnitude) && sq>.96f && sq<1.04f)continue;
                        Require(false,label+" invalid position or normal at "+j);
                        break;
                    }
                }
            }
        }
        Require(paths.Count>=424,"incomplete manifest");
        var finish=Resources.Load<Material>("Haven/Saltglass");
        CompileHaven();
        CheckBedding();
        Require(finish && finish.shader.isSupported && !ShaderUtil.ShaderHasError(finish.shader),"Saltglass shader");
        foreach(string map in new[]{"PetrelRelief","PetrelSurface","PetrelRose","PetrelRoseWear","PetrelTwill","PetrelYarn"})
        {
            var texture=Resources.Load<Texture2D>("Haven/"+map);
            var settings=AssetImporter.GetAtPath(Folder+map+".png") as TextureImporter;
            bool normal=map is "PetrelRose" or "PetrelRelief" or "PetrelTwill";
            Require(texture && settings && settings.mipmapEnabled && !settings.sRGBTexture && texture.mipmapCount>1 &&
                texture.width==(map.StartsWith("PetrelRose")?1024:512) && texture.height==texture.width &&
                settings.textureType==(normal?TextureImporterType.NormalMap:TextureImporterType.Default) &&
                finish.GetTexture("_"+map)==texture,map+" import and binding");
        }
        Debug.Log($"FOUNDRY DONE models={paths.Count} meshes={meshes} vertices={vertices} triangles={triangles} issues={errors}");
        if(errors!=0)throw new InvalidOperationException("Haven asset audit failed");
    }
}
#endif
