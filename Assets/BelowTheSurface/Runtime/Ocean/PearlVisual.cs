using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    /// <summary>Local presentation only. The pearl stays centred on the interaction point.</summary>
    internal sealed class PearlVisual : MonoBehaviour
    {
        private Transform upper, lower, pearl;
        private Mesh valve, jewel;
        private Material shell, opal, sparkle;
        private Texture2D palette, glint;

        private void Awake()
        {
            if (Application.isBatchMode) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var luminous = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!lit || !luminous) return;

            // A single colour ramp serves the ridges, milky lining and gilded lips of both valves.
            palette = new Texture2D(8, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            palette.SetPixels32(new Color32[]
            {
                new(24, 26, 75, 255), new(51, 53, 159, 255), new(57, 169, 196, 255), new(134, 246, 201, 255),
                new(147, 80, 177, 255), new(252, 157, 179, 255), new(255, 189, 78, 255), new(255, 248, 214, 255)
            });
            palette.Apply(false, true);
            shell = new Material(lit);
            shell.SetTexture("_BaseMap", palette);
            shell.SetFloat("_Smoothness", .68f);
            shell.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            valve = MakeValve();
            lower = Part("Lower shell", valve, shell);
            upper = Part("Upper shell", valve, shell);
            upper.localPosition = lower.localPosition = Vector3.back * .55f;

            opal = new Material(lit);
            opal.SetColor("_BaseColor", new Color(.93f, .85f, .75f));
            opal.SetFloat("_Smoothness", .54f);
            opal.EnableKeyword("_EMISSION");
            opal.SetColor("_EmissionColor", new Color(.085f, .062f, .038f));
            jewel = MakeOpal();
            pearl = Part("Heart pearl", jewel, opal);
            AddGlints(luminous);
            Animate(0, 0);
        }

        internal void Animate(float time, float open)
        {
            if (!pearl) return;
            float spread = Mathf.SmoothStep(0, 1, open);
            float breath = Mathf.Sin(time * 1.9f);
            lower.localRotation = Quaternion.Euler(12 + spread * 13 + breath, 0, 0);
            upper.localRotation = Quaternion.AngleAxis(-14 - spread * 29 - breath, Vector3.right)
                * Quaternion.AngleAxis(180, Vector3.forward);
            pearl.localScale = Vector3.one * (.187f + .025f * spread + .007f * Mathf.Sin(time * 3.8f));
            pearl.localPosition = new Vector3(0, .027f * breath, .09f * spread);
        }

        private Transform Part(string label, Mesh mesh, Material material)
        {
            var part = new GameObject(label);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part.transform;
        }

        private static Mesh MakeValve()
        {
            // Eleven flutes grow from a narrow hinge. Trace the exterior to the scalloped
            // edge, roll over the lip, then return along the concave inner surface.
            const int steps = 66, stride = steps + 1;
            float[] rings = { 0, .16f, .32f, .5f, .68f, .81f, .91f, .965f, 1 };
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            void Quad(int a, int b, int c, int d)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(c); indices.Add(d); indices.Add(a);
            }
            int last = rings.Length * 2 - 1;
            for (int row = 0; row <= last; row++)
            {
                bool inside = row >= rings.Length;
                float t = rings[inside ? last - row : row];
                for (int i = 0; i <= steps; i++)
                {
                    float u = i * (2f / steps) - 1;
                    float angle = u * 1.62f;
                    float rib = .5f - .5f * Mathf.Cos(i * Mathf.PI / 3);
                    float extension = 1 + .055f * rib * t * t;
                    float x = Mathf.Lerp(.11f * u, .73f * Mathf.Sin(angle) * extension, t);
                    float z = (.74f + .42f * Mathf.Cos(angle)) * t * extension;
                    float bowl = Mathf.Sin(t * Mathf.PI) * (.245f - .18f * u * u);
                    float y = -bowl - t * (.02f + rib * .058f) - (inside ? 0 : .04f);
                    vertices.Add(new Vector3(x, y, z));
                    float shade = inside ? 4 + t + rib * .37f : .24f + (1.2f + t) * rib;
                    if (row == 7) shade = 3;
                    if (row == 8 || row == 9) shade = 6 + rib;
                    uv.Add(new Vector2((shade + .5f) / 8, .5f));
                    int v = vertices.Count - 1;
                    if (row > 0 && i > 0) Quad(v - stride - 1, v - stride, v, v - 1);
                }
            }
            for (int row = 0; row < rings.Length - 1; row++)
            {
                int a = row * stride, b = (last - row) * stride;
                Quad(a, a + stride, b - stride, b);
                Quad(b + steps, b + steps - stride, a + steps + stride, a + steps);
            }
            for (int i = 0; i < steps; i++)
                Quad(i + 1, i, last * stride + i, last * stride + i + 1);
            var mesh = new Mesh { name = "Scalloped valve" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Mesh MakeOpal()
        {
            // Painted crescent reflections stay visible even at midnight in deep water.
            const int rings = 16, sides = 24;
            var vertices = new Vector3[(rings + 1) * sides];
            var colors = new Color[vertices.Length];
            var indices = new List<int>();
            for (int j = 0; j <= rings; j++)
            {
                float lat = (j / (float)rings - .5f) * Mathf.PI;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * (2 * Mathf.PI / sides);
                    int v = j * sides + i;
                    var n = new Vector3(Mathf.Sin(a) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Cos(a) * Mathf.Cos(lat));
                    vertices[v] = n;
                    float gleam = Mathf.Pow(Mathf.Max(0, Vector3.Dot(n, new Vector3(.37f, .48f, .795f))), 46);
                    var tint = Color.Lerp(new Color(.41f, .32f, .91f), new Color(1, .88f, .53f), .5f + n.y * .65f);
                    tint = Color.Lerp(new Color(.22f, .99f, .95f), tint, Mathf.Min(1, Mathf.Abs(n.z) * 3));
                    colors[v] = Color.Lerp(tint, Color.white, gleam);
                    if (j == rings) continue;
                    int next = j * sides + (i + 1) % sides;
                    if (j > 0) { indices.Add(v); indices.Add(next); indices.Add(v + sides); }
                    if (j < rings - 1) { indices.Add(next); indices.Add(next + sides); indices.Add(v + sides); }
                }
            }
            var mesh = new Mesh { name = "Opalescent pearl", vertices = vertices, colors = colors };
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void AddGlints(Shader shader)
        {
            glint = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float dx = Mathf.Abs(x - 15.5f) / 16, dy = Mathf.Abs(y - 15.5f) / 16;
                    float alpha = Mathf.Clamp01((1 - dx - dy - 10 * dx * dy) * 1.7f);
                    glint.SetPixel(x, y, new Color(1, 1, 1, alpha));
                }
            glint.Apply(false, true);
            sparkle = new Material(shader) { renderQueue = 3000 };
            sparkle.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            sparkle.SetTexture("_BaseMap", glint);
            sparkle.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            sparkle.SetFloat("_DstBlend", (float)BlendMode.One);
            sparkle.SetFloat("_ZWrite", 0);
            var motes = new GameObject("Rising glints");
            motes.transform.SetParent(transform, false);
            motes.transform.localPosition = new Vector3(0, -.42f, .24f);
            var stars = motes.AddComponent<ParticleSystem>();
            stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = stars.main;
            main.prewarm = true;
            main.maxParticles = 24;
            main.startLifetime = 2.8f;
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(.065f, .21f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.3f, .84f, .92f, .24f), new Color(1, .82f, .35f, .31f));
            var shape = stars.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .69f;
            var velocity = stars.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = .58f;
            var size = stars.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, 0), new Keyframe(.29f, 1), new Keyframe(.51f, .18f), new Keyframe(.71f, .94f), new Keyframe(1, 0)));
            var renderer = stars.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkle;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            stars.Play();
        }

        private void OnDestroy()
        {
            Destroy(valve); Destroy(jewel);
            Destroy(shell); Destroy(opal); Destroy(sparkle);
            Destroy(palette); Destroy(glint);
        }
    }
}
