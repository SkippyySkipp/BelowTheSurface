using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    // Sent on the shared berth, never written to a character or the voyage.
    [System.Serializable]
    internal sealed class NightWatch
    {
        internal enum Sign { Quiet, Underpass, Roll, Beacon, Twin, Pearl, Louse, Limpet, Mason }
        public Sign sign;
        public int version,tier,crew,aboard,observer,helper,part,ticket;
        public float brushAt;
        public bool nested;
        [System.NonSerialized] internal float lastBrush,drained,lastDrain;
        public Vector3 point,escape;
        public float start,finish,speed,reveal;
        internal bool Live(float now)=>sign!=Sign.Quiet && version>0 && now<finish;
        internal float Age(float now)=>Max(0,now-start);
        internal float Opening(float now)=>reveal<=0?0:SmoothStep(0,1,(now-reveal)/.83f);
        internal float Submerge(float now)
        {
            float wet=reveal<=0?0:Clamp01((now-reveal)/3.7f);
            return wet*wet;
        }
        internal int Dial(float now,int present)=>sign==Sign.Roll && Live(now) && present==aboard &&
            Age(now)>=1.15f && now<finish-1 ? present+1:present;
        internal float Signal(float now)
        {
            float age=Repeat(Age(now),5.1f);
            // A double flash followed by the long dark interval.
            return 1-SmoothStep(0,1,Min(Abs(age-.4f),Abs(age-1.19f))/.36f);
        }
        internal Vector3 Course(float now)
        {
            float t=Age(now);
            switch(sign)
            {
                case Sign.Underpass:
                    float k=t/12,arc=Sin(PI*k);
                    return point+new Vector3(Lerp(12,-11,k),-12+arc*6.7f-.48f*Sin(3*PI*k),
                        (t-5.5f)*2.14f+speed*t);
                case Sign.Pearl:
                    float u=reveal<=0?0:Clamp01((now-reveal-1.37f)/2.75f);
                    return point+Vector3.up*(.029f*Sin(t*2.7f)+Opening(now)*.32f)+escape*(u*u);
                case Sign.Twin:
                    float depth=Submerge(now);
                    return point+escape*depth+Vector3.up*(.16f*Sin(t*1.58f)-depth*5.9f);
                case Sign.Beacon:
                    return point-Vector3.up*(12.95f*SmoothStep(0,1,reveal<=0?0:(now-reveal)/4.3f));
                default:return point;
            }
        }
        internal static string Entry(Sign kind)=>kind switch
        {
            Sign.Roll=>"The brass tally gained a hand. No one boarded.",
            Sign.Underpass=>"The second keel has gills.",
            Sign.Pearl=>"The maker’s mark is an eye. The salvage bell swims.",
            Sign.Twin=>"Our twin. Its lamp hangs upside down.",
            Sign.Beacon=>"The lamp goes dark. Its reflection keeps flashing.",
            Sign.Louse=>"The salt louse grips a seam in the left sleeve.",
            Sign.Limpet=>"A limpet the size of a hatch clung under the starboard rail.",
            Sign.Mason=>"A mason crab paved its nest with fragments from the wreck.",
            _=>""
        };
    }
}
