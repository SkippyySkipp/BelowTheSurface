using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        bool WhaleFocus(Transform eye,DivePlot site,int op,int n,long ms)
        {
            var w=site.giants;
            if(w==null || n is <0 or >1)return false;
            var at=eye.position-site.bed;
            bool Framed(Vector3 point,float lo,float hi,float facing=.946f)
            {
                Vector3 ray=point-at;
                return ray.sqrMagnitude>lo*lo && Aimed(eye,site.bed+point,hi,facing)
                    && !school.Obstructed(eye,ray*.88f);
            }
            if(w.watch==2)
            {
                var mat=w.Bed(n,ms);
                return at.y>mat.y+.26f && (op==94?Framed(mat,1.49f,8.84f):op==95 && Framed(mat,.42f,2.79f,.923f));
            }
            if(w.watch!=1)return false;
            return op switch
            {
                91=>n==0 && at.y>w.Flukes.y+.86f && at.z<w.Flukes.z+.52f && Framed(w.Flukes,2.9f,10.1f),
                93=>at.x<w.Whale.x-1.46f && Framed(w.Aim(n,ms),.37f,2.82f,.964f),
                98=>n==0 && Framed(w.Whale,5.8f,13,.786f),
                99=>n==0 && at.x<w.Whale.x-2 && Framed(w.Passengers(ms),1.21f,6.17f),
                96=>Framed(w.Calf(ms),1.72f,n==1?4.38f:8.35f,.89f),
                _=>false
            };
        }
        void GiantOrder(int id,Peer peer,DivePlot site,CoopInput input)
        {
            var d=peer.Diver;
            if(!CanVisit(d) || input.rescueTarget!=id || d.Profile.Harbor.Cove(input.aquarium)!=site ||
                site.kind!=2 || site.sepia?.open==true)return;
            int op=input.slot,n=input.specimen,voyage=d.Profile.Expedition.voyages;
            long ms=FulmarLine.Clock;
            var w=site.Giants;
            if(op is 90 or 92 or 97)
            {
                if(FieldFocus(d,site)!=0)return;
            }
            else if(!WhaleFocus(d.Motor.View,site,op,n,ms))return;
            if(op==90)
            {
                if(site.run?.Current(ms)==true || !w.Open(n,site.seed,voyage,ms))return;
            }
            else if(!w.Act(op,n,voyage,ms))
            {
                if(op==92 && w.pending)Tell(id,"Check the pale nicks along the back edge of the tail.");
                return;
            }
            site.revision++;
            d.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,op switch
            {
                90 when n==1=>"Watch from above and behind the tail.",
                90=>"Photograph each shell before attaching a seed mat.",
                91=>"Match the chips at the reserve post.",
                92=>w.Animal+" and her calf   ·   "+FlukeBook.Reach[w.Channel],
                93=>"The flipper lifted. Swim back six metres and watch.",
                94=>"Shell survey recorded   ·   "+w.Garden(n),
                95=>"Coir secured. Check back after another voyage.",
                96 when n==0=>"Follow the calf toward the far end of the reserve.",
                96=>"Feeding ground found. Look for the silver school.",
                98=>w.spots==3?"She is rolling over. Look underneath.":"Relaxed again. Find the next colony.",
                99=>"Three little passengers. Your photograph is in the camera.",
                _=>"Watch ended. The field notes are safe."
            });
        }

        string GiantHint((int owner,int index) key,DivePlot site,bool pressed)
        {
            if(key.owner!=MyBerth || site.kind!=2 || site.giants is not {watch:>0} w)return null;
            var eye=local.Motor.View;
            long ms=FulmarLine.Clock;
            bool See(int op,int n=0)=>WhaleFocus(eye,site,op,n,ms);
            string Show(int op,int n,string text)
            {
                bool snap=op is 91 or 94 or 99;
                if(pressed)
                {
                    if(snap)
                    {
                        var image=Expose(eye.GetComponent<Camera>());
                        if(!image)return "Camera unavailable";
                        if(proof)Destroy(proof);
                        proof=image;
                        DiveAudio.Play("Click",.41f);
                    }
                    else if(op is 93 or 95)local.Interaction.PlayDiveAction(false);
                    PlotCommand(key.index,site,op,n);
                }
                return "["+local.Interaction.InteractKey+"] "+text+(snap?"   ·   M to keep":"");
            }
            if(w.watch==2)
            {
                for(int i=0;i<2;i++)
                {
                    int bit=1<<i;
                    bool planted=(w.mats&bit)!=0;
                    if((w.frames&(1<<(i+(planted?2+2*w.Age(i):0))))==0 && See(94,i))return Show(94,i,"Photograph   ·   "+(i==0?"Rill":"Drum"));
                    if((w.frames&bit)!=0 && !planted && See(95,i))return Show(95,i,"Secure seed mat");
                }
                return null;
            }
            if(w.waiting && See(98))
                return ms-w.brushed<=2300?"Give her a moment":Show(98,0,"Watch the flipper lower");
            if(!w.pending && (!w.Named || local.Profile.Expedition.voyages>w.trip) && See(91))
                return Show(91,0,"Photograph the flukes");
            if(!w.Named)return null;
            if(w.Leader && !w.feeding)
            {
                if(w.departed==0 && See(96))return Show(96,0,"Follow the calf");
                if(w.Passage(ms)>=1 && See(96,1))return Show(96,1,"Chart feeding ground");
            }
            if(w.rolled>0 && ms-w.rolled>3500 && (w.spots&4)==0 && See(99))return Show(99,0,"Photograph passengers");
            for(int i=0;i<2;i++)
                if((w.spots&(1<<i))==0 && See(93,i))
                    return w.waiting?"Swim back six metres and turn toward her":Show(93,i,"Brush the loose shell grit");
            return null;
        }
    }
}
