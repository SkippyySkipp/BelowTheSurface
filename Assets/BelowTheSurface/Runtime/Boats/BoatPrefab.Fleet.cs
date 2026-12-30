using UnityEngine;

namespace BelowTheSurface.Boats
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class BoatPrefab
    {
        // The exporter reads this same catalog. Beam is the half-width in local units.
        [System.Serializable]
        private sealed class FleetCatalog { public Vessel[] ships; }
        [System.Serializable]
        private sealed class Vessel
        {
            public string name, description, paint, trim, signal, style;
            public int price, saveId;
            public float beam, bow, stern;
            public float sideDeck, aftDeck;
        }

        private static FleetCatalog catalog;
        private static Vessel[] Ships => (catalog ??= JsonUtility.FromJson<FleetCatalog>(
            Resources.Load<TextAsset>("Fleet/Flotilla").text)).ships;
        internal static int HullCount => Ships.Length + 2;
        // Only reordered hulls have an explicit save ID.
        private static int[] shopOrder;
        private static int ShopTier(int id)
        {
            if (shopOrder == null)
            {
                shopOrder = new int[HullCount + 1];
                for (int i = 3; i <= HullCount; i++) shopOrder[SaveId(i)] = i;
            }
            return shopOrder[id];
        }
        private static int SaveId(int tier) => Ships[tier-3].saveId > 0 ? Ships[tier-3].saveId : tier;
        internal bool HasWorkDeck => HullTier >= 3;
        private Vessel Current => Ships[HullTier - 3];
        internal float HalfBeam => Current.beam;
        internal float BowLength => Current.bow;
        internal float SternLength => Current.stern;
        // World-space waterline, measured from the hull pivot (not the deck centre).
        internal void SailingSize(out float beam,out float bow,out float aft)
        {
            var scale=transform.lossyScale;
            beam=(HasWorkDeck?HalfBeam:SkiffWidth)*scale.x;
            bow=(HasWorkDeck?BowLength:2.25f)*scale.z;
            aft=(HasWorkDeck?SternLength:2.15f)*scale.z;
        }
        internal bool HasAftDeck => HasWorkDeck && Current.aftDeck > 0;
        internal float CabinLampOffset => HasAftDeck ? HalfBeam - Current.sideDeck + .11f : HalfBeam - .311f;
        internal bool MetalHull => Storage.fleetTier is >= 9 and <= 11 || (HasWorkDeck && Current.style == "foil");
        private bool Alien => HasWorkDeck && Current.style is "scarlet" or "violet";
        private static Color Pigment(string hex,Color stock)
        {
            string code=hex?.Trim();
            return ColorUtility.TryParseHtmlString(code?.StartsWith("#")==true ? code : "#"+code,out var c) ? c : stock;
        }
        internal Color DockPaint => Pigment(HasWorkDeck ? Current.paint : HasCrownfin ? "203E74" : "287473",new Color(.12f,.56f,.56f));
        internal Color DockTrim => Pigment(HasWorkDeck ? Current.trim : HasCrownfin ? "EBB655" : "D89456",new Color(1,.69f,.32f));
        internal Color DockSignal => Pigment(HasWorkDeck ? Current.signal : HasCrownfin ? "FFE797" : "55F0DD",new Color(.12f,.94f,1));
        internal Color DeckTint => Alien
            ? (Current.style == "scarlet" ? new Color(1,.19f,.145f) : new Color(.73f,.37f,1))
            : new Color(1,.84f,.55f);
        // A sailor waiting at the harbor needs the water cut out of the
        // boarding hull. The host may simultaneously be viewing the voyage.
        internal Matrix4x4 WaterToHull => transform.worldToLocalMatrix;
        internal Vector4 OceanFootprint => HasWorkDeck
            ? new Vector4(HalfBeam,BowLength,SternLength,MetalHull ? 1.55f : 2.05f)
            : Expanded ? new Vector4(0,0,0,WideScale) : Vector4.zero;

        internal static string HullName(int tier) => tier switch
        {
            1 => "Tidefin", 2 => "Crownfin",
            _ => tier >= 3 && tier <= HullCount ? Ships[tier - 3].name : $"boat tier {tier}"
        };
        internal static string HullDescription(int tier) => tier switch
        {
            1 => "Open fishing skiff", 2 => "Royal skiff · emergency rescue",
            _ => Ships[tier - 3].description
        };
        internal Texture2D HullPreview(int tier) => tier switch
        {
            1 => TidefinPreview, 2 => CrownfinPreview,
            _ => Resources.Load<Texture2D>("Fleet/" + HullName(tier) + "View")
        };
        internal int HullCost(int tier) => tier == 2 ? CrownfinPrice :
            tier >= 3 && tier <= HullCount ? SharedPrice(Ships[tier - 3].price) : 0;
        private static int BonusAt(int tier) => Mathf.Max(0,tier - 2) * 10;
        private int HoldBonus => BonusAt(HullTier);
        internal int HullCapacity(int tier, Hold cargo) => CrownfinCapacityAt(CrownfinStorageLevel(cargo)) + BonusAt(tier);

        // OceanTest has overrides on the starter tackle. Measure the original
        // drum pivots once so the drums seat on the new beds in either context.
        private Vector3 anchorHub, rescueHub;
        internal Vector3 WinchOffset(bool rope) => HasWorkDeck
            ? WorkTarget(rope) - (rope ? rescueHub : anchorHub)
            : Expanded ? Vector3.right * (rope ? .51f : -.44f) : Vector3.zero;
        private Vector3 WorkTarget(bool rope) => rope
            ? new Vector3(HalfBeam-.15f,.634f,-1.663f)
            : new Vector3(.115f-HalfBeam,.558f,1.84f);
        internal Vector3 RescuePoint(int side) => transform.TransformPoint(HasWorkDeck
            ? new Vector3(side*(HalfBeam+.61f),0,0) : new Vector3(side*(SkiffWidth+.48f),0,.5f));
        internal float KeelClearance => HasWorkDeck ? HalfBeam+.31f : SkiffWidth+.21f;
        internal bool SwimStep(Vector3 swimmer, out Vector3 grip, out Vector3 outward)
        {
            var p = transform.InverseTransformPoint(swimmer);
            outward = Vector3.right * Mathf.Sign(p.x);
            grip = outward * (HalfBeam+.036f) + new Vector3(0,.113f,Mathf.Clamp(p.z,-.272f,.272f));
            float distance = Mathf.Abs(p.x)-HalfBeam;
            return distance >= -.09f && distance <= 1.42f && Mathf.Abs(p.z) <= 1.04f &&
                p.y >= -2.04f && p.y < .18f;
        }

        private int preparedTier;
        private (Mesh mesh, Material[] materials)[] prepared;
        private Transform workDeck, portWinch, rescueWinch, lifeRing, locker, bait, market;
        private Vector3 portOrigin, rescueOrigin, ringOrigin, lockerOrigin, baitOrigin, marketOrigin;
        private BoxCollider[] smallHull;
        private MeshRenderer smallMask;
        private BoxCollider marketBox;
        private Vector3 marketSize, marketCenter;
        private MaterialPropertyBlock livery;
        int harborColor;
        Color HullFinish=>harborColor switch
        {
            1=>new Color32(0x16,0x8B,0x8E,255), 2=>new Color32(0xB8,0x4C,0x37,255),
            3=>new Color32(0x25,0x2F,0x48,255), 4=>new Color32(0xE9,0xC3,0x8A,255),
            _=>DockPaint
        };
        internal void HarborPaint(int paint,int design=0)
        {
            if(!FleetPaint.Valid(design))design=0;
            if(harborColor==paint && inlay==design)return;
            harborColor=paint;inlay=design;
            RefreshFinish();
        }

        // An FBX can retain both submeshes while a missing remap silently supplies
        // a white default material. Resolve the shared finish once, before caching
        // the hull for refits, preview or distant traffic. Never edit the source.
        static bool MarineSurface(Material slot,int role) =>
            slot && slot.HasProperty("_Fleet") && slot.GetFloat("_Fleet")==role &&
            slot.HasProperty("_Register") && (role==2 || slot.HasProperty("_BaseMap") &&
            slot.GetTexture("_BaseMap") is Texture atlas && atlas && atlas!=Texture2D.whiteTexture);

        internal static Material[] HullSkin(MeshRenderer renderer,int tier)
        {
            var slots=renderer.sharedMaterials;
            if(slots.Length!=2)System.Array.Resize(ref slots,2);
            if(tier>=3)
            {
                if(!MarineSurface(slots[0],1))slots[0]=Resources.Load<Material>("Fleet/FleetLacquer");
                if(!MarineSurface(slots[1],2))slots[1]=Resources.Load<Material>("Fleet/FleetGlass");
                if(MarineSurface(slots[0],1) && MarineSurface(slots[1],2))return slots;
            }
            else
            {
                if(MarineSurface(slots[0],0) && slots[1])return slots;
                // Each wide skiff binds the same atlas through an independent FBX remap.
                string wide=HullName(tier)+"Expanded";
                var stock=Resources.Load<GameObject>("Fleet/"+wide)?.transform.Find(wide+"_LOD0")
                    ?.GetComponent<MeshRenderer>()?.sharedMaterials;
                if(stock is {Length:2})
                {
                    if(!MarineSurface(slots[0],0))slots[0]=stock[0];
                    if(!slots[1])slots[1]=stock[1];
                    if(MarineSurface(slots[0],0) && slots[1])return slots;
                }
            }
            Debug.LogError($"Missing hull finish for {renderer.name}.",renderer);
            return null;
        }

        private bool PrepareWorkDeck(int tier)
        {
            // The dedicated build strips render-only meshes and materials.
            // The same authored deck dimensions still drive server collisions.
            if (HeadlessHull) return smallHull != null || BindDeck();
            if (preparedTier == tier && prepared != null) return true;
            string modelName = HullName(tier);
            var model = Resources.Load<GameObject>("Fleet/" + modelName);
            if (!model) return false;
            var parts = new (Mesh, Material[])[hullParts.Count];
            for (int i=0; i<parts.Length; i++)
            {
                var part = model.transform.Find($"{modelName}_LOD{i}")?.GetComponent<MeshFilter>();
                if (!part || !part.sharedMesh || !part.TryGetComponent<MeshRenderer>(out var renderer)) return false;
                var materials = HullSkin(renderer,tier);
                if (materials == null || part.sharedMesh.subMeshCount != materials.Length) return false;
                parts[i] = (part.sharedMesh,materials);
            }
            if (smallHull == null && !BindDeck()) return false;
            prepared = parts;
            preparedTier = tier;
            return true;
        }

        private bool BindDeck()
        {
            var deck = transform.Find("Deck and hull");
            portWinch = transform.Find("Port anchor");
            rescueWinch = transform.Find("Starboard rescue winch");
            smallMask = hullVisuals.Find("WaterSeal")?.GetComponent<MeshRenderer>();
            if (!deck || !portWinch || !rescueWinch || (!HeadlessHull && !smallMask)) return false;
            market = transform.Find("FishMarket");
            locker = deck.Find("Stores");
            bait = deck.Find("Bait barrel");
            if (!market || !locker || !bait || !market.TryGetComponent(out marketBox)) return false;
            var anchorDrum = portWinch.Find("Windlass");
            var rescueDrum = rescueWinch.Find("Windlass");
            if (!anchorDrum || !rescueDrum) return false;
            anchorHub = transform.InverseTransformPoint(anchorDrum.position);
            rescueHub = transform.InverseTransformPoint(rescueDrum.position);
            portOrigin = portWinch.localPosition;
            rescueOrigin = rescueWinch.localPosition;
            lifeRing = rescueWinch.Find("LifeRing");
            if (lifeRing) ringOrigin = lifeRing.localPosition;
            marketSize = marketBox.size;
            marketCenter = marketBox.center;
            marketOrigin = market.localPosition;
            lockerOrigin = locker.localPosition;
            baitOrigin = bait.localPosition;
            smallHull = deck.GetComponentsInChildren<BoxCollider>(true);
            SaveStations();
            return true;
        }

        private void FitDeck()
        {
            bool active = HasWorkDeck;
            portWinch.localPosition = portOrigin + WinchOffset(false);
            rescueWinch.localPosition = rescueOrigin + WinchOffset(true);
            // The skiff's lifebuoy hangs over a rail. Rest it above the new reel table.
            if (lifeRing)
                lifeRing.localPosition = ringOrigin + (active
                    ? rescueWinch.InverseTransformVector(transform.TransformVector(0,.164f,0)) : Vector3.zero);
            market.localPosition = active ? new Vector3(HalfBeam-.51f,.147f,1.52f) :
                marketOrigin + Vector3.right*(Expanded ? .6188f : 0);
            marketBox.size = active ? new Vector3(.56f,.524f,.675f) : marketSize;
            marketBox.center = active ? new Vector3(0,.174f,0) : marketCenter;
            locker.localPosition = active ? new Vector3(1.026f,.378f,-2.53f) :
                lockerOrigin + Vector3.right*(Expanded ? .648f : 0);
            bait.localPosition = active ? new Vector3(-1.026f,.46f,-2.53f) :
                baitOrigin + Vector3.left*(Expanded ? .645f : 0);
            if (smallMask) smallMask.enabled = !active;
            if (!active) FitStations();
            foreach (var c in smallHull)
                if (c.transform != locker && c.transform != bait) c.enabled = !active;

            if (workDeck)
            {
                workDeck.gameObject.SetActive(false);
                Destroy(workDeck.gameObject);
            }
            livery = null;
            if (!active) return;
            workDeck = BuildDeck();
            if (HeadlessHull) return;
            livery = new MaterialPropertyBlock();
            livery.SetColor("_Paint",HullFinish);
            livery.SetColor("_Brightwork",DockTrim);
            livery.SetColor("_Signal",DockSignal);
            livery.SetFloat("_Astral",Storage.fleetTier is 12 or 13 || Alien ? 1 : 0);
            if (Alien)
            {
                // Same pivot as the orbital chamber in greatships.py, in Unity axes.
                bool red = Current.style == "scarlet";
                livery.SetVector("_Reactor",new Vector4(0,1.634f+(red ? 3.025f : 3.469f),
                    -SternLength-.317f,red ? 1.014f : 1.213f));
            }
            livery.SetFloat("_Power",Storage.deckLit ? 1 : 0);
        }

        private Transform BuildDeck()
        {
            var root = new GameObject(Current.name + " walkable deck").transform;
            root.SetParent(transform, false);
            void Box(string label, Vector3 center, Vector3 size, float yaw = 0)
            {
                var piece = new GameObject(label).transform;
                piece.SetParent(root, false);
                piece.localPosition = center;
                piece.localRotation = Quaternion.Euler(0,yaw,0);
                piece.gameObject.AddComponent<BoxCollider>().size = size;
            }
            float w = HalfBeam, bow = BowLength, stern = SternLength;
            const float shoulder = 2.12f;
            float Width(float z) => w-(w-.098f)*Mathf.Pow(Mathf.Clamp01((z-shoulder)/(bow-shoulder)),MetalHull ? 1.55f : 2.05f);
            Box("Main deck",new(0,-.43f,(shoulder-2.99f)*.5f),new(w*2,.98f,shoulder+2.99f));
            Box("Stern",new(0,-.352f,-(stern+2.99f)*.5f),new(2*w-.31f,.824f,stern-2.99f));
            Box("Port switches",new(.245f-w,.58f,-1.516f),new(.264f,1.04f,.444f));
            Box("Steering post",new(PilotSide,.53f,1.23f),new(.34f,.96f,.31f));
            if (AnchorsEnabled) Box("Port windlass",new(.155f-w,.534f,1.84f),new(.574f,.95f,.788f));
            Box("Rescue reel",new(w-.155f,.52f,-1.705f),new(.551f,.92f,.78f));
            Box("Hose coupling",new(-.65f,.582f,-2.54f),new(.148f,1.058f,.152f));
            bool canopyOnly = HullTier is 3 or 4 or 8;
            if (canopyOnly)
            {
                Box("Shelter roof",new(0,2.084f,-(stern+2.65f)*.5f),new(2*w-.61f,.211f,stern-2.65f));
                Box("Aft screen",new(0,.828f,.335f-stern),new(2*w-.81f,1.551f,.145f));
            }
            else if (HasAftDeck)
            {
                // Keep both passages and the service deck behind the bridge open.
                // The hatch covers and recessed tracks use the flat deck collider.
                float rear = stern-Current.aftDeck;
                float cabin = w-Current.sideDeck;
                Box("Pilot house",new(0,1.178f,-(2.98f+rear)*.5f),new(cabin*2+.108f,2.236f,rear-2.98f));
                Box("Aft guard",new(0,.459f,-stern+.025f),new(w*2-.33f,.913f,.158f));
                // Manta's jets are outboard. The other ships have two seated
                // pedestals or posts. Only the alien ships bridge them with a yoke.
                if (Current.style != "foil")
                    for (int side=-1; side<=1; side+=2)
                        Box("Aft pedestal",new(side*(w-.791f),.678f,.655f-stern),new(.635f,1.24f,.637f));
                if (Alien)
                    Box("Orbital yoke",new(0,1.137f,.332f-stern),new(2*w-1.48f,2.19f,.747f));
            }
            else Box("Pilot house",new(0,1.113f,-(2.98f+stern)*.5f),new(2*w-.78f,2.1f,stern-2.98f));
            for (int side=-1; side<=1; side+=2)
            {
                // Leave 1.68 local units open at each side for the swim steps.
                Box("After rail",new(side*(w-.095f),.369f,-(stern+.84f)*.5f),new(.161f,.734f,stern-.84f));
                Box("Forward rail",new(side*(w-.032f),.349f,1.48f),new(.146f,.69f,1.28f));
                if (canopyOnly)
                    Box("Awning post",new(side*(w-.49f),1,-2.985f),new(.132f,1.911f,.132f));
            }
            // Short, flush strips follow the bow taper. Their seams cannot catch a foot.
            int strips = HasAftDeck ? Mathf.Max(14,Mathf.CeilToInt((bow-shoulder)/.62f)) : 8;
            float dz = (bow-shoulder)/strips;
            for (int i=0; i<strips; i++)
            {
                float a=shoulder+i*dz, z=a+dz*.5f;
                float delta=Width(a+dz)-Width(a);
                Box("Bow deck",new(0,-.306f,z),new(2*Width(z),.732f,dz+.005f));
                for (int side=-1; side<=1; side+=2)
                {
                    float height=.683f+.569f*Mathf.Pow((i+.5f)/strips,1.7f);
                    Box("Curved rail",new(side*(Width(z)-.04f),height*.5f,z),
                        new(.152f,height,Mathf.Sqrt(dz*dz+delta*delta)+.022f),side*Mathf.Atan2(delta,dz)*Mathf.Rad2Deg);
                }
            }
            Box("Stem",new(0,.783f,bow-.303f),new(.425f,1.477f,.591f));
            return root;
        }
    }
}
