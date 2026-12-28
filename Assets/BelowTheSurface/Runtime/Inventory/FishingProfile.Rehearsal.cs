using System;
using System.Collections.Generic;
using UnityEngine;

namespace BelowTheSurface.Inventory
{
    [Serializable] internal sealed class Rehearsal
    {
        public string tag;
        public int revision,cover,decoy,attempts,observed,site,response;
        public long began;
        public int layout,feeding,avoids,logged,flawless,lastHits,lastCourse;
        public bool guiding;
        internal static readonly string[] Habitats={"Open shoal","Reef arch","Deep garden"};
        internal static readonly string[] Lures={"Shoal fish","Surfacing bait","Tender"};
        internal static readonly string[] Behavior={"Approaches boat","Hides","Hunts"};
        internal static int Home(int kind)=>kind==3?2:kind==2?0:1;
        internal bool Pending=>began>0;
        internal int Arch=>layout%3;
        internal int Kelp=>(layout/3+2)%3;
        internal int SiteBit=>1<<cover;
        internal int CourseBit=>1<<(cover*3+decoy);
        internal bool Ready=>(observed&5)==5 || (feeding&avoids)!=0;
        internal bool CanChoose(int where)=>(uint)where<3 && ((observed&5)==5 || (feeding&avoids&1<<where)!=0);
        internal int Result(int kind)
        {
            if(decoy==2)return cover==Home(kind)?1:0;
            return cover==Home(kind) && decoy==(kind==2?1:0)?2:1;
        }
        internal bool Act(int command,int value,int kind,long ms)
        {
            if(kind is <1 or >3 || ms<1)return false;
            if(command==0 && !Pending && value is >=10 and <=18)layout=value-10;
            else if(command==3 && Pending && guiding)
            {
                if(ms-began<DecoyCourse.Duration)return false;
                var pass=new DecoyCourse(this,kind);
                if(!pass.Replay(value))return false;
                response=pass.Result;
                if(pass.Success)
                {
                    if(decoy==2)avoids|=SiteBit;
                    else feeding|=SiteBit;
                    logged|=CourseBit;
                }
                if(pass.Hits==DecoyCourse.Count)flawless|=CourseBit;
                lastHits=pass.Hits;lastCourse=CourseBit;
                attempts=Math.Min(9999,attempts+1);began=0;guiding=false;
            }
            else if(value is <0 or >2)return false;
            else if(command==0 && !Pending)cover=value;
            else if(command==1 && !Pending)decoy=value;
            else if(command==2 && value<2 && !Pending){began=ms;guiding=value==1;}
            else if(command==3 && value==0 && Pending && ms-began>=4900)
            {
                response=Result(kind);
                observed|=1<<response;
                attempts=Math.Min(9999,attempts+1);began=0;lastCourse=0;
            }
            else if(command==4 && CanChoose(value) && !Pending)site=value+1;
            else if(command==5 && value==0 && Pending){began=0;guiding=false;}
            else return false;
            revision++;
            return true;
        }
        internal Vector3 Decoy(float time)
        {
            return new Vector3(3.46f*Mathf.Cos(time*1.21f),decoy==2?2.61f:decoy==1?1.56f+.9f*Mathf.Sin(time*1.2f):-.479f+.19f*Mathf.Sin(time*2.7f),-1.87f+.55f*Mathf.Sin(time));
        }
        internal Vector3 Aim(int kind,float t)
        {
            var start=new Vector3(3.182f,0,-.4f);
            var target=Result(kind)==1?Refuge:Decoy(Mathf.Max(0,t-.473f))-Vector3.up*.422f;
            return Vector3.Lerp(start,target,Mathf.SmoothStep(0,1,t/3.6f))+new Vector3(0,.219f*Mathf.Sin(t*2.31f),-.463f*Mathf.Sin(t));
        }
        internal Vector3 Refuge=>new((Arch-1)*3.94f,-1.32f,1.75f);
    }

    // A passage out and back across the pool. The player selects a depth or a boat lane
    // and can flick the bait or cut the motor once on each leg. Only the eight decisions
    // travel in the existing record command. The host recreates the cues and outcome.
    internal sealed class DecoyCourse
    {
        internal const int Count=8,Beat=1200,Duration=Beat*Count;
        const int End=1<<(3*Count);
        internal readonly int[] cues=new int[Count];
        internal readonly int Need;
        internal readonly bool Boat,Ideal;
        internal int Steps,Hits,Tape=End;
        internal bool Success=>Hits>=Need;
        internal int Result=>Boat?(Success?1:0):(Success?2:1);
        internal int Choice(int step)=>(Tape>>(3*step))&7;
        internal DecoyCourse(Rehearsal r,int kind)
        {
            Boat=r.decoy==2;
            int gap=Math.Abs(r.Arch-r.Kelp);
            Ideal=gap==(kind==3?0:kind);
            bool native=r.cover==Rehearsal.Home(kind);
            // Matching cover makes a difficult approach easier. A trained animal can also
            // demonstrate independent feeding away from its usual habitat.
            Need=8-(native?1:0)-(Ideal?1:0)-(Boat || r.decoy==(kind==2?1:0)?1:0);
            uint seed=(uint)(kind*31+r.attempts*89+r.cover*97+r.decoy*53+r.layout*17);
            if(r.tag!=null)foreach(char letter in r.tag)seed=unchecked(seed*33+letter);
            for(int i=0;i<Count;i++)
            {
                seed=unchecked(seed*1664525+1013904223);
                int column=Column(i);
                bool arch=column==r.Arch,kelp=column==r.Kelp;
                int lane=Boat?(arch?2:kelp?0:1):arch?0:kelp?2:r.decoy;
                if(i>=4)lane=(lane+1+(int)((seed>>21)&1))%3;
                if(i>0 && lane==cues[i-1]%3)lane=(lane+1)%3;
                // A tender must drift past shelter. Bait darts away at the end of a run.
                bool action=Boat?arch || kelp && i>=4:i==3 || i==7 || (seed>>29)==0;
                cues[i]=lane+(action?3:0);
            }
        }
        static int Column(int step)=>step switch{0 or 6 or 7=>2,1 or 5=>1,_=>0};
        internal static float Across(float phase)=>5.02f*Mathf.Cos(phase*Mathf.PI*.25f);
        internal Vector3 Target(float phase,int choice)
        {
            int lane=choice%3;
            float x=Across(phase);
            return Boat?new Vector3(x,2.19f,2.41f*(lane-1)):
                new Vector3(x,-1.39f+lane*1.37f,-1.22f);
        }
        internal bool Take(int choice)
        {
            if(choice is <0 or >5 || Steps>=Count)return false;
            Tape|=choice<<(3*Steps);
            if(choice==cues[Steps])Hits++;
            Steps++;
            return true;
        }
        internal bool Replay(int tape)
        {
            if(Steps!=0 || tape is <End or >=(End*2))return false;
            for(int i=0;i<Count;i++)if(!Take((tape>>(3*i))&7))return false;
            return true;
        }
    }
    [Serializable] internal sealed class ReleaseStudy
    {
        public List<Rehearsal> records;
        public int site,kind,trip;
        public bool fieldTested;
        public string species;
        internal Rehearsal Find(Exhibit entry)=>entry==null || string.IsNullOrEmpty(entry.fish.specimenId)?
            null:records?.Find(x=>x?.tag==entry.fish.specimenId);
        internal bool Conduct(Exhibit e,string tag,int op,int param,int revision,long ms)
        {
            if(e==null || e.replica || string.IsNullOrEmpty(tag) || e.fish.specimenId!=tag || e.fish.origin!=3)return false;
            var prior=Find(e);
            var run=prior??new Rehearsal{tag=tag};
            if(run.revision!=revision || !run.Act(op,param,e.aquarium,ms))return false;
            if(prior==null)(records??=new List<Rehearsal>()).Add(run);
            return true;
        }
        internal bool Return(Exhibit e,int voyage)
        {
            if(e==null || e.replica || e.fish.origin!=3 || e.aquarium is <1 or >3 || voyage<0)return false;
            var run=Find(e);
            // A practice pass can be left open by closing the study window.
            // Do not discard it, or silently credit a different saved site.
            if(run?.Pending==true || run!=null && run.site!=0 && !run.CanChoose(run.site-1))return false;
            if(run?.site>0)
            {
                site=run.site;kind=e.aquarium;species=e.species;trip=voyage;
                fieldTested=(run.feeding&run.avoids&1<<(run.site-1))!=0;
            }
            if(run!=null)records.Remove(run);
            return true;
        }
        internal string Telemetry(int voyage)
        {
            if(site is <1 or >3 || kind is <1 or >3 || trip<0)return "No transmitter in the water";
            if(voyage<=trip)return "Return after a voyage for the next reading.";
            if(!fieldTested)return site==1+Rehearsal.Home(kind)?
                "Fast turns at bait depth. Independent strikes detected.":"Staying close to cover. No confirmed strikes yet.";
            int days=voyage-trip;
            string reading=days==1?"Independent strikes. Turned away from a passing tender.":
                ((days+kind)%4) switch
                {
                    0=>"Two strikes at first light. Returned to shelter at midday.",
                    1=>"The launch passed overhead. No pursuit. Hunting resumed.",
                    2=>"A bait school moved offshore. The tag followed in short bursts.",
                    _=>"Night patrol. Three sharp feeding turns near the release site."
                };
            return Rehearsal.Habitats[site-1]+"   ·   Voyage "+days+"   ·   "+reading;
        }
    }
    internal sealed partial class MarineLog
    {
        public ReleaseStudy rehearsal;
        internal ReleaseStudy Rehearsal=>rehearsal??=new();
    }
}
