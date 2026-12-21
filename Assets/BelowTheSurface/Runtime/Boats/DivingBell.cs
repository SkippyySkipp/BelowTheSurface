using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    // The save owns the purchase. Deployment lasts for the current voyage only.
    internal sealed class DivingBell
    {
        internal const float Dock = 5f;
        // Leave room for the 1.8 m controller and its skin on both sides of the seal.
        private const float Scale = 1.14f;
        internal float Depth = Dock;
        internal int Direction; // +1 lower, -1 retrieve
        internal bool Blocked;
        internal bool Out => Depth > Dock || Direction != 0;
        private float limit;
        private float nextCommand;

        static float Sea => OceanRenderer.Active ? OceanRenderer.Active.Settings.waterLevel : 0f;
        static Vector3 Center(BoatPrefab boat, float depth)
        {
            Vector3 p = boat.transform.position;
            p.y = Sea - depth;
            return p;
        }

        // Sample the footprint once per lowering command, while the boat is anchored.
        private static float Clearance(BoatPrefab boat)
        {
            float safe = boat.bellDepth;
            for (int x = -3; x <= 3; x++)
            for (int z = -3; z <= 3; z++)
            {
                if (x*x + z*z > 12) continue;
                float bed = Seafloor.Height(Center(boat, 0) + new Vector3(x, 0, z));
                if (float.IsFinite(bed)) safe = Mathf.Min(safe, Sea - bed - 2.9f);
            }
            return Mathf.Max(Dock, safe);
        }

        internal bool Command(BoatPrefab boat, int command)
        {
            if (!boat.HasBell || boat.AnchorDown < 1 || boat.WinchDirection != 0 ||
                command < -1 || command > 1 || Time.unscaledTime < nextCommand) return false;
            if (command == 0)
            {
                Direction = 0;
                return true;
            }
            if (Direction != 0 || Blocked || (command < 0 && Depth <= Dock)) return false;
            if (command > 0)
            {
                limit = Clearance(boat);
                if (Depth >= limit) return false;
            }
            Direction = command;
            nextCommand = Time.unscaledTime + .25f;
            return true;
        }

        internal bool Near(BoatPrefab boat, Vector3 feet)
        {
            Vector3 d = feet + Vector3.up * .8f - Center(boat, Depth);
            return Mathf.Abs(d.y) < 4.1f && d.x*d.x + d.z*d.z < 4.3f*4.3f;
        }

        internal void Tick(BoatPrefab boat, bool occupied)
        {
            Blocked = occupied;
            if (occupied || boat.AnchorDown < 1 || !boat.HasBell) Direction = 0;
            if (Direction == 0) return;
            float target = Direction > 0 ? limit : Dock;
            float speed = Direction > 0 ? boat.bellDropSpeed : boat.bellReelSpeed;
            Depth = Mathf.MoveTowards(Depth, target, speed * Mathf.Min(Time.deltaTime, .1f));
            if (Depth == target) Direction = 0;
        }

        private GameObject model, cable;
        private Transform hatch, wheel;
        private readonly Dictionary<string, Material> palette = new();
        private float displayedDepth, opening;
        private bool missing;

        // FBX material suffixes carry the Blender palette in sRGB.
        private Material Finish(string name, Shader shader)
        {
            if (palette.TryGetValue(name, out var existing)) return existing;
            var material = new Material(shader) { name = name };
            if (ColorUtility.TryParseHtmlString("#" + name.Substring(name.LastIndexOf('_') + 1), out Color tint))
                material.SetColor("_BaseColor", tint);
            material.SetFloat("_Metallic", name.StartsWith("Brass") ? .5f : .07f);
            material.SetFloat("_Smoothness", name.StartsWith("Glass") ? .9f : .35f);
            if (name.StartsWith("Glow"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", tint * 1.8f);
            }
            palette.Add(name, material);
            return material;
        }

        private void Assemble()
        {
            var asset = Resources.Load<GameObject>("DiveBell/Nautilus");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!asset || !shader)
            {
                missing = true;
                Debug.LogError("Missing DiveBell/Nautilus or URP Lit shader.");
                return;
            }
            model = Object.Instantiate(asset);
            model.name = "Nautilus • Crownfin diving bell";
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = Finish(materials[i].name, shader);
                renderer.sharedMaterials = materials;
            }
            hatch = model.transform.Find("Hatch");
            wheel = model.transform.Find("Wheel");
            wheel.SetParent(hatch, true);
            model.transform.localScale = Vector3.one * Scale;
            var light = new GameObject("Warm ceiling diffuser").AddComponent<Light>();
            light.transform.SetParent(model.transform, false);
            light.transform.localPosition = Vector3.up;
            light.color = new Color(1f, .83f, .62f);
            light.range = 3.1f;
            light.intensity = 2.8f;
            light.shadows = LightShadows.None;
            // Keep the rig independent of the hull Rigidbody and its deck detection.
            var body = model.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var shell = model.transform.Find("Habitat");
            shell.gameObject.AddComponent<MeshCollider>().sharedMesh = shell.GetComponent<MeshFilter>().sharedMesh;
            var door = hatch.gameObject.AddComponent<BoxCollider>();
            door.center = hatch.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            door.size = hatch.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cable.name = "Bell • braided lift cable";
            cable.GetComponent<Collider>().enabled = false;
            cable.GetComponent<Renderer>().sharedMaterial = Finish("Seal_122938", shader);
            displayedDepth = Depth;
        }

        internal void Display(BoatPrefab boat)
        {
            if (!boat.HasBell)
            {
                if (model) Dispose();
                return;
            }
            if (!model && !missing) Assemble();
            if (!model) return;
            displayedDepth = Mathf.Lerp(displayedDepth, Depth, 1 - Mathf.Exp(-18 * Time.deltaTime));
            if (Mathf.Abs(displayedDepth - Depth) < .01f) displayedDepth = Depth;
            var center = Center(boat, displayedDepth);
            model.transform.SetPositionAndRotation(center, Quaternion.Euler(0,boat.transform.eulerAngles.y,0));
            // A single wet opening for inspection. Pressure and airlock logic come later.
            bool open = Depth > Dock && Direction == 0;
            opening = Mathf.MoveTowards(opening, open ? 1 : 0, Time.deltaTime);
            wheel.localRotation = Quaternion.AngleAxis(155 * Mathf.Clamp01(opening * 3), Vector3.forward);
            hatch.localRotation = Quaternion.Euler(0, Mathf.SmoothStep(0, 113, (opening - .33f) * 1.5f), 0);
            Vector3 top = boat.transform.position, eye = center + Vector3.up * (2.51f * Scale);
            cable.transform.SetPositionAndRotation((top + eye)*.5f, Quaternion.FromToRotation(Vector3.up, top - eye));
            cable.transform.localScale = new Vector3(.057f, Vector3.Distance(top,eye)*.5f, .057f);
        }

        internal void Dispose()
        {
            if (model) Object.Destroy(model);
            if (cable) Object.Destroy(cable);
            foreach (var mat in palette.Values) Object.Destroy(mat);
            palette.Clear();
        }
    }
}
