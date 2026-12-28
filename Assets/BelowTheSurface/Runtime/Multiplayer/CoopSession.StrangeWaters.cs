using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // This school is a private visual sight, like the survey gear. The
        // capsule's actual trajectory determines whether it joins the shoal.
        Transform surveyHabitat,releaseGear,shoalRing;
        readonly Transform[] scoutFish=new Transform[4];
        int surveyRule,releasePlan;
        void ShowFieldTransect(CurrentStudy route,long ms)
        {
            int law=route.Rule;
            if(surveyHabitat && surveyRule!=law)
            {
                RemoveWatchPart(surveyHabitat);surveyHabitat=null;
            }
            if(law==0)return;
            if(!surveyHabitat)
            {
                surveyRule=law;
                surveyHabitat=NewPart("Drift reading",driftRoom,Vector3.zero);
                releaseGear=FoundryPart(law==1?"DraftKeel":law==2?"BuntingShade":"MatchbookBell",surveyHabitat,Vector3.zero);
                shoalRing=FoundryPart("ChorusRipple",surveyHabitat,Vector3.zero);
                TintStudy(shoalRing,40);
                for(int i=0;i<scoutFish.Length;i++)
                {
                    var fish=scoutFish[i]=PelagicBody.Create(51+law,surveyHabitat).transform;
                    fish.localScale=Vector3.one*FishSchool.ModelScale(i==0?.59f:.37f);
                }
            }
            var target=route.Rendezvous;
            float beat=TideClock*2.4f;
            shoalRing.position=target-Vector3.up*.81f;
            shoalRing.localScale=Vector3.one*(.81f+.068f*Mathf.Sin(beat));
            bool away=route.inTransit>0;
            float age=away?(ms-route.inTransit)*.001f:-1;
            float change=Mathf.SmoothStep(0,1,age-CurrentStudy.TripTime(route.trigger));
            releaseGear.gameObject.SetActive(away);
            if(away)
            {
                releaseGear.position=package.position-Vector3.up*(law==2?.98f:.34f);
                releaseGear.rotation=Quaternion.Euler(law==3?47*Mathf.Sin(2*Mathf.PI*change):0,0,0);
                releaseGear.localScale=Vector3.one*(law==1?1.28f:law==2?.15f+.67f*change:6.7f);
            }
            // A miss leaves the fish circling the sight. On a hit they rise
            // with the keel, gather under the sail or turn with the tide.
            float join=age>=12 && route.MetSchool?Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,17,age)):0;
            var focus=package.position-Vector3.up*(law==2?.92f:.64f);
            focus.y=Mathf.Max(target.y-3.1f,focus.y);
            var centre=Vector3.Lerp(target-Vector3.up*2.26f,focus,join);
            float spread=law==2?1-.59f*join:1;
            float turn=law==3?180*change:0;
            for(int i=0;i<scoutFish.Length;i++)
            {
                var f=scoutFish[i];
                f.position=centre+new Vector3((i-1.5f)*.48f*spread,.17f*Mathf.Sin(beat+i),.43f*Mathf.Cos(beat*.61f+i));
                f.rotation=Quaternion.Euler(-12*Mathf.Cos(beat+i),turn+19*Mathf.Sin(beat+i),4*Mathf.Sin(beat));
            }
        }

        // No world colliders or catchable stock. A guest uses their own instruments.
        static Vector3 StudyPoint(DivePlot plot,OffingBook book,bool watching,long now)
        {
            var foot=OffingBook.FieldBase(plot);
            return watching?book.Shoal(foot,book.Progress(plot,now)):book.Instrument(foot,0);
        }
        string LawPrompt((int owner,int index) key,DivePlot plot,bool pressed)
        {
            var h=OwnBerth?.book;
            if(h?.offing is not {ActiveLaw:>0} book || h.bottle?.active==true ||
                local.Vitals.OxygenNormalized<=.32f || (local.Body.position-plot.bed).sqrMagnitude>20*20)return null;
            bool watch=book.Studying(plot);
            long now=FulmarLine.Clock;
            var target=StudyPoint(plot,book,watch,now);
            var eye=local.Motor.View;
            var delta=eye.position-target;
            if(!Aimed(eye,target,2.9f,.917f) || school.Obstructed(eye,-delta*.88f))return null;
            if(watch && (book.Progress(plot,now)<.99f || !book.Steady(delta,local.Motor.Velocity.magnitude)))
                return book.StudyHint+"   ·   Float still, 1–3 m away";
            if(pressed)PlotCommand(key.index,plot,27,watch?1:0,key.owner,book.revision.ToString());
            return $"[{local.Interaction.InteractKey}] "+(watch?"Study the school":book.GearHint);
        }
        void LawOrder(int id,Peer peer,DivePlot plot,CoopInput input)
        {
            var diver=peer.Diver;
            if(!CanVisit(diver) || diver.Vitals.OxygenNormalized<=.32f || input.specimen is <0 or >1 ||
                !int.TryParse(input.identity,out int revision))return;
            var h=diver.Profile.Harbor;
            if(h.offing is not {ActiveLaw:>0} book || h.bottle?.active==true || book.revision!=revision)return;
            bool watch=input.specimen==1;
            long now=FulmarLine.Clock;
            var target=StudyPoint(plot,book,watch,now);
            var eye=diver.Motor.View;
            var delta=eye.position-target;
            if(!Aimed(eye,target,2.9f,.917f) || school.Obstructed(eye,-delta*.88f) ||
                !book.SampleLaw(plot,input.aquarium,watch,delta,diver.Motor.Velocity.magnitude,now))return;
            diver.Profile.SaveHarbor();nextHarbor=0;
            Tell(id,watch?$"{book.SeaName}   ·   Field studies {HarborLog.Bits(book.lawStudies)}/9":book.StudyHint);
        }

        sealed partial class CoveView
        {
            Transform experiment,apparatus,studyRing;
            Transform[] fieldFish;
            int fieldRule;
            internal void ShowLaw(DivePlot plot,OffingBook log,float distance,float time)
            {
                int law=log?.ActiveLaw??0;
                if(experiment && law!=fieldRule)
                {
                    RemoveWatchPart(experiment);experiment=null;
                }
                if(law==0 || distance>47*47)
                {
                    if(experiment)experiment.gameObject.SetActive(false);
                    return;
                }
                if(!experiment)
                {
                    fieldRule=law;
                    experiment=NewPart("Field study",root,Vector3.zero);
                    experiment.position=OffingBook.FieldBase(plot);
                    var crib=FoundryPart("BuntingCrib",experiment,Vector3.zero);
                    crib.localScale=Vector3.one*.43f;
                    apparatus=FoundryPart(law==1?"DraftKeel":law==2?"BuntingShade":"MatchbookBell",experiment,Vector3.zero);
                    studyRing=FoundryPart("ChorusRipple",experiment,Vector3.zero);
                    TintStudy(studyRing,40);
                    fieldFish=new Transform[3];
                    for(int j=0;j<3;j++)
                    {
                        var fish=fieldFish[j]=PelagicBody.Create(52+plot.seed%3,experiment).transform;
                        fish.localScale=Vector3.one*FishSchool.ModelScale(j==0?.45f:.29f);
                    }
                }
                experiment.gameObject.SetActive(true);
                bool scanning=log.Studying(plot);
                float phase=log.Progress(plot,FulmarLine.Clock);
                float beat=time*2.43f;
                apparatus.localPosition=law==2?Vector3.zero:log.Instrument(Vector3.zero,phase);
                apparatus.localRotation=Quaternion.Euler(law==3?26*Mathf.Sin(phase*20)*(1-phase):0,
                    180+(law==1?phase*142:0),0);
                apparatus.localScale=law==2?new Vector3(.37f+.63f*phase,.89f,.32f+.68f*phase):Vector3.one*(law==1?1.65f:8.5f);
                var shoal=log.Shoal(Vector3.zero,phase);
                for(int j=0;j<3;j++)
                {
                    var fish=fieldFish[j];
                    float left=j==1?-1:j==2?1:0;
                    fish.localPosition=shoal+new Vector3(left*.4f+.082f*Mathf.Sin(beat+j),
                        .085f*Mathf.Cos(beat+j)+.14f*left,.22f*Mathf.Abs(left));
                    fish.localRotation=Quaternion.Euler(0,(law==3?90+phase*180:90)+18*Mathf.Sin(beat+j),4*Mathf.Cos(beat));
                }
                studyRing.localPosition=(scanning?shoal:log.Instrument(Vector3.zero,0))-Vector3.up*.23f;
                studyRing.localScale=Vector3.one*(.52f+.061f*Mathf.Sin(beat));
            }
        }
    }
}
