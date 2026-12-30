using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal readonly struct PelagicClimate
    {
        internal readonly float winter, autumn, spring, mist, moon, snowCloud, remaining;
        internal readonly int season;
        internal bool Red => moon>.28f;
        internal Vector4 Atmosphere=>new(winter,autumn,mist,moon);
        static float Ease(float x)=>SmoothStep(0,1,x);
        internal static uint Hash(int seed,int index)
        {
            uint n=unchecked((uint)(seed^index*73856093));
            n=unchecked((n^(n>>16))*0x7feb352du);
            n=unchecked((n^(n>>15))*0x846ca68bu);
            return n^(n>>16);
        }
        static float Weight(int s,int current,float phase)
        {
            float blend=Ease(phase*9);
            return current==s?blend:current==((s+1)&3)?1-blend:0;
        }
        // A visual-only preset for the title scene, not a voyage weather override.
        internal PelagicClimate(float fog,bool crimson)
        {
            winter=autumn=spring=snowCloud=remaining=0;
            season=1;
            mist=Clamp01(fog);
            moon=crimson?1:0;
        }
        internal PelagicClimate(int seed,float seconds,float days,float duration,byte overrides=0)
        {
            // Start within summer, after spring's fade. Vary the date by seed
            // while leaving at least half a summer and a full autumn before snow.
            float firstSummer=1.125f+(Hash(seed,173)&255)*(.375f/255f);
            float cycle=firstSummer+Max(0,seconds)/Max(60,duration);
            season=FloorToInt(cycle)&3;
            float u=Repeat(cycle,1);
            remaining=(1-u)*Max(60,duration);
            spring=Weight(0,season,u);
            autumn=Weight(2,season,u);
            winter=Weight(3,season,u);
            // The cloud front arrives in late autumn and clears after the last
            // spring flakes. Use voyage time so joiners see the same sky.
            snowCloud=season switch
            {
                2 => Ease(InverseLerp(.96f,1,u)),
                3 => 1,
                0 => 1-Ease(InverseLerp(1f/9,.16f,u)),
                _ => 0
            };
            // Half-day offset keeps the same moon through midnight. Every block
            // of three nights contains one lunar event at a seed-dependent offset.
            int night=FloorToInt(days-.5f);
            int block=FloorToInt(night/3f);
            uint roll=Hash(seed^8197,block);
            float dark=Ease(InverseLerp(.25f,.14f,Abs(Repeat(days+.5f,1)-.5f)));
            moon=night-3*block==roll%3?dark:0;
            // Manual season, fog and moon are independent. Zero restores each natural cycle.
            int selected=overrides&7;
            if(selected>0)
            {
                season=selected-1;
                spring=season==0?1:0;
                autumn=season==2?1:0;
                winter=season==3?1:0;
                snowCloud=winter;
            }
            if((overrides&96)!=0)moon=(overrides&32)!=0?1:0;
            int window=FloorToInt(seconds/156);
            uint bank=Hash(seed+479,window);
            float t=Repeat(seconds,156);
            float ordinary=bank%100<37?Ease(t/22)*Ease((92+(bank>>8)%56-t)/28):0;
            // Use voyage time so a late joiner sees the host's existing weather.
            // Leave the opening five minutes clear, then ease in any active bank.
            mist=Ease(InverseLerp(300,322,seconds))*Lerp(ordinary,(roll&128)==0?0:1,moon);
            if((overrides&24)!=0)mist=(overrides&8)!=0?1:0;
        }
    }

    public sealed partial class OceanRenderer
    {
        [Header("Season length (solar seconds)")]
        // Drift against the solar day so each season gets both daylight and darkness.
        [SerializeField, Min(60)] float seasonLength=810;
        internal float solarPeriod=1200, solarStart=9;
        internal byte ClimateOverrides;
        internal PelagicClimate Climate=>ClimateAt(SolarSeconds);
        internal PelagicClimate ClimateAt(float seconds)=>gameObject.scene.name=="LoadingScreen"?TitleClimate:HasFloor?new PelagicClimate(FloorSeed,seconds,
            solarStart/24+seconds/Max(6,solarPeriod),seasonLength,ClimateOverrides):default;
        internal void CatchUpDeck()
        {
            if(!HasFloor)return;
            float winter=Climate.winter;
            // Only on entry. An ongoing voyage keeps gradual icing and drying.
            UpdateBoatWeather(winter,Storm*(1-winter),24);
        }
        internal static bool Snowing => Active && Active.Climate.winter > .01f;
        internal static bool BloodMoon=>Active && Active.Climate.Red;
        static readonly int SkyWeather=Shader.PropertyToID("_PelagicWeather");
        static readonly int Spring=Shader.PropertyToID("_SpringFlush");
        static readonly int BoatWeather=Shader.PropertyToID("_BTS_BoatWeather");
        internal Vector4 DeckWeather { get; private set; }
        // Ice follows the accumulated winter coating, so short flurries leave
        // only powder. All boats of a given design share one frozen mesh.
        internal float RailIce => InverseLerp(.65f,1,DeckWeather.x);
        Mesh[] iceByTier;
        Material railIce;
        internal void DrawRailIce(int tier,Matrix4x4 matrix)
        {
            if(RailIce<=0 || tier<1 || tier>Boats.BoatPrefab.HullCount)return;
            iceByTier??=new Mesh[Boats.BoatPrefab.HullCount+1];
            if(!iceByTier[tier])iceByTier[tier]=Boats.BoatPrefab.FreezeRails(tier);
            if(!railIce)railIce=new Material(Resources.Load<Shader>("RailIce"));
            railIce.SetFloat("_Rime",RailIce);
            var draw=new RenderParams(railIce)
            {
                shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows=false
            };
            Graphics.RenderMesh(draw,iceByTier[tier],0,matrix);
        }

        void ReleaseRailIce()
        {
            if(iceByTier!=null)foreach(var mesh in iceByTier)if(mesh)Destroy(mesh);
            iceByTier=null;
            if(railIce)Destroy(railIce);
            railIce=null;
        }

        // All hulls, including distant traffic and late-spawned boats, share the same coating.
        internal void UpdateBoatWeather(float winter,float rain,float seconds)
        {
            var state=DeckWeather;
            state.x=MoveTowards(state.x,winter,seconds*(winter>state.x ? .083f : .065f+.19f*rain));
            state.y=MoveTowards(state.y,Clamp01(rain*2),seconds*(rain*2>state.y ? .55f : .048f));
            state.z=rain;
            state.w=settings ? settings.waterLevel : 0;
            DeckWeather=state;
            Shader.SetGlobalVector(BoatWeather,state);
        }
        [SerializeField, Range(5,45)] float iceRefreezeSeconds=32;
        IceWake iceWake;
        void PublishClimate()
        {
            var weather=Climate;
            Shader.SetGlobalVector(SkyWeather,weather.Atmosphere);
            Shader.SetGlobalFloat(Spring,weather.spring);
            UpdateBoatWeather(weather.winter,Storm*(1-weather.winter),Time.deltaTime);
            if(weather.winter<=0)
            {
                iceWake?.Dispose();
                iceWake=null;
                return;
            }
            iceWake??=new IceWake();
            float now=WaveTime;
            void Track(int i,Boats.BoatPrefab b)
            {
                if(!b || !b.isActiveAndEnabled)
                {
                    iceWake.Track(i,null,Vector4.zero,now);
                    return;
                }
                var p=b.transform.position;
                var scale=b.transform.lossyScale;
                float beam=(b.HasWorkDeck?b.HalfBeam:.94f*Max(1,b.OceanFootprint.w)+.32f)*scale.x;
                float stern=(b.HasWorkDeck?b.SternLength:2.62f)*scale.z;
                float bow=(b.HasWorkDeck?b.BowLength:3.1f)*scale.z;
                var forward=b.transform.forward;
                iceWake.Track(i,b,new Vector4(p.x,beam,p.z-stern,p.z+bow),now,new(forward.x,forward.z),stern);
            }
            Track(0,Vessel);Track(1,OtherVessel);Track(2,ThirdVessel);
            Track(3,FourthVessel);Track(4,FifthVessel);Track(5,SixthVessel);
        }
    }
}
