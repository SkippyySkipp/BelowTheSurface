using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    // A moving, quality-dependent window of deterministic shoals. The GPU pulses each bell
    // on the wave clock, so clients share the same display without packets.
    internal sealed class LanternJellies : MonoBehaviour
    {
        private const float Cell = 24, FirstDepth = 0;
        // High covers five cells per axis, with at most three bells in each.
        private readonly Matrix4x4[] shoals = new Matrix4x4[5*5*5*3];
        private readonly Matrix4x4[] cleared = new Matrix4x4[5*5*5*3];
        private int radius;
        private Vector3Int previous;
        private float previousSea = float.NaN;
        private int count, lastSeed;
        private Mesh mesh;
        private Material glow;
        private Camera viewer;

        private void LateUpdate()
        {
            if (!viewer || !viewer.isActiveAndEnabled) viewer = Camera.main;
            var ocean = OceanRenderer.Active;
            if (!viewer || !ocean || !ocean.Settings) return;
            float sea = ocean.Settings.waterLevel;
            var eye = viewer.transform.position;
            if (sea - eye.y < FirstDepth - Cell) return;
            if (!mesh)
            {
                // An authored material keeps the instanced shader variant in player builds.
                var template = Resources.Load<Material>("JellyGlow");
                if (!template || !SystemInfo.supportsInstancing) { enabled = false; return; }
                glow = new Material(template) { enableInstancing = true };
                mesh = MakeJelly();
            }
            var cell = Vector3Int.FloorToInt(new Vector3(eye.x, sea - eye.y - FirstDepth, eye.z) / Cell);
            int quality = OceanRenderer.SceneryQuality;
            int reach = quality == 2 ? 2 : 1;
            if (cell != previous || previousSea != sea || lastSeed != ocean.FloorSeed || reach != radius)
            {
                radius = reach;
                lastSeed = ocean.FloorSeed;
                Populate(cell, sea);
            }
            if (count == 0) return;
            glow.SetFloat("_JellyRange",quality == 2 ? 48 : quality == 1 ? 23 : 14);
            glow.SetFloat("_JellyTime", ocean.WaveTime);
            glow.SetFloat("_Haze", RenderSettings.fog ? RenderSettings.fogDensity : 0);
            var batch = new RenderParams(glow) { camera = viewer, layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off };
            for (int i=0;i<count;i++)
            {
                var pose=shoals[i];
                Vector3 p=Boats.DivingBell.Outside(pose.GetColumn(3),3.6f);
                pose.SetColumn(3,new Vector4(p.x,p.y,p.z,1));
                cleared[i]=pose;
            }
            Graphics.RenderMeshInstanced(batch, mesh, 0, cleared, count);
        }

        private void Populate(Vector3Int cell, float sea)
        {
            previous = cell;
            previousSea = sea;
            count = 0;
            for (int x = cell.x - radius; x <= cell.x + radius; x++)
            for (int y = Mathf.Max(0, cell.y - radius); y <= cell.y + radius; y++)
            for (int z = cell.z - radius; z <= cell.z + radius; z++)
            {
                uint seed = unchecked((uint)(x * 73856093 ^ y * 19349663 ^ z * 83492791 ^ lastSeed ^ 321773));
                float Roll()
                {
                    seed ^= seed << 13;
                    seed ^= seed >> 17;
                    seed ^= seed << 5;
                    return (seed & 65535) / 65536f;
                }
                float chance = Roll();
                Vector3 centre = new(x * Cell + 4 + 16 * Roll(), sea - FirstDepth - y * Cell - 3 - 18 * Roll(),
                    z * Cell + 4 + 16 * Roll());
                if (chance >= BiomeCatalog.Current.At(sea-centre.y).jellyChance ||
                    centre.y < Seafloor.Height(centre) + 3) continue;
                float phase = Roll() * Mathf.PI * 2;
                for (int i = 0; i < 3; i++)
                {
                    phase += 2.0944f;
                    var p = centre + new Vector3(Mathf.Cos(phase), Roll() - .5f, Mathf.Sin(phase)) * (1 + Roll());
                    shoals[count++] = Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * (.72f + .6f * Roll()));
                }
            }
        }

        internal static Mesh MakeJelly()
        {
            var points = new List<Vector3>();
            var uv = new List<Vector3>();
            var indices = new List<int>();
            void Stitch(int stride)
            {
                int i = points.Count - 1;
                indices.Add(i-stride-1); indices.Add(i-stride); indices.Add(i);
                indices.Add(i-stride-1); indices.Add(i); indices.Add(i-1);
            }

            // UV.z selects the translucent bell, trailing ribbons or soft inner glow.
            float[] radius = { 0, .13f, .227f, .27f, .246f, .268f };
            float[] height = { .25f, .222f, .154f, .055f, .012f, -.018f };
            for (int r = 0; r < radius.Length; r++)
            for (int j = 0; j <= 24; j++)
            {
                float a = j * Mathf.PI / 12;
                float y = height[r] + (r == 5 ? .021f * Mathf.Cos(8*a) : 0);
                points.Add(new Vector3(Mathf.Cos(a) * radius[r], y, Mathf.Sin(a) * radius[r]));
                uv.Add(new Vector3(j / 24f, r / 5f, 0));
                if (r > 0 && j > 0) Stitch(25);
            }
            for (int i = 0; i < 8; i++)
            for (int k = 0; k <= 10; k++)
            for (int edge = -1; edge <= 1; edge += 2)
            {
                float a = i * Mathf.PI / 4, t = k * .1f;
                float r = i % 2 == 0 ? .105f : .19f;
                points.Add(new Vector3(Mathf.Cos(a) * r, .045f - t * (.83f + .24f * Mathf.Sin(i*7)), Mathf.Sin(a) * r));
                uv.Add(new Vector3(edge, t, 1));
                if (k > 0 && edge > 0) Stitch(2);
            }
            for (int i = 0; i < 4; i++)
            {
                points.Add(Vector3.up * .095f);
                uv.Add(new Vector3(i % 2 * 2 - 1, i / 2 * 2 - 1, 2));
            }
            Stitch(2);
            var result = new Mesh { name = "Lantern jelly" };
            result.SetVertices(points);
            result.SetUVs(0, uv);
            result.SetTriangles(indices, 0);
            result.bounds = new Bounds(Vector3.zero, new Vector3(4, 4, 4));
            result.UploadMeshData(true);
            return result;
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (glow) Destroy(glow);
        }
    }
}
