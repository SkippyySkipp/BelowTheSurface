using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // The bite point is the origin. Both silhouettes fit the same rig, with a rigid
    // skull, a hinged lower lip and a travelling wave down the spine towards -Z.
    internal sealed class DeepPredatorVisual : MonoBehaviour
    {
        private const int Jaw = 8, Lure = 9;
        private const float Hinge = .94f;
        private readonly Transform[] joints = new Transform[Lure + 1];
        private readonly Mesh[] shapes = new Mesh[2];
        private SkinnedMeshRenderer body;
        private Texture2D palette, glow;
        private Material skin;
        private float phase, gape;

        private static Vector3 Pivot(int i) => i switch
        {
            0 => Vector3.zero,
            Jaw => Vector3.back * Hinge,
            Lure => new Vector3(0, .88f, -1),
            _ => Vector3.back * (1 + .5f * i)
        };

        private void BuildRig()
        {
            for (int i = 0; i < joints.Length; i++)
            {
                int parent = i > 0 && i < Jaw ? i - 1 : 0;
                var joint = new GameObject(i == Jaw ? "Mandible" : i == Lure ? "Lure" : $"Spine {i}").transform;
                joint.SetParent(i == 0 ? transform : joints[parent], false);
                joint.localPosition = Pivot(i) - Pivot(parent);
                joints[i] = joint;
            }
            palette = Swatches(Colours);
            var emission = (Color32[])Colours.Clone();
            for (int i = 0; i < (int)Paint.Cyan; i++)
                emission[i] = (Color)emission[i] * (i == (int)Paint.Fang ? .36f : .54f);
            glow = Swatches(emission);
            skin = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Deep predator" };
            skin.SetTexture("_BaseMap", palette);
            skin.SetFloat("_Smoothness", .52f);
            skin.EnableKeyword("_EMISSION");
            skin.SetTexture("_EmissionMap", glow);
            body = gameObject.AddComponent<SkinnedMeshRenderer>();
            body.bones = joints;
            body.rootBone = joints[0];
            body.quality = SkinQuality.Bone2;
            body.sharedMaterial = skin;
            body.shadowCastingMode = ShadowCastingMode.Off;
        }

        internal void Pose(bool angler, bool threatening, bool rushing)
        {
            if (Application.isBatchMode) return;
            if (!body) BuildRig();
            int index = angler ? 1 : 0;
            if (!shapes[index]) shapes[index] = new Shape(angler).Make();
            if (body.sharedMesh != shapes[index])
            {
                body.sharedMesh = shapes[index];
                body.localBounds = new Bounds(new Vector3(0, .4f, -2.3f), new Vector3(6, 5, 6.5f));
            }

            float dt = Mathf.Min(.1f, Time.deltaTime);
            phase += dt * (angler ? 2.3f : 4.4f) * (rushing ? 2.3f : threatening ? 1.4f : 1);
            gape = Mathf.MoveTowards(gape, rushing ? 1 : threatening ? .76f : 0, dt * 4);
            joints[0].localRotation = Quaternion.Euler(-4 * gape, 2 * Mathf.Sin(phase), 4 * Mathf.Sin(.56f * phase));
            for (int i = 1; i < Jaw; i++)
            {
                float bend = angler ? Mathf.Max(0, 5 * i - 15) : 14 + 1.6f * i;
                joints[i].localRotation = Quaternion.Euler(0, bend * Mathf.Sin(phase - i * 1.19f), 0);
            }
            joints[Jaw].localRotation = Quaternion.Euler(4 + (angler ? 26 : 38) * gape + 3 * Mathf.Sin(phase), 0, 0);
            if (angler) joints[Lure].localRotation = Quaternion.Euler(5 * Mathf.Sin(phase), 0, 8 * Mathf.Cos(.75f * phase));
            skin.SetColor("_EmissionColor", Color.white * (1.5f + gape + .25f * Mathf.Cos(phase)));
        }

        private void OnDestroy()
        {
            foreach (var shape in shapes) if (shape) Destroy(shape);
            if (palette) Destroy(palette);
            if (glow) Destroy(glow);
            if (skin) Destroy(skin);
        }

        private enum Paint { Ink, Hide, Scale, Belly, Fin, Throat, Gum, Fang, Cyan, Amber, Hot }
        private static readonly Color32[] Colours =
        {
            new(9,7,19,255), new(31,27,54,255), new(36,81,95,255), new(72,113,122,255),
            new(90,49,76,255), new(50,7,29,255), new(154,47,69,255), new(232,239,198,255),
            new(31,239,255,255), new(255,151,26,255), new(255,241,150,255)
        };

        private static Texture2D Swatches(Color32[] colours)
        {
            var map = new Texture2D(colours.Length, 1, TextureFormat.RGBA32, false)
                { name = "Deep predator colours", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            map.SetPixels32(colours);
            map.Apply(false, true);
            return map;
        }

        private sealed class Shape
        {
            private readonly bool angler;
            private readonly List<Vector3> vertices = new();
            private readonly List<Vector2> uv = new();
            private readonly List<BoneWeight> weights = new();
            private readonly List<int> indices = new();
            private int hinge;

            public Shape(bool angler) => this.angler = angler;

            private void Vertex(Vector3 p, Paint colour)
            {
                float joint = Mathf.Clamp((-p.z - 1) * 2, 0, Jaw - 1);
                if (hinge == Lure || (hinge == Jaw && p.z > -Hinge)) joint = hinge;
                int nearest = Mathf.RoundToInt(joint);
                float blend = Mathf.Abs(joint - nearest);
                weights.Add(new BoneWeight { boneIndex0 = nearest, weight0 = 1 - blend,
                    boneIndex1 = nearest > joint ? Mathf.FloorToInt(joint) : Mathf.CeilToInt(joint), weight1 = blend });
                indices.Add(vertices.Count);
                vertices.Add(p);
                uv.Add(new Vector2(((int)colour + .5f) / Colours.Length, .5f));
            }

            private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Paint colour)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) (b, c) = (c, b);
                Vertex(a, colour);
                Vertex(b, colour);
                Vertex(c, colour);
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Paint colour)
            {
                Face(a, b, c, outward, colour);
                Face(a, c, d, outward, colour);
            }

            private void Spike(Vector3 a, Vector3 b, Vector3 c, Vector3 tip, Paint colour)
            {
                Face(a, b, tip, a - c, colour);
                Face(b, c, tip, b - a, colour);
                Face(c, a, tip, c - b, colour);
                Face(a, b, c, a - tip, colour);
            }

            private void Orb(Vector3 centre, Vector3 size, Paint colour)
            {
                Vector3 Edge(int i) => centre + new Vector3(size.x * Mathf.Cos(i * Mathf.PI / 4), 0,
                    size.z * Mathf.Sin(i * Mathf.PI / 4));
                for (int i = 0; i < 8; i++)
                {
                    Face(Edge(i), Edge(i+1), centre + Vector3.up * size.y, Vector3.up, colour);
                    Face(Edge(i), Edge(i+1), centre - Vector3.up * size.y, Vector3.down, colour);
                }
            }

            // Mirrored half-rings. Index 5 is the corner of the mouth.
            private static readonly Vector2[] Arc =
            {
                new(0,1), new(.38f,.94f), new(.71f,.71f), new(.92f,.4f), new(.99f,.17f),
                new(1,0), new(.98f,-.21f), new(.9f,-.45f), new(.7f,-.72f), new(.38f,-.94f), new(0,-1)
            };
            private static readonly float[] Eel = { .25f,.235f,.22f,.21f,.19f,.165f,.132f,.1f,.065f,.03f,0 };
            private static readonly float[] Angler = { 1.13f,1.17f,1.1f,.94f,.74f,.54f,.36f,.21f,.14f,.12f,0 };

            private void Flank(int side)
            {
                var widths = angler ? Angler : Eel;
                var normal = Vector3.right * side;
                var hide = angler ? Paint.Hide : Paint.Scale;
                Vector3 Ring(int i, int j) => new(side * Arc[j].x * widths[i],
                    Arc[j].y * widths[i] * (angler ? .92f : 1.14f), -1.25f - .36f * i);
                Vector3 Hood(int j) => new(side * Arc[j].x * (angler ? 1.06f : .246f),
                    Arc[j].y * (angler ? 1.04f : .26f), -.38f - .56f * Arc[j].x * Arc[j].x);
                Vector3 Lip(int j) => new(side * Arc[j].x * (angler ? .93f : .2f),
                    Arc[j].y * (angler ? .54f : .104f), -Hinge * Mathf.Pow(Arc[j].x, angler ? 4 : 2));
                Vector3 Gum(int j) => Vector3.Scale(Lip(j), new Vector3(.91f, .83f, 1));
                var throat = Vector3.back * 1.2f;
                for (int j = 0; j < Arc.Length - 1; j++)
                {
                    int k = j + 1;
                    bool lower = j >= 5;
                    hinge = lower ? Jaw : 0;
                    var outwards = normal + Vector3.up * Arc[j].y;
                    Quad(Ring(0,j), Ring(0,k), Hood(k), Hood(j), outwards, hide);
                    Quad(Hood(j), Hood(k), Lip(k), Lip(j), outwards + Vector3.forward, lower ? Paint.Fin : hide);
                    Quad(Lip(j), Lip(k), Gum(k), Gum(j), Vector3.forward, Paint.Gum);
                    Face(Gum(j), Gum(k), throat, Vector3.forward, Paint.Throat);

                    // Stagger long and short fangs along the actual polygonal rim.
                    for (int t = 0; t < 2; t++)
                    {
                        var a = Vector3.Lerp(Gum(j), Gum(k), t * .5f + .07f);
                        var b = Vector3.Lerp(Gum(j), Gum(k), t * .5f + .41f);
                        var mid = .5f * (a + b);
                        float length = Mathf.Abs(mid.y) * (t == 0 ? 1.18f : .72f);
                        Spike(a, b, mid + Vector3.back * (angler ? .09f : .024f),
                            mid + new Vector3(-side * .16f, lower ? 1 : -1, -.29f) * length, Paint.Fang);
                    }
                    hinge = 0;
                    int tail = widths.Length - 2;
                    for (int i = 0; i < tail; i++)
                    {
                        var colour = j < 2 ? Paint.Hide : j >= 7 ? Paint.Belly : hide;
                        if (j == 4 && i % 4 != 3) colour = angler ? Paint.Fin : Paint.Cyan;
                        Quad(Ring(i,j), Ring(i,k), Ring(i+1,k), Ring(i+1,j), outwards, colour);
                    }
                    Face(Ring(tail,j), Ring(tail,k), Ring(tail + 1,j), outwards, hide);
                }

                float r = angler ? .205f : .069f;
                var eye = Hood(2);
                var look = (normal * .55f + Vector3.forward * .83f) * r;
                Orb(eye, Vector3.one * r, Paint.Ink);
                Orb(eye + look * .51f, Vector3.one * (.69f * r), angler ? Paint.Amber : Paint.Cyan);
                Orb(eye + look * 1.05f, new Vector3(.16f,.52f,.16f) * r, Paint.Ink);
                Spike(Hood(1), Hood(2), Ring(0,2), eye + new Vector3(side, 2.3f, -2) * r, hide);
                if (angler)
                    for (int i = 0; i < 3; i++)
                        Spike(Ring(i,5), Ring(i,7), Ring(i+1,6),
                            new Vector3(side * (1.9f - .17f * i), -.35f - .32f * i, -2.86f - .18f * i), Paint.Fin);
            }

            private void Lantern()
            {
                hinge = Lure;
                Vector3 Stem(int i) => new(0, .88f + 1.13f * Mathf.Sin(i * Mathf.PI / 11),
                    -.39f - .61f * Mathf.Cos(i * Mathf.PI / 11));
                Vector3 Edge(int i, int j) => Stem(i) + .037f * (Vector3.right * Mathf.Cos(j * Mathf.PI / 3) +
                    Vector3.Cross(Stem(i+1) - Stem(i-1), Vector3.right).normalized * Mathf.Sin(j * Mathf.PI / 3));
                for (int i = 0; i < 9; i++)
                for (int j = 0; j < 6; j++)
                    Quad(Edge(i,j), Edge(i+1,j), Edge(i+1,j+1), Edge(i,j+1), Edge(i,j) - Stem(i), Paint.Fin);
                Orb(Stem(9), new Vector3(.16f,.23f,.16f), Paint.Amber);
                Orb(Stem(9) + Vector3.down * .12f, Vector3.one * .115f, Paint.Hot);
                hinge = 0;
            }

            public Mesh Make()
            {
                Flank(-1);
                Flank(1);
                var widths = angler ? Angler : Eel;
                for (int i = 0; i < 9; i++)
                {
                    var basePoint = new Vector3(0, widths[i] * (angler ? .8f : 1), -1.25f - .36f * i);
                    var ridge = Vector3.right * widths[i] * .22f;
                    Spike(basePoint - ridge, basePoint + ridge, basePoint + Vector3.back * .48f,
                        basePoint + new Vector3(0, widths[i] * (i % 2 == 0 ? .72f : .47f), -.56f),
                        angler ? Paint.Fin : Paint.Scale);
                }
                if (angler)
                {
                    Lantern();
                    for (int side = -1; side <= 1; side += 2)
                        Spike(new(-.09f,0,-4), new(.09f,0,-4), new(0,side * .05f,-4.78f),
                            new(0,side * .72f,-5.08f), Paint.Fin);
                }
                var mesh = new Mesh { name = angler ? "Abyssal angler" : "Ribbon eel" };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.boneWeights = weights.ToArray();
                var bind = new Matrix4x4[Lure + 1];
                for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(-Pivot(i));
                mesh.bindposes = bind;
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
