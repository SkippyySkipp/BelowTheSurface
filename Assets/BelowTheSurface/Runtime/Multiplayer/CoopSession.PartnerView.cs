using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Boats;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class PairRig
        {
            readonly Transform rig,start,end;
            readonly RescueLine braid;
            readonly bool air;
            internal bool seen;
            internal PairRig(Transform owner,bool supply)
            {
                air=supply;
                rig=NewPart(air?"Air exchange":"Buddy lifeline",owner,Vector3.zero);
                start=NewPart("Out",rig,Vector3.zero);
                end=NewPart("In",rig,Vector3.zero);
                string fitting=air?"LifelineSocket":"LifelineSnap";
                FoundryPart(fitting,start,Vector3.zero);
                FoundryPart(fitting,end,Vector3.zero);
                braid=new RescueLine(rig);
            }
            internal void Display(FirstPersonBodyVisuals a,FirstPersonBodyVisuals b,float now)
            {
                seen=true;
                a.PairPort(start,air);
                b.PairPort(end,air);
                Vector3 p=start.TransformPoint(Vector3.forward*(air?.078f:.126f));
                Vector3 q=end.TransformPoint(Vector3.forward*(air?.078f:.126f));
                float distance=(p-q).magnitude;
                var stretch=Mathf.InverseLerp(air?1:3.35f,air?2.5f:5f,distance);
                braid.BetweenDivers(p,q,air,stretch,now*2);
            }
            internal void Dispose()
            {
                braid.Dispose();
                RemoveWatchPart(rig);
            }
        }
        readonly Dictionary<int,PairRig> pairRigs=new();
        readonly List<int> looseRigs=new();
        void ResetPartners()
        {
            foreach(var rig in pairRigs.Values)rig.Dispose();
            pairRigs.Clear();
            releasedTicket=pickTicket=localPick=0;
            if(local?.Motor)
            {
                local.Vitals.InStep=false;
                local.Motor.BuddyOut=Vector3.zero;
            }
        }
        void ViewPartners()
        {
            if(!school || local==null || !local.Profile || Race)return;
            float clock=TideClock;
            bool fresh=!school.Replica || Time.unscaledTime-lastWorldAt<.8f;
            if(school.Replica)
            {
                local.Motor.BuddyOut=Vector3.zero;
                local.Vitals.InStep=false;
            }
            foreach(var entry in pairRigs.Values)entry.seen=false;
            foreach(var b in berths.Values)
            {
                var l=b.link;
                if(!fresh || !Linked(b) || l.from!=b.id || !l.agreed || clock>=l.until)continue;
                // Do not re-apply drag or air savings while an emergency
                // release is in flight and the old snapshot is still visible.
                if(l.ticket==releasedTicket && l.Other(MyBerth)!=0)continue;
                var a=Source(l.from);var other=Source(l.to);
                if(a==null || other==null || !a.Motor || !other.Motor || !a.Visuals || !other.Visuals)continue;
                if(l.kind==PairKind.Hands)
                {
                    if(l.shown>0 && clock>=l.shown)
                    {
                        a.Visuals.HandGame(l.a,clock-l.shown);
                        other.Visuals.HandGame(l.b,clock-l.shown);
                    }
                    continue;
                }
                if(school.Replica && (a==local || other==local))
                {
                    local.Vitals.InStep=l.drafting;
                    if(l.kind==PairKind.Line)SoftLimit(a,other);
                }
                if(l.kind is not (PairKind.Line or PairKind.Air) ||
                    (a.Body.position-local.Body.position).sqrMagnitude>32*32 ||
                    (a.Body.position-other.Body.position).sqrMagnitude>36)continue;
                if(!pairRigs.TryGetValue(l.ticket,out var view))
                {
                    pairRigs.Add(l.ticket,view=new PairRig(transform,l.kind==PairKind.Air));
                    if(!Interrupted)DiveAudio.Play("Click",.39f,a.Body.position);
                }
                view.Display(a.Visuals,other.Visuals,clock);
            }
            looseRigs.Clear();
            foreach(var rig in pairRigs)if(!rig.Value.seen)looseRigs.Add(rig.Key);
            foreach(int n in looseRigs){pairRigs[n].Dispose();pairRigs.Remove(n);}
            var sea=OceanRenderer.Active;
            if(OwnBerth?.duty==1 && sea && local.Motor.OnDeck && !Interrupted &&
                sea.GaleCountdown is >0 and <46 && Time.time>=deckWarning)
            {
                deckWarning=Time.time+60;
                local.Interaction.ReceiveFeedback($"Captain   ·   Gale in {Mathf.CeilToInt(sea.GaleCountdown)} s. Check lines.");
                DiveAudio.Play("GaleRadio",.26f);
            }
        }
    }
}
