using UnityEngine;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        internal Transform Cuff=>left?.forearm;
        internal static readonly Vector3 CuffPoint=new(.003f,-.114f,-.079f);
        float offerUntil,brushUntil,offering,brushing;
        Transform brushTarget;
        internal void OfferCuff()=>offerUntil=Time.time+.12f;
        internal void Brush(Transform target)
        {
            brushTarget=target;
            brushUntil=Time.time+.12f;
        }
        void BrushPose(Vector3 eye,Quaternion sight,bool blocked)
        {
            bool ready=!blocked && movement.IsSwimming && !movement.InGuardianAttack && !equipped;
            float step=Time.deltaTime*6.8f;
            offering=Mathf.MoveTowards(offering,ready && offerUntil>Time.time?1:0,step);
            brushing=Mathf.MoveTowards(brushing,ready && brushUntil>Time.time?1:0,step);
            if(!ready)return;
            if(offering>.001f)
            {
                var position=eye+sight*new Vector3(.014f,-.214f,.46f);
                Reach(left,position,sight*Quaternion.Euler(-72,51,7),offering,.31f);
            }
            if(brushing>.001f && brushTarget)
            {
                float slide=Mathf.Sin(13*Time.time);
                Reach(right,brushTarget.position+sight*new Vector3(slide*.028f,.016f,-.009f),
                    sight*Quaternion.Euler(-78,-23+13*slide,-14),brushing,.69f);
            }
        }
    }
}
