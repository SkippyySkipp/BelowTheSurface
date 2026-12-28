#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// Uses the actual network disconnect routine and reef view in a disposable voyage.
public partial class HousingCheck
{
    IEnumerator CleanupStudy()
    {
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Call(session,"ShowPlots",false);
        for(int i=0;i<6;i++)yield return null;
        Call(session,"SurveyPetrel",OceanRenderer.Active);
        Call(session,"UpdateTideVault");
        var v=book.petrel;
        var reef=v?.reef;
        Check(reef is {revision:>0,landed:0},"cleanup starts on a fresh reef");
        if(reef==null || reef.revision<1)yield break;
        p.GuideRequest(FishingProfile.Lesson.Skip);
        p.EquipSuit(p.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
        if(bag.SelectedIndex>=0)bag.ToggleSlot(bag.SelectedIndex);
        Vector3 Target(int item)=>reef.Target(item,Time.time);
        void Approach(BoatTestPlayer body,int slot)
        {
            var point=Target(slot);
            SalvagePose(body,point+new Vector3(.13f,.78f,-1.55f),point);
            Call(session,"UpdateReef",v);
        }
        void Work(int id,object who,int item,int revision)
        {
            Set(who,"NextDiveAction",0f);
            Call(session,"WorkReef",id,who,new CoopInput{type="harp",slot=item,revision=revision});
        }
        Approach(motor,0);
        for(int i=0;i<8 && Get(session,"reefView")==null;i++)yield return null;
        Approach(motor,0);
        var earlier=Get(session,"reefView");
        Work(1,peer,0,reef.revision);
        Check(b.litter==1,"host holds an undelivered piece before a chart change");
        Call(session,"ReleaseTideVault");
        Check(b.litter==0 && (int)Call(session,"Gathered")==0 && reef.landed==0 &&
            !((Transform)Get(earlier,"root")).gameObject.activeSelf &&
            Get(Get(session,"school"),"harpGround")==null,"full chart unload clears wildlife and returns the carry");
        Call(session,"UpdateTideVault");
        for(int i=0;i<12 && Get(session,"reefView")==null;i++)yield return null;
        Approach(motor,0);
        var garden=Get(session,"reefView");
        Check(garden!=null && garden!=earlier && reef.landed==0,"reloaded chart has no donated cargo");
        var nets=(Transform[])Get(garden,"nets");
        var flask=(Transform)Get(garden,"bottle");
        Vector3 pot=Target(3);
        void Snapshot(string name)
        {
            Call(garden,"Refresh",reef,(int)Call(session,"Gathered"),Time.time,motor.View);
            VaultFrame(name,pot+new Vector3(-.84f,1.11f,-1.47f),pot+Vector3.up*.035f,57);
        }
        Snapshot("CleanupBefore");
        bool RoomForTrawl(Vector3 candidate)=>(bool)Call(session,"TrawlClear",candidate);
        var approach=reef.origin+new Vector3(.41f,2.13f,-9.97f);
        bool lane=true,offshore=false;
        for(int heading=-31;heading<=31;heading++)
        for(int distance=7;distance<=13;distance++)
        {
            var offset=Quaternion.Euler(0,heading,0)*Vector3.forward*distance;
            lane&=!RoomForTrawl(approach+offset);
            if(!offshore)offshore=RoomForTrawl(approach-offset-Vector3.forward*16);
        }
        Check(lane,"trawls avoid all 441 sampled bearings and ranges facing Harp");
        Check(offshore && !RoomForTrawl(pot) && !RoomForTrawl(v.origin+TideVault.Entry),
            "open water still admits rescues away from sites");
        if(v.gannet is {revision:>0} mine)Check(!RoomForTrawl(mine.crossing+Vector3.up*2),"no trawl in Gannet crossing");
        if(v.morrow is {revision:>0} cut)Check(!RoomForTrawl(cut.center+Vector3.up*3),"no trawl over Morrow");
        Check(!RoomForTrawl(new Vector3(float.NaN,0,0)),"invalid trawl position rejected");
        SalvagePose(motor,approach,reef.origin+Vector3.up);
        var lead=Get(peer,"Diver");
        var events=(OceanEvents)Get(session,"tides");
        var supplies=events.Find("jet");
        Check(supplies is {supplies:true,flow:>0} &&
            !(bool)Call(session,"BeginTide",supplies,lead,Time.time),"supply event waits for reef diver to return to open water");
        var sample=new OceanEvent{start=0,sites=new Vector3[1]};
        int accepted=0,rejected=0;
        bool sheltered=true;
        for(int course=0;course<18;course++)
        {
            sample.yaw=20*course;
            for(int radius=5;radius<=25;radius+=4)
            {
                var origin=sample.sites[0]=reef.origin+Vector3.up*2+sample.Course*radius;
                if((bool)Call(session,"OverDiveSite",origin,OceanEvent.DriftRadius)){rejected++;continue;}
                accepted++;
                for(int second=0;second<supplies.duration;second++)
                    if(reef.UnderReef(sample.Site(0,supplies,second),1.3f))sheltered=false;
            }
        }
        Check(accepted>0 && rejected>0 && sheltered,"drifting cargo clears reef along the full route");
        Approach(motor,0);

        var crew=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        if(crew.Contains(2)||cards.Contains(2))throw new InvalidOperationException("Spare QA seat required");
        object visitor=null;
        BoatTestPlayer guest=null;
        CoopSession.Berth card=null;
        void Join()
        {
            visitor=Activator.CreateInstance(peer.GetType(),true);
            var diver=Call(session,"SpawnDiver",1,true);
            var other=(FishingProfile)Get(diver,"<Profile>k__BackingField");
            guest=other.GetComponent<BoatTestPlayer>();
            other.Load("cleanup-qa-"+Guid.NewGuid().ToString("N"));
            other.GuideRequest(FishingProfile.Lesson.Skip);
            other.EquipSuit(other.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
            other.AtHarbor=false;
            Set(visitor,"Diver",diver);Set(visitor,"Seat",1);Set(visitor,"Id",2);
            var mooring=Get(visitor,"Harbor");
            Set(mooring,"arrived",true);
            card=(CoopSession.Berth)Get(mooring,"card");
            card.id=2;card.book=other.Harbor;
            crew.Add(2,visitor);cards[2]=card;
        }
        var connection=Get(session,"socket");
        try
        {
            Set(session,"socket",new SalvageReceipt());
            Join();
            Approach(guest,0);
            int initial=reef.revision;
            Work(2,visitor,0,initial);
            Work(1,peer,0,initial);
            Work(1,peer,0,reef.revision);
            Check(card.litter==1 && b.litter==0 && (int)Call(session,"Gathered")==1,"one carrier wins the snag");
            Check(JsonUtility.FromJson<CoopSession.Berth>(card.Snapshot(false)).litter==1,"crew sees carried net");
            Approach(guest,3);
            Check(!nets[0].gameObject.activeSelf && nets[1].gameObject.activeSelf,"only the carried net leaves its colony");
            int late=reef.revision;
            var gone=visitor;
            Set(session,"nextHarbor",Time.time+1);
            Call(session,"RemovePeer",2);
            Check(card.litter==0 && reef.revision==late+1 && reef.landed==0 &&
                (int)Call(session,"Gathered")==0 && (float)Get(session,"nextHarbor")==0,"disconnect returns reef piece immediately");
            Call(session,"RemovePeer",2);
            Check(reef.revision==late+1,"duplicate departure leaves chart stable");
            Approach(motor,0);
            Check(nets[0].gameObject.activeSelf,"returned net is visible again");
            Join();
            Approach(guest,0);
            Work(2,gone,0,reef.revision);
            Work(2,visitor,0,late);
            Check(card.litter==0 && reef.landed==0 && reef.revision==late+1,"old seat cannot recover the returned net");
            Work(2,visitor,0,reef.revision);
            Approach(motor,1);
            Work(1,peer,1,reef.revision);
            Check(card.litter==1 && b.litter==2 && (int)Call(session,"Gathered")==3,"two divers recover separate nets");
            Approach(guest,3);
            Work(2,visitor,3,late);
            Check(reef.landed==0 && card.litter==1,"stale delivery keeps the new carrier intact");
            Work(2,visitor,3,reef.revision);
            Check(reef.landed==1 && card.litter==0 && b.litter==2,"guest delivery keeps host cargo");
            int saved=reef.revision;
            Call(session,"RemovePeer",2);
            Check(reef.revision==saved && reef.landed==1 && b.litter==2,"delivered cargo survives departure");
            Approach(motor,3);
            Work(1,peer,3,reef.revision);
            Approach(motor,2);
            Work(1,peer,2,reef.revision);
            Approach(motor,3);
            Check(!flask.gameObject.activeSelf && b.litter==3,"drifting flask leaves the sea while carried");
            Work(1,peer,3,reef.revision);
            Work(1,peer,3,reef.revision);
            Check(reef.landed==7 && b.litter==0 && reef.revision==saved+3,"three distinct pieces delivered once");
            Snapshot("CleanupAfter");
            var original=new[]{nets[0].position,nets[1].position,flask.position};
            var record=JsonUtility.ToJson(reef);
            for(int mask=0;mask<8;mask++)
            {
                var restored=JsonUtility.FromJson<HarpReef>(record);
                restored.landed=mask;
                Call(garden,"Refresh",restored,0,Time.time,motor.View);
                bool Near(Transform item)=>(item.position-pot).sqrMagnitude<.9f;
                Check(Near(nets[0])==((mask&1)!=0) && Near(nets[1])==((mask&2)!=0) &&
                    Near(flask)==((mask&4)!=0) && nets[0].gameObject.activeSelf &&
                    nets[1].gameObject.activeSelf && flask.gameObject.activeSelf,"visible pot matches saved cargo "+mask);
            }
            Check(nets[0].position==original[0] && nets[1].position==original[1] && flask.position==original[2],
                "reconstructed pot matches the completed delivery");
        }
        finally
        {
            Set(session,"socket",connection);
            if(crew.Contains(2))Call(session,"RemovePeer",2);
            cards.Remove(2);
        }
        if(Environment.GetCommandLineArgs().Contains("-reefVoyage"))
        {
            var cycle=ReefVoyage(reef);
            while(cycle.MoveNext())yield return cycle.Current;
        }
    }

    // Keep the observation camera and its air supply steady. The ordinary host
    // update, hazards, fish, day, weather, spawning and colony clocks keep running.
    IEnumerator ReefVoyage(HarpReef reef)
    {
        var school=Get(session,"school");
        var swimmers=(IList)Get(school,"school");
        var garden=Get(session,"reefView");
        var beds=(Transform[])Get(garden,"beds");
        Vector3 point=reef.origin+new Vector3(0,1.42f,-3.12f);
        Vector3 lens=reef.origin+new Vector3(.41f,2.13f,-9.97f);
        float start=Time.realtimeSinceStartup;
        bool rumble=false,opened=false;
        int last=-1,fishMax=0,frames=0;
        float peak=0,finish=-1;
        int captureFrame=-1;
        bool clearSite=true;
        Check(Time.timeScale==1 && reef.tended==0 && reef.age<1,"natural reef starts without pruning or a fast clock");
        while(Time.realtimeSinceStartup-start<250)
        {
            SalvagePose(motor,lens,point);
            yield return null;
            frames++;
            // The first delta includes setup. The frame after a saved PNG includes
            // synchronous GPU readback and encoding. Report those costs separately.
            if(frames>1 && frames!=captureFrame+1)peak=Mathf.Max(peak,Time.unscaledDeltaTime);
            else Debug.Log($"HARP CAPTURE frame={frames} elapsed={Time.unscaledDeltaTime:F3}");
            if(Time.timeScale!=1)throw new InvalidOperationException("Changed voyage clock");
            int state=reef.Stage(0)*10+reef.Stage(1);
            if(state!=last)
            {
                Check(state>last,"natural reef stage advances "+state);
                captureFrame=frames;
                VaultFrame("HarpCycle"+state,lens,point,58);
                Debug.Log($"HARP CYCLE stage={state} frame={frames} age={reef.age:F2} wall={Time.realtimeSinceStartup-start:F2}");
                last=state;
            }
            if(frames%30==0)
            {
                var rescue=((CoopSession.DiveState)Get(session,"dive")).rescue;
                if(rescue!=null && reef.UnderReef(rescue.spot,4.5f))clearSite=false;
                int count=0;
                int index=(int)Get(school,"tideOffset");
                for(int i=20;i<24;i++)
                {
                    var fish=swimmers[index+i];
                    if((int)Get(fish,"tideSlot")<0 && ((Transform)Get(fish,"body")).gameObject.activeInHierarchy)count++;
                }
                fishMax=Mathf.Max(fishMax,count);
            }
            rumble|=reef.Warning;
            if(!opened && reef.fractured)
            {
                Check(rumble && reef.age>=HarpReef.Tremor,"natural reef tremor warns before fracture");
                opened=true;
            }
            if(reef.age>=160)
            {
                if(finish<0)finish=Time.realtimeSinceStartup;
                if(Time.realtimeSinceStartup-finish>=4)break;
            }
        }
        float wall=Time.realtimeSinceStartup-start;
        Check(reef.age==160 && opened && reef.tended==0 && last==33 && beds.All(b=>b.localScale.y>.98f),
            "natural reef reaches full growth in both beds");
        Check(wall>=158 && fishMax>=2,"natural reef supports returning fish at normal speed");
        Check(clearSite,"natural reef swim lane stays clear of trawls");
        Debug.Log($"HARP VOYAGE wall={wall:F2} frames={frames} peakFrame={peak*1000:F1}ms fishMax={fishMax}");
        VaultFrame("HarpRecovery",lens,point,58);
    }
}
#endif
