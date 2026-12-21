using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // +Z is the nose. The host moves the root, the jaw and fins move locally.
    internal sealed class ReefSharkVisual : MonoBehaviour
    {
        private Transform[] rig;
        private Mesh mesh;
        private Texture2D palette;
        private Material skin;
        private float phase, lastTime;

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            Transform Bone(string label, Transform parent, float z, float x = 0, float y = 0)
            {
                var bone = new GameObject(label).transform;
                bone.SetParent(parent, false);
                bone.localPosition = new Vector3(x, y, z);
                return bone;
            }
            var chest = Bone("Chest", transform, 0);
            var spine = Bone("Spine", chest, -.06f);
            var stalk = Bone("Tail stalk", spine, -.51f);
            rig = new[] { chest, spine, stalk, Bone("Crescent tail", stalk, -.51f),
                Bone("Left fin", chest, .44f, -.27f, -.12f), Bone("Right fin", chest, .44f, .27f, -.12f),
                Bone("Mandible", chest, 1.15f, 0,-.135f) };

            mesh = Shape.Make();
            mesh.bindposes = System.Array.ConvertAll(rig, joint => joint.worldToLocalMatrix * transform.localToWorldMatrix);
            mesh.UploadMeshData(true);
            palette = new Texture2D(Colours.Length, 1, TextureFormat.RGBA32, false)
                { name = "Blacktip colours", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            palette.SetPixels32(Colours);
            palette.Apply(false, true);
            skin = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Reef blacktip" };
            skin.SetTexture("_BaseMap", palette);
            // Keep the pale countershading legible at night without lighting the water.
            skin.EnableKeyword("_EMISSION");
            skin.SetTexture("_EmissionMap", palette);
            skin.SetColor("_EmissionColor", new Color(.1f, .16f, .22f));
            skin.SetFloat("_Smoothness", .38f);
            var body = gameObject.AddComponent<SkinnedMeshRenderer>();
            body.sharedMesh = mesh;
            body.bones = rig;
            body.rootBone = chest;
            body.localBounds = new Bounds(Vector3.zero, new Vector3(3.2f, 2, 4));
            body.sharedMaterial = skin;
            body.shadowCastingMode = ShadowCastingMode.Off;
            body.quality = SkinQuality.Bone2;
        }

        internal void Animate(float time, float intensity, float open = 0)
        {
            if (rig == null) return;
            float effort = Mathf.Clamp01(intensity);
            phase += Mathf.Clamp(time - lastTime, 0, .1f) * (4.4f + 5.7f * effort);
            lastTime = time;
            float sweep = .74f + .33f * effort;
            rig[0].localRotation = Quaternion.Euler(0, 2.8f * Mathf.Sin(phase), 2 * Mathf.Sin(phase * .5f));
            for (int i = 1; i <= 3; i++)
                rig[i].localRotation = Quaternion.Euler(0, (i * 7 + 2) * sweep * Mathf.Sin(phase - i * .92f), 0);
            float bank = 5 * Mathf.Sin(.73f * phase) - 9 * effort;
            rig[4].localRotation = Quaternion.Euler(0, -6 * effort, -bank);
            rig[5].localRotation = Quaternion.Euler(0,  6 * effort,  bank);
            rig[6].localRotation = Quaternion.Slerp(rig[6].localRotation,
                Quaternion.Euler(29*open,0,0),1-Mathf.Exp(-Time.deltaTime*19));
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (palette) Destroy(palette);
            if (skin) Destroy(skin);
        }

        private enum Paint { Tip, Crown, Slate, Reef, Silver, Belly, Amber, Glint }
        private static readonly Color32[] Colours =
        {
            new(12, 24, 43, 255), new(39, 67, 92, 255), new(61, 105, 133, 255), new(71, 161, 170, 255),
            new(150, 202, 203, 255), new(236, 242, 221, 255), new(255, 174, 57, 255), new(255, 255, 255, 255)
        };

        private sealed class Shape
        {
            private readonly List<Vector3> points = new();
            private readonly List<Vector2> uv = new();
            private readonly List<BoneWeight> weights = new();
            private readonly List<int> indices = new();
            private int wing;

            // Blend adjacent joints along the spine. Fin roots are buried in the chest.
            private void Vertex(Vector3 p, Paint colour)
            {
                float joint = wing == 0 ? Mathf.Clamp((.16f - p.z) / .51f, 0, 3) : wing;
                int nearest = Mathf.RoundToInt(joint);
                float blend = Mathf.Abs(joint - nearest);
                weights.Add(new BoneWeight { boneIndex0 = nearest, boneIndex1 = nearest > joint
                    ? Mathf.FloorToInt(joint) : Mathf.CeilToInt(joint), weight0 = 1 - blend, weight1 = blend });
                indices.Add(points.Count);
                points.Add(p);
                uv.Add(new Vector2(((int)colour + .5f) / Colours.Length, .5f));
            }

            private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outwards, Paint colour)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outwards) < 0) (b, c) = (c, b);
                Vertex(a, colour);
                Vertex(b, colour);
                Vertex(c, colour);
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outwards, Paint colour)
            {
                Face(a, b, c, outwards, colour);
                Face(a, c, d, outwards, colour);
            }

            // Stations from the broad nose through the narrow caudal peduncle.
            private static readonly (float z, float width, float height, float lift)[] Sections =
            {
                (1.75f,.045f,.027f,.015f), (1.66f,.153f,.083f,.012f), (1.43f,.248f,.163f,0),
                (1.15f,.291f,.226f,0), (.87f,.314f,.281f,0), (.55f,.332f,.321f,0),
                (.26f,.322f,.324f,0), (-.08f,.28f,.28f,0), (-.47f,.195f,.212f,0),
                (-.81f,.116f,.137f,.008f), (-1.07f,.07f,.09f,.025f), (-1.22f,.064f,.082f,.047f)
            };

            private void Flank(int side)
            {
                Vector2[] contour = { new(0,1), new(.54f,.85f), new(.87f,.5f), new(.98f,.2f), new(1,0),
                    new(.975f,-.24f), new(.79f,-.6f), new(.48f,-.87f), new(0,-1) };
                Paint[] tones = { Paint.Crown, Paint.Crown, Paint.Slate, Paint.Reef, Paint.Silver,
                    Paint.Belly, Paint.Belly, Paint.Belly };
                Vector3 At(int i, int j)
                {
                    var s = Sections[i];
                    return new Vector3(side * s.width * contour[j].x, s.lift + s.height * contour[j].y, s.z);
                }
                for (int j = 0; j < tones.Length; j++)
                {
                    for (int i = 1; i < Sections.Length; i++)
                    {
                        wing = j >= 6 && i <= 3 ? 6 : 0;
                        Quad(At(i-1,j), At(i,j), At(i,j+1), At(i-1,j+1),
                            new Vector3(side, contour[j].y + contour[j+1].y, 0), tones[j]);
                    }
                    wing = j >= 6 ? 6 : 0;
                    Face(At(0,j), At(0,j+1), new Vector3(0,.015f,1.751f), Vector3.forward, tones[j]);
                    wing = 0;
                    int tail = Sections.Length - 1;
                    Face(At(tail,j), At(tail,j+1), new Vector3(0,.047f,-1.25f), Vector3.back, tones[j]);
                }

                // Two independent dark palate surfaces and interlocking serrations
                // along the seam. Keep the jaw hinge at the third station.
                for (int row=0; row<2; row++)
                {
                    wing = row==0 ? 0 : 6;
                    Vector3 inward = row==0 ? Vector3.down : Vector3.up;
                    for (int i=1; i<=3; i++)
                    {
                        Vector3 a=At(i-1,6), b=At(i,6);
                        Quad(a,b,new Vector3(0,b.y,b.z),new Vector3(0,a.y,a.z),inward,Paint.Tip);
                        for (int k=0; k<4; k++)
                        {
                            Vector3 root=Vector3.Lerp(a,b,(k+.33f+row*.26f)/4);
                            Vector3 tip=root+inward*(.035f+.009f*(k%2))-Vector3.forward*.014f;
                            Vector3 width=(b-a)*.088f;
                            Face(root-width,root+width,tip,Vector3.right*side,Paint.Glint);
                            Face(root-width,root+width,tip,Vector3.left*side,Paint.Belly);
                        }
                    }
                }
                wing = 0;

                // Fit the gills and smile directly to the same cross sections as the body.
                Vector3 OnSide(int i, int j, float t) =>
                    Vector3.Lerp(At(i,j), At(i+1,j), t) + Vector3.right * (side * .004f);
                Vector3 normal = Vector3.right * side;
                for (int i = 0; i < 5; i++)
                {
                    float t = .07f + i * .18f;
                    Quad(OnSide(4,2,t), OnSide(4,4,t+.028f), OnSide(4,5,t+.14f),
                        OnSide(4,4,t+.10f), normal, Paint.Tip);
                }
                Face(OnSide(1,6,0), OnSide(1,6,1), OnSide(1,6,1) + Vector3.down * .024f, normal, Paint.Tip);
                Face(OnSide(2,6,0), OnSide(2,6,0) + Vector3.down * .024f, OnSide(2,6,.84f) +
                    new Vector3(.026f * side, .044f, 0), normal, Paint.Tip);

                Vector3 eye = OnSide(2,3,.3f);
                void Disc(Vector3 centre, float radius, Paint shade)
                {
                    Vector3 Edge(int k) => centre + (Vector3.up * Mathf.Sin(k * Mathf.PI/5) +
                        new Vector3(-.18f * side,0,1) * Mathf.Cos(k * Mathf.PI/5)) * radius;
                    for (int k = 0; k < 10; k++) Face(centre, Edge(k), Edge(k+1), normal, shade);
                }
                Disc(eye + normal * .005f, .059f, Paint.Tip);
                Disc(eye + normal * .009f, .047f, Paint.Amber);
                Disc(eye + normal * .013f, .034f, Paint.Tip);
                Disc(eye + normal * .017f + new Vector3(0,.015f,.015f), .011f, Paint.Glint);
            }

            // Each swept foil has a raised leading ridge, concave trailing edge and dark tip.
            private void Fin(Vector3 root, Vector3 bend, Vector3 tip, float chord, float thickness, bool paired = false)
            {
                Vector3 ridge = (paired ? Vector3.up : Vector3.right) * thickness;
                Vector3[] Section(Vector3 at, float f) => new[] { at + Vector3.forward * (.4f * chord * f),
                    at + ridge * f, at - Vector3.forward * (.6f * chord * f), at - ridge * f };
                var first = Section(root, 1);
                var second = Section(bend, .46f);
                var last = Section(Vector3.Lerp(bend, tip, .58f), .24f);
                for (int i = 0; i < 4; i++)
                {
                    int j = (i+1)%4;
                    Vector3 outwards = first[i] + first[j] - 2 * root;
                    Quad(first[i], first[j], second[j], second[i], outwards,
                        paired && i >= 2 ? Paint.Silver : i == 1 || i == 2 ? Paint.Slate : Paint.Crown);
                    Quad(second[i], second[j], last[j], last[i], outwards, Paint.Reef);
                    Face(last[i], last[j], tip, outwards, Paint.Tip);
                }
            }

            public static Mesh Make()
            {
                var shape = new Shape();
                shape.Flank(-1);
                shape.Flank(1);
                shape.Fin(new(0,.22f,.16f), new(0,.515f,.014f), new(0,.77f,-.166f), .56f, .071f);
                shape.Fin(new(0,.10f,-.79f), new(0,.19f,-.84f), new(0,.248f,-.94f), .2f, .026f);
                shape.Fin(new(0,.038f,-1.16f), new(0,.37f,-1.43f), new(0,.688f,-1.75f), .4f, .065f);
                shape.Fin(new(0,.05f,-1.16f), new(0,-.222f,-1.32f), new(0,-.427f,-1.57f), .36f, .058f);
                foreach (int s in new[] { -1, 1 })
                {
                    shape.wing = 0;
                    shape.Fin(new(s*.115f,-.12f,-.4f), new(s*.22f,-.187f,-.506f), new(s*.294f,-.211f,-.69f), .24f, .032f, true);
                    shape.wing = s < 0 ? 4 : 5;
                    shape.Fin(new(s*.215f,-.103f,.478f), new(s*.65f,-.205f,.24f), new(s*.992f,-.305f,-.112f), .47f, .052f, true);
                }
                var result = new Mesh { name = "Reef blacktip" };
                result.SetVertices(shape.points);
                result.SetUVs(0, shape.uv);
                result.SetTriangles(shape.indices, 0);
                result.boneWeights = shape.weights.ToArray();
                result.RecalculateNormals();
                return result;
            }
        }
    }
}
