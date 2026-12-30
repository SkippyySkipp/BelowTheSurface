#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using BelowTheSurface.Ocean;
using UnityEngine;

// Editor batch fixture only. Verify exact triangle multiplicity, winding,
// positions, normals, occlusion, paint and both texture-coordinate channels.
internal static class CoastTileCheck
{
    internal static string[] Models()=>PassageAtlas.Islands.Select(i=>i.Summit).Concat(PassageAtlas.Summits)
            .Concat(Enumerable.Range(0,6).Select(i=>"Divide"+i)).Append("TarnPass")
            .Concat(Enumerable.Range(0,OffshoreBank.Shapes).Select(i=>"Skerry"+i))
            .Concat(Enumerable.Range(0,PassageAtlas.BankOffset+OffshoreBank.Shapes).Select(i=>"Cay"+i.ToString("00")))
            .Distinct().ToArray();

    public static void Run()
    {
        if(!Application.isBatchMode || Application.companyName!="UnchartedIsolatedQA")
            throw new InvalidOperationException("Requires an isolated editor");
        var models=Models();
        int pages=0,triangles=0,vertices=0,indices=0,menu=0;
        foreach(string name in models)
        {
            var source=CoastMesh.Load(name);
            var tiles=CoastTiles.Load(name);
            var vertex=new Dictionary<(Vector3,Vector3,Color32,Vector2,Vector2),int>();
            var trianglesLeft=new Dictionary<(int,int,int),int>();
            void Visit(Mesh m,bool original)
            {
                var p=m.vertices;
                var n=m.normals;
                var c=m.colors32;
                var s=m.uv;
                var r=m.uv2;
                var faces=m.triangles;
                int[] ids=new int[p.Length];
                for(int i=0;i<ids.Length;i++)
                {
                    var key=(p[i],n[i],c[i],s[i],r[i]);
                    if(!vertex.TryGetValue(key,out ids[i]))
                    {
                        if(!original)throw new Exception(name+" changed vertex attributes");
                        ids[i]=vertex.Count;
                        vertex.Add(key,ids[i]);
                    }
                }
                for(int i=0;i<faces.Length;i+=3)
                {
                    var key=(ids[faces[i]],ids[faces[i+1]],ids[faces[i+2]]);
                    int count=trianglesLeft.GetValueOrDefault(key);
                    if(!original && count==0)throw new Exception(name+" extra or reversed triangle");
                    if(!original && count==1)trianglesLeft.Remove(key);
                    else trianglesLeft[key]=count+(original?1:-1);
                }
            }
            Visit(source,true);
            foreach(var tile in tiles.parts)
            {
                int count=(int)tile.GetIndexCount(0);
                if(count<3 || tile.subMeshCount!=1 || count>48000 || tile.vertexCount>12000 ||
                    name=="TarnPass" && count>=4000)throw new Exception(name+" exceeds budget");
                Visit(tile,false);
                pages++;triangles+=count/3;
                vertices=Math.Max(vertices,tile.vertexCount);
                indices=Math.Max(indices,count);
                if(name=="TarnPass")menu=Math.Max(menu,count);
            }
            if(trianglesLeft.Count!=0)throw new Exception(name+" missing geometry");
        }
        Debug.Log($"COAST PASS models {models.Length} pieces {pages} triangles {triangles} max vertices {vertices} indices {indices} menu indices {menu}");
    }
}
#endif
