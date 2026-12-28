using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Ocean
{
    internal sealed partial class BottleRoute
    {
        // The existing 1P HC ABCD recipes are byte-for-byte unchanged. New leading
        // digits denote salvage or escort. Store the chosen law with the recipe,
        // so changing a captain's world never changes their favorite's solution.
        public int assignment,stop;
        internal static bool IsRising(int code)=>(code/10000&1)!=0;
        internal static int Layout(int code)=>10000000+code%10000000-(code/10000%10/2)*20000;
        internal static int Adapt(int code,int task,int law)
        {
            if(!Printable(code) || (uint)task>3 || (uint)law>3)return 0;
            // Keep 4xxxxxxx reserved. A kelp run keeps the same school as
            // the matching middle-deck escort, even on a different hull.
            return Layout(code)+(task==3?4:task)*10000000+(task==0?0:law*20000);
        }
        internal static int Swap(int code)=>Printable(code)?code+(IsRising(code)?-10000:10000):0;
        internal static string TaskName(int code)
        {
            string title=(code/10000000) switch{2=>"Lift case",3=>"Escort",5=>"Kelp crossing",_=>"Letter"};
            int law=code/10000%10/2;
            return law is >=1 and <=3?title+" · "+SidePass.Laws[law-1]:title;
        }

        internal bool Handling=>Ready && step==3 && assignment!=0 && stop is >=1 and <=3;
        internal bool Kelp=>assignment/10000000==5;
        internal bool Escort=>assignment/10000000==3 || Kelp;
        internal int Species=>Escort?52+Digit(route,3)%3:0;
        internal int SeaRule=>assignment/10000%10/2;
        internal float Direction=>(Digit(route,3)<3?1:-1)*(SeaRule==3?-1:1);
        internal string End=>Direction>0?"bow":"stern";
        internal string CargoHint=>Kelp?$"Kelp {stop} / 3   ·   "+(stop==3?"Release the school":"Turn the school"):
            Escort?
            (stop==1?"Meet the school on the middle deck":stop==2?"Guide past the centre hatch":"Lead out through the "+End)
            :stop==1?"Attach the bag in the bilge":stop==2?"Steady the "+(Direction>0?"right":"left")+" line in the hatch":"Release the case above the open roof";
        internal string Approach=>Kelp?KelpHint:Escort?
            "Lead toward the "+End+". Face the fish, still and 1–3 m ahead.":
            stop==1?"Reach down from above":stop==2?(Direction>0?"Pull from the right":"Pull from the left"):"Reach up from below";
        internal float Transit(long now)
        {
            if(stop<=1)return 1;
            float duration=Escort?(stop==2?2250:3870):SeaRule==1?1470:2660;
            return Mathf.SmoothStep(0,1,Mathf.Clamp01((now-lifted)/duration));
        }
        // Stamps also encode the height of each kelp opening. The diver
        // blocks the wrong exit instead of pulling fish through the hull.
        internal int Bank=>Digit(route,0)<3?1:-1;
        int Opening(int k)=>Digit(route,k)%3;
        float KelpHeight(int k)=>SeaRule switch
        {
            1=>2.87f+1.12f*k+.17f*Opening(k),
            2=>1.84f+.21f*Opening(k),
            _=>2.77f+1.13f*Opening(k)
        };
        internal Vector3 Guard
        {
            get
            {
                if(SeaRule==2)return Vector3.right*Bank;
                if(SeaRule==3)return Vector3.forward*(stop==2?Direction:-Direction);
                float depth=KelpHeight(stop)-KelpHeight(stop-1);
                return Mathf.Abs(depth)<.3f?Vector3.back*Direction:depth>0?Vector3.down:Vector3.up;
            }
        }
        string KelpHint=>Guard.y<0?"Hover below the ring to lift them":
            Guard.y>0?"Hover above the ring to turn them down":
            Guard.x!=0?"Stay level, just outside the kelp":
            Guard.z<0?"Block the south side of the school":"Block the north side of the school";
        Vector3 KelpGate(DivePlot plot,int k)
        {
            var local=new Vector3(Bank*(7.19f+.18f*Opening(k)),KelpHeight(k),Direction*(k-1)*3.49f);
            return plot.bed+local;
        }
        Vector3 CargoPoint(DivePlot plot,long now)
        {
            // The Plover's two interior decks have a clear 3.66 x 3.79 m
            // centre well. Rotate it with the wreck, including both listing poses.
            float t=Transit(now);
            float stage=stop-1+t;
            float phase=(float)(now%60000)*.001f;
            if(Kelp)
            {
                var position=Vector3.Lerp(KelpGate(plot,Mathf.Max(0,stop-2)),KelpGate(plot,stop-1),t);
                float sway=SeaRule==2?.053f:.31f;
                return position+new Vector3(sway*Mathf.Sin(phase*1.15f),.082f*Mathf.Cos(phase),0);
            }
            if(Escort)
            {
                float z=stage<2?Mathf.Lerp(-3.94f,0,stage-1):Mathf.Lerp(0,7.33f,stage-2);
                float shelter=SeaRule==2?.11f:.49f;
                float height=SeaRule==1?.61f:SeaRule==2?-.19f:.17f;
                return plot.Point(new Vector3(Mathf.Sin(phase*1.15f)*shelter,height+.1f*Mathf.Sin(phase),z*Direction));
            }
            float y=stage<2?Mathf.Lerp(-2.29f,.26f,stage-1):Mathf.Lerp(.26f,4.92f,stage-2);
            float width=SeaRule==2?.08f:SeaRule==3?.51f:.28f;
            return plot.Point(new Vector3(width*Mathf.Sin(phase*1.2f)*Direction,y,.19f*Mathf.Cos(phase)));
        }
        internal bool CanGuide(DivePlot plot,Vector3 eye,float speed,long now)
        {
            if(!Handling || !Plays(plot) || !plot.Station || !plot.Landed || Transit(now)<.98f)return false;
            var delta=eye-CargoPoint(plot,now);
            if(!(delta.sqrMagnitude<=2.93f*2.93f))return false;
            if(Kelp)return speed<=.85f && Vector3.Dot(delta,Guard)>.76f &&
                (SeaRule!=2 || Mathf.Abs(delta.y)<.45f);
            delta=Quaternion.Inverse(plot.Angle)*delta;
            if(Escort)return delta.z*Direction>1.05f && speed<=(SeaRule==2?1.1f:.82f);
            return stop switch{1=>delta.y>.34f,2=>delta.x*Direction>.42f,_=>delta.y<-.34f};
        }
        internal bool GuideCargo(DivePlot plot,Vector3 eye,float speed,long now)
        {
            if(!CanGuide(plot,eye,speed,now))return false;
            lifted=now;
            if(++stop==4)step=4;
            revision++;
            return true;
        }
    }
}
