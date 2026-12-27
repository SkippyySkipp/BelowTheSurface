using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        sealed class Windwatch
        {
            internal readonly Transform stand,needle,cups;
            float spin;
            internal Windwatch(Transform parent,HousePlan plan,int stage,bool server)
            {
                var at=plan.tier==1?new Vector3(-3.63f,.108f,-10.53f):new Vector3(-4.37f,plan.floor,-7.11f);
                stand=NewPart("Windwatch",parent,at);
                stand.localRotation=Quaternion.Euler(0,-61,0);
                float height=stage>0?2.22f:.48f;
                Block(stand,Vector3.up*height*.5f,new Vector3(.57f,height,.57f));
                if(server)return;
                FoundryPart("WindwatchBase",stand,Vector3.zero);
                if(stage<1)return;
                FoundryPart("WindwatchPole",stand,Vector3.zero);
                if(stage<2)return;
                FoundryPart("WindwatchClock",stand,new Vector3(0,1.337f,-.211f));
                needle=FoundryPart("WindwatchHand",stand,new Vector3(0,1.337f,-.292f));
                cups=FoundryPart("WindwatchCups",stand,Vector3.up*2.187f);
                Read(Time.time);
            }
            float previous;
            internal void Read(float now)
            {
                var sea=OceanRenderer.Active;
                if(!cups || !sea)return;
                var bulletin=sea.Report;
                spin=Mathf.Repeat(spin+Mathf.Clamp(now-previous,0,.25f)*(84+346*OceanRenderer.Storm+18*Mathf.Sin(now)),360);
                cups.localRotation=Quaternion.Euler(0,spin,0);
                needle.localRotation=Quaternion.AngleAxis(Mathf.Lerp(-129,129,bulletin.pressure),Vector3.forward)*Quaternion.Euler(0,180,0);
                previous=now;
            }
        }
    }
}
