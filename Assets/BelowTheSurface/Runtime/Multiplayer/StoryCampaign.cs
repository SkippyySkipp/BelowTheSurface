using System;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // A campaign is optional. An empty list can never confer completion.
    [CreateAssetMenu(menuName="Below The Surface/Story Campaign")]
    public sealed class StoryCampaign : ScriptableObject
    {
        public enum Goal { LandFish, RecordGiants, UpgradeHull, ReachSuit, MakeSales }
        [Serializable] public struct Mission
        {
            public string id, objective;
            public Goal goal;
            [Min(1)] public int required;
            public bool finale;
        }
        public Mission[] missions=Array.Empty<Mission>();
        internal bool Next(string previous,out Mission mission)
        {
            mission=default;
            if(missions==null || missions.Length==0)return false;
            int index=0;
            if(!string.IsNullOrEmpty(previous))
            {
                int i=Array.FindIndex(missions,m=>m.id==previous);
                if(i<0 || missions[i].finale)return false;
                index=i+1;
            }
            if(index>=missions.Length)return false;
            mission=missions[index];
            return mission.required>0 && !string.IsNullOrWhiteSpace(mission.id) &&
                !string.IsNullOrWhiteSpace(mission.objective) && mission.id!=previous &&
                (!mission.finale || index==missions.Length-1);
        }
    }
}
