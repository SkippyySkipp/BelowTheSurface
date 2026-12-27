using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Header("Acoustic encounters")]
        [SerializeField, Min(5)] float pingInterval=12;
        [SerializeField, Min(1)] float silenceSeconds=2.35f;
        [SerializeField, Min(.4f)] float overloadSeconds=1.55f;
        [SerializeField, Range(1,8)] float disruptionSeconds=4.2f;
        [SerializeField, Range(0,1)] float stalkChance=.42f;
        [SerializeField, Min(15)] float stalkDepth=35;
        float nextPrize, approachAt, silence, charging, listenAfter;
        Vector3 heardPoint;
        int stalkCycle;
        static bool SoundHunter(Hunter h) => h is Hunter.Listener or Hunter.Dynamo or Hunter.Sentry or Hunter.Lure;
        static bool InOpenWater(Diver d) => Diving(d) && !Protected(d) && !d.Profile.Learning &&
            d.Profile.GuideReady && !d.Motor.Carried && !d.Motor.Pulling &&
            !Boats.DivingBell.Sheltered(d.Motor.View.position);
        static bool Shining(Diver d) => d.Profile.OpticOn && d.Profile.Optic>0;
        static bool Still(Diver d) => d.Motor.MovementAmount<.08f && d.Motor.Velocity.sqrMagnitude<.32f &&
            !Shining(d) && !(d.Interaction && d.Interaction.LastMotion==DiveInteraction.Motion.Vacuum &&
                d.Profile.UsingVacuum && Time.time<d.nextCry);

        void SeedPressureShelf()
        {
            if(Time.time<nextPrize) return;
            nextPrize=Time.time+1.6f;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(InOpenWater(d)) school.OfferPrize(d.Profile,d.Motor.View,Time.time);
            }
        }

        void PingPressed()
        {
            if(panel || local.Profile.Jammed || !Diving(local) || Time.time<local.Profile.nextPing) return;
            if(school.Replica) Send(new CoopInput {type="sounding"});
            else RequestSounding(1,local);
        }

        void RequestSounding(int id,Diver d)
        {
            var p=d.Profile;
            if(school.Replica || !p.CanSound || p.Jammed || Time.time<p.nextPing || !Diving(d) ||
                d.Motor.Carried || d.Motor.Pulling || d.Motor.Struggling || Boats.DivingBell.Sheltered(d.Motor.View.position)) return;
            p.nextPing=Time.time+pingInterval;
            p.FieldPing();
            Cue(id,"ping");
            if(CanReadPearl(d,ActiveWatch,14))
            {
                RevealPearl(ActiveWatch,id,d,true);
                return;
            }
            if(!AtWatch && InOpenWater(d)) BroadcastNoise(id,d);
        }

        // Reliable one-off cues, never client claims of damage or world positions.
        void Cue(int id,string name)
        {
            if(!server && id==1) ReceiveSounding(name);
            else SendTo(id,new CoopState { type="sounding",feedback=name });
        }

        bool SpringLure(FishingProfile profile,Vector3 point)
        {
            if(AtWatch || school.Replica || dive.phase!=Hunt.Away || Time.time<listenAfter) return false;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d.Profile!=profile || !InOpenWater(d) || !SafeWatch(d) || d.alarm!=0) continue;
                var eye=d.Motor.View;
                if(school.Obstructed(eye,point-eye.position)) return false;
                // The fish is the moving tip of a buried jaw. It splits apart
                // on capture. Back up the jaw before the committed follow-up.
                StartSoundHunter(pair.Key,d,Hunter.Lure,point);
                // The first split is a warning. Only the telegraphed rush can land a bite.
                Cue(pair.Key,"lure");
                return true;
            }
            return false;
        }

        void FishCry(FishingProfile profile,Vector3 point)
        {
            if(school.Replica) return;
            foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d.Profile!=profile || !InOpenWater(d) || Time.time<d.nextCry) continue;
                d.nextCry=Time.time+3.5f;
                Cue(pair.Key,"scream");
                school.ScatterFrom(point,5,Vector3.zero);
                BroadcastNoise(pair.Key,d);
                return;
            }
        }

        void BroadcastNoise(int id,Diver d)
        {
            if(d.alarm!=0) return;
            var point=d.Motor.View.position;
            if(dive.phase==Hunt.Away)
            {
                if(Time.time>=listenAfter) ApproachSound(id,d,Hunter.Listener);
                return;
            }
            if(dive.phase==Hunt.Guard && (point-dive.shark).sqrMagnitude<18*18 &&
                !school.Obstructed(d.Motor.View,dive.shark-point))
            {
                dive.target=id;
                BeginShoalChase(point);
                return;
            }
            if(dive.phase!=Hunt.Circle || (point-dive.shark).sqrMagnitude>24*24 ||
                school.Obstructed(d.Motor.View,dive.shark-point)) return;
            if(dive.hunter==Hunter.Listener)
            {
                heardPoint=point;
                dive.target=id;
                silence=0;
            }
            else if((dive.hunter is Hunter.Blacktip or Hunter.Angler or Hunter.Eel) && CanHunt(d,dive.hunter))
            {
                dive.target=id;
                pursuitStart=point;
                escapeAxis=(point-dive.shark).normalized;
                phaseUntil=Min(phaseUntil,Time.time+1.2f);
            }
        }

        bool TryStalker(int id,Diver d)
        {
            if(!InOpenWater(d) || d.alarm!=0 || d.Vitals.DepthMeters<stalkDepth ||
                hearing.NextDouble()>=stalkChance) return false;
            Hunter kind=d.Profile.Optic<=0 ? Hunter.Listener :
                Shining(d) && (stalkCycle++&1)==0 ? Hunter.Dynamo : Hunter.Sentry;
            return ApproachSound(id,d,kind);
        }

        bool ApproachSound(int id,Diver d,Hunter kind)
        {
            var eye=d.Motor.View;
            float yaw=eye.eulerAngles.y+(kind==Hunter.Sentry ? 180 : kind==Hunter.Listener ? 98 : 17);
            for(int k=0;k<6;k++)
            {
                var offset=Quaternion.Euler(0,yaw+(k%2==0?1:-1)*k*22,0)*Vector3.forward*
                    (kind==Hunter.Sentry ? 9 : 13)+Vector3.up*(k<2?.45f:2.8f);
                var spot=eye.position+offset;
                if(spot.y>d.Profile.SeaLevel-2 || Seafloor.Height(spot)>spot.y-2 ||
                    Boats.DivingBell.Intersects(spot,3) || school.Obstructed(eye,offset)) continue;
                StartSoundHunter(id,d,kind,spot);
                return true;
            }
            return false;
        }

        void StartSoundHunter(int id,Diver d,Hunter kind,Vector3 spot)
        {
            heardPoint=d.Motor.View.position;
            dive.target=id;
            dive.phase=Hunt.Circle;
            dive.hunter=kind;
            dive.shark=spot;
            dive.direction=(heardPoint-spot).normalized;
            dive.anglerHit=false;
            wounds=0;
            silence=charging=0;
            approachAt=Time.time;
            passedMeals.Clear();
        }

        void SoundPursuit(float dt)
        {
            float age=Time.time-approachAt;
            if(!peers.TryGetValue(dive.target,out var peer) || age>17 || peer.Diver.alarm!=0 ||
                (!forcedHunt && (!InOpenWater(peer.Diver) || peer.Diver.Vitals.DepthMeters<7)))
            { Retreat(-dive.direction); return; }
            var d=peer.Diver;
            var eye=d.Motor.View;
            Vector3 delta=eye.position-dive.shark;
            float range=delta.magnitude;
            if(dive.hunter==Hunter.Lure && !SafeWatch(d)){Retreat(-dive.direction);return;}
            if(range>29 || school.Obstructed(eye,-delta)) { Retreat(-dive.direction); return; }
            bool beam=Shining(d) && range<18 && Vector3.Dot(eye.forward,-delta.normalized)>.91f;
            Vector3 goal=eye.position;
            float speed=3.65f;
            switch(dive.hunter)
            {
                case Hunter.Listener:
                    // Work from the last noise, not live coordinates. A diver can
                    // move before settling, but must also kill the noisy headlamp.
                    if(!Still(d)) { heardPoint=eye.position; silence=0; }
                    else silence+=dt;
                    if(silence>=silenceSeconds) { Retreat(-dive.direction); return; }
                    goal=heardPoint;
                    speed=age<1.1f?1.6f:4.6f;
                    break;
                case Hunter.Dynamo:
                    charging=beam?charging+dt:0;
                    if(charging>=overloadSeconds)
                    {
                        d.Profile.Disrupt(disruptionSeconds);
                        Cue(dive.target,"emp");
                        Retreat(-dive.direction);
                        return;
                    }
                    silence=Shining(d)?0:silence+dt;
                    if(silence>1.35f) { Retreat(-dive.direction); return; }
                    if(range>6) goal=eye.position+eye.forward*3.6f;
                    break;
                case Hunter.Sentry:
                    if(beam)
                    {
                        charging+=dt;
                        if(charging>3.1f) Retreat(-dive.direction);
                        return;
                    }
                    charging=0;
                    speed=age<2.2f?1.65f:3.2f;
                    if(range>5) goal-=eye.forward*2.6f;
                    break;
                case Hunter.Lure:
                    if(age<.96f) { dive.shark-=dive.direction*(3.7f*dt); return; }
                    break;
            }
            Vector3 travel=goal-dive.shark;
            if(dive.phase==Hunt.Circle)
            {
                if(travel.sqrMagnitude>.01f) dive.direction=Vector3.RotateTowards(dive.direction,travel.normalized,dt*3,0);
                if(travel.sqrMagnitude>3.8f*3.8f && dive.hunter!=Hunter.Lure)
                { dive.shark=Vector3.MoveTowards(dive.shark,goal,speed*dt); return; }
                if(dive.hunter==Hunter.Listener && silence>0) return;
                dive.phase=Hunt.Warn;
                phaseUntil=Time.time+(dive.hunter==Hunter.Lure?1.41f:.84f);
            }
            if(dive.phase==Hunt.Warn)
            {
                if(dive.hunter==Hunter.Listener && silence>0) { dive.phase=Hunt.Circle; return; }
                if(Time.time<phaseUntil) return;
                dive.direction=travel.sqrMagnitude>.01f?travel.normalized:dive.direction;
                dive.phase=Hunt.Rush;
                phaseUntil=Time.time+.95f;
            }
            // Lock the rush. A sidestep still works after the warning.
            dive.shark+=dive.direction*(8.6f*dt);
            if((eye.position-dive.shark-dive.direction*.72f).sqrMagnitude<1.22f)
            {
                d.Health.ApplyDamage(dive.hunter==Hunter.Lure ? 19 : 28);
                Retreat(dive.direction);
            }
            else if(Time.time>phaseUntil) Retreat(dive.direction);
        }

        string SoundWarning(DiveState state)
        {
            if(state.phase==Hunt.Retreat || state.phase==Hunt.Away) return null;
            if(state.phase==Hunt.Rush) return "Dodge sideways!";
            return state.hunter switch
            {
                Hunter.Listener => "It heard you! Turn off your light. Stay still!",
                Hunter.Dynamo => "Lamp hunter! Press [F] to turn off your light!",
                Hunter.Sentry => (state.shark-local.Motor.View.position).sqrMagnitude<32 ?
                    "Behind you! Keep your light on it" : null,
                Hunter.Lure => "False lure!   Dodge sideways!",
                _ => null
            };
        }
    }
}
