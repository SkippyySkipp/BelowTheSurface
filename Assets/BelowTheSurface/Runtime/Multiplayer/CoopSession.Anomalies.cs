using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float siteVoice,siteArrival;
        bool siteKnocked;

        // One of each per four abyssal shelves, in a seeded order. Repeats on new runs
        // outwards and across the ocean. Coordinates are independent of a player's tier.
        internal static OceanSign LocateSite(int seed,int shelf,int lane,out Vector3 point,out int key)
        {
            point=default;
            key=unchecked(seed ^ shelf*73856093 ^ lane*19349663);
            if(shelf<6)return OceanSign.None;
            int block=unchecked(seed*397 ^ lane*131 ^ ((shelf-6)/4)*199);
            int index=(shelf-6+(block&3))&3;
            var random=new System.Random(key);
            float x=lane*144+random.Next(-16,17);
            point=new Vector3(x,0,Seafloor.ShelfCenter(seed,shelf,x)+random.Next(-18,19));
            point.y=Seafloor.Height(point);
            var result=(OceanSign)((int)OceanSign.Door+index);
            if(result==OceanSign.Void)point.y+=10;
            return result;
        }

        void VisitSite(OceanRenderer ocean,Vector3 eye,bool wet,bool calm)
        {
            float now=Time.time;
            if(now>=nextSiteScan)
            {
                nextSiteScan=now+.6f;
                int shelf=Seafloor.ShelfIndex(ocean.FloorSeed,eye.x,eye.z);
                var kind=LocateSite(ocean.FloorSeed,shelf,RoundToInt(eye.x/144),out var point,out int key);
                float range=(eye-point).sqrMagnitude;
                if(landmark!=null && (key!=siteKey || range>68*68 || kind!=site))
                {
                    landmark.Dispose();
                    landmark=null;
                }
                if(landmark==null && wet && kind!=OceanSign.None && range<53*53)
                {
                    site=kind;
                    siteKey=key;
                    siteArrival=now;
                    siteKnocked=false;
                    landmark=new AbyssFigure(transform,site,key,point);
                    landmark.root.position=point;
                }
            }
            if(landmark==null)return;
            var p=local.Profile;
            var center=landmark.root.position;
            float distance=Vector3.Distance(eye,center);
            float strength=InverseLerp(50,32,distance)*InverseLerp(0,2,now-siteArrival);
            // An impression must never screen a real predator or obscure a rescue.
            if(Boats.DivingBell.Intersects(center,14)) calm=false;
            if(!calm)strength=0;
            if(site==OceanSign.Void)strength*=.82f*InverseLerp(7.8f,10.2f,distance);
            landmark.Draw(ocean.WaveTime,strength,1);
            if(!wet || !calm || distance>36)return;
            if(site==OceanSign.Void)p.VoidWeight=InverseLerp(10,4,distance);
            if(distance>15 && p.Expedition.sonar>0)p.StrangeEcho="SONAR    /    Stationary return";
            // Never replace a real depth, pressure warning or oxygen value.
            p.DepthEcho=distance<11 && local.Motor.SuitStress<.01f && Repeat(now-siteArrival,16)<2.3f;
            if(distance<12 && !siteKnocked && now>siteVoice)
            {
                siteKnocked=true;
                siteVoice=now+80;
                DiveAudio.Play(site==OceanSign.Door?"KeelKnock":site==OceanSign.Village?"DeadChannel":"ShelfSong",
                    .49f,center+Vector3.up);
            }
        }
    }
}
