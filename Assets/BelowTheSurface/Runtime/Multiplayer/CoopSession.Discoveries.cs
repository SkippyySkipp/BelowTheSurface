using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;
using Site = BelowTheSurface.Ocean.Seafloor.Site;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        const int SurveyAction = -2;
        sealed class Landmark
        {
            public Site site;
            public GameObject root;
            public Renderer trim;
            public GameObject[] caches;
            public Transform[] clasps;
            public int grade;

            public void FitCaches(bool draw)
            {
                // Pooled landmarks retain only their current fittings. Different sites
                // can reuse the same wreck but must never inherit another site's crown.
                int next = draw ? site.TreasureGrade : 0;
                for (int i = 0; i < caches.Length; i++)
                {
                    var mount = caches[i].transform;
                    mount.localPosition = site.CacheOffset(i);
                    if (grade == next) continue;
                    if (clasps != null && clasps[i])
                    {
                        clasps[i].gameObject.SetActive(false);
                        Destroy(clasps[i].gameObject);
                    }
                    if (next == 0) continue;
                    clasps ??= new Transform[caches.Length];
                    clasps[i] = Haven(next == 2 ? "Coronation" : "Starfall", mount, Vector3.zero);
                    clasps[i].localRotation = Quaternion.identity;
                }
                grade = next;
            }
            public string key;
            public int seen;
            public CourtWatch court;
            public SirenSeal seal;
            public GameObject herb;
            public string herbKey;
            public bool shade;
        }

        readonly List<Site> nearby = new(96);
        readonly HashSet<Vector3Int> visitedSites = new();
        readonly Dictionary<Vector3Int, Landmark> landmarks = new();
        readonly Dictionary<(DiscoveryCatalog.Entry, int), Stack<Landmark>> reserves = new();
        readonly List<Vector3Int> retired = new();
        float nextStream;
        int pass, streamedSeed;
        Vector3 previousEye;

        void StreamDiscoveries()
        {
            var ocean = OceanRenderer.Active;
            if (!ocean || !ocean.HasFloor || !DiscoveryCatalog.Current) return;
            Vector3 eye = local.Motor.View.position;
            if (Time.unscaledTime < nextStream && streamedSeed == ocean.FloorSeed &&
                (eye - previousEye).sqrMagnitude < 25) return;
            previousEye = eye;
            nextStream = Time.unscaledTime + .2f;
            pass++;
            nearby.Clear();
            visitedSites.Clear();
            int quality = OceanRenderer.SceneryQuality;
            float localRange = quality switch { 0 => 31, 1 => 45, _ => 62 };
            if (!server) Seafloor.Nearby(ocean, eye, localRange, nearby, 20);
            float trimRange = quality switch { 0 => 20, 1 => 33, _ => 62 };
            // Remote divers need solids for host-side CharacterController simulation.
            foreach (var observer in observers)
                if (observer && (server || observer != local.Motor.View) &&
                    (server || (observer.position - eye).sqrMagnitude > (localRange - 26) * (localRange - 26)))
                    Seafloor.Nearby(ocean, observer.position, 26, nearby, 20);
            if (streamedSeed != ocean.FloorSeed)
            {
                RecycleDistant();
                streamedSeed = ocean.FloorSeed;
            }
            local.Profile.NearbySite = null;
            foreach (var site in nearby)
            {
                if (!visitedSites.Add(site.cell)) continue;
                if (!landmarks.TryGetValue(site.cell, out var mark))
                {
                    bool castle=MermaidCourt.IsCastle(site);
                    GameObject prefab = site.entry.variations[site.variation];
                    if (!prefab) continue;
                    var poolKey = (site.entry, site.variation);
                    if (!reserves.TryGetValue(poolKey, out var pool))
                        reserves.Add(poolKey, pool = new Stack<Landmark>());
                    if (!pool.TryPop(out mark))
                    {
                        mark = new Landmark
                        {
                            root = castle ? MermaidCourt.Create("Court",transform) : Instantiate(prefab, transform),
                            caches = new GameObject[site.entry.interactions.Length]
                        };
                        // The outer LOD keeps the full solid silhouette and collision.
                        foreach (Transform part in mark.root.transform)
                            if (part.name.EndsWith("Trim", System.StringComparison.Ordinal))
                                mark.trim = part.GetComponent<Renderer>();
                        for (int i = 0; i < mark.caches.Length; i++)
                            mark.caches[i] = castle ? MermaidCourt.Create("Hoard",mark.root.transform) :
                                Instantiate(DiscoveryCatalog.Current.cache, mark.root.transform);
                    }
                    mark.site = site;
                    mark.key = site.Key;
                    mark.root.transform.SetPositionAndRotation(site.position, site.rotation);
                    mark.FitCaches(!server);
                    PrepareReef(mark,castle);
                    if(castle)PrepareSeal(mark);
                    mark.root.SetActive(true);
                    landmarks.Add(site.cell, mark);
                }
                mark.seen = pass;
                if(mark.seal!=null && !server)mark.seal.Display(local.Profile,mark.key);
                float distanceSquared = (site.position - eye).sqrMagnitude;
                if (mark.trim)
                {
                    float detailRange=mark.court!=null ? Mathf.Clamp(trimRange,36,48) : trimRange;
                    mark.trim.enabled = !server && distanceSquared < detailRange * detailRange;
                }
                bool visible = !server && !local.Profile.Surveyed(mark.key);
                if (visible && distanceSquared < (site.Radius + 3) * (site.Radius + 3))
                    local.Profile.NearbySite = site.entry.title;
                if(mark.herb)
                    mark.herb.SetActive(!server && distanceSquared<32*32 && !local.Profile.Surveyed(mark.herbKey));
                foreach (var chest in mark.caches)
                    if (chest.activeSelf != visible) chest.SetActive(visible);
            }
            RecycleDistant();
        }

        void RecycleDistant()
        {
            retired.Clear();
            foreach (var pair in landmarks)
            {
                var mark = pair.Value;
                if (mark.seen == pass) continue;
                retired.Add(pair.Key);
                if(mark.court!=null) ReleaseSentries(mark.court);
                mark.root.SetActive(false);
                var pool = reserves[(mark.site.entry, mark.site.variation)];
                if (pool.Count < 2) pool.Push(mark);
                else Destroy(mark.root);
            }
            foreach (var cell in retired) landmarks.Remove(cell);
        }

        // Clients only send the survey action. Reacquire the chest using the simulated
        // diver's eyes, pressure rating and line of sight before awarding anything.
        // Both the local prompt and host action use the same reach and occlusion test.
        static bool CanSalvage(Diver diver, Vector3 point, float reach, float aim)
        {
            var eye = diver.Motor.View;
            return Aimed(eye, point, reach, aim) && diver.Profile.CanReach(point) &&
                !Physics.Linecast(eye.position, point, Physics.DefaultRaycastLayers &
                    ~(1 << diver.Motor.gameObject.layer), QueryTriggerInteraction.Ignore);
        }

        bool SurveyTarget(Diver diver, out Site found)
        {
            var eye = diver.Motor.View;
            found = default;
            float reach = diver.Profile.Stat(Inventory.Gear.Recovery);
            foreach (var mark in landmarks.Values)
            {
                var site = mark.site;
                if (site.seed != OceanRenderer.Active.FloorSeed ||
                    (site.position - eye.position).sqrMagnitude > (site.Radius + reach + 1) * (site.Radius + reach + 1)) continue;
                if(mark.seal!=null && !mark.seal.Open(diver.Profile,mark.key))continue;
                for (int i = 0; i < site.entry.interactions.Length; i++)
                {
                    var point = site.Point(i) + Vector3.up * .46f;
                    if (diver.Profile.Suit.tier < site.tier || !diver.Profile.CanReach(site.position) ||
                        !CanSalvage(diver, point, reach, .75f)) continue;
                    found = site;
                    return true;
                }
            }
            return false;
        }
    }
}
