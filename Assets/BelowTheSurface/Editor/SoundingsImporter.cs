using System;
using System.IO;
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using System.IO.Compression;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Editor
{
    // The Blender publisher applies the local frame, hard normals, custom
    // vertex data and contact bake together. No DCC software in the player.
    [ScriptedImporter(2, "soundings")]
    public sealed class SoundingsImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            using var file = File.OpenRead(context.assetPath);
            using var stream = new DeflateStream(file, CompressionMode.Decompress);
            using var data = new BinaryReader(stream);
            if (data.ReadUInt32() != 0x31444e53) throw new InvalidDataException("Expected an SND1 mesh");
            int count = data.ReadInt32(), indices = data.ReadInt32();
            if (count < 3 || count > 2000000 || indices <= 0 || indices > 12000000 || indices%3 != 0)
                throw new InvalidDataException("Invalid Soundings mesh dimensions");

            var packed = data.ReadBytes(count * 64);
            if (packed.Length != count * 64) throw new EndOfStreamException();
            var src = new float[count * 16];
            Buffer.BlockCopy(packed, 0, src, 0, packed.Length);
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var pigment = new Color32[count];
            var surface = new Vector2[count];
            var relief = new Vector2[count];
            var roots = new Vector2[count];
            for (int i = 0, k = 0; i < count; ++i, k += 16)
            {
                points[i] = new Vector3(src[k], src[k+1], src[k+2]);
                normals[i] = new Vector3(src[k+3], src[k+4], src[k+5]).normalized;
                pigment[i] = new Color(src[k+6], src[k+7], src[k+8], src[k+9]);
                surface[i] = new Vector2(src[k+10], src[k+11]);
                relief[i] = new Vector2(src[k+12], src[k+13]);
                roots[i] = new Vector2(src[k+14], src[k+15]);
            }
            var faces = new int[indices];
            var bytes = data.ReadBytes(indices * 4);
            if (bytes.Length != indices * 4 || stream.ReadByte() >= 0) throw new InvalidDataException("Invalid index data");
            Buffer.BlockCopy(bytes, 0, faces, 0, bytes.Length);
            foreach (int i in faces) if ((uint)i >= count) throw new InvalidDataException("Invalid triangle");
            var mesh = new Mesh {
                name = Path.GetFileNameWithoutExtension(context.assetPath),
                indexFormat = count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = points, normals = normals, colors32 = pigment,
                uv = surface, uv2 = relief, triangles = faces
            };
            if (mesh.name == "FirstLight") mesh.uv3 = roots;
            mesh.RecalculateBounds();
            context.AddObjectToAsset("mark", mesh);
            if (Tiles(mesh.name)) BakeTiles(context,mesh,points,normals,pigment,surface,relief,faces);
            context.SetMainObject(mesh);
        }

        static bool Tiles(string id) =>
            id is "KeeperPoint" or "WestWood" or "Cascade" or "GullArch" or "LanternArch"
            or "HighFalls" or "Seracs" or "IceWall" or "TarnPass" ||
            id.StartsWith("Divide",StringComparison.Ordinal) || id.StartsWith("Crown",StringComparison.Ordinal) ||
            id.StartsWith("Folded",StringComparison.Ordinal) || id.StartsWith("Skerry",StringComparison.Ordinal) ||
            id.StartsWith("Cay",StringComparison.Ordinal);

        // Partition in the importer once. A Morton key groups adjacent triangles
        // without slicing them. An edge shared by two pages gets the very same
        // position, split normal, material coordinates and baked occlusion.
        static int Spread(int v)
        {
            v=(v|v<<8)&0x00ff00ff;
            v=(v|v<<4)&0x0f0f0f0f;
            v=(v|v<<2)&0x33333333;
            return (v|v<<1)&0x55555555;
        }

        static void BakeTiles(AssetImportContext context,Mesh source,Vector3[] p,Vector3[] n,
            Color32[] c,Vector2[] uv,Vector2[] relief,int[] indices)
        {
            var output=ScriptableObject.CreateInstance<CoastTiles>();
            output.name=source.name+" Coast";
            int maxIndices=source.name=="TarnPass" ? 3999 : 48000;
            const int maxVertices=12000;
            if(p.Length<=maxVertices && indices.Length<=maxIndices)
                output.parts=new[]{source};
            else
            {
                var size=source.bounds.size;
                var min=source.bounds.min;
                var order=new long[indices.Length/3];
                for(int i=0;i<order.Length;i++)
                {
                    int t=3*i;
                    var center=(p[indices[t]]+p[indices[t+1]]+p[indices[t+2]])/3f-min;
                    int x=Spread((int)(Mathf.Clamp01(center.x/Mathf.Max(size.x,.001f))*32767));
                    int z=Spread((int)(Mathf.Clamp01(center.z/Mathf.Max(size.z,.001f))*32767));
                    order[i]=((long)(x|(z<<1))<<32)|(uint)t;
                }
                Array.Sort(order);
                var parts=new List<Mesh>();
                var local=new int[p.Length]; // one-based so zero represents an unseen vertex
                var original=new List<int>(maxVertices);
                var vertices=new List<Vector3>(maxVertices);
                var normals=new List<Vector3>(maxVertices);
                var colors=new List<Color32>(maxVertices);
                var surface=new List<Vector2>(maxVertices);
                var details=new List<Vector2>(maxVertices);
                var faces=new List<int>(maxIndices);
                void Flush()
                {
                    if(faces.Count==0)return;
                    var tile=new Mesh {name=source.name+" "+parts.Count};
                    tile.SetVertices(vertices);
                    tile.SetNormals(normals);
                    tile.SetColors(colors);
                    tile.SetUVs(0,surface);
                    tile.SetUVs(1,details);
                    tile.SetTriangles(faces,0);
                    context.AddObjectToAsset("tile"+parts.Count,tile);
                    parts.Add(tile);
                    foreach(int vertex in original)local[vertex]=0;
                    original.Clear();vertices.Clear();normals.Clear();colors.Clear();
                    surface.Clear();details.Clear();faces.Clear();
                }
                foreach(long key in order)
                {
                    if(faces.Count+3>maxIndices || vertices.Count+3>maxVertices)Flush();
                    int t=unchecked((int)key);
                    for(int j=0;j<3;j++)
                    {
                        int v=indices[t+j];
                        if(local[v]==0)
                        {
                            original.Add(v);
                            vertices.Add(p[v]);normals.Add(n[v]);colors.Add(c[v]);
                            surface.Add(uv[v]);details.Add(relief[v]);
                            local[v]=vertices.Count;
                        }
                        faces.Add(local[v]-1);
                    }
                }
                Flush();
                output.parts=parts.ToArray();
            }
            context.AddObjectToAsset("coast",output);
        }
    }
}
