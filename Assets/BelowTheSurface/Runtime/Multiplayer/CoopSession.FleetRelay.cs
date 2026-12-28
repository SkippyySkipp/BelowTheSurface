using System;
using BelowTheSurface.Inventory;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed partial class Channel
        {
            // The launch owns the bill of lading. Radio updates include everything a
            // spectator needs, while contact, wave exposure and credit stay on the host.
            public int middleHull,lastHull,intact;
            public bool lashed,serviced,alongside;
            public float thaw;
            [NonSerialized] float stress,impactUntil;
            [NonSerialized] bool service;
            internal float RelayTime=>timer+8*(3-intact)+(serviced?4:0);
            internal int Tack=>(manifest&1)==0?1:-1;
            internal int DeckSide=>-Tack;
            internal Vector3 RelayGate(int k)=>k switch
            {
                0=>new Vector3(Tack*(1.84f+.22f*(manifest%4)),0,11),
                1=>new Vector3(-Tack*(2.18f+.34f*(manifest%5)),0,26),
                _=>new Vector3(Tack*(2.6f+.38f*(manifest%6)),0,47)
            };
            internal Vector3 Bank(int side)=>Gate(0)+new Vector3(side*6.63f,0,side*Tack*.84f);
            internal Vector3 Deck=>Gate(1)+Vector3.right*(DeckSide*6.87f);
            internal void LoadRelay(PilotBook p)
            {
                option=p.Load;middleHull=p.second;lastHull=p.third;
                intact=3;thaw=30;
            }
            internal void RelayKeys(int keys)
            {
                if((keys&8)!=0)lashed=!lashed;
                if((keys&16)!=0 && gate==1 && !serviced)service=true;
            }
            internal float RelayLimit(float top)=>lashed?Min(3.49f,top*.61f):top;
            internal float WavePhase(Vector3 local)=>local.z+.24f*Tack*local.x+timer*2.23f+manifest%7;
            float Swell(Vector3 local)=>Sin(WavePhase(local)*(.25f*PI))*InverseLerp(28,33,local.z);
            internal float Roll(Vector3 world)=>gate==2 && !foul?Swell(Spot(world))*(lashed?3.7f:9.4f):0;
            Vector3 RelayCurrent(Launch l,float dt)
            {
                if(gate!=2 || l.brake)return Vector3.zero;
                var at=Spot(l.point);
                return Frame*Vector3.right*((1.48f*Swell(at)+.52f*Tack*InverseLerp(28,33,at.z))*dt);
            }
            static float BankRange(Vector3 local)=>local.x*local.x+.636f*local.z*local.z;
            static float DeckRange(Vector3 local)=>Max(Abs(local.x),Abs(local.z));
            internal bool RelayContact(Launch l,Vector3 proposed)
            {
                var next=Spot(proposed);
                var old=Spot(l.point);
                // Obstacles belong only to this exercise. Never trap other launches
                // or add invisible world colliders. Reverse movement always clears.
                bool Ground(int side)
                {
                    var root=Bank(side);
                    var distance=BankRange(next-root);
                    float gap=gate==0 && first==1?4.21f:4.57f;
                    return distance<gap*gap && distance<BankRange(old-root);
                }
                var off=DeckRange(next-Deck);
                if(!(off<4.38f && off<DeckRange(old-Deck)) && !Ground(1) && !Ground(-1))return false;
                if(!done && !foul && Abs(l.speed)>(lashed?4.2f:option==1?1.8f:2.7f))LoseCase();
                return true;
            }
            void LoseCase()
            {
                if(timer<impactUntil)return;
                impactUntil=timer+1.1f;stress=0;
                intact--;
                if(intact==0)Fail(8);
                else error=8;
            }
            void RelayStep(Launch l,Vector3 at,Vector3 goal,bool use,float dt,float slope)
            {
                float speed=Abs(l.speed);
                float swell=Abs(Swell(at));
                // Ice melts on the voyage clock only. Re-icing at the hoist resets it.
                if(option==2 && (thaw-=dt)<=0){thaw+=15;LoseCase();}
                if(error==8 && timer>=impactUntil)error=0;
                if(error==6 && speed<=1.174f)error=0;
                if(!lashed && !foul)
                {
                    float tolerance=option==1?3.05f:4.04f;
                    if(gate==2 && lastHull==4)tolerance+=1.45f;
                    float surf=gate==2?swell+Min(.35f,Abs(slope)):0;
                    float turn=option==1?Abs(l.rudder)*.91f:0;
                    stress=Max(0,stress+dt*(Max(0,speed-tolerance)*(surf+turn)-.33f));
                    if(stress>=1.12f)LoseCase();
                }
                else stress=Max(0,stress-dt);
                if(foul)return;
                var d=at-goal;
                // The berth is long enough to brake into, but abeam of the marks.
                alongside=Abs(d.x)<(gate==0?2.02f:2.33f) && Abs(d.z)<Width;
                if(service && alongside && speed<=1.174f && gate==1 && !serviced &&
                    (intact<3 || option==2))
                {
                    serviced=true;intact=Min(3,intact+1);thaw=30;stress=0;error=0;
                }
                service=false;
                if(!use || !alongside)return;
                if(speed>1.174f){error=6;return;}
                gate++;l.speed=0;alongside=false;
            }
            void Deliver(PilotBook p)
            {
                p.lastManifest=manifest;p.lastCargo=option;p.lastIntact=intact;
                if(intact==3)p.cleanLoads=Min(99999,p.cleanLoads+1);
            }
            internal string RelayNote()
            {
                string tag=$"#{manifest:0000} {PilotBook.Loads[option]} {intact}/3";
                if(done)return $"{tag}   ·   {timer:0.0} s + {RelayTime-timer:0} s = {RelayTime:0.0} s    K  Moor";
                if(foul)return (error==8?"Cargo lost":"Course limit")+"   ·   K  Recall and retry";
                string where=gate==0?"Mangrove gap":gate==1?"Working deck":"Breakers";
                string action=error==8?"Case lost +8 s":error==6?"Brake and retry":
                    gate==1 && !serviced && (intact<3 || option==2) && alongside?"R repack +4 s":
                    alongside?"E moor now":gate==2 && !lashed?"Lash or slow":"E moor slowly";
                if(option==2)tag+=$"  {CeilToInt(thaw)} s ice";
                return $"{tag}  ·  {where}  ·  {action}    Q {(lashed?"loosen":"lash")}    B brake    K recall";
            }
        }
    }
}
