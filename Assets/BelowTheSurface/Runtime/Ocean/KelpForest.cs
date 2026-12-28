using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BelowTheSurface.Ocean
{
    [DisallowMultipleComponent]
    public sealed class KelpForest : MonoBehaviour
    {
        public int VisibleSegments { get; private set; }
        public int VisibleTriangles { get; private set; }

#if UNITY_EDITOR || !UNITY_SERVER
        [SerializeField] private Camera viewer;
        [SerializeField] private Material material;
        [Tooltip("Ribbon, broad and crown, with near and distant mesh for each.")]
        [SerializeField] private Mesh[] meshes = new Mesh[6];
        [SerializeField, Range(14f, 55f)] private float nearSurfaceRange = 37f;
        [SerializeField, Range(8f, 28f)] private float deepestRange = 18f;
        [SerializeField, Range(5f, 20f)] private float detailedRange = 12f;

        private static readonly int WaterLevelId = Shader.PropertyToID("_KelpWaterLevel");
        private static readonly int DrawRangeId = Shader.PropertyToID("_KelpDrawRange");

        private readonly List<Matrix4x4>[] batches = new List<Matrix4x4>[6];
        private readonly int[] triangles = new int[6];
        private readonly Plane[] frustum = new Plane[6];

        private void OnEnable()
        {
            for (int i = 0; i < batches.Length; i++)
            {
                batches[i] ??= new List<Matrix4x4>(256);
                triangles[i] = meshes != null && i < meshes.Length && meshes[i] ? (int)meshes[i].GetIndexCount(0) / 3 : 0;
            }
        }

        private void LateUpdate()
        {
            if (!viewer) viewer = Camera.main;
            if (!viewer || !material || meshes == null || meshes.Length != 6) return;

            var ocean = OceanRenderer.Active;
            float sea = ocean && ocean.Settings ? ocean.Settings.waterLevel : 0f;
            Vector3 eye = viewer.transform.position;
            Vector2 horizontal = new(eye.x, eye.z);
            float depth = Mathf.Max(0, sea - eye.y);
            // Nothing penetrates the water surface. The deep forest is cheaper to render
            // because the existing underwater fog hides distant silhouettes.
            float range = Mathf.Lerp(nearSurfaceRange, deepestRange, Mathf.SmoothStep(0f, 1f, depth / 80f));
            int quality = OceanRenderer.SceneryQuality;
            float detail = quality == 0 ? 7 : quality == 2 ? Mathf.Max(18,detailedRange) : detailedRange;
            if (quality == 2) range = 72;
            else if (quality == 0) range = Mathf.Min(range,18);
            if (eye.y - sea > 12f)
            {
                VisibleSegments = VisibleTriangles = 0;
                return;
            }

            // From the boat only the upper foliage is visible through the surface.
            if (eye.y > sea && quality != 2) range = Mathf.Min(range, 26f);
            GeometryUtility.CalculateFrustumPlanes(viewer, frustum);
            foreach (var batch in batches) batch.Clear();
            var cell = KelpHabitat.Cell(horizontal);
            int radius = Mathf.CeilToInt((range + 4f) / KelpHabitat.CellSize);
            for (int z = cell.y - radius; z <= cell.y + radius; z++)
            {
                for (int x = cell.x - radius; x <= cell.x + radius; x++)
                {
                    int count = KelpHabitat.ColumnCount(x, z);
                    for (int i = 0; i < count; i++)
                    {
                        var column = KelpHabitat.GetColumn(x, z, i);
                        float horizontalSq = (horizontal - column.centre).sqrMagnitude;
                        if (horizontalSq > (range + 2f) * (range + 2f)) continue;
                        float top = sea - column.topDepth;
                        float floor = Seafloor.Height(new Vector3(column.centre.x, 0, column.centre.y));
                        if (!KelpHabitat.Grows(column,sea,floor) ||
                            Boats.DivingBell.InLiftColumn(new Vector3(column.centre.x,floor,column.centre.y),
                                3.1f*column.width+1.9f,top-floor)) continue;
                        // Vary the spacing between blades without opening gaps between sections.
                        float stretch = Mathf.Lerp(.92f, 1.22f, (column.seed >> 24) / 255f);
                        float segmentHeight = KelpHabitat.SegmentHeight * stretch;
                        float twist = Mathf.Lerp(109f, 163f, ((column.seed >> 8) & 255u) / 255f);
                        int first = Mathf.Max(0, Mathf.FloorToInt((top - eye.y - range) / segmentHeight));
                        int last = Mathf.FloorToInt((top - eye.y + range) / segmentHeight);

                        for (int segment = first; segment <= last; segment++)
                        {
                            float bottom = top - (segment + 1) * segmentHeight;
                            if (bottom + segmentHeight < floor) break;
                            float vertical = Mathf.Max(0, Mathf.Abs(bottom + segmentHeight * .5f - eye.y) - segmentHeight * .5f);
                            float distanceSq = horizontalSq + vertical * vertical;
                            if (distanceSq > (range + 2f) * (range + 2f)) continue;
                            int variant = KelpHabitat.Variant(column, segment);
                            int lod = distanceSq < detail * detail ? 0 : 1;
                            float width = column.width * Mathf.Lerp(1f, .81f, Mathf.Clamp01((sea - bottom) / 90f));
                            float diameter = 2f * (3.1f * width + 1.9f);
                            var centre = new Vector3(column.centre.x, bottom + segmentHeight * .5f, column.centre.y);
                            // Include the full frond silhouette and its animated current displacement.
                            var bounds = new Bounds(centre, new Vector3(diameter, segmentHeight + 4.5f, diameter));
                            if (!GeometryUtility.TestPlanesAABB(frustum, bounds)) continue;

                            // Rotate each adjoining segment around the same stipe. Visually
                            // continuous tips stay aligned while successive leaf clusters differ.
                            float yaw = column.yaw + Mathf.Repeat(segment * twist, 360f);
                            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
                            var matrix = Matrix4x4.TRS(new Vector3(column.centre.x, bottom, column.centre.y),
                                rotation, new Vector3(width, stretch, width));
                            batches[variant * 2 + lod].Add(matrix);
                        }
                    }
                }
            }

            Shader.SetGlobalFloat(WaterLevelId, sea);
            Shader.SetGlobalFloat(DrawRangeId, range);
            VisibleSegments = VisibleTriangles = 0;
            var renderParams = new RenderParams(material)
            {
                camera = viewer,
                layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off
            };
            // One shared atlas, six mesh types, no individual plant GameObjects.
            // Unity culls each batch and receives only matrices for this frame.
            for (int i = 0; i < batches.Length; i++)
            {
                var batch = batches[i];
                if (batch.Count == 0 || !meshes[i]) continue;
                VisibleSegments += batch.Count;
                VisibleTriangles += batch.Count * triangles[i];
                // Conservative chunk size for the object-to-world / world-to-object buffer.
                for (int start = 0; start < batch.Count; start += 500)
                    Graphics.RenderMeshInstanced(renderParams, meshes[i], 0, batch, Mathf.Min(500, batch.Count - start), start);
            }
        }
#endif
    }
}

