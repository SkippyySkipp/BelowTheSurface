using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class Seafloor
    {
        // Six ecological provinces with five formations each. Preserve the depth bands
        // for pressure, prices and missions. Worlds permute the order within each province.
        static readonly string[] provinces={
            "Sunlace Flats",
            "Chalice Bay",
            "Honeycomb Sound",
            "Rosewater Banks",
            "Gullwing Shoal",
            "Anemone Steps",
            "Fern Cathedral",
            "Glass Eel Run",
            "Copper Orchard",
            "Tanglewood",
            "Mariner’s Rest",
            "Salt Chapel",
            "Widow’s Crossing",
            "Bellwether Shoals",
            "Admiralty Yard",
            "Lantern Hollow",
            "Bluefire Falls",
            "Prism Delta",
            "Starlit Arcade",
            "Jade Cascades",
            "Ashen Crown",
            "Cinder Fields",
            "Sulfur Terrace",
            "Obsidian Choir",
            "Furnace Gate",
            "Moonless Basin",
            "Pale Ossuary",
            "Midnight Vault",
            "Black Ice Rift",
            "The Silent Court",
        };
        static readonly int[] stone={0,1,2,3,4, 1,2,3,4,0, 2,3,4,5,6, 3,4,5,6,7, 4,5,6,7,2, 7,6,5,4,3};
        static readonly int[] growth={1,3,0,2,1, 0,1,2,1,3, 1,3,5,2,4, 5,3,4,1,6, 5,4,6,3,7, 3,7,6,5,4};
        internal static int Province(int seed,int stage,float x)
        {
            int lane=Mathf.FloorToInt((x+72f)/144f);
            int group=stage<2?0:stage<3?1:stage<5?2:stage<6?3:stage<7?4:stage<9?5:(stage-9)%6;
            int shift=(int)(Offset(seed,group+174)*4.999f);
            return group*5+((lane+shift+stage/6+stage)%5+5)%5;
        }
        // Use the same horizontal shelf boundaries as navigation. Waves, local ridges and
        // the diver's Y coordinate must not change the name of the water we're sailing over.
        internal static void Location(Vector3 point, out string biome, out string province)
        {
            var water = OceanRenderer.Active;
            if (!water || !water.HasFloor)
            {
                biome = BiomeCatalog.Current ? BiomeCatalog.Current.At(0).title : "Open Ocean";
                province = null;
                return;
            }
            int seed = water.FloorSeed;
            int stage = ShelfIndex(seed,point.x,point.z);
            biome = water.Biomes.At(Level(seed,stage)).title;
            province = stage == 0 ? null : provinces[Province(seed,stage,point.x)];
        }

        static Color Sediment(int region)
        {
            var hue=(region/5) switch{0=>.09f,1=>.36f,2=>.046f,3=>.53f,4=>.01f,_=>.73f};
            return Color.HSVToRGB(hue+.039f*(region%5),.23f+.045f*(region%5),1.17f,true);
        }
    }
}
