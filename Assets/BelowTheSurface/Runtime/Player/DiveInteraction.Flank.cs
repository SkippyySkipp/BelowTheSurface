using UnityEngine;

namespace BelowTheSurface.Player
{
    public sealed partial class DiveInteraction
    {
        const string Precise="Clean fold";
        Vector3 sweepMark;
        float wasAiming;
        Material thread;
        LineRenderer catchArc;
        void NoteFlank(int target)
        {
            sweepMark=school.PositionAt(target);
            wasAiming=Time.time;
        }
        void Stitch()
        {
            if(!motor || motor.RemoteAvatar || motor.ServerControlled || !eye || !inventory.NetEquipped)return;
            if(!catchArc)
            {
                var path=new GameObject("Net path");
                path.transform.SetParent(transform,false);
                catchArc=path.AddComponent<LineRenderer>();
                catchArc.useWorldSpace=true;catchArc.positionCount=21;
                catchArc.startWidth=.051f;catchArc.endWidth=.017f;
                thread=new Material(Resources.Load<Shader>("Haven/PloverLight"));
                thread.SetColor("_Tint",new Color(.191f,1,.875f,1.69f));
                catchArc.sharedMaterial=thread;
            }
            var destination=Time.time-wasAiming<1.22f && (sweepMark-eye.position).sqrMagnitude<16?sweepMark:eye.position+1.62f*eye.forward;
            var start=eye.TransformPoint(new Vector3(.39f,-.31f,.471f));
            for(int i=0;i<21;i++)
            {
                float u=i*.05f;
                float curve=Mathf.Sin(u*Mathf.PI);
                var p=Vector3.Lerp(start,destination,u)+curve*(eye.right*(.209f-.438f*u)-eye.up*.17f);
                catchArc.SetPosition(i,p);
            }
            catchArc.enabled=true;
            CancelInvoke(nameof(FinishStitch));Invoke(nameof(FinishStitch),.47f);
            DiveAudio.Play("ReelSteel",.21f);
        }
        void FinishStitch(){if(catchArc)catchArc.enabled=false;}
    }
}
