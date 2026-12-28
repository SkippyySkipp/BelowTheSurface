using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using static BelowTheSurface.Ocean.MarineFixture;

namespace BelowTheSurface.Boats
{
    [DefaultExecutionOrder(130)]
    internal sealed class BoatLighting : MonoBehaviour
    {
        private BoatPrefab boat;
        internal readonly DeckPrecipitation Weather = new();
        [System.Serializable]
        sealed class Fittings
        {
            public string name="";
            public Vector4[] lamps=System.Array.Empty<Vector4>();
        }
        [System.Serializable]
        sealed class Catalog { public Fittings[] boats=System.Array.Empty<Fittings>(); }
        static Catalog catalog;
        private Material burnerMaterial;
        private Mesh burners;
        private MeshRenderer glow;
        void OnDestroy()
        {
            Weather.Dispose();
            if(burners)Destroy(burners);
            if(burnerMaterial)Destroy(burnerMaterial);
        }
        Vector4[] FitLamps()
        {
            if(burners)Destroy(burners);
            glow=null;
            catalog??=JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("Fleet/DeckLamps").text);
            string name=BoatPrefab.HullName(tier);
            foreach(var row in catalog.boats)
            {
                if(row.name!=name || row.lamps.Length==0)continue;
                burners=LanternBatch.Build(row.lamps);
                if(!burnerMaterial)burnerMaterial=new Material(Resources.Load<Shader>("Haven/LanternGlow"));
                glow=LanternBatch.Attach(rig,burners,burnerMaterial);
                glow.enabled=false;
                return row.lamps;
            }
            return System.Array.Empty<Vector4>();
        }
        private Transform viewer, rig;
        private MaterialPropertyBlock lanternTint;
        private bool wasLit, wasFlooded, deckReady;
        private bool crown, warned, generator;
        private int tier;
        private readonly Transform[] breakers = new Transform[2];
        private MarineFixture deck, underwater, radio, cooler;
        private readonly MarineFixture[] ports = new MarineFixture[3];
        private readonly Light[] bulbs = new Light[3];
        private readonly DiveBeam[] beams = new DiveBeam[3];
        private static readonly Color Amber = new(1,.65f,.29f);

        internal static Vector3 Switch(BoatPrefab owner, bool flood) => owner.HasWorkDeck
            ? new Vector3(.804f-owner.HalfBeam,.776f,-1.516f + (flood ? .265f : -.265f))
            : new Vector3(0,1.02f,2.56f);

        internal void Setup(BoatPrefab owner, Transform camera)
        {
            lanternTint = new MaterialPropertyBlock();
            boat = owner;
            viewer = camera;
            var original = transform.Find("Lantern glow")?.GetComponent<Light>();
            if (original) original.enabled = false;
        }

        private MarineFixture Control(bool flood)
        {
            var panel = MarineFixture.At(rig, flood ? "Flood switch" : "Deck switch", Switch(boat,flood));
            panel.transform.localRotation = Quaternion.Euler(0,generator ? 90 : 180,0);
            if (generator)
            {
                // Physical breaker in a recessed socket in the cast housing. A lit
                // jewel and the handle position both indicate the replicated state.
                panel.Disc(Vector3.zero,.077f,.025f,Brass,16);
                panel.Disc(new(0,0,.014f),.065f,.02f,Rubber,16);
                panel.Disc(new(0,.065f,.018f),.028f,.029f,Slate);
                panel.Disc(new(0,.065f,.037f),.019f,.018f,Lens);
                var handle = MarineFixture.At(panel.transform,"Breaker lever",new(0,-.015f,.023f));
                breakers[flood ? 1 : 0] = handle.transform;
                handle.Disc(new(0,0,.03f),.017f,.094f,Brass,10);
                handle.Box(new(0,0,.082f),new(.124f,.053f,.041f),Rubber);
                handle.Box(new(0,0,.099f),new(.103f,.045f,.024f),flood ? new Color(.09f,.77f,.96f) : new Color(1,.51f,.087f));
                if (flood)
                {
                    for (int i=-3;i<=3;i++)
                    {
                        float crest = .005f*Mathf.Sin(i*1.22f);
                        for (int j=-1;j<=1;j+=2)
                            handle.Box(new(i*.011f,crest+j*.007f,.113f),new(.011f,.005f,.005f),Lens);
                    }
                }
                else
                {
                    handle.Disc(new(0,0,.114f),.009f,.006f,Lens);
                    for (int i=0;i<8;i++)
                    {
                        float a=i*Mathf.PI*.25f;
                        handle.Disc(new(Mathf.Cos(a)*.017f,Mathf.Sin(a)*.017f,.114f),.003f,.006f,Edge,6);
                    }
                }
                for (int s=-1; s<=1; s+=2)
                    handle.Box(new(.059f*s,0,.084f),new(.014f,.054f,.046f),Brass);
                handle.Finish();
                handle.Illuminate(flood ? Color.cyan : Amber,1.1f);
                panel.Finish();
                return panel;
            }
            panel.Box(new(0,0,-.071f),new(.17f,.22f,.12f),Slate);
            panel.Box(Vector3.zero,new(.15f,.20f,.03f),Brass);
            panel.Box(new(0,-.025f,.024f),new(.088f,.11f,.028f),Rubber);
            panel.Box(new(0,-.02f,.05f),new(.077f,.045f,.043f),flood ? Enamel : Edge);
            panel.Disc(new(0,.06f,.02f),.022f,.023f,Lens);
            for (int side=-1;side<=1;side+=2)
            {
                panel.Disc(new(.057f*side,.079f,.018f),.007f,.009f,Edge,6);
                panel.Disc(new(.057f*side,-.079f,.018f),.007f,.009f,Edge,6);
                panel.Box(new(.054f*side,-.026f,.022f),new(.009f,.081f,.015f),Slate);
            }
            panel.Finish();
            return panel;
        }

        private void Refit()
        {
            if (rig)
            {
                rig.gameObject.SetActive(false);
                Destroy(rig.gameObject);
            }
            crown = boat.HasCrownfin;
            generator = boat.HasWorkDeck;
            tier = boat.HullTier;
            rig = new GameObject("Marine electrical").transform;
            rig.SetParent(transform,false);
            deck = Control(false);
            var fittings=FitLamps();
            for (int i=0; i < (crown ? 3 : 1); i++)
            {
                // Use the authored swing lantern and Crownfin's two stern cages.
                Vector3 point = i == 0 ? new Vector3(.272f,1.265f,3.158f) :
                    new Vector3(i == 1 ? -.91f : .91f,1.86f,-2.12f);
                if (generator)
                    point = i == 0 ? new Vector3(0,1.535f,boat.BowLength-.34f) :
                        new Vector3((i == 1 ? -1 : 1)*boat.CabinLampOffset,1.596f,-2.823f);
                // Retain the existing light budget. Where a ship has several
                // lamps, the bow and the two cabin lamps lead the table.
                if(i<fittings.Length)point=fittings[i];
                var mount = new GameObject("Lantern bounce").transform;
                mount.SetParent(rig,false);
                mount.localPosition = point;
                var bulb = bulbs[i] = mount.gameObject.AddComponent<Light>();
                bulb.type = LightType.Point;
                bulb.color = crown ? boat.DeckTint : Amber;
                bulb.range = crown ? 5.2f : 4.3f;
                bulb.intensity = crown ? 3.4f : 3.7f;
                bulb.shadows = LightShadows.None;
            }
            deckReady = false;
            if (!crown) return;
            if (generator)
            {
                FitFloodlights();
                // Hold the buoy upright in a pair of brass saddles on the reel table.
                var cradle = MarineFixture.At(rig,"Lifebuoy rack",new(boat.HalfBeam-.012f,.529f,-1.669f));
                for (int i=-1;i<=1;i+=2)
                {
                    cradle.Box(new(0,.018f,i*.161f),new(.169f,.036f,.064f),Slate);
                    cradle.Box(new(.059f,.091f,i*.161f),new(.027f,.172f,.055f),Brass);
                    cradle.Box(new(-.056f,.057f,i*.161f),new(.032f,.088f,.055f),Brass);
                    cradle.Box(new(-.056f,.101f,i*.161f),new(.036f,.014f,.061f),Edge);
                }
                cradle.Finish();
            }
            // Crownfin retains the weather warning in the canopy. No pedestal
            // or generator occupies the skiff's port aisle.
            radio = MarineFixture.At(rig,"Gale receiver",generator ?
                new Vector3(.245f-boat.HalfBeam,1.357f,-1.516f) : new Vector3(-.543f,1.917f,-.872f));
            if (generator)
            {
                radio.transform.localRotation = Quaternion.Euler(0,90,0);
                for (int s=-1; s<=1; s+=2)
                    radio.Box(new(s*.14f,-.221f,0),new(.038f,.25f,.071f),Brass);
                radio.Box(new(0,-.108f,0),new(.32f,.034f,.148f),Slate);
            }
            else radio.Box(new(0,.144f,0),new(.058f,.147f,.082f),Brass);
            radio.Box(Vector3.zero,new(.38f,.21f,.16f),Enamel);
            radio.Box(new(0,0,.084f),new(.35f,.18f,.021f),Rubber);
            for (int side=-1;side<=1;side+=2)
            {
                radio.Box(new(.175f*side,0,.006f),new(.019f,.218f,.174f),Brass);
                for (int row=-1;row<=1;row+=2)
                    radio.Disc(new(.174f*side,.089f*row,.098f),.009f,.012f,Edge,6);
            }
            radio.Box(new(-.046f,.049f,.099f),new(.192f,.045f,.016f),Brass);
            radio.Box(new(-.046f,.049f,.108f),new(.175f,.032f,.007f),Edge);
            for(int mark=0;mark<9;mark++)
                radio.Box(new(-.121f+.019f*mark,.055f,.113f),new(.003f,mark%2==0?.018f:.009f,.004f),Rubber);
            radio.Box(new(-.072f,.049f,.116f),new(.006f,.032f,.004f),new Color(.84f,.21f,.07f));
            radio.Disc(new(.118f,.037f,.1f),.039f,.012f,Brass);
            radio.Box(new(0,.112f,0),new(.365f,.014f,.156f),Brass);
            radio.Box(new(-.14f,.18f,0),new(.012f,.28f,.012f),Brass);
            radio.Disc(new(.118f,.037f,.106f),.032f,.023f,Lens);
            radio.Disc(new(.118f,-.042f,.106f),.03f,.042f,Brass);
            radio.Disc(new(.118f,-.042f,.131f),.024f,.012f,Slate);
            radio.Box(new(.118f,-.031f,.139f),new(.005f,.019f,.006f),Edge);
            for (int i=0;i<5;i++) radio.Box(new(-.05f,.005f-i*.017f,.103f),new(.172f,.007f,.013f),Brass);
            radio.Finish();
            cooler = MarineFixture.At(rig,"Cold hold compressor",generator ? new Vector3(-1.026f,.414f,-2.18f) : new Vector3(-.59f,.51f,-2.08f));
            cooler.Box(Vector3.zero,new(.27f,.4f,.21f),Enamel);
            cooler.Box(new(.062f,-.201f,-.05f),new(.42f,.049f,.28f),Slate);
            cooler.Box(new(0,-.28f,0),new(.21f,.158f,.16f),Rubber);
            for (int side=-1;side<=1;side+=2)
            {
                cooler.Box(new(side*.115f,0,.104f),new(.014f,.36f,.015f),Brass);
                cooler.Disc(new(side*.115f,.16f,.112f),.009f,.014f,Edge,6);
            }
            cooler.Box(new(0,.186f,0),new(.29f,.045f,.22f),Edge);
            for (int i=0;i<6;i++) cooler.Box(new(0,.04f-.03f*i,.107f),new(.194f,.015f,.016f),Slate);
            cooler.Box(new(0,.116f,.11f),new(.15f,.025f,.015f),Lens);
            cooler.Finish();
            cooler.Illuminate(Color.cyan,1.5f);
        }

        private void FitFloodlights()
        {
            underwater = Control(true);
            for (int i=0; i<3; i++)
            {
                float side = i-1;
                var port = ports[i] = MarineFixture.At(rig,"Keel floodlight",new Vector3(side*.31f,-1.038f,side*1.51f));
                port.transform.localRotation = Quaternion.LookRotation(new Vector3(side*.36f,-1,side*.4f));
                port.Disc(new(0,0,-.13f),.15f,.27f,Slate);
                port.Lamp(Vector3.zero,.135f,Lens);
                port.Finish();
                beams[i] = DiveBeam.Mount(port.transform,"Hull wash",true);
                beams[i].transform.localPosition = Vector3.forward*.12f;
            }
        }

        private void LateUpdate()
        {
            if (!boat || !viewer) return;
            if (!rig || tier != boat.HullTier)
            {
                Refit();
                Weather.BindLamps(rig);
            }
            bool low = OceanRenderer.SceneryQuality == 0;
            float distance = (viewer.position-transform.position).sqrMagnitude;
            bool near = distance < (low ? 900 : 3600);
            Weather.Tick(boat,viewer.position,near);
            bool lit = boat.Storage.deckLit;
            if (!deckReady || lit != wasLit || wasFlooded != boat.Storage.floodLit)
            {
                deckReady = true;
                wasLit = lit;
                wasFlooded = boat.Storage.floodLit;
                lanternTint.SetColor("_BaseColor",lit ? new Color(1.4f,1.13f,.63f) : new Color(.19f,.13f,.08f));
                lanternTint.SetFloat("_Power",lit ? 1 : 0);
                boat.TintLanternGlass(lanternTint);
            }
            if(glow)glow.enabled=lit && near;
            deck.Illuminate(Amber,lit ? 2 : 0);
            for (int i=0; i<(crown ? 3 : 1); i++)
            {
                bulbs[i].enabled = lit && near && (!low || i != 1);
            }
            if (crown)
            {
                cooler.gameObject.SetActive(boat.ChillLevel > 0);
                SignalGale();
            }
            if (generator)
            {
                bool flood = boat.Storage.floodLit;
                for (int i=0;i<breakers.Length;i++)
                {
                    bool on = i==0 ? lit : flood;
                    float angle = on ? -34f : 34f;
                    breakers[i].localRotation = Quaternion.RotateTowards(breakers[i].localRotation,
                        Quaternion.Euler(angle,0,0),Time.deltaTime*588f);
                }
                underwater.Illuminate(Color.cyan,flood ? 2 : 0);
                for (int i=0;i<3;i++)
                {
                    ports[i].Illuminate(boat.flood.color,flood ? 2 : 0);
                    beams[i].Aim(boat.flood, flood && near && (!low || i == 1));
                }
            }
            if (OceanRenderer.Active && OceanRenderer.Active.Vessel == boat) DiveBeam.Publish(viewer.position);
        }

        private void SignalGale()
        {
            var ocean = OceanRenderer.Active;
            if (!ocean) return;
            var report = ocean.Report;
            float remaining = report.underWay ? ocean.GaleCountdown : report.untilFront;
            bool warning = report.incoming;
            if (!warning && (remaining < -1 || remaining > 32)) warned = false;
            if (warning && !warned && (viewer.position-radio.transform.position).sqrMagnitude < 16*16)
            {
                warned = true;
                DiveAudio.Play("GaleRadio",.86f,radio.transform.position);
            }
            radio.Illuminate(new Color(1,.25f,.045f), warning && Mathf.Repeat(remaining,1)<.45f ? 4 : 0);
        }
    }
}
