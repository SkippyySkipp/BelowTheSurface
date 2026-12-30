using System;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        string raceKey,scoreText,finalBoard;
        float nextScore,elapsedSeconds,saveClock;
        int lastRoster;
        readonly List<(long points,string name,string line)> entries=new(Capacity);

        void EnterRace(Peer peer)
        {
            peer.Diver.Profile.EnterCompetition(steam.Rules.cash);
            lastRoster=-1;
            if(raceKey!=null)return;
            raceKey=DiveDisplay.SlotKey(DiveDisplay.SaveSlot)+".competition";
            elapsedSeconds=PlayerPrefs.GetFloat(raceKey);
            finalBoard=PlayerPrefs.GetString(raceKey+".final");
            friendlyFire=steam.Rules.contact;
        }

        void SaveRace()
        {
            if(raceKey==null)return;
            PlayerPrefs.SetFloat(raceKey,elapsedSeconds);
            if(!string.IsNullOrEmpty(finalBoard))PlayerPrefs.SetString(raceKey+".final",finalBoard);
            PlayerPrefs.Save();
        }

        void UpdateVoyage()
        {
            if(!steam || !steam.Hosting)return;
            if(ExpeditionMode) { StoryTick(); PublishSignal(); }
            // Only the local client has its own verified PlayFab response. Never use
            // a peer's self-reported unlock or a host's account for another player.
            bool bonuses=steam.Mode==SteamDiveLobby.Voyage.Cooperative || Race && steam.Rules.rewards;
            bool entitled=steam.Archive && steam.Archive.FreeSeas;
            foreach(var pair in peers)
            {
                var p=pair.Value;
                bool apply=bonuses && (pair.Key==1 && entitled || steam.TestWorld);
                if(apply!=p.Diver.Profile.StoryRewards)
                {
                    p.Diver.Profile.StoryRewards=apply;
                    p.Revision++;
                }
            }
            if(!Race || raceKey==null)return;
            var rules=steam.Rules;
            bool running=peers.Count>=rules.Required && string.IsNullOrEmpty(finalBoard);
            if(running)
            {
                elapsedSeconds+=Time.deltaTime;
                foreach(var p in peers.Values)p.Diver.Profile.CheckSurface();
                if(rules.minutes!=0 && Time.unscaledTime>=saveClock)
                {
                    saveClock=Time.unscaledTime+30;
                    SaveRace();
                }
            }
            if(Time.unscaledTime<nextScore && lastRoster==peers.Count)return;
            nextScore=Time.unscaledTime+1;
            string text=string.IsNullOrEmpty(finalBoard)?Standings(rules,running):finalBoard;
            if(scoreText==text && lastRoster==peers.Count)return;
            lastRoster=peers.Count;
            ReceiveScores(text);
            var state=new CoopState{type="standings",feedback=text};
            foreach(var id in peers.Keys)if(id!=1)SendTo(id,state);
        }

        // A host publishes read-only crew stats in ordinary voyages as well as races.
        // Solo uses the same roster locally, without sending a network message.
        void UpdateCrewStandings()
        {
            if (Race || peers.Count == 0 || Time.unscaledTime < nextScore && lastRoster == peers.Count) return;
            nextScore=Time.unscaledTime+1;
            lastRoster=peers.Count;
            entries.Clear();
            foreach(var peer in peers.Values)
            {
                var p=peer.Diver.Profile;
                string name=peer.Diver.Nickname;
                string rarity=p.TotalCaught==0?"-":((FishRarity)p.Rarest).ToString();
                entries.Add((p.Earnings,name,$"{name}   ·   ${p.Balance:N0}   ·   +${p.Earnings:N0}   ·   {p.TotalCaught} fish   ·   {rarity}   ·   ${p.RecordPrice:N0} best   ·   {p.SuccessfulDepth}m   ·   {p.Deaths} lost   ·   Hull {p.Boat.HullTier}"));
            }
            entries.Sort((a,b)=>{int rank=b.points.CompareTo(a.points);return rank!=0?rank:string.CompareOrdinal(a.name,b.name);});
            string text=$"Crew stats    /    {peers.Count} {(peers.Count==1?"diver":"divers")}";
            foreach(var row in entries)text+="\n"+row.line;
            ReceiveScores(text);
            if (!server && !PlayerHost) return;
            var state=new CoopState{type="standings",feedback=text};
            foreach(var id in peers.Keys)if(server || id!=1)SendTo(id,state);
        }
        string Standings(RaceRules rules,bool running)
        {
            entries.Clear();
            long port=0,starboard=0;
            foreach(var peer in peers.Values)
            {
                var p=peer.Diver.Profile;
                var name=peer.Diver.Nickname;
                long points=rules.Score(p.Earnings,p.Balance,p.RecordPrice,p.SuccessfulDepth);
                if(rules.teams)
                {
                    bool red=(peer.Seat&1)==0;
                    if(red)port=rules.TeamScore(port,points);else starboard=rules.TeamScore(starboard,points);
                    name=(red?"Coral   ":"Tide   ")+name;
                }
                string rarity=p.TotalCaught==0?"—":((FishRarity)p.Rarest).ToString();
                entries.Add((points,name,$"{name}   ·   ${p.Balance:N0}   ·   +${p.Earnings:N0}   ·   {p.TotalCaught} fish   ·   {rarity}   ·   ${p.RecordPrice:N0} best   ·   {p.SuccessfulDepth}m   ·   {p.Deaths} lost   ·   Hull {p.Boat.HullTier}"));
            }
            entries.Sort((a,b)=>b.points.CompareTo(a.points));
            int left=Mathf.Max(0,Mathf.CeilToInt(rules.minutes*60-elapsedSeconds));
            string clock=rules.minutes==0?"Unlimited":$"{left/60:00}:{left%60:00}";
            string header=RaceRules.Titles[rules.win]+"    /    "+(running?clock:$"Waiting for {rules.Required} divers");
            bool ended=running && (rules.minutes>0 && left==0 || rules.win==2 &&
                (rules.teams?Math.Max(port,starboard):entries[0].points)>=50000);
            if(ended)
            {
                bool tie=rules.teams?port==starboard:entries[0].points==entries[1].points;
                string winner=rules.teams?(port>starboard?"Coral":"Tide"):entries[0].name;
                header+="    /    "+(tie?"Draw":winner+" wins");
            }
            if(rules.teams)header+=$"\nCoral   {port:N0}        Tide   {starboard:N0}";
            foreach(var row in entries)header+="\n"+row.line;
            if(ended){finalBoard=header;SaveRace();}
            return header;
        }
        void ReceiveScores(string value)
        {
            if(string.IsNullOrEmpty(value) || value.Length>2200)return;
            scoreText=value;
        }

        void UpdateStandings()
        {
            if (scoreText == null || local == null || !local.Inventory.HUD) return;
            bool visible = !panel && !local.Health.IsDead && !leaving;
            local.Inventory.HUD.ShowStandings(scoreText, visible, Keyboard.current?.tabKey.isPressed == true);
        }
    }
}
