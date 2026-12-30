using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BelowTheSurface.Ocean
{
    [DisallowMultipleComponent]
    public sealed class UnderwaterEnvironment : MonoBehaviour
    {
        [SerializeField] private OceanSettings settings;
        [SerializeField] private Transform viewer;
        [SerializeField] private Light sun;
        [SerializeField] private Light causticLight;
        [SerializeField] private float causticRotationSpeed = 7f;

        [SerializeField] private Material underwaterSky;
        [SerializeField] private ParticleSystem marineSnow;
        [SerializeField, Range(0, .25f)] private float maximumFog = .105f;
        private Material surfaceSky;
        private AmbientMode initialAmbientMode;
        private bool wasUnderwater;
        private bool initialFog;
        private FogMode initialFogMode;
        private Color initialFogColor;
        private float initialFogDensity;
        private Color initialAmbient;
        private Color initialSunColor;
        private float initialSunIntensity;

        [Header("Day and night")]
        [SerializeField, Min(.1f)] private float dayMinutes = 20;
        [SerializeField, Range(0, 24)] private float startHour = 9;
        internal string HabitatClock
        {
            get
            {
                float solar = OceanRenderer.Active ? OceanRenderer.Active.SolarSeconds : 0;
                int minute = (int)(60*Mathf.Repeat(startHour+24*solar/(60*Mathf.Max(.1f,dayMinutes)),24));
                return $"{minute/60:00}:{minute%60:00}";
            }
        }
        [Header("Title background (LoadingScreen only)")]
        [SerializeField] private TitleDay titleTime = TitleDay.Sunset;
        [SerializeField] private bool titleBloodMoon = true;
        [SerializeField,Range(0,1)] private float titleFog = .015f;
        [SerializeField] private TitleWeather titleWeather = TitleWeather.Calm;
        [SerializeField,Range(0,1)] private float titleStormStrength = .65f;
        [SerializeField,Range(0,360)] private float titleSunAzimuth = 146;
        [SerializeField,Range(-30,30)] private float titleMoonOffset=10;
        [SerializeField,Range(3,25)] private float titleMoonHeight=9;
        [SerializeField] private bool titleLandscapeHills;
        [SerializeField,Min(1)] private float titleShotHoldSeconds=12;
        [SerializeField,Min(.05f)] private float titleShotFadeSeconds=.65f;
        [System.Serializable]
        private sealed class TitleShot
        {
            public string name;
            public bool enabled;
            public Transform marker;
            [Range(30,75)] public float fov=45;
            public bool showHouse=true,showBoat,showFleet,halfMoon;
        }
        [SerializeField] private TitleShot[] titleShots;
        private enum TitleDay { Daylight, Sunset, Night, Sunrise }
        private enum TitleWeather { Calm, GreenGale, ArcticSurge, Thunderstorm, CrimsonTempest, AbyssalEclipse }
        bool TitleScene=>gameObject.scene.name=="LoadingScreen";
        Transform titleHouse,titleFleet;
        GameObject titleBoat;
        Boats.BoatPrefab titleVessel;
        int titleShot=-1,pendingShot=-1;
        float titleShotTime;
        internal float TitleFade {get;private set;}
        internal int EnabledTitleShots
        {
            get
            {
                int count=0;
                if(titleShots!=null)foreach(var shot in titleShots)if(shot!=null && shot.enabled && shot.marker)count++;
                return count;
            }
        }
        internal string CurrentTitleShot=>titleShot>=0 && titleShot<titleShots.Length?titleShots[titleShot].name:"";
        internal bool TitleHouseReady=>TitleScene && titleHouse;
        float TitleHour=>titleTime switch {TitleDay.Daylight=>12,TitleDay.Night=>20.1f,TitleDay.Sunrise=>6.3f,_=>18.53f};

        internal static bool TryTitleCameraNumber(string name,out int number)
        {
            number=0;
            const string prefix="Camera ";
            if(string.IsNullOrWhiteSpace(name) || !name.StartsWith(prefix,System.StringComparison.OrdinalIgnoreCase))return false;
            int start=prefix.Length,end=start;
            while(end<name.Length && name[end]>='0' && name[end]<='9')end++;
            return end>start && (end==name.Length || char.IsWhiteSpace(name[end]) || name[end]=='-') &&
                int.TryParse(name.Substring(start,end-start),out number) && number>0;
        }

        // Numbered empty markers or cameras are discovered in the title scene only.
        // Existing Inspector settings are retained by marker identity when sorted.
        [ContextMenu("Discover numbered title cameras")]
        internal void DiscoverTitleCameras()
        {
            if(!TitleScene)return;
            var existing=new System.Collections.Generic.Dictionary<Transform,TitleShot>();
            if(titleShots!=null)foreach(var shot in titleShots)
                if(shot!=null && shot.marker && !existing.ContainsKey(shot.marker))existing.Add(shot.marker,shot);
            var numbered=new System.Collections.Generic.SortedDictionary<int,Transform>();
            foreach(var root in gameObject.scene.GetRootGameObjects())
                foreach(var marker in root.GetComponentsInChildren<Transform>(true))
                {
                    if(marker==viewer || !TryTitleCameraNumber(marker.name,out int number))continue;
                    if(!numbered.ContainsKey(number))numbered.Add(number,marker);
                    // A numbered Camera can act as a position marker, but the
                    // existing title camera is the only camera/listener rendering.
                    if(Application.isPlaying)
                    {
                        if(marker.TryGetComponent<Camera>(out var extra))extra.enabled=false;
                        if(marker.TryGetComponent<AudioListener>(out var listener))listener.enabled=false;
                    }
                }
            if(numbered.Count==0)return;
            var list=new System.Collections.Generic.List<TitleShot>();
            foreach(var item in numbered)
            {
                var marker=item.Value;
                if(existing.TryGetValue(marker,out var previous)){list.Add(previous);continue;}
                list.Add(new TitleShot {name=marker.name,marker=marker,enabled=true,
                    fov=marker.TryGetComponent<Camera>(out var camera)?camera.fieldOfView:45});
            }
            // Repeated discovery without a hierarchy change is a no-op.
            bool changed=titleShots==null || titleShots.Length!=list.Count;
            if(!changed)for(int i=0;i<list.Count;i++)if(titleShots[i]!=list[i]){changed=true;break;}
            if(!changed)return;
            titleShots=list.ToArray();
            titleShot=-1;pendingShot=-1;titleShotTime=0;TitleFade=0;
#if UNITY_EDITOR
            if(!Application.isPlaying)UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }
        void MakeTitleHouse()
        {
            if(!TitleScene || !viewer || titleHouse)return;
            var cove=Resources.Load<GameObject>("Haven/Cove");
            var gallery=Resources.Load<GameObject>("Haven/Gallery");
            var skin=Resources.Load<Material>("Haven/Saltglass");
            if(!cove || !gallery || !skin)
            {
                Debug.LogWarning("Title house art unavailable; leaving the authored background.");
                return;
            }
            // Reuse the exact base Harbor residence exports and material roles.
            // Nothing from a live berth, player, save or network is created.
            titleHouse=new GameObject("Title Harbor House").transform;
            titleHouse.SetParent(transform,false);
            titleHouse.position=new Vector3(0,settings?settings.waterLevel+.55f:.55f,0);
            foreach(var source in new[]{cove,gallery})
            {
                var model=Instantiate(source,titleHouse,false);
                model.name=source.name;
                model.transform.localRotation=Quaternion.Euler(0,180,0);
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var materials=renderer.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)materials[i]=skin;
                    renderer.sharedMaterials=materials;
                    var block=new MaterialPropertyBlock();
                    block.SetVector("_ShoreRight",titleHouse.right);
                    block.SetVector("_CoralCentre",Vector3.down*100);
                    renderer.SetPropertyBlock(block);
                }
                foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            }
            var skirt=Resources.Load<GameObject>("Haven/Skirt");
            if(skirt)
            {
                var model=Instantiate(skirt,titleHouse,false);
                model.name="Skirt";
                model.transform.localPosition=Vector3.down*2.67f;
                model.transform.localRotation=Quaternion.Euler(0,180,0);
                model.transform.localScale=new Vector3(1.32f,3,1.32f);
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots=renderer.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)slots[i]=Resources.Load<Material>("Haven/Harbor");
                    renderer.sharedMaterials=slots;
                }
                foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            }
            foreach(int side in new[]{-1,1})
            {
                var lantern=new GameObject("Title porch lantern").AddComponent<Light>();
                lantern.transform.SetParent(titleHouse,false);
                lantern.transform.localPosition=new Vector3(side*2.21f,2.22f,-7.48f);
                lantern.range=7;lantern.intensity=5.5f;lantern.color=new Color(1,.57f,.22f);
            }
            foreach(var root in gameObject.scene.GetRootGameObjects())
                if(root.name=="Boat"){titleBoat=root;break;}
            var ocean=OceanRenderer.Active;
            if(ocean)titleVessel=ocean.Vessel;
            DiscoverTitleCameras();
            UpdateTitleShots(0);
            ApplyTitleAtmosphere(ocean);
        }

        // Decorative copies only. These never create a boat controller, Pelican seat or save data.
        void CreateTitleFleet()
        {
            if(titleFleet)return;
            titleFleet=new GameObject("Title harbor fleet").transform;
            titleFleet.SetParent(transform,false);
            float surface=settings?settings.waterLevel:0;
            Transform Art(string path,Transform parent,Vector3 position,Vector3 scale,float yaw,bool pier=false)
            {
                var source=Resources.Load<GameObject>(path);
                if(!source)return null;
                var model=Instantiate(source,parent,false).transform;
                model.localPosition=position;model.localScale=scale;model.localRotation=Quaternion.Euler(0,yaw,0);
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots=renderer.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)
                    {
                        var role=slots[i]?slots[i].name:"";
                        slots[i]=Resources.Load<Material>(role=="FleetLacquer"?"Fleet/FleetLacquer":
                            role=="FleetGlass"?"Fleet/FleetGlass":path.Contains("SkiffGangway")?"Haven/Saltglass":"Haven/Harbor");
                    }
                    renderer.sharedMaterials=slots;
                    var block=new MaterialPropertyBlock();
                    block.SetVector("_ShoreRight",parent.right);block.SetVector("_CoralCentre",Vector3.down*100);
                    block.SetColor("_Paint",path.Contains("Nautilus")?new Color(.86f,.35f,.05f):new Color(.1f,.48f,.45f));block.SetColor("_Brightwork",new Color(.99f,.69f,.31f));
                    block.SetFloat("_Power",1);
                    if(pier)block.SetFloat("_Offshore",4);
                    renderer.SetPropertyBlock(block);
                }
                foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                return model;
            }
            // Match HarborCheck.Portraits("Coast"): the original title skiff,
            // copper lighthouse, hibiscus grove and gold Nautilus at its berth.
            Art("Haven/Beacon",titleFleet,new Vector3(-9.18f,surface+1.32f,3),Vector3.one,180);
            Art("Haven/Grove",titleFleet,new Vector3(9.32f,surface+1.32f,2.6f),Vector3.one,180);
            Art("Haven/Nautilus",titleFleet,new Vector3(16.8f,surface+.24f,-6.5f),Vector3.one,290);
            Art("Haven/SkiffGangway",titleFleet,new Vector3(0,surface+1.32f,-18.34f),Vector3.one,180,true);
            if(titleBoat)
            {
                var source=titleBoat.transform;
                var skiff=new GameObject("Title Tidefin skiff").transform;
                skiff.SetParent(titleFleet,false);
                skiff.localPosition=new Vector3(-.79f,surface,-21.16f);
                skiff.localRotation=Quaternion.Euler(0,90,0);
                skiff.localScale=source.lossyScale;
                foreach(var mesh in source.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool visible=true;
                    for(var t=mesh.transform;t!=source;t=t.parent)
                        if(!t.gameObject.activeSelf || t.name.ToLowerInvariant().Contains("anchor")){visible=false;break;}
                    if(!visible || !mesh.enabled || !mesh.TryGetComponent<MeshFilter>(out var filter))continue;
                    var copy=new GameObject(mesh.name).transform;
                    copy.SetParent(skiff,false);
                    copy.localPosition=source.InverseTransformPoint(mesh.transform.position);
                    copy.localRotation=Quaternion.Inverse(source.rotation)*mesh.transform.rotation;
                    var scale=mesh.transform.lossyScale;var parentScale=source.lossyScale;
                    copy.localScale=new Vector3(scale.x/parentScale.x,scale.y/parentScale.y,scale.z/parentScale.z);
                    copy.gameObject.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
                    var renderer=copy.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials=mesh.sharedMaterials;
                    renderer.shadowCastingMode=mesh.shadowCastingMode;
                    var block=new MaterialPropertyBlock();mesh.GetPropertyBlock(block);renderer.SetPropertyBlock(block);
                }
            }
        }

        int NextTitleShot(int current)
        {
            if(titleShots==null || titleShots.Length==0)return -1;
            for(int step=1;step<=titleShots.Length;step++)
            {
                int index=(current+step)%titleShots.Length;
                var shot=titleShots[index];
                if(shot!=null && shot.enabled && shot.marker)return index;
            }
            return -1;
        }

        void FrameTitleShot(int index)
        {
            if(!TitleHouseReady || !viewer || index<0 || index>=titleShots.Length)return;
            var shot=titleShots[index];
            if(shot==null || !shot.marker)return;
            viewer.SetPositionAndRotation(shot.marker.position,shot.marker.rotation);
            if(viewer.TryGetComponent<Camera>(out var camera))camera.fieldOfView=shot.fov;
            if(titleHouse.gameObject.activeSelf!=shot.showHouse)titleHouse.gameObject.SetActive(shot.showHouse);
            titleHouse.position=new Vector3(0,(settings?settings.waterLevel:0)+(shot.showFleet?1.32f:.55f),0);
            if(shot.showFleet)CreateTitleFleet();
            if(titleFleet && titleFleet.gameObject.activeSelf!=shot.showFleet)titleFleet.gameObject.SetActive(shot.showFleet);
            if(titleBoat && titleBoat.activeSelf!=shot.showBoat)
            {
                titleBoat.SetActive(shot.showBoat);
                var ocean=OceanRenderer.Active;
                if(ocean && ocean.gameObject.scene==gameObject.scene)ocean.Vessel=shot.showBoat?titleVessel:null;
            }
        }

        void UpdateTitleShots(float dt)
        {
            int next=NextTitleShot(titleShot);
            if(next<0)
            {
                // Disabling all shots returns to the house without a blank screen.
                next=titleShots!=null && titleShots.Length>0 && titleShots[0]?.marker?0:-1;
                if(next<0)return;
            }
            if(titleShot<0 || EnabledTitleShots<=1)
            {
                titleShot=next;
                TitleFade=0;pendingShot=-1;titleShotTime=0;
                FrameTitleShot(titleShot);
                return;
            }
            float fade=Mathf.Max(.05f,titleShotFadeSeconds);
            if(pendingShot>=0)
            {
                TitleFade=Mathf.Min(1,TitleFade+dt/fade);
                if(TitleFade>=1)
                {
                    titleShot=pendingShot;
                    pendingShot=-1;
                    titleShotTime=0;
                }
            }
            else if(TitleFade>0)TitleFade=Mathf.Max(0,TitleFade-dt/fade);
            else
            {
                titleShotTime+=dt;
                if(!titleShots[titleShot].enabled || titleShotTime>=Mathf.Max(1,titleShotHoldSeconds))
                    pendingShot=next;
            }
            FrameTitleShot(titleShot);
        }

        void ApplyTitleAtmosphere(OceanRenderer ocean)
        {
            if(!TitleHouseReady || !ocean || ocean.gameObject.scene!=gameObject.scene)return;
            if(!ocean.SolarFrozen)ocean.FreezeSun(true);
            SetHour(ocean,TitleHour);
            ocean.SetTitleAtmosphere(titleFog,titleBloodMoon,titleWeather==TitleWeather.Calm?0:titleStormStrength,
                (byte)Mathf.Max(0,(int)titleWeather-1));
        }
        private Material cycleSky, originalSky;
        private OuterIsles isles;
        [Header("Submerged visibility")]
        [SerializeField] private AnimationCurve naturalLight = new(
            new Keyframe(0,1), new Keyframe(15,.94f), new Keyframe(40,.46f),
            new Keyframe(80,.14f), new Keyframe(150,.045f), new Keyframe(230,.016f),
            new Keyframe(330,.007f), new Keyframe(450,.0018f));
        [SerializeField, Range(.01f,.06f)] private float litFogLimit = .019f;
        [SerializeField, Range(.1f,.8f)] private float deepFogDensity = .185f;
        [SerializeField] private Color deepMist = new(.047f,.094f,.149f);
        [SerializeField, Range(1, 10)] private float diverLightRadius = 6.5f;
        [SerializeField, Range(0, 1)] private float diverLightStrength = .34f;
        private static readonly int DiverLight = Shader.PropertyToID("_BTS_DiverLight");
        private static readonly int DiverLightColor = Shader.PropertyToID("_BTS_DiverLightColor");
        private Inventory.FishingProfile observer;
        private FilmGrain grain;
        private Vignette vignette;
        private int vision;
        private Volume opticalGrade;
        private LayerMask originalVolumeMask;
        private ColorAdjustments opticalColor;
        private float ambientIntensity;
        private Color initialEquator, initialGround;
        private static readonly int SurfaceLight = Shader.PropertyToID("_BTS_SurfaceLight");
        private static readonly int NorthernReach = Shader.PropertyToID("_BTS_NorthernReach");
        private static readonly int SkyTint = Shader.PropertyToID("_BTS_SkyTint");
        private static readonly int SnowCloud = Shader.PropertyToID("_BTS_SnowCloud");
        private Quaternion sunRotation;
        private bool cycle;
        private Volume surfaceGrade;
        private Bloom bloom;
        private ColorAdjustments surfaceColor;
        private UniversalAdditionalCameraData cameraData;
        private AntialiasingMode originalAA;

        private void CreateSurfaceGrade()
        {
            if (viewer && viewer.TryGetComponent(out cameraData))
                originalAA = cameraData.antialiasing;
            surfaceGrade = gameObject.AddComponent<Volume>();
            surfaceGrade.isGlobal = true;
            bloom = surfaceGrade.profile.Add<Bloom>();
            surfaceColor = surfaceGrade.profile.Add<ColorAdjustments>();
            if (viewer) observer = viewer.GetComponentInParent<Inventory.FishingProfile>();
            if (observer && cameraData)
            {
                // Isolate the optical grade from the default volume mask used by
                // the menu, secondary views and HUD. Only the local eye opts in.
                var mount = new GameObject("Personal optics");
                mount.transform.SetParent(transform,false);
                mount.layer = LayerMask.NameToLayer("Divers");
                originalVolumeMask = cameraData.volumeLayerMask;
                cameraData.volumeLayerMask = originalVolumeMask.value | (1 << mount.layer);
                opticalGrade = mount.AddComponent<Volume>();
                opticalGrade.isGlobal = true;
                opticalGrade.priority = surfaceGrade.priority + 1;
                opticalGrade.weight = 0;
                grain = opticalGrade.profile.Add<FilmGrain>();
                grain.intensity.Override(.065f);
                vignette = opticalGrade.profile.Add<Vignette>();
                vignette.intensity.Override(.21f);
                vignette.smoothness.Override(.52f);
                opticalColor = opticalGrade.profile.Add<ColorAdjustments>();
            }
            surfaceColor.contrast.Override(7f);
            surfaceColor.postExposure.Override(-.10f);
        }

        private void OnEnable()
        {
            cycle = sun && (gameObject.scene.name == "OceanTest" || gameObject.scene.name == "LoadingScreen");
            if (!cycle) return;
            sunRotation = sun.transform.rotation;
            ambientIntensity = RenderSettings.ambientIntensity;
            originalSky = RenderSettings.skybox;
            CreateSurfaceGrade();
            initialEquator = RenderSettings.ambientEquatorColor;
            initialGround = RenderSettings.ambientGroundColor;
            var sky = Resources.Load<Shader>("TradeSky");
            var banks = Resources.Load<Texture2D>("Cumulus");
            if (sky && sky.isSupported && banks)
            {
                cycleSky = new Material(sky);
                cycleSky.SetTexture("_Banks", banks);
                Shader.SetGlobalTexture("_BTS_Banks", banks);
                RenderSettings.skybox = cycleSky;
            }
        }

        internal void SetHour(OceanRenderer ocean, float hour)
        {
            float desired = Mathf.Repeat(hour - startHour, 24) / 24 * 60 * Mathf.Max(.1f, dayMinutes);
            ocean.SolarOffset = desired - (ocean.SolarFrozen ? 0 : ocean.WaveTime);
        }

        static readonly int WeatherAir=Shader.PropertyToID("_BTS_WeatherAir");
        static readonly int SurfaceVeil=Shader.PropertyToID("_BTS_SurfaceVeil");

        static void ClearAir()
        {
            Shader.SetGlobalVector(WeatherAir,Vector4.zero);
            Shader.SetGlobalVector(SurfaceVeil,Vector4.zero);
        }

        // Waves, traffic, co-op boats and the shore share the air between
        // the camera and the horizon. A rain front can arrive without mist.
        internal static void SurfaceAir(Color horizon,float mist,float gale,float snow,
            bool original,FogMode mode,float density)
        {
            float wet=Mathf.Clamp01(Mathf.Max(gale,snow*.61f));
            float fog=Mathf.Clamp01(mist);
            // Blend from the actual clear mode. The scene's linear fog
            // density field is unused and must not cause a pop at onset.
            float dry=original && mode!=FogMode.Linear?density:0;
            float bank=Mathf.Lerp(dry,.032f,fog*(1.79f-.79f*fog));
            float air=Mathf.Max(bank,.018f*Mathf.Sqrt(wet));
            bool changed=wet>.0001f || fog>.0001f;
            // The clear sea's linear range starts at 500 m, beyond every
            // shipping lane and approach model. Air between the player and
            // those models should scatter the same light as the coast.
            // Preserve 99.6% of linear contrast at 20 m, 72% at 180 m.
            const float coastalDensity=.00318f;
            bool coast=original && mode==FogMode.Linear;
            RenderSettings.fog=changed || original;
            RenderSettings.fogMode=changed || coast?FogMode.ExponentialSquared:mode;
            RenderSettings.fogDensity=coast?Mathf.Max(coastalDensity,air):changed?air:density;
            RenderSettings.fogColor=horizon.gamma;
            // The mountains and sea already have painted aerial perspective.
            // Keep the weather term separate so we don't haze them twice.
            Shader.SetGlobalVector(WeatherAir,new Vector4(horizon.r,horizon.g,horizon.b,
                changed?air*air*1.442695f:0));
            float start=RenderSettings.fogStartDistance;
            Shader.SetGlobalVector(SurfaceVeil,coast?new Vector4(coastalDensity*coastalDensity*1.442695f,
                start,1f/Mathf.Max(1,RenderSettings.fogEndDistance-start),0):Vector4.zero);
        }

        private void UpdateDay(float seconds, bool submerged, float depth, int quality)
        {
            if(submerged)ClearAir();
            float solar = OceanRenderer.Active ? OceanRenderer.Active.SolarSeconds : seconds;
            float angle = Mathf.Repeat(startHour / 24f + solar / (60f * Mathf.Max(.1f, dayMinutes)), 1f) * 360 - 90;
            float altitude = Mathf.Sin(angle * Mathf.Deg2Rad);
            float light = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.12f, .45f, altitude));
            float brightness = Mathf.Lerp(.12f, 1, light) * Mathf.Lerp(1, (OceanRenderer.Active?OceanRenderer.Active.FrontLight:1), OceanRenderer.Storm);
            var azimuth=TitleHouseReady?titleSunAzimuth:sunRotation.eulerAngles.y;
            var rotation = Quaternion.Euler(angle, azimuth, 0);
            Vector3 toSun = rotation * Vector3.back;
            if(TitleHouseReady && titleBloodMoon)
            {
                bool half=titleShot>=0&&titleShot<titleShots.Length&&titleShots[titleShot].halfMoon;
                toSun=-(Quaternion.Euler(-(half?Mathf.Min(4.5f,titleMoonHeight):titleMoonHeight),
                    viewer.eulerAngles.y+(half?0:titleMoonOffset),0)*Vector3.forward);
            }
            sun.transform.rotation = altitude < 0 ? Quaternion.Euler(angle + 180, azimuth, 0) : rotation;
            if (submerged)
            {
                float ambient = Mathf.Clamp01(naturalLight.Evaluate(depth)) * brightness;
                // At the bottom of a marked dive, the vent plume, mineral seam
                // or survey lamps silhouette the nearby rock. Keep the rest of
                // the deep water dark, including the long descent to the mark.
                int id=Soundings.Near(viewer.position.x,viewer.position.z,44);
                float glow=0;
                if(id>=3)
                {
                    Vector3 delta=viewer.position-Soundings.Position(id);
                    delta.y=depth-Soundings.TargetDepth(id);
                    glow=Mathf.SmoothStep(1,0,Mathf.InverseLerp(14,43,delta.magnitude));
                    ambient=Mathf.Max(ambient,(id==3?.33f+.3f*brightness:.255f)*glow);
                }
                if(observer) observer.AmbientLight=ambient;
                float visibility = Mathf.Max(ambient, vision == 2 ? .48f : vision == 1 ? .33f : 0);
                waterExposure = visibility;
                Shader.SetGlobalFloat(DiveLight, visibility);
                RenderSettings.fogColor *= Mathf.Sqrt(visibility);
                float limit = vision > 0 ? litFogLimit * .8f :
                    observer && observer.OpticOn ? litFogLimit : .033f;
                // Let distance obscure the abyss while nearby objects keep their pigment.
                float deep = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(40, 115, depth));
                float storm = 1 + (OceanRenderer.Active?OceanRenderer.Active.Mist:0) * OceanRenderer.Storm;
                float density = Mathf.Min(limit, RenderSettings.fogDensity * storm);
                float penetration = vision == 2 ? .51f : vision == 1 ? .66f :
                    observer && observer.OpticOn ? .82f : 1f;
                // In deep water the default fog leaves under 2% contrast beyond
                // 11 m without a lamp or 14 m with the starter lamp.
                float mist = deepFogDensity * penetration * storm*(1-.62f*glow);
                RenderSettings.fogDensity = Mathf.Lerp(density, Mathf.Max(density, mist), deep);
                var veil=id==6?new Color(.151f,.084f,.047f):new Color(.029f,.12f,.19f);
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor,Color.Lerp(deepMist,veil,glow),deep);
                // A notch in the shelf admits an oblique shaft at the wreck.
                // It closes at dusk. Deeper sites are lit by their own sources.
                if(id==3 || id==4)
                {
                    var shaft=(id==3?new Color(.052f,.334f,.426f):new Color(.045f,.205f,.328f))*brightness;
                    RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,shaft,glow);
                }
                UpdateDive(seconds, depth, ambient, altitude, quality,id==3?glow:0);
                sun.intensity *= ambient;
                float fill = deep * (1 - visibility);
                RenderSettings.ambientLight = RenderSettings.ambientLight * visibility
                    + new Color(.28f,.35f,.43f) * fill;
                // Goggles raise ambient visibility. Never impose a minimum haze in clear water.
                if (vision > 0)
                    RenderSettings.ambientLight += new Color(.42f,.49f,.51f) * (visibility-ambient);
                if (causticLight) causticLight.intensity *= ambient;
                RenderSettings.ambientIntensity = ambientIntensity * (visibility + .6f * fill);
                return;
            }

            float day = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.18f, .24f, altitude));
            float dusk = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.015f, .35f, Mathf.Abs(altitude)));
            float gale = OceanRenderer.Storm;
            Color Palette(Color night, Color noon, Color twilight, Color storm)
            {
                var clear = Color.Lerp(Color.Lerp(night, noon, day), twilight, dusk);
                return Color.Lerp(clear, storm * Mathf.Lerp(.16f, .48f, day), gale);
            }

            // Linear sky radiance. Send the same horizon to distant water and fog.
            Color horizon = Palette(new(.037f,.084f,.17f), new(.49f,.76f,1.04f), new(1.15f,.48f,.24f), new(.18f,.37f,.39f));
            Color zenith = Palette(new(.002f,.006f,.034f), new(.032f,.205f,.67f), new(.094f,.11f,.32f), new(.018f,.05f,.10f));
            var weather=OceanRenderer.Active ? OceanRenderer.Active.Climate : default;
            float overcast=weather.snowCloud;
            horizon=Color.Lerp(horizon,Palette(new(.043f,.065f,.106f),new(.59f,.69f,.76f),
                new(.53f,.40f,.40f),new(.22f,.36f,.42f)),overcast);
            horizon=Color.Lerp(horizon,new Color(.215f,.022f,.036f),weather.moon*(TitleHouseReady?.36f:.81f));
            zenith=Color.Lerp(zenith,new Color(.049f,.002f,.017f),weather.moon*(TitleHouseReady?.58f:1));
            horizon=Color.Lerp(horizon,Color.Lerp(new Color(.078f,.104f,.14f),new Color(.55f,.698f,.70f),day),weather.mist*.65f);
            SurfaceAir(horizon,weather.mist,gale,overcast,initialFog,initialFogMode,initialFogDensity);
            if (cycleSky)
            {
                cycleSky.SetVector("_SkyClock", new Vector4(seconds, day, dusk, gale));
                cycleSky.SetVector("_ToSun", toSun);
                cycleSky.SetFloat("_TitleMoonClearance",TitleHouseReady&&titleBloodMoon?1:0);
                cycleSky.SetFloat("_TitleMoonHalf",TitleHouseReady&&titleBloodMoon&&titleShot>=0&&titleShot<titleShots.Length&&titleShots[titleShot].halfMoon?1:0);
                cycleSky.SetVector("_Horizon", horizon);
                cycleSky.SetVector("_Zenith", zenith);
            }
            Shader.SetGlobalVector("_BTS_MoonDirection",-toSun);
            Shader.SetGlobalVector(SurfaceLight, new Vector4(day, dusk, gale, 1));
            Shader.SetGlobalVector(SkyTint, horizon);
            Shader.SetGlobalFloat(SnowCloud,overcast);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.ambientSkyColor = Palette(new(.22f,.32f,.54f), new(.59f,.75f,.96f), new(.72f,.57f,.70f), new(.48f,.69f,.74f));
            RenderSettings.ambientEquatorColor = Palette(new(.13f,.21f,.34f), new(.43f,.51f,.59f), new(.62f,.38f,.30f), new(.24f,.42f,.45f));
            RenderSettings.ambientGroundColor = Palette(new(.065f,.108f,.18f), new(.25f,.33f,.36f), new(.26f,.16f,.23f), new(.10f,.22f,.26f));
            sun.color = Color.Lerp(Color.Lerp(new Color(.46f,.68f,1), initialSunColor, day),
                new Color(1,.57f,.29f), dusk);
            sun.color = Color.Lerp(sun.color, Color.Lerp(Color.white,(OceanRenderer.Active?OceanRenderer.Active.FrontColor:Color.white),.28f), gale);
            sun.color=Color.Lerp(sun.color,new Color(1,.18f,.14f),weather.moon*(TitleHouseReady?.36f:1));
            sun.intensity = initialSunIntensity * Mathf.Lerp(.31f, 1.37f, day) * Mathf.Lerp(1,(OceanRenderer.Active?OceanRenderer.Active.FrontLight:1),gale)
                * (1-.57f*overcast);
        }

        private void Awake()
        {
            if (sun)
            {
                var daylight = sun.GetUniversalAdditionalLightData();
                daylight.renderingLayers = (uint)daylight.renderingLayers | Player.FirstPersonBodyVisuals.InstrumentLayer;
            }
            initialAmbientMode = RenderSettings.ambientMode;
            initialFog = RenderSettings.fog;
            initialFogMode = RenderSettings.fogMode;
            initialFogColor = RenderSettings.fogColor;
            initialFogDensity = RenderSettings.fogDensity;
            initialAmbient = RenderSettings.ambientLight;
            if (sun != null)
            {
                initialSunColor = sun.color;
                initialSunIntensity = sun.intensity;
            }
        }

        private ParticleSystem rain;
        private Material rainMaterial;

        [Header("Underwater scattering")]
        [SerializeField, Range(0, 1)] private float shaftStrength = .74f;
        [SerializeField, Range(0, 2)] private float planktonDensity = 1;
        private Material shafts;
        private bool cabinAir,pelicanAir;
        private bool snowConfigured;
        private Camera diveCamera;
        private static readonly int DiveSun = Shader.PropertyToID("_DiveSun");
        private static readonly int WaterColumn = Shader.PropertyToID("_BTS_WaterColumn");
        private float waterExposure;
        private static readonly int DiveLight = Shader.PropertyToID("_BTS_DiveLight");
        private static readonly int DiveTime = Shader.PropertyToID("_DiveTime");

        private void PrepareDive()
        {
            if (!shafts && viewer.TryGetComponent(out diveCamera))
            {
                var shader = Resources.Load<Shader>("SunShafts");
                if (shader && shader.isSupported) shafts = new Material(shader);
            }
            if (!marineSnow || snowConfigured) return;
            snowConfigured = true;
            marineSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = marineSnow.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1400;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.018f, .105f);
            main.startSize = new ParticleSystem.MinMaxCurve(.018f, .068f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.38f,.87f,1,.47f), new Color(1,.97f,.75f,.93f));
            var shape = marineSnow.shape;
            shape.radius = 8f;
            var velocity = marineSnow.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = .065f;
            velocity.y = -.042f;
            velocity.z = .026f;
            var noise = marineSnow.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = .14f;
            noise.frequency = .38f;
            noise.scrollSpeed = .12f;
            var fade = marineSnow.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f),
                        new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
        }

        private float biomeParticles = 1;
        private void UpdateDive(float seconds, float depth, float brightness, float altitude, int quality,float opening=0)
        {
            if (!wasUnderwater) PrepareDive();
            Vector3 direction = -sun.transform.forward;
            // Refraction compresses the sky into a cone above the swimmer.
            direction.x *= .75f;
            direction.z *= .75f;
            direction.y = Mathf.Sqrt(1 - direction.x*direction.x - direction.z*direction.z);
            float amount = shaftStrength * Mathf.Max(Mathf.Exp(-depth*.046f)*Mathf.InverseLerp(68,32,depth),.68f*opening) * brightness *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.04f,.27f, altitude)) *
                Mathf.InverseLerp(.06f, 1.3f, depth);
            Shader.SetGlobalVector(DiveSun, new Vector4(direction.x, direction.y, direction.z, amount));
            if (shafts && diveCamera && amount > .009f && !pelicanAir)
            {
                shafts.SetInt("_AirMask",cabinAir ? 1 : 0);
                shafts.SetFloat(DiveTime, seconds);
                var draw = new RenderParams(shafts)
                {
                    camera = diveCamera,
                    worldBounds = new Bounds(viewer.position, Vector3.one * 10),
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false
                };
                Graphics.RenderPrimitives(draw, MeshTopology.Triangles, 3);
            }
            if (marineSnow)
            {
                marineSnow.transform.position = viewer.position + viewer.forward * 1.6f;
                var emission = marineSnow.emission;
                emission.rateOverTime = planktonDensity * biomeParticles * (quality == 0 ? 102 : 256);
                if (!marineSnow.isPlaying && planktonDensity > 0)
                {
                    // Seed the water immediately on entry without simulating several seconds of noise.
                    marineSnow.Emit(Mathf.RoundToInt(biomeParticles*(quality == 0 ? 100 : 240)));
                    marineSnow.Play();
                }
            }
        }

        ParticleSystem flurries;
        Material snowMaterial;
        void Snow(float winter)
        {
            if(winter<=.01f || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {
                if(flurries && (flurries.isPlaying || flurries.isPaused || flurries.particleCount>0))
                    flurries.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            if(!flurries)
            {
                snowMaterial=new Material(Resources.Load<Shader>("GreenGale")){renderQueue=3011};
                flurries=new GameObject("Windblown snow").AddComponent<ParticleSystem>();
                flurries.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=flurries.main;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.startLifetime=5.5f;main.maxParticles=3900;main.startSpeed=0;
                main.startSize=new ParticleSystem.MinMaxCurve(.019f,.083f);
                main.startColor=new Color(.94f,.98f,1,.97f);
                var source=flurries.shape;source.shapeType=ParticleSystemShapeType.Box;
                source.scale=new Vector3(33,8,33);
                var n=flurries.noise;
                n.enabled=true;n.strength=.48f;n.frequency=.67f;n.scrollSpeed=.31f;
                var renderer=flurries.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=snowMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            var v=flurries.velocityOverLifetime;
            v.enabled=true;v.space=ParticleSystemSimulationSpace.World;
            v.x=1.21f+OceanRenderer.Storm*2.7f;v.y=-2.35f;v.z=-.55f;
            flurries.transform.position=viewer.position+new Vector3(-4,7.6f,3);
            var rate=flurries.emission;rate.rateOverTime=winter*(475+195*OceanRenderer.Storm);
            snowMaterial.SetFloat("_GaleStrength",1.28f);
            if(!flurries.isPlaying)flurries.Play();
        }

        Multiplayer.CoopSession lodgeSession;
        static readonly int Shelter = Shader.PropertyToID("_HarborShelter");

        static readonly int ShelterAxis=Shader.PropertyToID("_HarborAxis");
        void ShelterPrecipitation()
        {
            if ((!flurries || !flurries.isPlaying) && (!rain || !rain.isPlaying)) return;
            if (!lodgeSession) lodgeSession=FindAnyObjectByType<Multiplayer.CoopSession>();
            Vector4 axis=new(1,0,0,0);
            Vector4 origin=lodgeSession ? lodgeSession.WeatherShelter(viewer.position,out axis) : Vector4.zero;
            if (snowMaterial) { snowMaterial.SetVector(Shelter,origin); snowMaterial.SetVector(ShelterAxis,axis); }
            if (rainMaterial) { rainMaterial.SetVector(Shelter,origin); rainMaterial.SetVector(ShelterAxis,axis); }
        }

        private void UpdateGale(bool submerged)
        {
            float winter=OceanRenderer.Active?OceanRenderer.Active.Climate.winter:0;
            Snow(submerged?0:winter);
            float strength = OceanRenderer.Storm*(1-winter);
            if (submerged || strength <= .01f || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                if (rain && rain.gameObject.activeSelf)
                {
                    rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    rain.gameObject.SetActive(false);
                }
                return;
            }
            if (!rain)
            {
                var shader = Resources.Load<Shader>("GreenGale");
                if (!shader) return;
                rainMaterial = new Material(shader) { renderQueue = 3010 };
                var drops = new GameObject("Green Gale rain");
                rain = drops.AddComponent<ParticleSystem>();
                rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = rain.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Shape;
                main.maxParticles = 1600;
                main.startLifetime = .72f;
                main.startSpeed = 0;
                main.startSize = new ParticleSystem.MinMaxCurve(.008f, .022f);
                var shape = rain.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(18, .5f, 18);
                var velocity = rain.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.y = -17;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(.55f,.80f,.94f,.56f), new Color(.89f,1,.95f,1));
                var streaks = rain.GetComponent<ParticleSystemRenderer>();
                streaks.sharedMaterial = rainMaterial;
                streaks.renderMode = ParticleSystemRenderMode.Stretch;
                streaks.velocityScale = .013f;
                streaks.lengthScale = 2;
                streaks.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Keep rain and windblown foam heading the same way. Start the drops
            // upwind so they cross the diver's position at eye height.
            Vector2 wind = settings.GetWave(0).direction.normalized * Mathf.Lerp(3, 7, strength);
            var drift = rain.velocityOverLifetime;
            drift.x = wind.x;
            drift.z = wind.y;
            rain.transform.position = viewer.position + Vector3.up * 7 - new Vector3(wind.x, 0, wind.y) * (7f/17f);
            var emission = rain.emission;
            emission.rateOverTime = OceanRenderer.Active.Rain * strength;
            if (!rain.gameObject.activeSelf) rain.gameObject.SetActive(true);
            if (!rain.isPlaying) rain.Play();
            rainMaterial.SetFloat("_GaleStrength", strength);
        }

        // A soft light around the local diver, independent of the forward helmet beam.
        private void UpdateDiverLight(OceanRenderer ocean, float depth)
        {
            if (!ocean || !ocean.HasFloor || ocean.Biomes.levels.Length < 3)
            {
                Shader.SetGlobalVector(DiverLightColor, Vector4.zero);
                return;
            }
            var third = ocean.Biomes.levels[2];
            float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, third.transition, depth - third.minDepth));
            Vector3 center = viewer.position;
            Shader.SetGlobalVector(DiverLight, new Vector4(center.x, center.y, center.z, 1f / diverLightRadius));
            Shader.SetGlobalVector(DiverLightColor, new Vector4(.55f, .8f, 1f, 0) * (diverLightStrength * fade));
        }

        // Scale by existing brightness so the abyss stays dark and visibility stays unchanged.
        static Color WinterLight(Color color, float frost)
        {
            float peak = color.maxColorComponent;
            return Color.Lerp(color, new Color(.33f * peak, .69f * peak, 1.42f * peak, color.a), frost * .94f);
        }

        private void Start(){MakeTitleHouse();}

        private void LateUpdate()
        {
            if (viewer == null && Camera.main != null)
                viewer = Camera.main.transform;
            if (settings == null || viewer == null)
                return;

            var ocean = OceanRenderer.Active;
            if(ocean){ocean.solarPeriod=Mathf.Max(6,60*dayMinutes);ocean.solarStart=startHour;}
            if(TitleHouseReady){UpdateTitleShots(Time.unscaledDeltaTime);ApplyTitleAtmosphere(ocean);}
            float waveTime = ocean && ocean.Settings == settings ? ocean.WaveTime : Time.time;
            WaterSample sample = OceanWaveMath.Sample(settings, viewer.position, waveTime);
            float depth = sample.height - viewer.position.y;
            // Head bob and wave sampling can straddle the meniscus on
            // alternating frames. Hold the current sky/fog inside a narrow
            // band; keep the depth sent to the water column non-negative.
            bool underwater = depth > (wasUnderwater ? -.025f : .05f);
            if(underwater)depth=Mathf.Max(0,depth);
            float pocket=OceanRenderer.Pocket(viewer.position);
            pelicanAir=observer && observer.InPelican;
            cabinAir = Boats.DivingBell.PublishAir(viewer.position) || pocket>0 || pelicanAir;

            waterExposure = 1;
            if (underwater)
            {
                float depth01 = Mathf.Clamp01(depth / settings.fullDepth);
                // The regular sky ignores fog, so swap it only when crossing the surface.
                if (!wasUnderwater)
                {
                    surfaceSky = RenderSettings.skybox;
                    if (underwaterSky != null) RenderSettings.skybox = underwaterSky;
                }
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = Color.Lerp(settings.shallowFogColor, settings.deepFogColor, depth01);
                // Cap extinction so nearby creatures remain visible on deep dives.
                RenderSettings.fogDensity = Mathf.Min(maximumFog, settings.fogDensityAtSurface + depth * settings.fogDensityPerMeter);

                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.Lerp(settings.underwaterAmbient, settings.deepFogColor, depth01);
                float frost = ocean && !cabinAir ? ocean.Climate.winter : 0;
                if (ocean && ocean.HasFloor)
                {
                    float t = ocean.Biomes.Blend(settings.waterLevel-viewer.position.y,out var a,out var b);
                    RenderSettings.fogColor = Color.Lerp(a.fog,b.fog,t);
                    RenderSettings.fogDensity = Mathf.Min(maximumFog,Mathf.Lerp(a.density,b.density,t));
                    RenderSettings.ambientLight = Color.Lerp(a.ambient,b.ambient,t);
                    biomeParticles = Mathf.Lerp(a.particles,b.particles,t);
                    Shader.SetGlobalColor("_BTS_Spores",Color.Lerp(Color.Lerp(a.plankton,b.plankton,t), new Color(.72f,.91f,1f), frost * .74f).linear);
                    Shader.SetGlobalColor("_BTS_WaterTint",WinterLight(Color.Lerp(a.water,b.water,t), frost).linear);
                }
                if (sun != null)
                {
                    sun.color = Color.Lerp(new Color(0.45f, 0.82f, 0.88f), new Color(0.08f, 0.24f, 0.33f), depth01);
                    sun.intensity = Mathf.Lerp(initialSunIntensity * 0.65f, initialSunIntensity * 0.08f, depth01);
                }
                if (frost > 0)
                {
                    RenderSettings.fogColor = WinterLight(RenderSettings.fogColor, frost);
                    RenderSettings.ambientLight = WinterLight(RenderSettings.ambientLight, frost * .85f);
                    if (sun) sun.color = Color.Lerp(sun.color, new Color(.69f,.86f,1f) * sun.color.maxColorComponent, frost * .85f);
                }
            }
            else if (wasUnderwater)
            {
                RestoreSurfaceLighting();
            }

            if (causticLight != null)
            {
                causticLight.enabled = !pelicanAir && (underwater || depth <= .05f && depth > -18f);
                causticLight.transform.Rotate(Vector3.forward, causticRotationSpeed * Time.deltaTime, Space.Self);
                float nearSurface = Mathf.Clamp01(1f - Mathf.Max(0f, depth) / 35f);
                causticLight.intensity = 1.25f * nearSurface;
            }

            Shader.SetGlobalFloat("_BTS_Underwater", underwater ? 1f : 0f);
            Shader.SetGlobalFloat("_BTS_ViewerDepth", Mathf.Max(0f, depth));
            UpdateDiverLight(ocean, settings.waterLevel - viewer.position.y);
            if (cycle)
            {
                var display = Player.DiveDisplay.Active;
                int quality = display ? display.GraphicsQuality : 2;
                // Only strong HDR highlights should bloom on a dive. Keep surface grading above water.
                // Only the scene viewer owns the grade. Replica divers have disabled cameras.
                vision = underwater && observer && observer.OpticOn ? Mathf.Max(0,-observer.Optic) : 0;
                bool green = vision == 1;
                surfaceGrade.weight = quality == 0 ? 0 : 1;
                surfaceColor.active = !underwater;
                if (opticalGrade)
                {
                    opticalGrade.weight = vision > 0 ? 1 : 0;
                    grain.active = vignette.active = vision>0;
                    vignette.intensity.Override(green?.19f:.11f);
                    opticalColor.colorFilter.Override(green ? new Color(.57f,1,.66f) : Color.white);
                    opticalColor.saturation.Override(green ? -28 : 0);
                    opticalColor.postExposure.Override(green ? .36f : .22f);
                }
                bloom.threshold.Override(underwater ? 1.5f : .94f);
                bloom.intensity.Override(underwater ? .48f : .21f);
                bloom.scatter.Override(underwater ? .64f : .55f);
                if (cameraData)
                    cameraData.antialiasing = quality == 2 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing :
                        quality == 1 ? AntialiasingMode.FastApproximateAntialiasing : originalAA;
                UpdateDay(waveTime, underwater, depth, quality);
                bool showCoast = !underwater && ocean && (ocean.HasFloor || TitleScene && (!TitleHouseReady || titleLandscapeHills)) && cycleSky;
                Shader.SetGlobalFloat(NorthernReach,showCoast ? OuterIsles.Passage(viewer.position.z) : 0);
                if (showCoast || underwater && ocean && ocean.HasFloor && depth<18 && cycleSky)
                {
                    isles ??= new OuterIsles();
                    isles.Draw(viewer,ocean,TitleHouseReady);
                }
                if(underwater && !cabinAir && ocean && ocean.HasFloor)
                {
                    var eye=viewer.position;
                    if(ocean.vault?.morrow is {revision:>0} throat)
                    {
                        var q=eye-throat.center;
                        float inside=Mathf.SmoothStep(1,0,Mathf.Max((Mathf.Abs(q.x)-1.16f)/1.62f,
                            Mathf.Max((Mathf.Abs(q.z)-2.25f)/3.67f,(q.y-2.21f)/1.36f)));
                        if(inside>0)
                        {
                            RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,new Color(.037f,.061f,.103f),inside);
                            RenderSettings.fogDensity=Mathf.Lerp(RenderSettings.fogDensity,.128f,inside);
                            RenderSettings.ambientLight*=Color.Lerp(Color.white,new Color(.34f,.31f,.49f),inside);
                            waterExposure*=1-.41f*inside;
                            if(sun)sun.intensity*=1-.73f*inside;
                            if(causticLight)causticLight.intensity*=1-.94f*inside;
                        }
                    }
                    var site=Seafloor.At(ocean,eye.x,eye.z,0);
                    if(MermaidCourt.IsCastle(site))
                    {
                        var p=eye-site.position;
                        float distance=new Vector2(p.x,p.z).magnitude;
                        float veil=Mathf.SmoothStep(1,0,Mathf.Max((distance-19)/16,(p.y-13)/17));
                        RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,new Color(.052f,.047f,.135f),.82f*veil);
                        RenderSettings.fogDensity*=1+.12f*veil;
                        RenderSettings.ambientLight*=Color.Lerp(Color.white,new Color(.71f,.56f,.85f),veil);
                        waterExposure*=1-.38f*veil;
                        if(sun)sun.intensity*=1-.43f*veil;
                    }
                }
                if(underwater && !cabinAir && observer && observer.VoidWeight>0)
                {
                    float shadow=observer.VoidWeight;
                    RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,new Color(.002f,.004f,.01f),shadow);
                    RenderSettings.fogDensity=Mathf.Lerp(RenderSettings.fogDensity,.54f,shadow);
                    waterExposure*=1-.96f*shadow;
                    RenderSettings.ambientLight*=1-.96f*shadow;
                    if(sun)sun.intensity*=1-.94f*shadow;
                    if(opticalGrade)
                    {
                        opticalGrade.weight=1;
                        opticalColor.postExposure.Override(Mathf.Lerp(vision==0?0:green?.36f:.22f,-3.3f,shadow));
                    }
                }
                var weather=OceanRenderer.Active;
                if(weather && !Boats.DivingBell.Sheltered(viewer.position))
                {
                    float flash=weather.Flash;
                    waterExposure+=flash*.13f;
                    if(flash>0 && sun) sun.intensity+=flash*(underwater?.12f:1.2f);
                    RenderSettings.ambientLight+=new Color(.32f,.36f,.49f)*flash*(underwater?.13f:1);
                    if(weather.Front==4 && OceanRenderer.Storm>0 && opticalGrade && (!observer || observer.VoidWeight==0))
                    {
                        opticalGrade.weight=Mathf.Max(opticalGrade.weight,OceanRenderer.Storm);
                        opticalColor.postExposure.Override(Mathf.Lerp(vision==0?0:green?.36f:.22f,vision>0?.25f:-1.42f,OceanRenderer.Storm));
                    }
                }
                if(underwater && !cabinAir && observer && observer.guardianFear>.005f)
                {
                    float fear=observer.guardianFear;
                    float shock=observer.guardianShock;
                    RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,new Color(.016f,.023f,.044f),.91f*fear);
                    RenderSettings.fogDensity=Mathf.Max(RenderSettings.fogDensity,.062f+.093f*fear);
                    waterExposure*=1-.71f*fear;
                    RenderSettings.ambientLight*=1-.71f*fear;
                    if(sun)sun.intensity*=1-.74f*fear;
                    if(opticalGrade)
                    {
                        opticalGrade.weight=1;
                        vignette.active=true;
                        vignette.intensity.Override(Mathf.Lerp(vision>0?.36f:.04f,.56f,fear)+.08f*shock);
                        opticalColor.postExposure.Override(Mathf.Min(opticalColor.postExposure.value,
                            (vision>0?.25f:0)-fear*1.35f-shock*.4f));
                    }
                }
                if(pocket>0)
                {
                    RenderSettings.fogDensity*=1-.81f*pocket;
                    RenderSettings.ambientLight=Color.Lerp(RenderSettings.ambientLight,new Color(.26f,.32f,.32f),pocket*.55f);
                }
                UpdateGale(underwater || cabinAir || Boats.DivingBell.Sheltered(viewer.position));
                ShelterPrecipitation();
            }
            // Publish after storms, panic and vision adjustments. The submerged
            // camera sees the same water column through dry cabin windows.
            Shader.SetGlobalVector(WaterColumn, underwater
                ? new Vector4(Mathf.Clamp01(waterExposure), RenderSettings.fogDensity * 1.20112f, depth, 1)
                : Vector4.zero);
            wasUnderwater = underwater;
        }

        private void OnDisable()
        {
            isles?.Dispose();
            isles=null;
            if (shafts) Destroy(shafts);
            if(flurries)Destroy(flurries.gameObject);
            if(snowMaterial)Destroy(snowMaterial);
            if (rain) Destroy(rain.gameObject);
            if (rainMaterial) Destroy(rainMaterial);
            if (wasUnderwater && !cycle) RestoreSurfaceLighting();
            if (cycle)
            {
                if (sun) sun.transform.rotation = sunRotation;
                if (cameraData) cameraData.antialiasing = originalAA;
                if (opticalGrade)
                {
                    if (cameraData) cameraData.volumeLayerMask = originalVolumeMask;
                    opticalGrade.enabled = false;
                    var optics = opticalGrade.profile;
                    foreach (var effect in optics.components) Destroy(effect);
                    Destroy(optics);
                    Destroy(opticalGrade.gameObject);
                }
                if (surfaceGrade)
                {
                    surfaceGrade.enabled = false;
                    var profile = surfaceGrade.profile;
                    foreach (var effect in profile.components) Destroy(effect);
                    Destroy(profile);
                    Destroy(surfaceGrade);
                }
                Shader.SetGlobalVector(SurfaceLight, Vector4.zero);
                Shader.SetGlobalFloat(SnowCloud,0);
                Shader.SetGlobalFloat(NorthernReach,0);
                Shader.SetGlobalTexture("_BTS_Banks", null);
                RestoreSurfaceLighting();
                RenderSettings.ambientEquatorColor = initialEquator;
                RenderSettings.ambientGroundColor = initialGround;
                RenderSettings.ambientIntensity = ambientIntensity;
                if (cycleSky)
                {
                    RenderSettings.skybox = originalSky;
                    Destroy(cycleSky);
                }
            }
            Shader.SetGlobalVector("_BTS_Air",Vector4.zero);
            Shader.SetGlobalVector("_BTS_OtherAir",Vector4.zero);
            pelicanAir=false;
            wasUnderwater = false;
            Shader.SetGlobalFloat("_BTS_Underwater", 0f);
            Shader.SetGlobalFloat("_BTS_ViewerDepth", 0f);
            Shader.SetGlobalVector(DiverLightColor, Vector4.zero);
        }

        public void Configure(OceanSettings newSettings, Transform newViewer, Light newSun, Light newCausticLight)
        {
            settings = newSettings;
            viewer = newViewer;
            sun = newSun;
            causticLight = newCausticLight;
        }

        private void RestoreSurfaceLighting()
        {
            ClearAir();
            Shader.SetGlobalColor("_BTS_Spores", Color.clear);
            Shader.SetGlobalColor("_BTS_WaterTint", Color.clear);
            Shader.SetGlobalVector(DiveSun, Vector4.zero);
            Shader.SetGlobalVector(WaterColumn, Vector4.zero);
            Shader.SetGlobalFloat(DiveLight, 0);
            if (marineSnow) marineSnow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (RenderSettings.skybox == underwaterSky) RenderSettings.skybox = surfaceSky;
            RenderSettings.ambientMode = initialAmbientMode;
            RenderSettings.fog = initialFog;
            RenderSettings.fogMode = initialFogMode;
            RenderSettings.fogColor = initialFogColor;
            RenderSettings.fogDensity = initialFogDensity;
            RenderSettings.ambientLight = initialAmbient;
            if (sun != null)
            {
                sun.color = initialSunColor;
                sun.intensity = initialSunIntensity;
            }
        }
    }
}
