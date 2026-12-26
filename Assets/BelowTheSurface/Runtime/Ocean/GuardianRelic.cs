using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // Each site's five sockets share one mesh and one set of surface maps.
    internal sealed class GuardianRelic : System.IDisposable
    {
        internal readonly Mesh mesh;
        internal readonly Material material;

        internal GuardianRelic(LegendHunt hunt)
        {
            mesh = LoadMesh(hunt);
            mesh.UploadMeshData(true);
            material = new Material(Resources.Load<Shader>("GuardianLoot/Relic")) { name = hunt.relic };
            material.SetTexture("_Pigment", Resources.Load<Texture2D>(hunt.Art + "Color"));
            material.SetTexture("_Relief", Resources.Load<Texture2D>(hunt.Art + "Normal"));
            material.SetTexture("_Finish", Resources.Load<Texture2D>(hunt.Art + "Finish"));
        }

        // ArtSource/Legends/relics.py exports split normals and UV seams in Unity axes.
        internal static Mesh LoadMesh(LegendHunt hunt)
        {
            var file = Resources.Load<TextAsset>(hunt.Art);
            using var input = new BinaryReader(new MemoryStream(file.bytes, false));
            int count = input.ReadInt32(), indices = input.ReadInt32();
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var faces = new int[indices];
            Vector3 ReadVector() => new(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            for (int i = 0; i < count; i++)
            {
                points[i] = ReadVector();
                normals[i] = ReadVector();
                // LookRotation points +Z at the diver. Preserve the handedness
                // of the photographed face, including the curved tooth tip.
                points[i].x *= -1;
                normals[i].x *= -1;
                uv[i] = new Vector2(input.ReadSingle(), input.ReadSingle());
            }
            for (int i = 0; i < indices; i += 3)
            {
                faces[i] = input.ReadInt32();
                faces[i+2] = input.ReadInt32();
                faces[i+1] = input.ReadInt32();
            }
            var mesh = new Mesh { name = hunt.relic, vertices = points, normals = normals, uv = uv, triangles = faces };
            mesh.RecalculateTangents();
            return mesh;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
