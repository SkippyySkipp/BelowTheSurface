using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    internal readonly struct ReefPinnacle
    {
        internal readonly Vector3 crown;
        internal readonly float radius,down,spin;
        internal readonly bool drift;
        internal ReefPinnacle(Vector3 p,float r,float length,float yaw,bool afloat)
        { crown=p;radius=r;down=length;spin=yaw;drift=afloat; }

        internal static ReefPinnacle[] Habitat(OceanRenderer sea,LegendGrounds site)
        {
            var shapes=new List<ReefPinnacle>(12);
            var kind=site.hunt.kind;
            bool drift=kind==Legend.Monk;
            var rand=new System.Random(unchecked(sea.FloorSeed*389+(int)kind));
            float Rand()=> (float)rand.NextDouble();
            // Broken outcrops flank the approach. The mouth of the channel and
            // the entire relic and refuge circuit remain open on every seed.
            for(int j=0;j<18;j++)
            {
                int side=(j%2==0)?1:-1;
                int layer=j/2;
                float angle=side*((layer%6)*.42f+.34f+.14f*Rand());
                if(kind==Legend.Twins)angle=side*(.94f+.265f*(layer%6)+.08f*Rand());
                float span=layer<6?24f+3*Rand():34f+4*Rand();
                Vector3 c=site.center+LegendGrounds.Radial(angle)*span;
                float r=2.44f+Rand()*1.56f;
                if(Abs(c.x)<6 || Seafloor.Reserved(sea,c.x,c.z,0,r+2))continue;
                float bed=Seafloor.Height(c);
                float seaY=sea.Settings.waterLevel;
                float rise=kind switch
                {
                    Legend.Megalodon=>-5+Rand()*3,
                    Legend.Kraken=>-3+Rand()*7,
                    Legend.Twins=>4+Rand()*11,
                    Legend.Midgard=>-2+Rand()*8,
                    Legend.Leviathan=>-6+Rand()*4,
                    _=>-4+Rand()*6
                };
                // Suspended weed rafts mark the deep bell field just above the patrol.
                c.y=drift?Min(seaY-6,Max(bed+10,c.y+7.8f+rise)):Min(seaY-6,Max(bed+1.16f,c.y+rise));
                if(!drift && (c.y<=bed+.6f || DeepWater.ClearStone(c,r+.7f)!=c))continue;
                bool room=true;
                foreach(var other in shapes)if(Flat(c,other.crown)<r+other.radius+1.6f)room=false;
                foreach(var p in site.shelters)if(Flat(c,p)<r+4.5f)room=false;
                foreach(var p in site.prizes)if(Flat(c,p)<r+6)room=false;
                if(!room)continue;
                for(int k=0;k<8;k++)bed=Min(bed,Seafloor.Height(c+LegendGrounds.Radial(k*PI/4)*r));
                shapes.Add(new ReefPinnacle(c,r,Max(4,c.y-bed+2),angle*Rad2Deg+Rand()*50,drift));
            }
            return shapes.ToArray();
        }
        static float Flat(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;
        internal Vector3 Push(Vector3 p,float gap)
        {
            var d=p-crown;
            d.y=0;
            float want=radius+gap;
            if(p.y>crown.y+gap || d.sqrMagnitude>=want*want)return p;
            float r=d.magnitude;
            if(crown.y+gap-p.y<want-r)p.y=crown.y+gap;
            else p+=(r<.001f?Vector3.right:d/r)*(want-r);
            return p;
        }
    }

    public sealed partial class OceanRenderer
    {
        internal LegendGrounds[] HuntingGrounds;
        internal LegendGrounds NearbyReef(Vector3 point)
        {
            if(HuntingGrounds==null || HuntingGrounds[0].seed!=FloorSeed)return null;
            foreach(var site in HuntingGrounds)
                if(Abs(point.z-site.center.z)<80 && Abs(point.x-site.center.x)<80)return site;
            return null;
        }
        internal bool ReefAt(Vector3 p,float extra,out ReefPinnacle rock)
        {
            rock=default;
            var site=NearbyReef(p);
            if(site==null || site.hunt.kind==Legend.Monk)return false;
            foreach(var r in site.reefs)
            {
                float dx=p.x-r.crown.x,dz=p.z-r.crown.z;
                if(dx*dx+dz*dz>=(r.radius+extra)*(r.radius+extra))continue;
                rock=r;
                return true;
            }
            return false;
        }
    }
}
