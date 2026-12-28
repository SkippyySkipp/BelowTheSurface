using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    // One survey per voyage. All points are serialized in world space so a resumed
    // voyage never recalculates a platform from the ship's current position.
    [Serializable] internal sealed partial class FarSound
    {
        public int revision,seed;
        public Vector3 quay;
        public int market,serial,sold,board;
        public bool alongside;
        internal static readonly Vector3 Gangway=new(0,-2.07f,-7.9f),Fox=new(13.67f,-.70f,0);
        internal static readonly Vector3[] Stops={
            new(-9,1.56f,0),new(-.05f,-1.87f,-1.92f),new(9,1.56f,0),new(0,1.24f,7.74f),
            Fox+new Vector3(-1.33f,.793f,.21f)
        };
        internal static readonly string[] ShopNames={"Tess   ·   Mooring office","Intake basket","Oren   ·   Chandlery",
            "Beacon wheel","Foxglove   ·   Price dial"};
        internal static readonly string[] Work={"Meet Tess at the west counter.","Clear the intake below the middle pontoon.",
            "Pick up a wick from Oren at the east stall.","Set the wick at the north tower."};
        internal const int Period=600,Trading=480;
        internal int Part=>(int)((uint)(seed^market)%3);
        internal int Cost=>325+Part*130;
        internal int Stock=>sold is >=0 and <2?2-sold:0;
        internal bool Clock(long time)
        {
            if(time<0 || time/Period>int.MaxValue)return false;
            int current=(int)(time/Period);
            bool here=time%Period<Trading;
            // The departure is final even if the host clock is corrected
            // backwards into this visit. Only a new period can restock.
            if(current<market || current==market && (alongside==here || !alongside && serial>0))return false;
            if(current>market){market=current;sold=0;}
            alongside=here;serial++;
            return true;
        }
        internal static FarSound Chart(TideVault wreck,OceanRenderer sea,Func<Vector3,bool> occupied)
        {
            var rng=new System.Random(wreck.seed^49189);
            for(int i=0;i<84;i++)
            {
                float r=94+13*(i/12);
                float a=i*2.399963f+(float)rng.NextDouble()*.24f;
                var p=wreck.origin+new Vector3(r*Mathf.Cos(a),0,r*Mathf.Sin(a));
                p.y=sea.Settings.waterLevel+.70f;
                if(Mathf.Abs(p.x)<31 || occupied(p) || WinterLead.Overhead(p) ||
                    wreck.gannet is {revision:>0} m && (m.crossing-p).sqrMagnitude<38*38 ||
                    wreck.reef is {revision:>0} reef && (reef.origin-p).sqrMagnitude<39*39 ||
                    wreck.morrow is {revision:>0} cave && (cave.center-p).sqrMagnitude<39*39 ||
                    sea.ReefAt(p,20,out _) || Seafloor.Reserved(sea,p.x,p.z,0,19))continue;
                bool clear=true;
                for(int j=0;j<30;j++)
                {
                    var q=p+new Vector3(j%5*8-16,0,j/5*8-10);
                    float h=Seafloor.Height(q);
                    if(!float.IsFinite(h) || p.y-h<5.6f){clear=false;break;}
                }
                if(clear && (sea.ReefAt(p+Vector3.forward*19,8,out _) ||
                    Seafloor.Reserved(sea,p.x,p.z+19,0,7)))continue;
                if(clear)return new FarSound{revision=1,seed=wreck.seed,quay=p};
            }
            return null;
        }
    }
}
