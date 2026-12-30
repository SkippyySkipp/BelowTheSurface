using UnityEngine;
namespace BelowTheSurface.Ocean
{
    public sealed partial class Seafloor
    {
        // The scene's launch faces +Z. Distort distance along that axis, never stack terrain
        // above a diver. Each edge has a bounded offset so neighbours cannot cross.
        static readonly float[] Edges={69,148,246,365,515,685,875,1085};
        static readonly float[] Depths={8.4f,19,38,61,112,184,275,381,500};
        const float Repeat=216;
        internal static int WorldSeed(string key)
        {
            key+=".shelfSeed";
            if (PlayerPrefs.HasKey(key)) return PlayerPrefs.GetInt(key);
            int seed=System.Guid.NewGuid().GetHashCode();
            PlayerPrefs.SetInt(key,seed);
            PlayerPrefs.Save();
            return seed;
        }

        static float Offset(int seed,int stage)
        {
            uint h=unchecked((uint)seed+(uint)stage*2654435761u);
            h=unchecked((h^(h>>16))*2246822519u);
            return ((h^(h>>13))&65535)/65535f;
        }

        // Constant-time lookup even many kilometres beyond the Dark Lands.
        static float Edge(int seed,int index,float x)
        {
            float baseZ=index<Edges.Length ? Edges[index] : Edges[^1]+(index-Edges.Length+1)*Repeat;
            float width=Mathf.Min(40,10+index*5);
            float a=Offset(seed,index)*194;
            float bow=Mathf.PerlinNoise(a,x*.009f)-.5f;
            float notch=Mathf.PerlinNoise(x*.036f,a+21)-.5f;
            return baseZ+width*(.63f*bow+.33f*notch+.76f*(Offset(seed^15733,index)-.5f));
        }

        internal static int ShelfIndex(int seed,float x,float z)
        {
            int stage=Mathf.Max(0,Edges.Length-1+Mathf.FloorToInt((z-Edges[^1])/Repeat));
            while(stage>0 && z<Edge(seed,stage-1,x))stage--;
            while(z>=Edge(seed,stage,x))stage++;
            return stage;
        }
        static float Level(int seed,int i) => i<Depths.Length ? Depths[i] :
            Depths[^1]+96*(i-Depths.Length+1)+48*(Offset(seed+91,i)-.5f);

        static float Ramp(int seed,int i) => (i<3?8:13)+Offset(seed+331,i)*(i<3?4:9);

        // Edge lies halfway down the slope. Use its shallow end for a first dive.
        internal static float FirstShelfLip(int seed,float x) => Edge(seed,0,x)-Ramp(seed,0);

        internal static float ShelfCenter(int seed,int index,float x)
        {
            return index<=0 ? 19 : .5f*(Edge(seed,index-1,x)+Edge(seed,index,x));
        }

        internal static string Heading(Transform viewer)
        {
            var ocean=OceanRenderer.Active;
            if (!ocean || !ocean.HasFloor) return "";
            int seed=ocean.FloorSeed;
            Vector3 p=viewer.position;
            int mark=Soundings.Near(p.x,p.z,46);
            if(mark>0)return $"{Soundings.Name(mark)}   ·   {Soundings.Landmark(mark)}";
            if(Mathf.Abs(p.x)>140 || p.z>1250 || p.z< -130)
                return $"Seabed {Mathf.RoundToInt(ocean.Settings.waterLevel-Height(p))} m   ·   [F2] Dive chart";
            int i=ShelfIndex(seed,p.x,p.z);
            float distance=Edge(seed,i,p.x)-p.z;
            float turn=Vector3.SignedAngle(Vector3.ProjectOnPlane(viewer.forward,Vector3.up),Vector3.forward,Vector3.up);
            string direction=Mathf.Abs(turn)<20 ? "ahead" : Mathf.Abs(turn)>158 ? "behind" : turn>0 ? "right" : "left";
            return $"Next drop {Mathf.CeilToInt(distance)}m {direction}  ·  {Level(seed,i+1):0}m deep";
        }

        internal static float Bedrock(OceanRenderer owner,float x,float z)=>Natural(owner,x,z,0);

        static float Natural(OceanRenderer owner,float x,float z,int layer)
        {
            int seed=owner.FloorSeed;
            int i=ShelfIndex(seed,x,z);
            float next=Edge(seed,i,x)-z;
            float prev=i==0?float.PositiveInfinity:z-Edge(seed,i-1,x);
            int lip=prev<next?i-1:i;
            float width=Ramp(seed,lip);
            float u=Mathf.Clamp01(.5f+(prev<next?prev:-next)/width*.5f);
            float plunge=Mathf.SmoothStep(0,1,u);
            float depth=Mathf.Lerp(Level(seed,lip),Level(seed,lip+1),plunge);
            float phase=Offset(seed,83)*167;
            float ridges=Mathf.PerlinNoise(phase+x*.031f,z*.026f)-.5f;
            float sand=Mathf.PerlinNoise(x*.105f,z*.097f+phase)-.5f;
            float rolls=Mathf.PerlinNoise(x*.009f+phase,z*.011f)-.5f;
            // Low undulations on the nursery, broad hummocks and broken rock deeper down.
            float amplitude=Mathf.Lerp(1.7f,11,Mathf.InverseLerp(8,165,depth));
            float relief=(ridges*.92f+rolls*.78f+sand*.27f)*amplitude;
            float apron=4*plunge*(1-plunge);
            float bench=apron*amplitude*(.55f*Mathf.Sin(13*u)+.54f*sand);
            float sea=owner.Settings.waterLevel;
            float formed=Soundings.Shape(x,z,depth+relief+bench,rolls,ridges,sand);
            float bed=OffshoreBank.At(seed,new Vector3(x,0,z)).Bed(x,z,sea,sea-formed);
            return PassageAtlas.Bed(x,z,sea,bed);
        }
    }
}
