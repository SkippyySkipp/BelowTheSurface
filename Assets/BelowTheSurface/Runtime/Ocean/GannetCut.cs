using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable] internal sealed class GannetCut
    {
        public Vector3 crossing,drop;
        public int pass,stage,revision;
        internal static readonly Vector3 Mouth=new(0,1.82f,-12.7f);
        internal static readonly Vector3 Out=new(-12.7f,1.82f,0);
        internal static readonly Vector3 Key=new(0,1.32f,1.32f);
        internal static readonly Vector3 Cart=new(9.56f,0,0);
        internal static readonly Vector3 Load=Cart+new Vector3(-.12f,1.38f,0);
        internal Vector3 Find=>crossing+(stage==0?Key:stage==1?Load:drop)+Vector3.up*.23f;
        internal static readonly Vector3 LeftSaddle=new(-13.37f,.04f,1.16f),NearSaddle=new(1.16f,.04f,-13.37f);
        public bool deliveredLeft;
        // Clear the saddle and the last pair of lamps before crediting the
        // delivery. A lost carrier beyond the recovery radius is a drop.
        internal static bool Outside(Vector3 local)=>local.y>0 && local.y<4.3f && local.sqrMagnitude<=324 &&
            (local.z< -13.35f && Mathf.Abs(local.x)<2.9f || local.x< -13.35f && Mathf.Abs(local.z)<2.9f);
        internal static Vector3 ExitPost(Vector3 local)=>local.z< -2?
            new Vector3(0,1.82f,-14.55f):new Vector3(-14.55f,1.82f,0);
        internal static bool InPassage(Vector3 local)=>local.y>.41f && local.y<3.55f &&
            (Mathf.Abs(local.x)<2.29f && local.z> -13.35f && local.z<1.66f ||
            Mathf.Abs(local.z)<2.26f && local.x> -13.35f && local.x<11.73f);

        internal bool UnderTrack(Vector3 anchor,float pad)
        {
            float x=Mathf.Abs(anchor.x-crossing.x),z=anchor.z-crossing.z;
            return x<14+pad && Mathf.Abs(z)<3.1f+pad || x<3.1f+pad && z> -13.8f-pad && z<=0;
        }

        internal static GannetCut Locate(TideVault wreck)
        {
            var sea=OceanRenderer.Active;
            if(!sea)return null;
            var sites=new List<Seafloor.Site>();
            int side=(wreck.seed&1)==0?1:-1;
            for(int k=0;k<96;k++)
            {
                var centre=wreck.origin+new Vector3((k%2==0?side:-side)*(40+9*(k/2%4)),0,(k/8-5)*9);
                if(Seafloor.Reserved(sea,centre.x,centre.z,0,5) ||
                    wreck.morrow is {revision:>0} c && c.Within(centre,16) ||
                    wreck.reef is {revision:>0} r && r.UnderReef(centre,16))continue;
                float high=float.NegativeInfinity,low=float.PositiveInfinity;
                bool Probe(Vector3 p)
                {
                    float h=Seafloor.Height(p);
                    if(!float.IsFinite(h))return false;
                    low=Mathf.Min(low,h);
                    high=Mathf.Max(high,h);
                    if(high-low>3.18f || sea.Settings.waterLevel-h<7.3f || sea.Settings.waterLevel-h>17.3f)return false;
                    p.y=h+2.1f;
                    return (!sea.ReefAt(p,1.62f,out var reef) || reef.crown.y<h+.2f) && DeepWater.ClearStone(p,1.5f)==p;
                }
                bool usable=true;
                for(int i=-14;i<=14 && usable;i+=2)
                    for(int j=-2;j<=2 && usable;j+=2)
                    {
                        usable=Probe(centre+new Vector3(i,0,j));
                        if(usable && i<=-4)usable=Probe(centre+new Vector3(j,0,i));
                    }
                if(!usable || sea.Settings.waterLevel-high>14.8f)continue;
                centre.y=high+.184f;
                sites.Clear();
                Seafloor.Nearby(sea,centre,36,sites,32);
                foreach(var site in sites)
                {
                    var p=site.position-centre;
                    float exclusion=site.Radius+4;
                    if(Mathf.Abs(p.z)<exclusion && Mathf.Abs(p.x)<13+exclusion ||
                        Mathf.Abs(p.x)<exclusion && p.z<exclusion && p.z> -13-exclusion){usable=false;break;}
                }
                if(usable)return new GannetCut{crossing=centre,pass=wreck.survey?.pass??0,revision=1};
            }
            return null;
        }
    }
}
