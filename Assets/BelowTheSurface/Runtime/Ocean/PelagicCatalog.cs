using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // Family order and variant order are persistent IDs. Append, never reorder.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    internal static partial class PelagicCatalog
    {
        internal const int Variants = 25, PerBand = 5 * Variants;
        internal readonly struct Family
        {
            internal readonly string name;
            internal readonly float height, width, crest, tail, wing;
            internal readonly string traits;
            internal bool Horror => Has('!');
            internal bool Has(char code) => traits.IndexOf(code) >= 0;
            internal Family(string name, float height, float width, float crest, float tail, float wing, string traits)
            {
                this.name = name;
                this.height = height;
                this.width = width;
                this.crest = crest;
                this.tail = tail;
                this.wing = wing;
                this.traits = traits;
            }
        }

        // Half-dimensions relative to a 45 cm catch. S sail, R ray, E eel, B barbels,
        // P spines, L lure, T streamers, H horns, M multiple eyes, F fan, J long snout.
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        internal static readonly Family[] Families =
        {
            new("Sunfin", .078f,.045f,.044f,.080f,.072f,"F"),
            new("Pennant",.095f,.032f,.100f,.058f,.063f,"ST"),
            new("Skipper",.042f,.040f,.018f,.054f,.140f,"J"),
            new("Butterfly",.108f,.038f,.035f,.060f,.093f,"FS"),
            new("Puffkin",.104f,.091f,.022f,.046f,.070f,"PF"),

            new("Brushtail",.067f,.046f,.046f,.094f,.064f,"FT"),
            new("Ribbonfish",.041f,.023f,.048f,.042f,.049f,"ET"),
            new("Bramblejaw",.067f,.064f,.046f,.073f,.081f,"!PB"),
            new("Leafwing",.044f,.063f,.019f,.038f,.215f,"RT"),
            new("Whiskerling",.058f,.062f,.026f,.069f,.091f,"BF"),

            new("Veilfin",.084f,.037f,.087f,.116f,.102f,"SFT"),
            new("Comet Ray",.033f,.079f,.012f,.031f,.258f,"R"),
            new("Crooktooth",.051f,.048f,.021f,.049f,.077f,"!EJ"),
            new("Bellmouth",.097f,.080f,.029f,.045f,.069f,"!ML"),
            new("Moon Koi",.069f,.051f,.028f,.070f,.090f,"BT"),

            new("Hull Saw",.042f,.042f,.048f,.061f,.057f,"!PEJ"),
            new("Harpfish",.075f,.038f,.123f,.080f,.069f,"SP"),
            new("Keelhaunt",.088f,.061f,.052f,.071f,.131f,"!HT"),
            new("Clippersail",.048f,.031f,.114f,.078f,.063f,"SJ"),
            new("Compass",.086f,.057f,.058f,.060f,.091f,"HF"),

            new("Geode",.087f,.069f,.053f,.062f,.060f,"PH"),
            new("Mirror Maw",.091f,.074f,.077f,.078f,.088f,"!MP"),
            new("Needle Wyrm",.032f,.031f,.022f,.035f,.052f,"!ETH"),
            new("Prism Skate",.039f,.071f,.024f,.027f,.235f,"RPF"),
            new("Shard Witch",.073f,.043f,.105f,.086f,.113f,"!LBS"),

            new("Kiln Eel",.048f,.044f,.024f,.041f,.055f,"!EB"),
            new("Cinder Bat",.046f,.083f,.020f,.048f,.249f,"!RH"),
            new("Vent Goblin",.109f,.081f,.028f,.051f,.072f,"!BLP"),
            new("Firebird",.062f,.035f,.095f,.123f,.139f,"SFT"),
            new("Slag Reaper",.069f,.070f,.078f,.099f,.073f,"!PHJ"),

            new("Idol Eye",.108f,.068f,.061f,.052f,.090f,"!MH"),
            new("Temple Asp",.042f,.041f,.052f,.038f,.148f,"!EFS"),
            new("Oracle",.080f,.039f,.081f,.091f,.098f,"HBT"),
            new("Tomb Singer",.055f,.054f,.111f,.096f,.129f,"!SBT"),
            new("Crown Biter",.085f,.079f,.036f,.054f,.094f,"!HPM"),

            new("Widow Ray",.047f,.064f,.018f,.042f,.263f,"!RMT"),
            new("Hollowjaw",.113f,.096f,.043f,.067f,.091f,"!LF"),
            new("Wraith",.033f,.029f,.049f,.057f,.076f,"!ELM"),
            new("Blackstar",.072f,.047f,.066f,.077f,.147f,"PTF"),
            new("Leviathan",.077f,.080f,.086f,.096f,.131f,"!HPBT"),

            new("Kitefin",0.041f,0.030f,0.032f,0.047f,0.190f,"RT"),
            new("Pearlskip",0.080f,0.054f,0.116f,0.107f,0.079f,"FB"),
            new("Ribbon Wrasse",0.094f,0.078f,0.092f,0.083f,0.098f,"ST"),
            new("Glider",0.108f,0.046f,0.068f,0.059f,0.117f,"JF"),
            new("Bumblejaw",0.066f,0.070f,0.044f,0.119f,0.136f,"PH"),
            new("Trumpeter",0.080f,0.038f,0.128f,0.095f,0.060f,"JB"),
            new("Kelp Tiger",0.094f,0.062f,0.104f,0.071f,0.079f,"PS"),
            new("Sicklefin",0.108f,0.030f,0.080f,0.047f,0.098f,"TF"),
            new("Sand Skate",0.041f,0.054f,0.056f,0.107f,0.226f,"RBF"),
            new("Cedar Tang",0.080f,0.078f,0.032f,0.083f,0.136f,"SF"),
            new("Censerfish",0.094f,0.046f,0.116f,0.059f,0.060f,"LB"),
            new("Lantern Pike",0.108f,0.070f,0.092f,0.119f,0.079f,"JTL"),
            new("Clown Sail",0.066f,0.038f,0.068f,0.095f,0.098f,"SHF"),
            new("Cobalt Moth",0.041f,0.062f,0.044f,0.071f,0.208f,"RP"),
            new("Grotto Loach",0.034f,0.030f,0.128f,0.047f,0.136f,"EBT"),
            new("Suncatcher",0.108f,0.054f,0.104f,0.107f,0.060f,"LSF"),
            new("Arrow Squill",0.066f,0.078f,0.080f,0.083f,0.079f,"JP"),
            new("Whistler",0.080f,0.046f,0.056f,0.059f,0.098f,"MFT"),
            new("Bellows Ray",0.041f,0.070f,0.032f,0.119f,0.190f,"RLT"),
            new("Briarback",0.108f,0.038f,0.116f,0.095f,0.136f,"HPB"),
            new("Bell Diver",0.066f,0.062f,0.092f,0.071f,0.060f,"!LBT"),
            new("Crown Eel",0.034f,0.030f,0.068f,0.047f,0.079f,"!EHP"),
            new("Cathedral Tang",0.094f,0.054f,0.044f,0.107f,0.098f,"SPT"),
            new("Shatterjaw",0.108f,0.078f,0.128f,0.083f,0.117f,"!MJP"),
            new("Vesper Skate",0.041f,0.046f,0.104f,0.059f,0.190f,"RTF"),
            new("Coal Darter",0.034f,0.070f,0.080f,0.119f,0.060f,"!EPB"),
            new("Kilnfish",0.094f,0.038f,0.056f,0.095f,0.079f,"!LPF"),
            new("Flux Ray",0.041f,0.062f,0.032f,0.071f,0.244f,"RHMT"),
            new("Cinder Sail",0.066f,0.030f,0.116f,0.047f,0.117f,"SJ"),
            new("Anvilhead",0.080f,0.054f,0.092f,0.107f,0.136f,"!HM"),
            new("Choirfish",0.094f,0.078f,0.068f,0.083f,0.060f,"!MS"),
            new("Oracle Eel",0.034f,0.046f,0.044f,0.059f,0.079f,"!ELT"),
            new("Spindle",0.066f,0.070f,0.128f,0.119f,0.098f,"!JMT"),
            new("Blind Manta",0.041f,0.038f,0.104f,0.095f,0.244f,"!RPL"),
            new("Prism Fan",0.094f,0.062f,0.080f,0.071f,0.136f,"PSTF"),
            new("Midnight Vicar",0.108f,0.030f,0.056f,0.047f,0.060f,"!HB"),
            new("Suturejaw",0.066f,0.054f,0.032f,0.107f,0.079f,"!MF"),
            new("Crypt Skate",0.041f,0.078f,0.116f,0.083f,0.208f,"!RHT"),
            new("Grief Eel",0.034f,0.046f,0.092f,0.059f,0.117f,"!EMT"),
            new("Moon Reaper",0.108f,0.070f,0.068f,0.119f,0.136f,"!JPH")
        };

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static readonly string[] light = ("Opal Coral Satin Citrine Azure Mango Jade Violet " +
            "Saffron Mint Rose Honey Copper Cloud Tidal Pearl Rainbow Frost Iris Dawn Ember Solar Starfall Gilded Aurora").Split(' ');
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static readonly string[] dark = ("Pale Ruin Mourning Bone Ash Blood Iron Night " +
            "Grave Dusk Dread Sable Fever Ghost Venom Plague Rust Razor Void Rot Abyss Feral Eclipse Crimson Deathless").Split(' ');

        internal const int Edition = PerBand * 8;
        internal static int Band(int index) => index % Edition / PerBand;
        private static ItemDefinition[] registry;
        internal static IReadOnlyList<ItemDefinition> All
        {
            get
            {
                if (registry != null && registry[0]) return registry;
                registry = new ItemDefinition[Families.Length * Variants];
                for (int i=0; i<registry.Length; i++)
                {
                    var f = Families[i/Variants];
                    int v = i%Variants;
                    var name = (f.Horror ? dark : light)[v] + " " + f.name;
                    var item = ScriptableObject.CreateInstance<ItemDefinition>();
                    item.hideFlags = HideFlags.HideAndDontSave;
                    item.name = name;
                    int score = v + Band(i)*3;
                    var rarity = score >= 36 ? FishRarity.Exceptional : score >= 24 ? FishRarity.Rare :
                        score >= 12 ? FishRarity.Uncommon : FishRarity.Common;
                    item.Configure("sea" + i.ToString("D4"), name,
                        f.Horror ? "Startles divers at close range. Catch with a net." : "Sell your catch at the boat market.",
                        8, ItemUseEffect.None, 0, false);
                    item.SetSpecies(i+1, rarity, 8 + score*2);
                    registry[i] = item;
                }
                return registry;
            }
        }

        internal static ItemDefinition Roll(int band, System.Random rng)
        {
            // Every variant remains obtainable. Higher ranks have a longer odds tail.
            int family = rng.Next(5);
            int variant = (int)(Variants * System.Math.Pow(rng.NextDouble(), 1.75));
            return All[rng.Next(2)*Edition+Mathf.Clamp(band,0,7)*PerBand + family*Variants + variant];
        }

        private static Texture2D portraits,secondAtlas;
        internal static Sprite Icon(int index)
        {
            if(index>=Edition)
            {
                if(!secondAtlas) secondAtlas=Resources.Load<Texture2D>("PelagicVoyages");
            }
            else if(!portraits) portraits=Resources.Load<Texture2D>("PelagicPortraits");
            var atlas=index>=Edition ? secondAtlas : portraits;
            int tile=index%Edition;
            if (!atlas) return null;
            int w = atlas.width/32, h = atlas.height/32;
            var sprite = Sprite.Create(atlas,new Rect(tile%32*w,tile/32*h,w,h),Vector2.one*.5f,
                w,0,SpriteMeshType.FullRect);
            sprite.name = All[index].DisplayName;
            return sprite;
        }
    }
}
