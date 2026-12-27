using UnityEngine;
using BelowTheSurface.Ocean;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Player
{
    public sealed partial class BoatTestPlayer
    {
        internal GuardianAttack BiteRig { get; private set; }
        internal GuardianPose BitePose { get; private set; }
        internal bool InGuardianAttack => BiteRig != null;
        float recoverStart, recoverSeconds;
        internal float SwimControl => recoverSeconds<=0 ? 1 : GuardianAttack.Ease((Time.time-recoverStart)/recoverSeconds);

        internal void ReactToGuardian(GuardianAttack rig,GuardianPose pose)
        {
            if (!InGuardianAttack)
            {
                movementVelocity=Vector3.zero;
                MovementAmount=verticalVelocity=0;
                jumpHeld=false;
                lastJumpPressedTime=float.NegativeInfinity;
            }
            BiteRig=rig;
            BitePose=pose;
        }

        internal void FreeFromGuardian(bool thrown)
        {
            if(!InGuardianAttack)return;
            recoverStart=Time.time;
            recoverSeconds=thrown ? BiteRig.swimBlend : 0;
            if(!RemoteAvatar && !ServerControlled)SnareRoll(0);
            BiteRig=null;
            BitePose=default;
            movementVelocity=Vector3.zero;
            verticalVelocity=0;
        }

        // Do not reparent the capsule or turn off collisions during a bite.
        // The ocean has logical rock and airlock boundaries beyond loaded physics tiles.
        internal static Vector3 LimitCast(Vector3 feet,Vector3 step,float water,float limit,float height)
        {
            step.y=Clamp(step.y,Min(0,water-limit+.12f-feet.y),Max(0,water-height-.3f-feet.y));
            return step;
        }

        internal bool SweepGuardian(Vector3 target, float seconds)
        {
            if(!controller || !controller.enabled || !controller.gameObject.activeInHierarchy || !pressure)return false;
            Vector3 start=transform.position;
            var motion=target-start;
            if(!float.IsFinite(motion.sqrMagnitude) || motion.sqrMagnitude>16)return false;
            int count=Max(1,CeilToInt(motion.magnitude/.18f));
            var step=motion/count;
            for(int i=0;i<count;i++)
            {
                var from=transform.position;
                var next=LimitCast(from,step,pressure.SeaLevel,pressure.DepthLimit,controller.height);
                next=Seafloor.SwimMotion(from,next,controller.height);
                next=Boats.DivingBell.Passage(from,next,CabinSeat);
                next=MermaidCourt.Passage(pressure,from,next);
                if(!float.IsFinite(next.sqrMagnitude) || next.sqrMagnitude>.24f*.24f ||
                    Boats.DivingBell.Sheltered(from+next+Vector3.up))break;
                controller.Move(LimitCast(from,next,pressure.SeaLevel,pressure.DepthLimit,controller.height));
            }
            movementVelocity=(transform.position-start)/Max(.001f,seconds);
            return (target-transform.position).sqrMagnitude<.085f*.085f;
        }
    }
}
