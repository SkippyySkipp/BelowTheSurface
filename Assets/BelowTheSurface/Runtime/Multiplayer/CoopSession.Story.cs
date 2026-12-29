using System;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        private StoryCampaign campaign;
        private string storyKey,objective,previousMission;
        private float updateStory,celebrationUntil;
        private int crewCount;
        private bool presented;
        internal event Action<string> MissionPassed;
        internal event Action<string> FinaleReached;

        string pennantKey;
        bool pennantUnlocked;
        // A local cosmetic survives slot removal. Only the separate, verified
        // PlayFab entitlement is allowed to activate functional Story bonuses.
        bool WayfinderOwned()
        {
            if (server || !steam || !steam.Hosting) return false;
            if (pennantKey == null)
            {
                pennantKey = "BelowTheSurface.Wayfinder." + (steam.Ready ? steam.Account : "offline");
                pennantUnlocked = PlayerPrefs.GetInt(pennantKey) == 1;
            }
            if (pennantUnlocked) return true;
            bool finished = steam.Mode == SteamDiveLobby.Voyage.Story && journal is { storyComplete:true } &&
                journal.completed?.Contains("finale") == true;
            if (!finished && !(steam.Archive && steam.Archive.FreeSeas)) return false;
            pennantUnlocked = true;
            PlayerPrefs.SetInt(pennantKey,1);
            PlayerPrefs.Save();
            return true;
        }

        void StoryTick()
        {
            if(Time.unscaledTime<updateStory)return;
            updateStory=Time.unscaledTime+.5f;
            if(storyKey==null)
            {
                if(steam.Mode==SteamDiveLobby.Voyage.Story)campaign=Resources.Load<StoryCampaign>("StoryCampaign");
                storyKey=DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".mission";
                previousMission=PlayerPrefs.GetString(storyKey);
            }
            CheckSignal();
            if(!campaign || !campaign.Next(previousMission,out var mission))
            {
                if(objective!=null && !objective.StartsWith("Story complete",StringComparison.Ordinal))
                {
                    objective=null;
                    foreach(int id in peers.Keys)if(id!=1)SendTo(id,new CoopState{type="mission",feedback=""});
                }
                return;
            }
            // Each objective uses existing host-side records. A reconnect cannot add
            // a second copy of a tally and a guest cannot submit a completion flag.
            long tally=0;
            foreach(var player in peers.Values)
            {
                var profile=player.Diver.Profile;
                tally=mission.goal switch
                {
                    StoryCampaign.Goal.LandFish=>tally+profile.TotalCaught,
                    StoryCampaign.Goal.RecordGiants=>tally+profile.Giants.Count,
                    StoryCampaign.Goal.ReachSuit=>Math.Max(tally,profile.Suit.tier),
                    StoryCampaign.Goal.UpgradeHull=>Math.Max(tally,profile.Boat.HullTier),
                    StoryCampaign.Goal.MakeSales=>tally+profile.Sales,
                    _=>0
                };
            }
            string next=mission.objective+"   "+Math.Min(tally,mission.required)+" / "+mission.required;
            bool complete=tally>=mission.required;
            if(complete)
            {
                previousMission=mission.id;
                PlayerPrefs.SetString(storyKey,previousMission);
                PlayerPrefs.Save();
                MissionPassed?.Invoke(previousMission);
                if(mission.finale)
                {
                    // Only trusted verification can grant persistent account benefits.
                    FinaleReached?.Invoke(previousMission);
                    next="Story complete   ·   Waiting for account verification";
                }
            }
            if(next==objective && crewCount==peers.Count)return;
            objective=next;
            crewCount=peers.Count;
            foreach(int id in peers.Keys)if(id!=1)SendTo(id,new CoopState{type="mission",feedback=next});
        }

        void ShowStory()
        {
            if(!steam || Event.current.type!=EventType.Repaint)return;
            if(steam.Mode==SteamDiveLobby.Voyage.Story && steam.Archive && steam.Archive.FreeSeas && !presented)
            {
                presented=true;
                string key="BelowTheSurface.RewardsShown."+steam.Account;
                if(!PlayerPrefs.HasKey(key))
                {
                    celebrationUntil=Time.unscaledTime+10;
                    PlayerPrefs.SetInt(key,1);
                    PlayerPrefs.Save();
                }
            }
            if(celebrationUntil>Time.unscaledTime)
            {
                float width=Mathf.Min(600,Screen.width*.88f);
                float x=(Screen.width-width)*.5f,y=Screen.height*.28f;
                GUI.Box(new Rect(x,y,width,200),"");
                void Line(int row,string text)=>InteractionText.Draw(new Rect(x,y+14+row*34,width,30),text);
                Line(0,"STORY COMPLETE    ·    REWARDS UNLOCKED");
                Line(1,"Bigger pack! Carry 10% more fish");
                Line(2,"Improved vacuum motor   +10% suction speed");
                Line(3,"Rope on? Hold R to get pulled back");
                Line(4,"Wayfinder pennant   ·   Flies on your bow");
            }
            else if(chapterIndex>=0 && signalLoad==null && RadioAvailable() &&
                    (chapterIndex==0 || (ScreeningAvailable || !local.Profile.Learning) && RouteOpen))
                DrawTransmission();
            else if(!string.IsNullOrEmpty(objective) && !local.Profile.Learning)
                InteractionText.Draw(new Rect(0,Screen.height*.145f,Screen.width,32),objective);
        }
    }
}
