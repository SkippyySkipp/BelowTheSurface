using UnityEngine;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        Transform tillerGrip;
        internal void SetTiller(Transform lever)=>tillerGrip=lever;
        void RaftPose()
        {
            if(!movement.RaftSeat || !tillerGrip || equipped || occluded)return;
            var knob=tillerGrip.TransformPoint(.375f,.489f,.895f);
            Reach(right,knob,tillerGrip.rotation*Quaternion.Euler(-93,4,-32),1,.82f);
        }
        float spratUntil,pitchAge;
        internal void PitchSprat(float age){spratUntil=Time.time+.097f;pitchAge=age;}
        void TossPose(bool busy)
        {
            if(busy || spratUntil<=Time.time || pitchAge>.34f)return;
            float push=Mathf.SmoothStep(0,1,Mathf.Clamp01(pitchAge*7));
            float draw=1-Mathf.SmoothStep(0,1,(pitchAge-.12f)/.22f);
            var hand=view.TransformPoint(.204f-push*.118f,-.313f+push*.24f,.461f+push*.171f);
            Reach(right,hand,view.rotation*Quaternion.Euler(-76-push*21,-26,53),draw,.36f-.28f*push);
        }
        int playSign;
        float handUntil,handBeat,throwLift;

        internal void PairPort(Transform fitting,bool air)
        {
            if(!harness)return;
            var mount=chestCenter+(air?new Vector3(.136f,.012f,.155f):new Vector3(-.173f,-.246f,.086f));
            fitting.SetPositionAndRotation(harness.TransformPoint(mount),harness.rotation*
                (air?Quaternion.Euler(10,29,0):Quaternion.Euler(21,-44,0)));
        }
        internal void HandGame(int choice,float beat)
        {
            if(choice is <1 or >3)return;
            playSign=choice;handBeat=beat;handUntil=Time.time+.1f;
        }
        bool ShowThrow(Vector3 eye,Quaternion sight,bool blocked)
        {
            bool live=!blocked && !equipped && handUntil>Time.time && !movement.IsSwimming;
            throwLift=Mathf.MoveTowards(throwLift,live?1:0,Time.deltaTime*6.6f);
            if(blocked || equipped || throwLift<=.001f)return false;
            float reveal=Mathf.SmoothStep(0,1,(handBeat-.82f)/.19f);
            float windup=(1-reveal)*Mathf.Sin(19*handBeat);
            var offset=new Vector3(.181f,-.248f+.078f*windup,.468f+.083f*reveal);
            var wrist=Quaternion.Euler(-73-17*windup,-13,playSign==2?-65*reveal:-9*reveal);
            Reach(right,eye+sight*offset,sight*wrist,throwLift,playSign==2?1-reveal:1);
            return playSign==3 && reveal>.5f && live;
        }
    }
}
