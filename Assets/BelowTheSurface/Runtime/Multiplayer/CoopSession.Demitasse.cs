using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        int nameWheel;
        string DenReading(Transform eye)
        {
            foreach(var key in seenPlots)
            {
                if(!berths.TryGetValue(key.Item1,out var host) || host.book?.Cove(key.Item2) is not {HasCup:true} plot ||
                    (eye.position-plot.Pivot).sqrMagnitude>31*31 || key.Item1!=MyBerth && !plot.Named)continue;
                if(!plot.emptyWater)return "Quiet water   ·   Leave 26 m around the cup";
                if(!plot.tenant)return "Waiting for a guest   ·   "+SignalBearing(eye,plot.Den);
                if(plot.Named || plot.observed==0)return (plot.Named?plot.Caption:"A new tenant")+"   ·   "+SignalBearing(eye,plot.Den);
                return "Name the shelter   ·   "+SignalBearing(eye,plot.Post);
            }
            return null;
        }

        sealed partial class CoveView
        {
            Transform cup,baby;
            readonly Transform[] arms=new Transform[8],eyes=new Transform[2];
            float confidence;
            int bank;
            void MakeDen()
            {
                cup=NewPart("Galley cup",root,Vector3.zero);
                FoundryPart("DemitasseCup",cup,Vector3.zero);
                baby=NewPart("Porcelain octopus",cup,Vector3.zero);
                FoundryPart("DemitasseHead",baby,Vector3.zero);
                for(int i=0;i<2;i++)
                {
                    eyes[i]=NewPart("Pupil",baby,new Vector3(i==0?-.051f:.051f,.048f,-.096f));
                    FoundryPart("DemitasseEye",eyes[i],Vector3.zero);
                }
                for(int i=0;i<8;i++)
                {
                    arms[i]=NewPart("Arm "+(i+1),baby,Vector3.down*.039f);
                    FoundryPart("DemitasseArm",arms[i],Vector3.zero);
                }
            }
            internal void ShowDen(DivePlot plot,Vector3 eye,float clock)
            {
                if(!plot.HasCup || (eye-anchor).sqrMagnitude>44*44)
                {
                    if(cup && cup.gameObject.activeSelf)cup.gameObject.SetActive(false);
                    return;
                }
                if(!cup)MakeDen();
                if(bank!=plot.cup)
                {
                    bank=plot.cup;
                    cup.position=plot.Den;
                    confidence=0;
                }
                if(!cup.gameObject.activeSelf)cup.gameObject.SetActive(true);
                Vector3 delta=eye-cup.position;
                bool awake=plot.tenant && delta.sqrMagnitude<16*16;
                if(baby.gameObject.activeSelf!=awake)baby.gameObject.SetActive(awake);
                if(!awake){if(playground)playground.gameObject.SetActive(false);return;}
                float wanted=delta.sqrMagnitude<1.36f*1.36f?0:1;
                confidence=Mathf.MoveTowards(confidence,wanted,Time.deltaTime*(wanted>0?.76f:5.31f));
                float extent=Mathf.SmoothStep(0,1,confidence);
                float phase=clock*2.21f+plot.seed%37;
                float pulse=Mathf.Sin(phase)*extent;
                float yaw=Mathf.Clamp(Mathf.DeltaAngle(0,Mathf.Atan2(-delta.x,-delta.z)*Mathf.Rad2Deg),-44,44);
                baby.localPosition=Vector3.up*(.118f+.218f*extent+.006f*pulse);
                baby.localRotation=Quaternion.Slerp(baby.localRotation,Quaternion.Euler(3*pulse,yaw,4*pulse),Time.deltaTime*3.5f);
                baby.localScale=new Vector3(1-.034f*pulse,1+.029f*pulse,1-.03f*pulse);
                for(int i=0;i<8;i++)
                {
                    float t=phase+i*1.154f;
                    arms[i].localRotation=Quaternion.Euler(Mathf.Lerp(16,-3+3.8f*Mathf.Sin(t),extent),
                        i*45+5*Mathf.Sin(t*.68f),9*Mathf.Sin(t*.85f));
                    arms[i].localScale=new Vector3(1,.36f+.64f*extent,.48f+extent*(.555f+.041f*Mathf.Sin(t)));
                }
                Puzzles(plot,clock);
                for(int i=0;i<2;i++)eyes[i].localRotation=Quaternion.Euler(
                    Mathf.Clamp(delta.y*13,-15,22)+3*Mathf.Sin(phase+i),yaw*.41f+Mathf.Sin(phase*.7f+i)*5,0);
            }
        }
    }
}
