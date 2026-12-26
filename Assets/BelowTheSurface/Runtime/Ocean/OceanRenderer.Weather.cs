using UnityEngine;

namespace BelowTheSurface.Ocean
{
    public sealed partial class OceanRenderer
    {
        [Header("Relative odds in order of severity")]
        [SerializeField] private float[] weatherWeights = {42,26,17,10,5};
        internal byte Front;
        internal float Flash;
        internal string StormTitle => Front switch {1=>"Arctic Surge",2=>"Thunderstorm",3=>"Crimson Tempest",4=>"Abyssal Eclipse",_=>"Green Gale"};
        internal Color FrontColor => ColorForFront(Front);
        internal static Color ColorForFront(int front) => front switch {
            1=>new(.08f,.94f,1), 2=>new(1,.84f,.1f), 3=>new(1,.065f,.09f),
            4=>new(.72f,.27f,1), _=>new(.12f,1,.37f)};
        internal float WaveForce => .57f+.11f*Front;
        internal float Mist => Front switch {1=>1.15f, 4=>1.8f, _=>.4f+.17f*Front};
        internal float Rain => Front switch {2=>1650,4=>650,_=>520+Front*250};
        internal float FrontLight => Front==4 ? .055f : .74f-Front*.13f;

        internal void RollFront()
        {
            float total=0;
            int n=Mathf.Min(5,weatherWeights.Length);
            for(int i=0;i<n;i++) total+=Mathf.Max(0,weatherWeights[i]);
            float pick=Random.value*total;
            Front=0;
            for(byte i=0;i<n;i++)
                if((pick-=Mathf.Max(0,weatherWeights[i]))<0) { Front=i; break; }
        }
    }
}
