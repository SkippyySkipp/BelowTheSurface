using System;
using System.Collections.Generic;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    internal sealed partial class CurrentStudy
    {
        // Older open transects have side zero and retain their absolute course.
        public int coastSeed,coastBand,coastSide;
        public bool shoal;
        internal static int Compass(Vector3 direction)=>Mathf.RoundToInt(Heading(direction))%360;
        internal bool Sight(Vector3 eye,out OuterIsles.Headland shore)
        {
            shore=default;
            return coastSide is -1 or 1 && OuterIsles.Shore(coastSeed,coastBand,coastSide,eye,out shore);
        }
        internal static string Silhouette(int style)=>style switch
        {
            0=>"Keeper’s light",1=>"Wooded bluff",2=>"Twin falls",3=>"Sea arch",
            4=>"Lantern arch",5=>"High falls",6=>"Ice spires",_=>"Ice cliffs"
        };
        internal string Instructions()
        {
            if(!Sight(origin,out var island))return $"From buoy   ·   {bearing:000}° for {rope:0} m";
            int sight=Compass(island.position-origin);
            int turn=Mathf.RoundToInt(Mathf.DeltaAngle(sight,bearing));
            string helm=Mathf.Abs(turn)==180?"turn back":turn==0?"straight":
                $"{Mathf.Abs(turn)}° {(turn<0?"left":"right")}";
            return $"{Silhouette(island.style)} {sight:000}°   ·   {helm}   ·   {rope:0} m";
        }

        internal bool CanLaunch(int world)=>!testing || world!=seed || shoal && revealed;

        // The skipper supplies just a mode. The host chooses the shore, course
        // and length, and commits the cast only after checking the whole run.
        internal bool Launch(int mode,int world,Vector3 buoy,long ms,int sky,Func<Vector3,Vector3,bool> clear)
        {
            if(mode is <0 or >1 || !CanLaunch(world) || ms<=0 || !float.IsFinite(buoy.sqrMagnitude))return false;
            int next=(Mathf.Clamp(round,0,99999)+1)%100000;
            var choices=new List<(int band,int side,int heading,float distance)>(8);
            int band=Mathf.FloorToInt(buoy.z/400);
            for(int k=band-2;k<=band+2;k++)
            for(int side=-1;side<=1;side+=2)
            {
                if(!OuterIsles.Shore(sky,k,side,buoy,out var land) || land.fade<.97f)continue;
                var ray=land.position-buoy;
                choices.Add((k,side,Compass(ray),ray.sqrMagnitude));
            }
            if(choices.Count==0)return false;
            choices.Sort((a,b)=>a.distance.CompareTo(b.distance));
            int count=Mathf.Min(3,choices.Count);
            int pick=(next==0?99999:next-1)%count;
            if(count>1 && choices[pick].side==coastSide && choices[pick].band==coastBand)pick=(pick+1)%count;
            var sight=choices[pick];
            var random=new System.Random(unchecked(world^next*113));
            int length=random.Next(12,23);
            int turn=random.Next(1,12);
            // Search the full compass before shortening the line. Five and
            // twelve are coprime so every sector is visited exactly once.
            for(int attempt=0;attempt<24;attempt++)
            {
                int heading=(sight.heading+30*((turn+attempt*5)%12))%360;
                int metres=attempt<12?length:9;
                Vector3 target=buoy+Radial(heading)*metres-Vector3.up*(mode==1?1.85f:4.26f);
                if(clear!=null && !clear(buoy,target))continue;
                coastSeed=sky;coastSide=sight.side;coastBand=sight.band;
                seed=world;round=next;origin=buoy;destination=target;bearing=heading;rope=metres;
                testing=true;shoal=mode==1;revealed=intercepted=false;known=0;inTransit=0;released=ms;
                mark=default;error=0;fieldLaw=trigger=0;
                return true;
            }
            return false;
        }
    }
}
