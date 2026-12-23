using System;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    [Serializable]
    internal sealed class RaceRules
    {
        public int minutes, cash, win, storms;
        public bool teams, contact, rewards;
        internal static readonly string[] Titles={"Earnings","Wealth","First to $50,000","Best catch","Deepest return"};
        internal static RaceRules Read(string json)
        {
            if(string.IsNullOrEmpty(json) || json.Length>500)return new();
            try
            {
                var r=JsonUtility.FromJson<RaceRules>(json);
                if(r!=null && r.minutes is 0 or 15 or 30 or 60 && r.cash is 0 or 500 or 2500 or 10000 &&
                    r.storms>=0 && r.storms<3 && r.win>=0 && r.win<Titles.Length)return r;
            }
            catch(ArgumentException) {}
            return new();
        }
        internal int Required=>teams?4:2;
        internal long Score(long earned,long wallet,int prize,int dive)=>win switch
        {
            1 or 2=>wallet,3=>prize,4=>dive,_=>earned
        };
        internal long TeamScore(long first,long second)=>win>=3 ? Math.Max(first,second) : first+second;
    }
}
