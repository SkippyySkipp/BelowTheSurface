#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using Entry = BelowTheSurface.Ocean.DiscoveryCatalog.Entry;
using Loot = BelowTheSurface.Ocean.DiscoveryCatalog.Loot;

public static class DiscoveryAuthor
{
    const string Root = "Assets/BelowTheSurface/Resources/Discoveries/";
    static Material finish;
    static GameObject Make(string name)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BelowTheSurface/Models/Discoveries/" + name + ".fbx");
        var root = new GameObject(name);
        foreach (var f in model.GetComponentsInChildren<MeshFilter>())
        {
            var part = new GameObject(f.name);
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = f.transform.position;
            part.transform.localRotation = f.transform.rotation;
            part.transform.localScale = f.transform.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = finish;
            if (f.name.EndsWith("Solid") && name != "Coffer")
                part.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }
        if (name != "Coffer" && !root.GetComponentInChildren<MeshCollider>()) throw new System.Exception(name);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, Root + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static Sprite Thumbnail(GameObject prefab, string name, float radius)
    {
        var o = Object.Instantiate(prefab, new Vector3(300, 100, 0), Quaternion.identity);
        var cam = new GameObject().AddComponent<Camera>();
        var light = new GameObject().AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1.7f;
        light.transform.rotation = Quaternion.Euler(47, -35, 10);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.58f, .72f, .82f);
        var bounds = new Bounds(o.transform.position, Vector3.zero);
        foreach (var r in o.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
        cam.orthographic = true; cam.orthographicSize = radius * .94f;
        cam.transform.position = bounds.center + new Vector3(15, 15, -19);
        cam.transform.LookAt(bounds.center);
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.04f, .15f, .2f);
        var rt = RenderTexture.GetTemporary(256, 256, 24);
        cam.targetTexture = rt; cam.Render();
        var old = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); tex.Apply();
        string file = Root + name + "Chart.png";
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = old; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
        Object.DestroyImmediate(tex); Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(light.gameObject); Object.DestroyImmediate(o);
        AssetDatabase.ImportAsset(file);
        var imp = (TextureImporter)AssetImporter.GetAtPath(file);
        imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(file);
    }

    public static void Run()
    {
        foreach (string key in new[] { "Pigment", "Light", "Relief", "Surface" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + key + ".png");
            if (key == "Relief") importer.textureType = TextureImporterType.NormalMap;
            if (key == "Surface") importer.sRGBTexture = false;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear; importer.anisoLevel = 4; importer.SaveAndReimport();
        }
        finish = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Texture2D Map(string key) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + key + ".png");
        finish.SetTexture("_BaseMap", Map("Pigment"));
        finish.SetTexture("_BumpMap", Map("Relief")); finish.SetFloat("_BumpScale", .69f);
        finish.SetTexture("_OcclusionMap", Map("Surface"));
        finish.SetTexture("_MetallicGlossMap", Map("Surface")); finish.SetFloat("_Smoothness", .29f);
        finish.SetTexture("_EmissionMap", Map("Light")); finish.SetColor("_EmissionColor", Color.white * .14f);
        finish.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
        foreach (var keyword in new[] { "_NORMALMAP", "_OCCLUSIONMAP", "_METALLICSPECGLOSSMAP", "_EMISSION" }) finish.EnableKeyword(keyword);
        finish.enableInstancing = true;
        AssetDatabase.CreateAsset(finish, Root + "Patina.mat");
        var atlas = ScriptableObject.CreateInstance<DiscoveryCatalog>();
        atlas.cache = Make("Coffer");
        var list = new List<Entry>(); var zones = BiomeCatalog.Current.levels;
        void Site(string key, string title, string bands, int depth, float r, float weight, float gap, string note, string common, string rare)
        {
            var prefabs = new[] { Make(key + "1"), Make(key + "2") };
            list.Add(new Entry
            {
                id = key.ToLowerInvariant(),
                title = title,
                minimumDepth = depth,
                radius = r,
                weight = weight,
                separation = gap,
                biomes = bands.Select(c => zones[c - '0'].title).ToArray(),
                variations = prefabs,
                journal = note,
                icon = Thumbnail(prefabs[1], key, r),
                loot = new[]{new Loot{artifact="Waterlogged log",weight=24,saleMultiplier=0},
                new Loot{artifact=common,weight=61,saleMultiplier=.81f},
                new Loot{artifact=rare,weight=15,saleMultiplier=1.85f}}
            });
        }
        Site("Skiff", "Minnow's End", "012", 5, 5.24f, 5, 23, "A handline still trails from the split bow.", "Brass hook", "Pearl compass");
        Site("Galleon", "The Bellwether", "12347", 21, 8.42f, 4, 34, "A torn pennant marks the flooded hold.", "Spice tin", "Captain's seal");
        Site("Portico", "Tidecourt", "01236", 8, 6.48f, 3, 25, "Look for shell towers. Defeat all six mermaids for a chance at a treasure map.", "Mosaic shard", "Sun tablet");
        Site("Geode", "The Glass Choir", "23467", 41, 8.15f, 4, 32, "The walls hum at the turn of the tide.", "Prism", "Singing geode");
        Site("Whale", "Cathedral of Ribs", "12347", 16, 7.53f, 3, 32, "A reef grows between the last great ribs.", "Ambergris", "Scrimshaw");
        Site("Habitat", "Station Nacre", "12345", 18, 6.32f, 3, 30, "The last sample vial is still warm.", "Depth gauge", "Survey recorder");
        Site("Quarter", "The Drowned Ward", "3467", 84, 9.27f, 5, 41, "Lanterns still burn on Lantern Street.", "House key", "Mayor's signet");
        Site("Ironclad", "Rusted Leviathan", "2357", 45, 8.46f, 4, 34, "The boilers burst along the waterline.", "Copper valve", "Ship chronometer");
        Site("Wyrm", "Cinderwing", "567", 232, 8.33f, 4, 39, "Obsidian has grown over the wing joints.", "Scale fossil", "Dragon opal");
        Site("Sanctum", "Temple of the Ebb", "2467", 49, 8.21f, 4, 38, "Defeat two mermaids per floor. Follow the gold-rimmed shafts to the vault beneath the dome.", "Temple coin", "Eclipse idol");
        Site("Furnace", "The Ember Organ", "57", 235, 7.43f, 5, 32, "Hot chimneys whistle in shifting chords.", "Basalt glass", "Fire pearl");
        Site("Light", "Last Light", "01236", 10, 6.04f, 2, 29, "The beacon shines for ships long gone.", "Lens fragment", "Keeper's watch");
        atlas.entries = list.ToArray();
        AssetDatabase.CreateAsset(atlas, Root + "Atlas.asset");
        AssetDatabase.SaveAssets();
        Debug.Log("AUTHORED " + atlas.entries.Length);
    }
}
#endif
