using BelowTheSurface.Ocean;
using BelowTheSurface.Boats;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Header("Storm encounters")]
        [SerializeField,Range(0,1)] float sirenChance=.13f, nightChance=.32f;
        [SerializeField,Min(1)] float descentSpeed=9;
        [SerializeField,Min(2)] float captiveSeconds=6.6f;
        [SerializeField,Min(1)] int sirenEscape=11,mimicEscape=16;
        float nextStalker,nextVoice,phaseStart,checkWaterAt;
        bool atGlass,finishedMimic;
        readonly System.Collections.Generic.HashSet<string> entered=new();
        static bool StormActor(Hunter hunter)=>hunter is Hunter.Siren or Hunter.Mimic;
        static bool SafeWater(Diver d)=>d.concealed || DivingBell.Sheltered(d.Motor.View.position) || d.Motor.OnDeck;
        internal static int MimicLimit(int divers)=>divers switch {1=>5,2=>7,3=>10,_=>12};

        [SerializeField,Min(30)] float deepSongDepth=135;
        bool deepSong,hadGale;
        void StormSearch()
        {
            bool gale=OceanRenderer.Gale;
            if(!gale && hadGale)
            {
                entered.Clear();
                foreach(var p in peers.Values) p.Diver.counted=p.Diver.due=false;
            }
            if(gale!=hadGale)checkWaterAt=0;
            hadGale=gale;
            if(Time.time<checkWaterAt) return;
            checkWaterAt=Time.time+(gale?.25f:1);
            int candidate=0,priority=0;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(!d.Profile.Boat || d.Health.IsDead || d.Motor.Carried || d.Motor.Carrying || Protected(d)) continue;
                bool wet=Diving(d) && !SafeWater(d);
                if(gale && wet && !d.counted && !d.Profile.Expedition.mimicSeen)
                {
                    d.counted=true;
                    if(entered.Add(pair.Value.Identity??"solo")) d.Profile.RecordStorm(false);
                    int remaining=MimicLimit(peers.Count)-d.Profile.Expedition.storms;
                    d.due=remaining<=0 || Random.value<1f/(remaining+1);
                }
                if(dive.phase!=Hunt.Away || Time.time<nextStalker) continue;
                bool window=d.Profile.Boat.HasBell && d.Profile.Boat.Bell.Out && DivingBell.Dry(d.Motor.View.position);
                if(gale && d.due && !d.Profile.Expedition.mimicSeen && (wet || window))
                {
                    int score=2+d.Profile.Expedition.storms;
                    if(score>priority) { candidate=pair.Key; priority=score; }
                }
                if(priority>0 || !wet || Time.time<nextVoice || d.Vitals.DepthMeters<3 || d.Profile.Learning) continue;
                if(d.zone>=0 || !gale && d.Vitals.DepthMeters<deepSongDepth)continue;
                bool alone=true;
                foreach(var neighbour in peers)
                    if(neighbour.Key!=pair.Key && Diving(neighbour.Value.Diver) &&
                        (neighbour.Value.Diver.Body.position-d.Body.position).sqrMagnitude<100) { alone=false; break; }
                if(alone) { candidate=pair.Key; priority=1; }
            }
            if(priority==0) return;
            bool mimic=priority>1;
            if(!mimic)
            {
                nextVoice=Time.time+(gale?8:22);
                var sea=OceanRenderer.Active;
                float hour=Mathf.Repeat(9+sea.SolarSeconds/50,24);
                float deep=Mathf.InverseLerp(deepSongDepth-50,deepSongDepth+140,peers[candidate].Diver.Vitals.DepthMeters);
                float chance=(hour<6 || hour>18?nightChance:sirenChance);
                if(Random.value>(gale?chance*(sea.Front==4?1.8f:1)+.145f*deep:chance*(.46f+.49f*deep))) return;
            }
            var target=peers[candidate].Diver;
            var eye=target.Motor.View;
            var heading=Quaternion.Euler(0,eye.eulerAngles.y+(mimic?10:Random.Range(42f,78f)),0)*Vector3.forward;
            atGlass=mimic && DivingBell.Dry(eye.position);
            var point=atGlass ? GlassPoint(target) : eye.position+heading*(mimic?7.2f:14f);
            point.y=Mathf.Max(point.y,Seafloor.Height(point)+1.4f);
            if(!atGlass && (point.y>eye.position.y+2.8f || school.Obstructed(eye,point-eye.position)))
            {
                if(!mimic)return;
                // A scheduled mimic may face a new reef or a steep shelf.
                // Try visible shoulders once before deferring to the next search.
                bool found=false;
                for(int i=0;i<4;i++)
                {
                    float turn=(i%2==0?-1:1)*(i<2?22:48);
                    point=eye.position+Quaternion.Euler(0,eye.eulerAngles.y+turn,0)*Vector3.forward*7.2f;
                    point.y=Mathf.Max(point.y,Seafloor.Height(point)+1.4f);
                    if(point.y>eye.position.y+2.8f || school.Obstructed(eye,point-eye.position) ||
                        DivingBell.Intersects(point,1))continue;
                    found=true;
                    break;
                }
                if(!found)return;
            }
            dive.target=candidate;
            dive.mimicId=candidate;
            if(mimic)
            {
                int seen=0;
                foreach(var p in peers) if(p.Key!=candidate && Random.Range(0,++seen)==0) dive.mimicId=p.Key;
            }
            wounds=0;
            finishedMimic=false;
            dive.anglerHit=false;
            deepSong=!gale;
            dive.hunter=mimic?Hunter.Mimic:Hunter.Siren;
            dive.shark=point;
            dive.direction=(eye.position-point).normalized;
            dive.phase=Hunt.Circle;
            phaseStart=Time.time;
            phaseUntil=Time.time+(mimic?13:5.4f);
        }

        static Vector3 GlassPoint(Diver d)
        {
            var b=d.Profile.Boat;
            var window=b.Bell.Window(b,0);
            return window+(window-b.Bell.Point(b,Vector3.zero)).normalized*.69f;
        }

        void StormPursuit(float dt)
        {
            bool mimic=dive.hunter==Hunter.Mimic;
            if((!forcedHunt && !OceanRenderer.Gale && (mimic || !deepSong)) || !peers.TryGetValue(dive.target,out var prey) ||
                mimic && !peers.ContainsKey(dive.mimicId))
            {
                Retreat(-dive.direction);
                return;
            }
            var d=prey.Diver;
            var eye=d.Motor.View;
            bool glass=mimic && atGlass && DivingBell.Dry(eye.position) && d.Profile.Boat.Bell.Out;
            if((deepSong && d.Vitals.DepthMeters<deepSongDepth-30) || Protected(d) || d.Health.IsDead || d.Motor.Carried || (!glass && (!Diving(d) || SafeWater(d))))
            {
                Retreat(-dive.direction);
                return;
            }
            if(mimic && !finishedMimic && Time.time-phaseStart>=1.1f)
            {
                finishedMimic=true;
                d.Profile.RecordStorm(true);
                d.due=false;
            }
            if(glass)
            {
                dive.shark=GlassPoint(d);
                if(Time.time>phaseUntil) Retreat(-dive.direction);
                return;
            }
            atGlass=false;
            Vector3 delta=eye.position-dive.shark;
            float range=delta.magnitude;
            bool starter=d.Profile.Boat.HullTier<=1;
            dive.direction=Vector3.RotateTowards(dive.direction,delta.normalized,dt*3,0);
            if(range>24 || (!forcedHunt && starter && (!mimic && Vector3.Dot(eye.forward,-delta.normalized)>.86f || range<5)))
            {
                Retreat(-dive.direction);
                return;
            }
            if(dive.phase==Hunt.Circle)
            {
                if(!starter && mimic && range<=5) BeginSnare(d);
                else if(Time.time>=phaseUntil)
                {
                    if(starter || mimic) Retreat(-dive.direction);
                    else { dive.phase=Hunt.Warn; phaseUntil=Time.time+1.05f; }
                }
                else if(!mimic) dive.shark+=dive.direction*dt*(starter?.47f:1.14f);
                return;
            }
            if(dive.phase==Hunt.Warn)
            {
                if(Time.time>=phaseUntil) { dive.phase=Hunt.Rush; phaseUntil=Time.time+3; }
                return;
            }
            if(dive.phase==Hunt.Rush)
            {
                if(Time.time>phaseUntil || school.Obstructed(eye,-delta)) { Retreat(-dive.direction); return; }
                if(range<2.1f) BeginSnare(d);
                else dive.shark+=dive.direction*dt*7.7f;
                return;
            }
            if(dive.phase!=Hunt.Hold) return;
            ApplyContact(d.Motor,dive,dive.target);
            dive.shark=eye.position+eye.forward*(mimic?1.06f:1.79f)-Vector3.up*(mimic?.02f:.51f);
            dive.direction=-eye.forward;
            if(Time.time>=phaseUntil)
            {
                if(!mimic) d.Health.ApplyDamage(d.Health.MaximumHealth);
                else d.Health.ApplyDamage(52);
                Retreat(-dive.direction);
            }
        }

        void BeginSnare(Diver d)
        {
            if(SafeWater(d) || school.Obstructed(d.Motor.View,dive.shark-d.Motor.View.position)) { Retreat(-dive.direction);return; }
            dive.phase=Hunt.Hold;
            dive.presses=0;
            dive.required=dive.hunter==Hunter.Mimic?mimicEscape:sirenEscape;
            nextStruggle=Time.time;
            phaseUntil=Time.time+captiveSeconds;
            ApplyContact(d.Motor,dive,dive.target);
        }
    }
}
