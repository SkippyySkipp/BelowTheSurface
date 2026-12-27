#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Site = BelowTheSurface.Ocean.Seafloor.Site;
[DefaultExecutionOrder(30000)]
public class ReefProbe : MonoBehaviour
{
    public static void Run()
    {
        SessionState.SetBool("DiscoveryProbe", true);
        EditorSceneManager.OpenScene("Assets/BelowTheSurface/Scenes/OceanTest.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod]
    static void Boot()
    {
        if (!SessionState.GetBool("DiscoveryProbe", false)) return;
        SessionState.EraseBool("DiscoveryProbe");
        new GameObject("Probe").AddComponent<ReefProbe>();
    }
    Camera cam; RenderTexture rt; FishingProfile profile; FishingHUD hud; CoopSession session;
    int tick; List<Site> sample = new(); List<Site> show = new(); int fails;
    string id = "DiscoveryQA" + System.Guid.NewGuid().ToString("N");
    string saveKey; const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
    void Check(bool b, string what) { if (!b) { Debug.LogError("POIFAIL " + what); fails++; } }
    void TestPrefabs(DiscoveryCatalog.Entry e)
    {
        foreach (var prefab in e.variations)
        {
            var o = Instantiate(prefab, new Vector3(500, 450, 0), Quaternion.identity);
            Physics.SyncTransforms();
            var origin = o.transform.position;
            bool Clear(Vector3 p)
            {
                return !Physics.CheckCapsule(p + Vector3.up * .34f, p + Vector3.up * 1.46f, .34f, 1, QueryTriggerInteraction.Ignore);
            }
            // Flood the interior with an upright in-game diver capsule. Use an open edge or a hole in the roof.
            var todo = new Queue<Vector3Int>(); var visited = new HashSet<Vector3Int>();
            for (int i = -18; i <= 18; i++) for (int j = -18; j <= 18; j++)
            {
                var p = new Vector3Int(i, 0, j); var pos = origin + Vector3.up * .18f + (Vector3)p * .5f;
                if (!Clear(pos)) continue;
                if (Mathf.Abs(i) == 18 || Mathf.Abs(j) == 18 || (!Physics.CapsuleCast(pos + Vector3.up * .34f, pos + Vector3.up * 1.46f, .34f, Vector3.up, 10, 1, QueryTriggerInteraction.Ignore)))
                {
                    visited.Add(p); todo.Enqueue(p);
                }
            }
            bool ok = false;
            var dirs = new Vector3Int[] { Vector3Int.left, Vector3Int.right, Vector3Int.forward, Vector3Int.back, Vector3Int.up, Vector3Int.down };
            while (todo.Count > 0 && !ok)
            {
                var cell = todo.Dequeue(); var pos = origin + (Vector3)cell * .5f + Vector3.up * .18f;
                if ((pos - origin).sqrMagnitude < 3.1f && !Physics.Linecast(pos + Vector3.up * 1.34f, origin + Vector3.up * .46f, 1)) ok = true;
                foreach (var d in dirs)
                {
                    var next = cell + d;
                    if (next.y > 4 || next.y < 0 || Mathf.Abs(next.x) > 18 || Mathf.Abs(next.z) > 18 || visited.Contains(next)) continue;
                    if (!Clear(pos + (Vector3)d * .5f) || !Clear(pos + (Vector3)d * .25f)) continue;
                    visited.Add(next); todo.Enqueue(next);
                }
            }
            Check(ok, prefab.name + " cache blocked");
            int lanes = 0;
            foreach (var d in new Vector3[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var p = origin + d * 9 + Vector3.up * .29f;
                if (!Physics.CapsuleCast(p + Vector3.up * .34f, p + Vector3.up * 1.46f, .34f, -d, 8.7f, 1, QueryTriggerInteraction.Ignore)) lanes++;
            }
            bool lane = false;
            foreach (var d in new Vector3[] { Vector3.left, Vector3.forward })
                for (float u = -1.8f; u <= 1.81f; u += .15f)
                {
                    var p = origin + d * 9 + Vector3.Cross(d, Vector3.up) * u + Vector3.up * .29f;
                    if (!Physics.CapsuleCast(p + Vector3.up * .34f, p + Vector3.up * 1.46f, .34f, -d, 18f, 1, QueryTriggerInteraction.Ignore)) lane = true;
                }
            if (new[] { "galleon", "ironclad", "habitat", "geode", "quarter" }.Contains(e.id)) Check(lane, "crossing " + prefab.name);
            Debug.Log("CROSSING " + prefab.name + " " + lane);
            Debug.Log("LANES " + prefab.name + " " + lanes + " reach " + ok);
            o.SetActive(false); Destroy(o);
        }
    }
    void Claim(Site site)
    {
        var d = typeof(CoopSession).GetField("local", F).GetValue(session);
        var method = typeof(CoopSession).GetMethod("TryDiveAction", F);
        var motor = profile.GetComponent<BoatTestPlayer>();
        var vitals = profile.GetComponent<PlayerVitals>();
        motor.enabled = true;
        typeof(BoatTestPlayer).GetProperty("IsSwimming").SetValue(motor, true);
        typeof(PlayerVitals).GetProperty("HeadUnderwater").SetValue(vitals, true);
        var camPos = site.position + Vector3.up * 1.55f + site.rotation * Vector3.back * 1.22f;
        cam.transform.position = camPos;
        cam.transform.LookAt(site.position + Vector3.up * .46f);
        var p = typeof(CoopSession).GetMethod("DivePrompt", F);
        string prompt = (string)p.Invoke(session, new object[] { false });
        Debug.Log("PROMPT " + site.entry.id + " " + prompt);
        Check(prompt != null && prompt.Contains("Survey"), site.entry.id + " prompt");
        method.Invoke(session, new object[] { 1, d, -2 });
        long b = profile.Balance;
        Check(profile.Surveyed(site.Key), "acquire " + site.entry.id);
        method.Invoke(session, new object[] { 1, d, -2 });
        Check(profile.Balance == b, "duplicate reward");
        motor.enabled = false;
    }
    void Start()
    {
        cam = Camera.main; profile = FindAnyObjectByType<FishingProfile>(); hud = FindAnyObjectByType<FishingHUD>();
        session = FindAnyObjectByType<CoopSession>();
        FindAnyObjectByType<FirstPersonBodyVisuals>().enabled = false;
        var motor = FindAnyObjectByType<BoatTestPlayer>(); motor.enabled = false;
        cam.transform.SetParent(null); cam.nearClipPlane = .04f;
        rt = new RenderTexture(960, 600, 24); cam.targetTexture = rt;
        profile.Load(id); saveKey = (string)typeof(FishingProfile).GetField("saveKey", F).GetValue(profile);
        var owner = OceanRenderer.Active;
        Debug.Log("POI SEED " + owner.FloorSeed + " view " + (cam.transform == motor.View));
        var entries = DiscoveryCatalog.Current.entries;
        foreach (var e in entries)
        {
            TestPrefabs(e);
            Check(e.icon && e.variations.Length > 0 && e.variations.All(p => p && p.GetComponentInChildren<MeshCollider>()), e.id + " prefab");
        }
        var counts = new int[entries.Length]; var shapes = new HashSet<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int layer = 0; layer < 16; layer++)
        {
            int found = 0;
            for (int z = -10; z <= 10; z++) for (int x = -10; x <= 10; x++)
            {
                var s = owner.Discoveries.Get(owner, new Vector3Int(x, layer, z)); if (s.entry == null) continue;
                if (layer == 0 && s.position.magnitude < 46) Debug.Log("POI start " + s.entry.id + " " + s.position);
                Check(s.entry.Eligible(owner.Biomes.At(s.depth), s.depth), "eligibility " + s.Key);
                float floor = Seafloor.Height(s.position + Vector3.up * 3);
                Check(Mathf.Abs(floor - s.position.y) < .12f, "bed " + s.Key + " " + floor + " " + s.position);
                foreach (var other in sample) if (other.cell.y == layer)
                    Check(Vector3.Distance(other.position, s.position) >= Mathf.Max(other.entry.separation, s.entry.separation), "separation");
                sample.Add(s); found++; counts[System.Array.IndexOf(entries, s.entry)]++; shapes.Add(s.entry.id + s.variation);
            }
            Debug.Log("POI layer " + layer + " = " + found);
        }
        Debug.Log("POI map " + sample.Count + " counts " + string.Join(",", counts) + " shapes " + shapes.Count + " ms " + clock.ElapsedMilliseconds);
        Check(shapes.Count == entries.Sum(e => e.variations.Length), "variants");
        foreach (var e in entries)
        {
            var candidates = sample.Where(s => s.entry == e).OrderBy(s => s.position.magnitude).ToList();
            if (candidates.Count > 0) show.Add(candidates[0]);
        }
        foreach (var s in show)
        {
            var again = owner.Discoveries.Get(owner, s.cell); Check(again.Key == s.Key && again.position == s.position && s.variation == again.variation, "repeat");
            if (s.tier > 1) Check(profile.SurveySite(s) == null, "tier block");
        }
        profile.EquipSuit(profile.Catalog.suits.Last().id);
        foreach (var s in show)
        {
            var before = profile.Balance;
            if (MermaidCourt.IsCastle(s))
                for(int i=0;i<MermaidCourt.PearlCount;i++)
                    Check(profile.TakeSirenPearl(s,i),"personal pearl "+i);
            var note = profile.SurveySite(s);
            Check(note != null && profile.SurveySite(s) == null && profile.Balance >= before, "claim " + s.entry.id);
        }
        long cash = profile.Balance; profile.Load(id);
        Check(profile.Balance == cash && profile.Surveys.Count == entries.Length, "load");
        foreach (var s in show) Check(profile.Surveyed(s.Key) && profile.SurveySite(s) == null, "saved " + s.entry.id);
        var message = JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(new CoopState { surveys = profile.Surveys.ToArray() }));
        Check(message.surveys.Length == show.Count, "network");
        Debug.Log("POI claims " + cash + " " + message.surveys.Length);
        hud.Show(false);
        var toggle = (UnityEngine.UI.Button)typeof(FishingHUD).GetField("sellAll", F).GetValue(hud);
        toggle.onClick.Invoke(); Canvas.ForceUpdateCanvases();
        var canv = toggle.GetComponentInParent<Canvas>().rootCanvas;
        var old = canv.renderMode; var oc = canv.worldCamera;
        canv.renderMode = RenderMode.ScreenSpaceCamera; canv.worldCamera = cam; canv.planeDistance = 1;
        Canvas.ForceUpdateCanvases(); cam.Render(); RenderTexture.active = rt;
        var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); shot.Apply();
        File.WriteAllBytes("Logs/journal.png", shot.EncodeToPNG()); RenderTexture.active = null; Destroy(shot);
        canv.renderMode = old; canv.worldCamera = oc;
        toggle.onClick.Invoke(); hud.Close();
        Debug.Log("GLOW " + Resources.Load<Material>("Discoveries/Patina").IsKeywordEnabled("_EMISSION"));
        foreach (var s in show) PlayerPrefs.DeleteKey(saveKey + ".site." + s.Key);
        PlayerPrefs.DeleteKey(saveKey); PlayerPrefs.Save(); profile.Load(null);
        var myId = typeof(CoopSession).GetField("myId", F);
        var oldId = myId.GetValue(session); myId.SetValue(session, 2);
        var seen = new CoopState { type = "surveyed", surveyedKey = "previous.session" };
        typeof(CoopSession).GetMethod("Receive", F).Invoke(session, new object[] { JsonUtility.FromJson<CoopState>(JsonUtility.ToJson(seen)) });
        Check(profile.Surveyed("previous.session"), "returning guest receipt");
        myId.SetValue(session, oldId); profile.EquipSuit(profile.Catalog.suits.Last().id);
    }
    void TestQuality(Site site)
    {
        // Batch mode skips the display. Supply an inactive settings object so this
        // test can exercise each preset without changing the user's saved settings.
        var active = typeof(DiveDisplay).GetProperty("Active", BindingFlags.NonPublic | BindingFlags.Static);
        var previous = DiveDisplay.Active;
        var settings = new GameObject("Quality test");
        settings.SetActive(false);
        var display = settings.AddComponent<DiveDisplay>();
        var original = cam.transform.position;
        try
        {
            active.SetValue(null, display);
            var stream = typeof(CoopSession).GetMethod("StreamDiscoveries", F);
            var marks = (System.Collections.IDictionary)typeof(CoopSession).GetField("landmarks", F).GetValue(session);
            for (int quality = 0; quality <= 2; quality++)
            {
                typeof(DiveDisplay).GetField("quality", F).SetValue(display, quality);
                foreach (float distance in new[] { 52f, 39f, 25f, 15f })
                {
                    cam.transform.position = site.position + Vector3.right * distance;
                    typeof(CoopSession).GetField("nextStream", F).SetValue(session, 0f);
                    stream.Invoke(session, null);
                    bool loaded = distance < new[] { 31, 45, 62 }[quality];
                    Check(marks.Contains(site.cell) == loaded, "stream range " + quality + " " + distance);
                    if (!marks.Contains(site.cell)) continue;
                    var mark = marks[site.cell];
                    var trim = (Renderer)mark.GetType().GetField("trim").GetValue(mark);
                    Check(trim && trim.enabled == (distance < new[] { 20, 33, 62 }[quality]), "trim " + quality + " " + distance);
                }
            }
        }
        finally
        {
            active.SetValue(null, previous);
            cam.transform.position = original;
            Destroy(settings);
        }
    }
    void Update()
    {
        int phase = tick / 42; if (phase >= show.Count) return;
        var s = show[phase];
        var d = s.entry.radius;
        Vector3 target = s.position + Vector3.up * d * .23f;
        var point = target + s.rotation * new Vector3(1.29f * d, .46f * d, .85f * d);
        if (point.y > -.75f) point.y = -1.1f;
        if (s.entry.id == "geode" || s.entry.id == "quarter" || s.entry.id == "sanctum" || s.entry.id == "habitat")
            point = target + s.rotation * new Vector3(.23f * d, .14f * d, 1.53f * d);
        cam.transform.position = point; cam.transform.LookAt(target); cam.fieldOfView = 59;
    }
    void LateUpdate()
    {
        int phase = tick / 42;
        if (phase >= show.Count)
        {
            if (tick == show.Count * 42)
            {
                var atlas = OceanRenderer.Active; var seed = atlas.FloorSeed;
                var backup = show[0];
                atlas.FloorSeed = 124;
                var other = atlas.Discoveries.Get(atlas, backup.cell);
                atlas.FloorSeed = seed;
                Check(atlas.Discoveries.Get(atlas, backup.cell).Key == backup.Key, "seed reset");
                var more = new List<Site>();
                Seafloor.Nearby(atlas, new Vector3(0, -1450, 0), 61, more);
                Check(more.Count > 0 && more.All(s => s.tier == 7), "endless");
                Debug.Log("ENDLESS sites " + more.Count);
                TestQuality(backup);
                cam.transform.position = backup.position + Vector3.up * 1.55f; tick++; return;
            }
            if (tick++ < show.Count * 42 + 26) return;
            var returned = show[0]; Check(profile.Surveyed(returned.Key) && profile.SurveySite(returned) == null, "reloaded");
            Debug.Log("POI failures " + fails); EditorApplication.Exit(fails > 0 ? 1 : 0); return;
        }
        var site = show[phase];
        if (tick % 42 == 40)
        {
            var marks = (System.Collections.IDictionary)typeof(CoopSession).GetField("landmarks", F).GetValue(session);
            Check(marks.Contains(site.cell), "live " + site.entry.id + " " + marks.Count);
            Debug.Log("POI loaded " + site.entry.id + " " + site.position + " " + marks.Count);
            cam.Render(); RenderTexture.active = rt;
            var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); shot.Apply();
            File.WriteAllBytes("Logs/chart-" + site.entry.id + ".png", shot.EncodeToPNG());
            RenderTexture.active = null; Destroy(shot); Claim(site);
        }
        tick++;
    }
}
#endif
