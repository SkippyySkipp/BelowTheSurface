using System;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    [Serializable]
    internal sealed class OceanEvents
    {
        [Serializable]
        internal sealed class Definition
        {
            public string id, title, description, audio, tint;
            public string[] biomes, models;
            public int level, fish, nodes, coins, perBand;
            public float probability, duration, cooldown, radius, rare, glow, flow, reward;
            public bool giant, notify, supplies;
            public bool Eligible(string biome,int rank) =>
                rank>=level && Array.IndexOf(biomes,biome)>=0;
            internal int Value(int band) => Mathf.RoundToInt((coins+perBand*band)*reward);
        }

        public float first, interval, rest;
        public Definition[] entries, passages;
        internal System.Collections.Generic.IEnumerable<Definition> All
        {
            get
            {
                foreach(var d in entries)yield return d;
                foreach(var d in passages)yield return d;
            }
        }
        internal Definition Find(string id)
        {
            if (!string.IsNullOrEmpty(id))
                {
                foreach(var d in entries) if(d.id==id) return d;
                foreach(var d in passages) if(d.id==id) return d;
            }
            return null;
        }
        internal static OceanEvents Load()
        {
            var catalog=JsonUtility.FromJson<OceanEvents>(Resources.Load<TextAsset>("Tides/Events").text);
            foreach(var d in catalog.All)
                if(string.IsNullOrEmpty(d.id) || catalog.Find(d.id)!=d || d.nodes<0 || d.nodes>12 ||
                   d.nodes>0 && (d.models==null || d.models.Length==0) || d.fish<0 || d.fish>24 ||
                   d.radius<5 || d.duration<=0 || d.cooldown<0 || d.reward<=0 || d.biomes.Length==0 ||
                   d.probability<0 || d.probability>1)
                    throw new ArgumentException("Invalid ocean event "+d.id);
            return catalog;
        }
    }

    // A complete snapshot, including consumed finds. No clock or loot value comes from a client.
    [Serializable]
    internal struct OceanEvent
    {
        public string id;
        public int serial,band,taken,season;
        public float start,seconds,yaw;
        public Vector3 center;
        public Vector3[] sites;
        internal bool Active(float clock) => serial>0 && clock>=start && clock<start+seconds;
        internal Vector3 Course => Quaternion.Euler(0,yaw,0)*Vector3.forward;
        // Crates and fish drift through the region without pushing swimmers.
        internal Vector3 DiverCurrent(Vector3 point,OceanEvents.Definition d) =>
            d!=null && d.supplies ? Vector3.zero : Current(point,d);
        internal Vector3 Current(Vector3 point,OceanEvents.Definition d)
        {
            if(d==null || d.flow==0) return Vector3.zero;
            float strength=Mathf.Clamp01((1-(point-center).sqrMagnitude/(d.radius*d.radius))*2);
            return Course*(d.flow*strength);
        }
        internal int Token(int i) => serial*16+i;
        internal bool Available(int i) => sites!=null && (uint)i<sites.Length && (taken & (1<<i))==0;
        internal const float DriftRadius=6.5f;
        internal Vector3 Site(int i,OceanEvents.Definition def,float clock)
        {
            Vector3 p=sites[i];
            if(def.flow<=0) return DeepWater.FreeWater(p,2.5f);
            // Smooth eddy. No wrap teleport and no accumulated drift between replicas.
            float t=(clock-start)*def.flow/7+i*1.8f;
            p+=Course*(DriftRadius*Mathf.Sin(t))+Vector3.Cross(Vector3.up,Course)*(1.7f*Mathf.Cos(t));
            p.y=Mathf.Max(Seafloor.Height(p)+.72f,p.y+.37f*Mathf.Sin(t*2));
            return DeepWater.FreeWater(p,2.5f);
        }
    }
}
