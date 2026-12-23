using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        [Header("Ocean behaviour")]
        [SerializeField,Range(0,1)] float ascentChance=.32f;
        [SerializeField,Min(1)] float ascentMinimum=32;
        [SerializeField,Range(0,1)] float ascentDamage=.36f;
        [SerializeField,Min(15)] float quietSeconds=70;
        float nextListen, nextMassFlight, lostAscent, trackingSince;
        Vector3 riseAxis;
        AbyssFigure riser;
        readonly System.Random hearing=new();

        internal static int FearStage(int hull) => Mathf.Clamp((hull-1)/4,0,4);
        static bool Rising(Diver d) => d.Motor.Velocity.y>.55f && Diving(d) && !Protected(d)
            && !d.Motor.Carried && !d.Motor.Carrying && !Boats.DivingBell.Sheltered(d.Motor.View.position);

        // One server decision per encounter. Peers receive the same pose, target and phase as any other hunt.
        void ListenForDivers()
        {
            float now=Time.time;
            if(now<nextListen || !school) return;
            nextListen=now+.4f;
            foreach(var pair in peers)
            {
                var p=pair.Value;
                var d=p.Diver;
                if(!Diving(d) || !d.Profile.Boat || d.Profile.Learning)
                {
                    p.ascending=0;
                    continue;
                }
                var eye=d.Motor.View;
                float depth=d.Vitals.DepthMeters;
                int stage=FearStage(d.Profile.Boat.HullTier);
                if(now>p.heardUntil+38)p.pumpMemory=0;
                if(d.Interaction && p.heardSequence!=d.Interaction.ActionSequence)
                {
                    p.heardSequence=d.Interaction.ActionSequence;
                    if(d.Interaction.LastMotion==DiveInteraction.Motion.Vacuum)
                    {
                        p.pumpMemory=Mathf.Min(6,p.pumpMemory+1);
                        p.heardUntil=now+12;
                    }
                }
                if(d.Profile.OpticOn && d.Profile.Optic>0 && now>=p.scatterAfter && depth>9)
                {
                    p.scatterAfter=now+1.6f;
                    school.ScatterFrom(eye.position,Mathf.Min(9,4+d.Profile.Optic),eye.forward);
                }
                if(stage<1 || depth<18) { p.ascending=0;continue; }
                if(now>nextMassFlight && now>45 && dive.phase==Hunt.Away && hearing.NextDouble()<.004)
                {
                    school.ScatterFrom(eye.position,19,Vector3.zero);
                    nextMassFlight=now+100;
                }
                if(stage<2 || depth<ascentMinimum || !Rising(d)) { p.ascending=0; continue; }
                p.ascending+=.4f;
                if(p.ascending<1.6f || now<p.nextRiseRoll || now+Mathf.Min(7,school.predatorInterval*.25f)<nextHunt || dive.phase!=Hunt.Away) continue;
                p.nextRiseRoll=now+32;
                if(hearing.NextDouble()>=ascentChance*school.LunarHuntFactor) continue;
                BeginAscent(pair.Key,d);
            }
        }

        bool BeginAscent(int id,Diver d)
        {
            var eye=d.Motor.View;
            Vector3 origin=eye.position+Vector3.down*10-d.Body.forward*1.5f;
            if(Seafloor.Height(origin)>origin.y-2 || school.Obstructed(eye,origin-eye.position)) return false;
            riseAxis=eye.position;
            trackingSince=Time.time;
            lostAscent=0;
            wounds=0;
            dive.target=id;
            dive.phase=Hunt.Rise;
            dive.hunter=Hunter.Ray;
            dive.anglerHit=false;
            dive.shark=origin;
            dive.direction=(eye.position-origin).normalized;
            return true;
        }

        void FollowAscent(float dt)
        {
            float age=Time.time-trackingSince;
            if(!peers.TryGetValue(dive.target,out var p) || !Diving(p.Diver) || Protected(p.Diver) ||
                p.Diver.Vitals.DepthMeters<3 || age>12 || Boats.DivingBell.Sheltered(p.Diver.Motor.View.position))
            { Retreat(Vector3.down); return; }
            var d=p.Diver;
            var eye=d.Motor.View;
            Vector3 delta=eye.position-dive.shark;
            lostAscent=Rising(d) ? 0 : lostAscent+dt;
            if(lostAscent>.8f || Vector3.ProjectOnPlane(eye.position-riseAxis,Vector3.up).sqrMagnitude>16 ||
                delta.y<=0 || delta.sqrMagnitude>20*20 || school.Obstructed(eye,-delta))
            { Retreat(Vector3.down); return; }
            float gap=Mathf.Lerp(10,1.25f,Mathf.SmoothStep(0,1,age/7));
            var goal=eye.position-Vector3.up*gap;
            dive.direction=Vector3.Slerp(dive.direction,delta.normalized,dt*4);
            dive.shark=Vector3.MoveTowards(dive.shark,goal,dt*(Mathf.Max(0,d.Motor.Velocity.y)+2.5f));
            if(age<6 || lostAscent>0 || delta.sqrMagnitude>2.25f) return;
            d.Health.ApplyDamage(Mathf.Round(d.Health.MaximumHealth*ascentDamage));
            Retreat(Vector3.down+d.Body.right);
        }

        void ShowRay(DiveState state,float clock,Vector3 eye)
        {
            riser ??= new AbyssFigure(transform,OceanSign.Ray,1);
            var root=riser.root;
            root.gameObject.SetActive(true);
            var point=school.Replica && renderedWorld?.dive?.hunter==Hunter.Ray ? predatorPoint : state.shark;
            var facing=Quaternion.LookRotation(state.direction.sqrMagnitude>.01f ? state.direction : Vector3.up,Vector3.right);
            root.SetPositionAndRotation(Boats.DivingBell.Outside(point,PredatorReach(Hunter.Ray))-facing*Vector3.forward*1.15f,previousHunt==Hunt.Away ? facing :
                Quaternion.Slerp(root.rotation,facing,1-Mathf.Exp(-6*Time.deltaTime)));
            float range=Vector3.Distance(point,eye);
            visibility=Mathf.MoveTowards(visibility,1,Time.deltaTime);
            riser.Draw(clock,visibility*Mathf.InverseLerp(22,12,range),1);
            if(state.phase==Hunt.Rise && IsPrey(state) && Time.time>pulseAt)
            {
                DiveAudio.Play("Undertone",.42f);
                pulseAt=Time.time+Mathf.Lerp(.86f,2.5f,range/10);
            }
        }
    }
}
