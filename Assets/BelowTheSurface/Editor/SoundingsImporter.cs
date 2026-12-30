using System;
using System.IO;
using System.IO.Compression;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Editor
{
    // The Blender publisher applies the local frame, hard normals, custom
    // vertex data and contact bake together. No DCC software in the player.
    [ScriptedImporter(1, "soundings")]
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
            context.SetMainObject(mesh);
        }
    }
}
