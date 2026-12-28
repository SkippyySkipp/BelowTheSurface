using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        float pollSurvey,checkSpring,compassAt,beepAt,heldSince,nextDig;
        int currentSignal=-1,holding=-1;
        float strength;
        string scanText;
        SurveyView surveyView;
        static bool SweepReady(Diver d)=>Diving(d) && !d.Motor.Struggling && !d.Motor.HaulingRam && !d.Motor.Carrying && !d.Motor.Carried &&
            !d.Motor.InGuardianAttack && !d.Profile.AtHarbor && !d.Profile.Jammed && !d.Profile.VacuumInHand &&
            !d.Profile.UsingVacuum && d.Inventory.SelectedSlot is not {IsEmpty:false};

        void SeedSurvey(TideVault v)
        {
            if(v.survey?.marks?.Length==PetrelSurvey.Count || Time.time<pollSurvey || !peers.TryGetValue(1,out var host))return;
            pollSurvey=Time.time+16;
            var area=PetrelSurvey.Plot(v);
            if(area==null)return;
            v.survey=area;
            host.Diver.Profile.SaveHarbor();
            nextHarbor=0;
        }

        static bool OnMark(Diver d,PetrelSurvey area,int i,FishSchool school)
        {
            if(area==null || !area.Live(i) || !d.Profile.Harbor.coil || !SweepReady(d))return false;
            var at=area.marks[i]+Vector3.up*.1f;
            var eye=d.Motor.View;
            return d.Profile.CanReach(at) && Aimed(eye,at,2.34f,.941f) && !school.Obstructed(eye,at-eye.position);
        }

        void SurveyWork(int id,Peer peer,CoopInput input)
        {
            var job=peer.Harbor;
            var v=Wreck;
            var area=v?.survey;
            if(input.specimen==0){job.dig=-1;return;}
            if(area==null || input.revision!=area.pass || !peers.TryGetValue(1,out var host) ||
                !OnMark(peer.Diver,area,input.slot,school))return;
            var h=peer.Diver.Profile.Harbor;
            if(h.haul.Count>=6){Tell(id,"Salvage rack full. Return home to sell or refit.",null);return;}
            if(input.specimen==1)
            {
                job.dig=input.slot;job.started=Time.time;job.surveyPass=area.pass;return;
            }
            if(input.specimen!=2 || job.dig!=input.slot || job.surveyPass!=area.pass ||
                Time.time-job.started<.87f+h.Service.ExtraDig(job.card.duty) || Time.time-job.started>3.2f)return;
            int i=job.dig;
            job.dig=-1;
            var part=new RecoveredPart{part=i%3,grade=h.Service.Finish(PetrelSurvey.Grade(v.seed,i,area.pass),job.card.duty),ticket=++h.haulSerial};
            area.depleted|=1<<i;
            h.haul.Add(part);
            host.Diver.Profile.SaveHarbor();
            ServiceCredit(peer.Diver,1,"Recovered "+part.Name);
            Tell(id,$"{part.Name}   ·   {part.grade}%   /   Rack {h.haul.Count} of 6",null);
            if(peer.Diver==local)peer.Diver.Interaction.PlayDiveAction(true);
            nextHarbor=0;
        }

        void SurveyInput(int i,int stage,int pass)
        {
            var input=new CoopInput{type="salvageSweep",slot=i,specimen=stage,revision=pass};
            if(school.Replica)Send(input);
            else if(peers.TryGetValue(1,out var host))SurveyWork(1,host,input);
        }

        void StopSweep()
        {
            if(holding<0)return;
            SurveyInput(holding,0,0);
            holding=-1;
        }

        string SweepPrompt(bool pressed)
        {
            var v=Wreck;
            var a=v?.survey;
            if(a==null || currentSignal<0 || OwnBerth?.book?.coil!=true ||
                !OnMark(local,a,currentSignal,school)){StopSweep();return null;}
            int mark=currentSignal;
            var h=OwnBerth.book;
            if(h.haul.Count>=6)return "Salvage rack full   ·   Return home";
            var key=local.Interaction.InteractKey;
            bool held=Keyboard.current!=null && Keyboard.current[key].isPressed && local.Motor.HasGameplayPointer;
            if(!held || holding!=mark)StopSweep();
            if(pressed && held && holding<0 && Time.time>=nextDig)
            {
                holding=mark;
                heldSince=Time.time;
                SurveyInput(mark,1,a.pass);
            }
            string name=PetrelSurvey.Names[mark%3];
            if(holding<0)return $"[Hold {key}]   Uncover {name}   ·   {PetrelSurvey.Grams[mark%3]*.001f:0.00} kg";
            float progress=(Time.time-heldSince)/(1.18f+h.Service.ExtraDig(OwnBerth.duty));
            if(progress<1)return $"Uncovering {name}   ·   {Mathf.RoundToInt(100*progress)}%";
            SurveyInput(mark,2,a.pass);
            nextDig=Time.time+.4f;
            holding=-1;
            return null;
        }

        void UpdateSurvey(TideVault v,bool near)
        {
            if(!school.Replica)SeedSurvey(v);
            var a=v.survey;
            if(a?.marks?.Length!=PetrelSurvey.Count)
            {
                currentSignal=holding=-1;scanText=null;
                if(local?.Visuals)local.Visuals.Sweep(false,0);
                return;
            }
            bool sample=Time.time>=checkSpring;
            if(sample)checkSpring=Time.time+.5f;
            if(near && surveyView==null && StartScenery(a.spring,13))surveyView=new SurveyView(transform,a.spring,a.heater);
            surveyView?.Update(a,server?null:local?.Motor.View,near);
            if(!school.Replica)
                foreach(var pair in peers)
                {
                    var d=pair.Value.Diver;
                    var job=pair.Value.Harbor;
                    if(job.dig>=0 && (Time.time-job.started>3.2f || a.pass!=job.surveyPass ||
                        !OnMark(d,a,job.dig,school)))job.dig=-1;
                    if(sample && a.heater)SpringBath(d,job,a);
                }
            if(server || local==null)return;
            var h=OwnBerth?.book;
            if(!near || h==null || !h.coil || !SweepReady(local) || local.Inventory.MenuOpen || local.Inventory.IsOpen ||
                !local.Interaction.enabled || !local.Motor.HasGameplayPointer || local.Motor.MenuOpen)
            {
                StopSweep();
                currentSignal=-1;
                scanText=null;
                strength=0;
            }
            else if(Time.time>=compassAt || !a.Live(currentSignal) && currentSignal>=0)
            {
                compassAt=Time.time+.075f;
                var eye=local.Motor.View;
                currentSignal=a.Signal(eye,school,h.longCoil,h.fineCoil || OwnBerth?.duty==4,out strength,h.Service.Reach(OwnBerth?.duty??0),h.Office.Equipped);
                if(currentSignal<0)scanText=a.depleted==PetrelSurvey.Full?"Petrel   ·   Survey complete":"Detector   ·   Sweep the seabed";
                else
                {
                    var at=a.marks[currentSignal];
                    if(beepAt<=Time.time)
                    {
                        beepAt=Time.time+Mathf.Lerp(.96f,.152f,strength);
                        DiveAudio.Play("EchoBlip",.079f+.177f*strength,at);
                    }
                    string source=h.fineCoil?PetrelSurvey.Names[currentSignal%3]:"Metal";
                    if(h.Office.Equipped)
                    {
                        int condition=h.Service.Finish(PetrelSurvey.Grade(v.seed,currentSignal,a.pass),OwnBerth.duty);
                        source+="   ·   "+condition+"% condition";
                    }
                    scanText=$"{source}   ·   {strength*100:0}%   {Bearing(eye,at)}";
                }
            }
            if(holding>=0 && (Keyboard.current==null || !Keyboard.current[local.Interaction.InteractKey].isPressed ||
                currentSignal!=holding || Time.time-heldSince>2))StopSweep();
            if(local.Visuals)local.Visuals.Sweep(scanText!=null,strength,h?.Office.Equipped==true);
            var crew=school.Replica?avatars:null;
            if(crew!=null)
            {
                foreach(var pair in crew)
                    if(pair.Value!=local && pair.Value.Visuals)
                    {
                        berths.TryGetValue(pair.Key,out var card);
                        pair.Value.Visuals.Sweep(near && card?.book?.coil==true && pair.Value.Motor.IsSwimming,
                            .22f,card?.book?.Office.Equipped==true);
                    }
            }
            else foreach(var pair in peers)
            {
                var d=pair.Value.Diver;
                if(d!=local && d.Visuals)d.Visuals.Sweep(near && d.Profile.Harbor.coil && SweepReady(d),.22f,d.Profile.Harbor.Office.Equipped);
            }
        }

        static int ThermalBand(Diver d,PetrelSurvey a)
        {
            if(a==null || !a.heater || !Diving(d) || d.Profile.AtHarbor || d.Profile.OverLimit ||
                Boats.DivingBell.Sheltered(d.Motor.View.position))return 0;
            var p=d.Motor.View.position-a.spring;
            if(p.y<-.13f || p.y>3.25f)return 0;
            float r=p.x*p.x+p.z*p.z;
            return r<2.25f?3:r<4?2:r<PetrelSurvey.SpringReach*PetrelSurvey.SpringReach?1:0;
        }
        void SpringBath(Diver d,Mooring job,PetrelSurvey a)
        {
            int band=ThermalBand(d,a);
            if(band==0)return;
            if(school.Obstructed(d.Motor.View,a.spring+Vector3.up*2.21f-d.Motor.View.position))return;
            if(band==3){d.Health.ApplyDamage(3);return;}
            if(band!=1 || d.Vitals.Oxygen<=0)return;
            var h=d.Profile.Harbor;
            long now=FulmarLine.Clock;
            bool resting=RestSeconds(h,now)>0;
            if(resting && (job.restVisit!=h.springVisit || job.restTicks>=6))return;
            if(!d.Health.RestoreHealth(1.5f))return;
            if(!resting)
            {
                // Reserve the whole visit on the first actual heal, once per window.
                // Rejoining can never refill the allowance mid-visit.
                job.restVisit=h.springVisit=now;
                job.restTicks=0;
                d.Profile.SaveHarbor();
            }
            job.restTicks++;
        }
        static int RestSeconds(HarborLog h,long now)
        {
            long start=h.springVisit;
            if(start<=0 || start>now || now-start>=45000)return 0;
            return (int)((45999-(now-start))/1000);
        }
    }
}
