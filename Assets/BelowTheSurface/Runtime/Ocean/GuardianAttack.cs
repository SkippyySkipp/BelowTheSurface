using UnityEngine;
using static UnityEngine.Mathf;

namespace BelowTheSurface.Ocean
{
    [CreateAssetMenu(menuName="Below the Surface/Guardian Attack")]
    public sealed class GuardianAttack : ScriptableObject
    {
        [Header("Acquisition (metres)")]
        [Min(1)] public float reach=6;
        [Range(.5f,1)] public float facing=.91f;
        [Min(.15f)] public float contact=.94f;
        [Tooltip("Seconds of the warning spent tracking before locking the strike direction.")]
        [Min(0)] public float tracking;
        [Min(0)] public float maxLead=3.6f;
        [Tooltip("Delay on a miss. Negative uses the full cooldown.")]
        public float missCooldown=-1;
        [Header("Animation events (seconds)")]
        [Min(.1f)] public float warning=1.5f, lunge=.43f, clasp=.23f, thrash=3, tumble=.94f, recovery=2.2f;
        [Header("Grip bone in sculpt space")]
        public Vector3 socket=new(0,-1,2.5f);
        [Range(0,1)] public float holdGape=.57f;
        [Range(0,1)] public float bodyFollow=.58f;
        [Min(.1f)] public float cycles=2.45f;
        public Vector3 sweep=new(1.08f,.38f,.32f);
        [Range(0,35)] public float roll=16;
        [Header("Release")]
        [Min(0)] public float impulse=10, lift=2, drag=2.4f, swimBlend=.65f;
        [Range(0,1)] public float damage=.5f;
        [Min(0)] public float protection=8, cooldown=15;
        [Header("Presentation")]
        public AudioClip call, catchSound, stress, impact;
        [Range(0,1)] public float volume=.75f, shake=.8f;

        internal const byte Patrol=0, Pursue=1, Telegraph=2, Recover=3, Lunge=4, Grab=5, Thrash=6, Throw=7, Detect=8;
        internal static GuardianAttack For(Legend kind) => Resources.Load<GuardianAttack>("GuardianAttacks/"+kind);
        internal static Quaternion Basis(Vector3 forward) => Quaternion.Euler(0,Atan2(forward.x,forward.z)*Rad2Deg,0);
        internal static float Ease(float t) => SmoothStep(0,1,Clamp01(t));
        internal static bool Captive(byte phase) => phase is Grab or Thrash or Throw;
        internal static bool Active(byte phase) => phase is Telegraph or Lunge or Grab or Thrash or Throw or Recover;
        internal float Beat(float t) => 2*PI*cycles*(t-.044f*Sin(2*PI*t));
        internal float Weight(float t) => Ease(t*7)*Ease((1-t)*7);
        internal Vector3 Swing(float t)
        {
            float a=Beat(t), w=Weight(t);
            // Load against the neck before the final forward cast.
            float cast=Ease((t-.82f)/.11f)-1.85f*Ease((t-.93f)/.07f);
            return Vector3.Scale(sweep,new Vector3(w*Sin(a),w*Sin(a*1.48f),w*.52f*(Cos(2*a)-1)-cast));
        }

        internal float GripRoll(float t) => roll*Weight(t)*Sin(Beat(t)-.47f);
        internal float Jaw(byte phase,float t) => phase switch {
            Telegraph => Lerp(.28f,.87f,Ease(t)), Lunge => Lerp(.87f,1,Ease(t*2)),
            Grab => Lerp(1,holdGape,Ease(t)), Thrash => holdGape+.044f*Sin(Beat(t))*Weight(t)
                +(1-holdGape)*Ease((t-.93f)/.07f),
            Throw => 1-Ease(t), Recover => .08f*(1-Ease(t)), _=>0
        };
    }
}
