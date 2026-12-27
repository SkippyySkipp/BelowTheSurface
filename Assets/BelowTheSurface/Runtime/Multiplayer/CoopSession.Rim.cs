using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Both impressions run through ObserveOcean. One active cue, no parallel timers
        // firing on top of an alarm, a visitor, a Meridian line or another apparition.
        float rimAt=-1,secondContact,flicker,echoAt,echoEnd;
        int rimCount;
        Vector3 rimSide;
        bool Alone(Transform eye)
        {
            if(school.Replica)
            {
                if(Time.unscaledTime-lastWorldAt>.5f)return false;
                foreach(var d in avatars.Values)
                    if(d!=local && d?.Motor && (eye.position-d.Body.position).sqrMagnitude<22*22)return false;
            }
            else foreach(var who in peers.Values)
                if(who.Diver!=local && (eye.position-who.Diver.Body.position).sqrMagnitude<22*22)return false;
            return true;
        }
        void EndRim()
        {
            if(rimAt>=0)
            {
                rimAt=-1;
                nextSign=Mathf.Max(nextSign,Time.time+26);
                soundAfter=Mathf.Max(soundAfter,Time.time+15);
                quietUntil=Mathf.Max(quietUntil,Time.time+6);
            }
            DiveAudio.StillWater(0);
        }
        void StartRim(Transform eye,float now)
        {
            rimAt=now;
            rimCount=0;
            secondContact=Between(3.13f,3.64f);
            rimSide=(impressions.Next(2)==0?1:-1)*eye.right-eye.forward*.23f;
            nextKnock=now+Between(197,285);
        }
        bool ListenAtRim(Transform eye,bool eligible,float now)
        {
            if(!eligible || InCut || local.Vitals.OxygenNormalized<.41f || !Alone(eye))
            {
                if(rimAt>=0)EndRim();
                return false;
            }
            if(rimAt<0)return false;
            float t=now-rimAt;
            if(t<0 || t>6.7f){EndRim();return false;}
            float envelope=Mathf.SmoothStep(0,1,t/1.77f)*Mathf.SmoothStep(0,1,(6.7f-t)/2.05f);
            DiveAudio.StillWater(envelope);
            // Exactly two soft impacts. Never the two-short-one-long family signal.
            if(rimCount<2 && t>=(rimCount==0?2.26f:secondContact))
            {
                float expected=rimCount==0?2.26f:secondContact;
                if(t-expected<.3f)DiveAudio.Play("RimTap",rimCount==0?.44f:.29f,eye.position+rimSide*.41f);
                rimCount++;
            }
            if(t is >=2.26f and <5.21f && MeridianDialogue.Subtitles)
            {
                float side=Vector3.Dot(rimSide,eye.right);
                local.Profile.StrangeEcho=side>.36f?"Soft tapping   /   Right":side<-.36f?"Soft tapping   /   Left":
                    Vector3.Dot(rimSide,eye.forward)>0?"Soft tapping   /   Ahead":"Soft tapping   /   Behind";
            }
            return true;
        }
        internal static float ThinAir(float oxygen,float left)
        {
            if(!float.IsFinite(oxygen) || left<=0 || left>=2.45f || oxygen<=.045f)return 0;
            float strength=Mathf.InverseLerp(.285f,.082f,oxygen);
            return strength*Mathf.SmoothStep(0,1,left/.75f)*Mathf.SmoothStep(0,1,(2.45f-left)/.66f);
        }
        float Peripheral(Diver d,bool available,bool steady,float now,float dt)
        {
            float oxygen=d.Vitals.OxygenNormalized;
            bool safe=available && !steady && !Interrupted && !InCut && d.alarm==0 && !d.Health.Critical &&
                !d.Health.IsDead && !d.Motor.Struggling && !d.Motor.Pulling && !d.Motor.Carried && !d.Motor.Carrying &&
                !d.Motor.InGuardianAttack && !d.Profile.Learning && !d.Profile.Jammed && !d.Profile.OverLimit &&
                !d.Profile.PredatorNearby && !moonListening && !OceanRenderer.BloodMoon && !OceanRenderer.Gale &&
                apparition==null && landmark==null && rimAt<0 && !LocalTide.Active(TideClock);
            if(!safe || oxygen>=.285f || oxygen<=.045f)
            {
                echoEnd=0;
                flicker=Mathf.MoveTowards(flicker,0,dt*4);
                return flicker;
            }
            if(now>echoAt && now>soundAfter && now>quietUntil)
            {
                echoEnd=now+2.45f;
                echoAt=now+Between(18,28);
                soundAfter=now+5;
                nextSign=Mathf.Max(now+8,nextSign);
                DiveAudio.Play("RimTap",Mathf.Lerp(.04f,.13f,Mathf.InverseLerp(.285f,.082f,oxygen)),
                    d.Motor.View.position+d.Motor.View.right*.36f+d.Motor.View.up*.24f);
            }
            flicker=ThinAir(oxygen,echoEnd-now);
            return flicker;
        }
    }
}
