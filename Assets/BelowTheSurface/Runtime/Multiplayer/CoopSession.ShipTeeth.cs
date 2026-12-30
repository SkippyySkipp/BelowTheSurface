using System.Collections.Generic;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // A seat number can be reused between two world ticks. Never join
        // opposite sides of the arch across a departure, chart or pilot swap.
        internal sealed class RingCrossings
        {
            readonly Dictionary<int,(object rider,PilotSketch sheet,int cut,int seed,Vector3 pos,float at)> last=new();
            internal void Clear()=>last.Clear();
            internal bool Sample(int seat,object rider,PilotSketch sheet,FarSound site,Vector3 point,bool aboard,float now)
            {
                if(!aboard || rider==null || sheet==null || site==null || sheet.world!=site.seed ||
                    sheet.heading is <1 or >2 || !float.IsFinite(point.sqrMagnitude) || !float.IsFinite(now))
                {last.Remove(seat);return false;}
                int cut=sheet.heading-1;
                bool valid=last.TryGetValue(seat,out var prev) && prev.rider==rider && prev.sheet==sheet &&
                    prev.seed==site.seed && prev.cut==cut && now>=prev.at && now-prev.at<=.61f;
                if(valid && sheet.Cross(site,cut,prev.pos,point,true)){last.Remove(seat);return true;}
                last[seat]=(rider,sheet,cut,site.seed,point,now);
                return false;
            }
        }
        readonly RingCrossings pilotCrossings=new();
        Transform lookout,strait;
        Vector3 archAt;
        float archCheck;
        int tracing,tiltStep,traceMark;
        bool Tracing=>tracing!=0;
        void ClearTeeth()
        {
            if(packet!=null)RemoveWatchPart(packet.root);
            packet=null;
            if(lookout)RemoveWatchPart(lookout);
            if(strait)RemoveWatchPart(strait);
            lookout=strait=null;archAt=default;
            pilotCrossings.Clear();tracing=0;
        }
        bool ObstructsPassage(Vector3 centre,Vector3 along)
        {
            for(int i=0;i<=LastBoat;i++)
            {
                var crew=CrewFor(i);
                if(crew?.boat==null)continue;
                // Reserve the whole launch lane, even with only a skiff in it.
                // The player can refit to the widest hull before returning here.
                if(FarSound.BlocksLane(centre,along,crew.launchX,LaunchSpacing*.5f) ||
                   FarSound.BlocksHull(centre,along,crew.boat,crew.hull.position,crew.hull.rotation))return true;
                if(crew.boat.PassagePoint is Vector3 passage &&
                   FarSound.BlocksHull(centre,along,crew.boat,passage,crew.passageHeading))return true;
            }
            return false;
        }
        void ShipTeeth(TideVault v,FarSound site)
        {
            if(!school.Replica)
            {
                // Older charts can already have a stack across the route. Only
                // re-site the rocks. The quay, sketch and earned crossings stay put.
                bool blocked=site.teeth!=default && ObstructsPassage(site.teeth,site.Sightline);
                if(blocked)site.teeth=default;
                if(site.teeth==default && (blocked || Time.time>=archCheck))
                {
                    archCheck=Time.time+51;
                    if(site.FindTeeth(v,OceanRenderer.Active,p=>SurfaceConflict(p,StackClearance),ObstructsPassage) || blocked)
                    {site.revision++;SaveCut();}
                }
            }
            if(site.teeth==default)
            {
                if(strait)ClearTeeth();
                pilotCrossings.Clear();
                return;
            }
            if(!school.Replica)AdvancePacket(site,PhaseOfFront());
            if(archAt!=site.teeth || Offing(site.teeth)>238*238)
            {
                if(strait)ClearTeeth();
                if(Offing(site.teeth)>238*238)return;
            }
            if(!strait)
            {
                if(!StartScenery(site.teeth,42))return;
                archAt=site.teeth;
                var rot=Quaternion.LookRotation(site.Sightline);
                strait=NewPart("Ship's Teeth",transform,Vector3.zero);
                strait.SetPositionAndRotation(site.teeth,rot);
                for(int i=0;i<3;i++)
                {
                    var mount=NewPart("Arch",strait,Vector3.right*((i-1)*FarSound.StackSpacing));
                    if(i==0)mount.localScale=new Vector3(1,.724f,1);
                    for(int flank=-1;flank<=1;flank+=2)
                    {
                        Block(mount,new Vector3(flank*FarSound.PillarOffset,.014f,0),FarSound.PillarSize);
                        Block(mount,new Vector3(flank*2.461f,-34.147f,0),new Vector3(3.747f,61.8f,4.923f));
                    }
                    Block(mount,Vector3.up*4.51f,new Vector3(5.743f,1.59f,2.147f));
                    if(!server)
                    {
                        FoundryPart("ParallaxNeedle",mount,Vector3.zero);
                        FoundryPart(i==1?"ParallaxFork":i==0?"ParallaxSpit":"ParallaxSpire",mount,Vector3.zero);
                    }
                }
                lookout=NewPart("Sight across the sound",transform,Vector3.zero);
                lookout.SetPositionAndRotation(site.Eyepiece,rot);
                Block(lookout,Vector3.down*.725f,new Vector3(.247f,1.58f,.205f));
                if(!server)FoundryPart("ParallaxRing",lookout,Vector3.zero);
            }
            UpdatePacket(site);
            if(Tracing && (local==null || local.Health.IsDead || local.Profile.AtHarbor || ledgerOpen || panel || stage!=null ||
                (local.Motor.View.position-site.Eyepiece).sqrMagnitude>17))tracing=0;
            if(school.Replica)return;
            foreach(var entry in peers)
            {
                var p=entry.Value;
                var d=p.Diver;
                var s=d.Profile.Harbor?.pilotBook;
                if(s is {custom:true,leftPier:false} && !d.Profile.AtHarbor && (d.Body.position-site.Eyepiece).sqrMagnitude>36)
                {
                    s.leftPier=true;s.revision++;d.Profile.SaveHarbor();nextHarbor=0;
                }
                bool aboard=d.Motor.Aboard && !d.Profile.AtHarbor && !d.Health.IsDead && p.Harbor.arrived;
                int cut=(s?.heading??0)-1;
                if(!pilotCrossings.Sample(entry.Key,d,s,site,d.Body.position,aboard,Time.time))continue;
                if(cut==0 && s.safe==0){d.Profile.Harbor.Pin(13);d.Profile.Harbor.quayRevision++;}
                s.revision++;d.Profile.SaveHarbor();nextHarbor=0;
                Tell(entry.Key,PilotSketch.Passes[cut]+" charted. "+(cut==0?"Two calls ahead. Ferry above, skate below.":"Two clear routes."));
            }
        }

        static bool CanSight(Diver d,FarSound site)=>site!=null && site.teeth!=default && d!=null &&
            !d.Health.IsDead && !d.Motor.IsSwimming && !d.Motor.Climbing && !d.Motor.Struggling &&
            !d.Motor.InGuardianAttack && !d.Profile.AtHarbor && !d.Vitals.HeadUnderwater && PilotSketch.OnRail(d.Motor.View.position,site);
        void SightOrder(int id,Peer p,CoopInput input,FarSound site)
        {
            var d=p.Diver;
            var h=d.Profile.Harbor;
            var s=h.Sketch;
            var eye=d.Motor.View;
            int n=input.specimen;
            if(site.teeth==default || d.Health.IsDead || h!=p.Harbor.card.book || input.revision!=s.revision ||
                Time.unscaledTime<p.NextDiveAction || input.slot!=20 && !CanSight(d,site))return;
            p.NextDiveAction=Time.unscaledTime+.29f;
            string note;
            if(input.slot==20)
            {
                h.Pin(h.passagePin==11?0:11);
                note=h.passagePin==11?"West pontoon   ·   Stillwater":"Pilot sketch stowed.";
            }
            else if(input.slot==21 && input.aquarium==0 && s.Record(site,n,eye.position,eye.forward))
            {
                note=PilotSketch.Passes[n]+" in sight. Sail through from the quay.";
                h.Pin(11);
            }
            else if(input.slot==22 && s.Copy(site,n,eye.position,eye.forward))
                note="Your lookout is on file. Walk away, then match the sketch.";
            else if(input.slot==23 && s.Recognise(site,eye.position,eye.forward,input.aquarium))
                note="View matched   ·   "+s.views+" memories.";
            else return;
            h.quayRevision++;s.revision++;d.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,note);
            if(d==local){d.Interaction.PlayDiveAction(false);DiveAudio.Play("Click",.4f);}
        }
        void Trace(int kind,int target)
        {
            if(ledgerOpen)CloseLedger();
            traceMark=target;
            tiltStep=kind==3?0:2;
            tracing=kind;
        }
        string SightPrompt(FarSound site,bool pressed)
        {
            if(!CanSight(local,site))return null;
            var eye=local.Motor.View;
            var s=OwnBerth.book.Sketch;
            if(!Tracing && !Aimed(eye,site.Eyepiece,2.99f,.88f))return null;
            string button=$"[{local.Interaction.InteractKey}] ";
            if(s.custom && !s.leftPier && !Tracing)return "Leave the ring by 6 m before retracing your view.";
            if(!Tracing)
            {
                if(pressed)Trace(s.custom?2:1,s.custom?s.landmark:(s.sailed&1)!=0?1:0);
                return button+"Look through the brass ring   ·   Step away to exit";
            }
            if(tiltStep!=0)
            {
                if(pressed)tiltStep--;
                return button+"Turn the tracing until level   ·   "+(tiltStep*12)+"°";
            }
            Vector3 target=site.Keyhole(traceMark);
            bool matching=tracing==2;
            var p=matching?site.Eyepiece+s.sketch:site.MarkEye(traceMark);
            Vector3 diff=p-eye.position;
            if(tracing!=3 && (diff.sqrMagnitude>.181f || !matching && PilotSketch.Through(site,eye.position,eye.forward)!=traceMark))
            {
                Vector3 across=Vector3.ProjectOnPlane(diff,Vector3.up);
                if(across.sqrMagnitude>.044f)return "Match the outline   ·   "+Bearing(eye,p);
                return "Aim at the "+(traceMark==0?"split mast":"right arch")+" opening";
            }
            if(Vector3.Dot(eye.forward,(target-eye.position).normalized)<.9983f)return "Centre the arch in your drawing.";
            if(pressed)
            {
                int op=tracing==3?22:matching?23:s.Known(traceMark)?22:21;
                PortCommand(op,traceMark,s.revision,tiltStep);
                tracing=0;
            }
            return button+(tracing==3?"Save this view":matching?"Match the memory":s.Known(traceMark)?"Sketch the lookout":"Chart "+PilotSketch.Passes[traceMark]);
        }
        void DrawTracing()
        {
            if(!Tracing || Wreck?.sound is not {revision:>0} site || !CanSight(local,site))return;
            var s=OwnBerth.book.Sketch;
            var lens=local.Motor.View.GetComponent<Camera>();
            if(!lens)return;
            var location=tracing==2?site.Eyepiece+s.sketch:tracing==3?lens.transform.position:site.MarkEye(traceMark);
            Quaternion bearing=Quaternion.Inverse(Quaternion.LookRotation(site.Keyhole(traceMark)-location));
            float scale=Screen.height*.5f/Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
            Vector2 middle=new Vector2(Screen.width,Screen.height)*.5f;
            var original=GUI.matrix;
            var color=GUI.color;
            Vector2 Pin(Vector3 p)
            {
                var d=bearing*(p-location);
                return middle+new Vector2(d.x,-d.y)*(scale/Mathf.Max(.4f,d.z));
            }
            void Ink(Vector2 a,Vector2 b,Color c,float width=2)
            {
                var save=GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg,a);
                GUI.color=c;
                GUI.DrawTexture(new Rect(a.x,a.y-width*.5f,Vector2.Distance(a,b)+1,width),Texture2D.whiteTexture);
                GUI.matrix=save;
            }
            try
            {
                GUIUtility.RotateAroundPivot(tiltStep*12,middle);
                var ochre=new Color(1,.78f,.29f,.81f);
                var mist=new Color(.86f,.98f,1,.77f);
                for(int i=0;i<3;i++)
                {
                    Vector2 Edge(float x,float h)=>Pin(site.Stack(i)+site.Beam*x+Vector3.up*(i==0?h*.724f:h));
                    for(int k=-1;k<=1;k+=2)
                    {
                        Ink(Edge(k*3.95f,0),Edge(k*3.61f,2.83f),mist);
                        Ink(Edge(k*3.61f,2.83f),Edge(k*1.93f,5.06f),mist);
                        Ink(Edge(k*1.93f,5.06f),Edge(0,5.24f),mist);
                        Ink(Edge(k*1.26f,.04f),Edge(k*1.31f,2.23f),ochre);
                        Ink(Edge(k*1.31f,2.23f),Edge(0,3.73f),ochre);
                        if(i==1)Ink(Edge(.3f,6.73f),Edge(.3f+k*.82f,8.46f-k),ochre,2.4f);
                    }
                    if(i==1)Ink(Edge(0,5.24f),Edge(.31f,6.8f),ochre);
                }
                Ink(middle-Vector2.up*6,middle+Vector2.up*6,mist,1);
                Ink(middle-Vector2.right*6,middle+Vector2.right*6,mist,1);
            }
            finally{GUI.matrix=original;GUI.color=color;}
        }
    }
}
