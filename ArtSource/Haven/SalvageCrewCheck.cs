#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

// -vault -salvageStudy in the disposable fixture only.
public partial class HousingCheck
{
    // A successful guest draw always sends a private receipt, even during
    // this synchronous local simulation. Do not open a network transport.
    sealed class SalvageReceipt : IDiveChannel
    {
        public int sent;
        public bool Connected=>true;
        public bool Finished=>false;
        public string Error=>null;
        public bool Read(out string message){message=null;return false;}
        public void Send(string message){if(!string.IsNullOrEmpty(message))sent++;}
        public void Dispose(){}
    }

    IEnumerator SalvageStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated salvage fixture only");
        var sea=OceanRenderer.Active;
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Call(session,"ShowPlots",false);
        for(int i=0;i<6;i++)yield return null;
        Call(session,"SurveyPetrel",sea);
        Call(session,"UpdateTideVault");
        var v=book.petrel;
        Check(v?.survey?.HasHeat==true && v.gannet?.revision>0,"live spring and mine");
        if(v?.survey?.HasHeat!=true || v.gannet==null)yield break;
        p.GuideRequest(FishingProfile.Lesson.Skip);
        p.EquipSuit(p.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
        if(bag.SelectedIndex>=0)bag.ToggleSlot(bag.SelectedIndex);
        book.coil=book.returnComputer=true;
        CheckCoilAndSprings(sea);
        while(Time.time<1.25f)yield return null;

        var crew=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        if(crew.Contains(2)||cards.Contains(2))throw new InvalidOperationException("Spare QA seat required");
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        var diver=Call(session,"SpawnDiver",1,true);
        var other=(FishingProfile)Get(diver,"<Profile>k__BackingField");
        var guest=other.GetComponent<BoatTestPlayer>();
        try
        {
            other.Load("salvage-qa-"+Guid.NewGuid().ToString("N"));
            other.GuideRequest(FishingProfile.Lesson.Skip);
            other.EquipSuit(other.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
            other.AtHarbor=false;
            Set(visitor,"Diver",diver);Set(visitor,"Seat",1);Set(visitor,"Id",2);
            var harbour=Get(visitor,"Harbor");
            Set(harbour,"arrived",true);
            var card=(CoopSession.Berth)Get(harbour,"card");
            card.id=2;card.book=other.Harbor;
            crew.Add(2,visitor);cards.Add(2,card);
            CheckSpringSite(v);
            CheckCrewCache(v,visitor,guest);
            var connection=Get(session,"socket");
            try
            {
                Set(session,"socket",new SalvageReceipt());
                CheckSalvageRetry(v,visitor,other,guest);
                CheckScooter(v,visitor,other,guest);
                CheckVestTravel(v,visitor,other,guest);
            }
            finally{Set(session,"socket",connection);}
            CheckTwinExits(v,guest);
        }
        finally
        {
            cards.Remove(2);crew.Remove(2);
            guest.gameObject.SetActive(false);
            Destroy(guest.gameObject);
        }
    }

    void CheckCoilAndSprings(OceanRenderer sea)
    {
        var school=(FishSchool)Get(session,"school");
        var test=new GameObject("Coil receiver").transform;
        int saved=sea.FloorSeed;
        try
        {
            test.position=Vector3.up*330;
            test.rotation=Quaternion.Euler(0,112,0);
            var sample=new PetrelSurvey{marks=new Vector3[6],depleted=62};
            foreach(int sign in new[]{-1,1})
            {
                var at=test.TransformPoint(new Vector3(sign*6,0,16));
                sample.marks[0]=at-Vector3.up*.12f;
                var projected=CoopSession.CoilSource(test.position,at)-test.position;
                Check(sample.Signal(test,school,false,true,out _,2)<0 &&
                    sample.Signal(test,school,true,true,out var power,2)==0 && power>0 &&
                    projected.magnitude<2 && Vector3.Dot(projected.normalized,(at-test.position).normalized)>.999f &&
                    CoopSession.CoilBearing(test,at).EndsWith(sign<0?"left":"right"),"17 m directional pulse "+sign);
            }
            sample.depleted=63;
            Check(sample.Signal(test,school,true,true,out var silent,2)<0 && silent==0 &&
                Resources.Load<AudioClip>("DiveSounds/EchoBlip"),"installed detector clip and depleted silence");
            var sites=new HashSet<Vector3>();
            foreach(int seed in new[]{191,9175,-74113,974434,1011,-1499002291})
            {
                sea.FloorSeed=seed;
                var site=TideVault.Survey(sea,p.Boat.transform.position);
                if(site==null)continue;
                var field=PetrelSurvey.Plot(site);
                if(field?.HasHeat!=true)continue;
                sites.Add(field.spring);
                site.survey=JsonUtility.FromJson<PetrelSurvey>(JsonUtility.ToJson(field));
                var again=PetrelSurvey.Plot(site,1);
                Check(again?.HasHeat==true && again.spring==field.spring &&
                    again.marks.All(x=>(x-again.spring).sqrMagnitude>=20.25f) &&
                    field.Temperature(field.spring+Vector3.up*2)==3 &&
                    field.Temperature(field.spring+Vector3.right*1.7f)==2 &&
                    field.Temperature(field.spring+Vector3.right*3.6f)==1 &&
                    field.Temperature(field.spring+Vector3.right*3.9f)==0,"spring pass and heat bands "+seed);
            }
            Check(sites.Count>=3,"distinct springs over six shelf seeds "+sites.Count);
        }
        finally{sea.FloorSeed=saved;Destroy(test.gameObject);}
    }

    void SalvagePose(BoatTestPlayer who,Vector3 eye,Vector3 target,float oxygen=94)
    {
        var cc=who.GetComponent<CharacterController>();
        cc.enabled=false;who.transform.position+=eye-who.View.position;cc.enabled=true;
        who.SetNetworkState(true,false,0);
        who.View.LookAt(target);
        who.GetComponent<PlayerVitals>().ApplyNetworkState(oxygen,p.SeaLevel-eye.y);
        Physics.SyncTransforms();
    }

    void CheckSpringSite(TideVault v)
    {
        var field=v.survey;
        var spring=field.spring;
        var host=Get(peer,"Diver");
        int Band()=>(int)Call(session,"ThermalBand",host,field);
        SalvagePose(motor,spring+new Vector3(0,1.84f,-2.86f),spring+Vector3.up);
        Call(session,"UpdateSurvey",v,true);
        var view=Get(session,"surveyView");
        var root=(Transform)Get(view,"root");
        var plume=root.Find("Mineral bubbles");
        Check(plume && root.position==spring && (plume.localPosition-new Vector3(.112f,1.81f,-.007f)).magnitude<.02f &&
            Band()==1,"live spring plume and safe rim");
        var wall=new GameObject("Spring bulkhead").AddComponent<BoxCollider>();
        wall.size=new Vector3(1.25f,.9f,.09f);
        wall.transform.position=spring+new Vector3(0,2.12f,-.49f);
        Physics.SyncTransforms();
        var health=motor.GetComponent<PlayerHealth>();
        health.ApplyNetworkState(70);
        Call(session,"SpringBath",host,m,field);
        Check(Band()==0 && health.CurrentHealth==70,"bulkhead blocks warning and heat");
        wall.enabled=false;Destroy(wall.gameObject);
        Physics.SyncTransforms();
        for(int n=0;n<9;n++)Call(session,"SpringBath",host,m,field);
        Check(health.CurrentHealth==79,"six healing ticks per visit");
        string Reading()=>(string)Call(session,"VaultReading")??"";
        SalvagePose(motor,spring+new Vector3(0,2.41f,-1.73f),spring+Vector3.up);
        Call(session,"SpringBath",host,m,field);
        Check(Band()==2 && Reading().Contains("Hot core") && health.CurrentHealth==79,"visible warning before scald");
        SalvagePose(motor,spring+new Vector3(0,2.41f,-.97f),spring+Vector3.up);
        Call(session,"SpringBath",host,m,field);
        Check(Band()==3 && Reading().Contains("Scalding") && health.CurrentHealth==76,"scald in open core");
        var moved=JsonUtility.FromJson<PetrelSurvey>(JsonUtility.ToJson(field));
        moved.spring+=Vector3.right;
        Check(!(bool)Call(view,"Matches",moved),"moved spring invalidates old plume");
        VaultFrame("SalvageSpring",spring+new Vector3(.77f,1.68f,-3.75f),spring+Vector3.up*.98f,55);
    }

    void CheckCrewCache(TideVault v,object visitor,BoatTestPlayer guest)
    {
        var host=Get(peer,"Diver");
        Check(CoopSession.CacheSlope(0,.065f) && !CoopSession.CacheSlope(0,.067f) &&
            !CoopSession.CacheSlope(0,float.NaN),"bottle foot tilt bounds");
        var waterline=v.origin+TideVault.Center+Vector3.up*TideVault.Waterline;
        Check(!CoopSession.CacheEnvelope(waterline-Vector3.up*.22f) &&
            CoopSession.CacheEnvelope(waterline-Vector3.up*.65f),"valve near the air bell stays submerged");
        bool found=false;
        b.staging=true;
        for(int j=0;j<48 && !found;j++)
        {
            var pt=v.origin+new Vector3((j%6-3)*.78f,0,-8.1f-j/6);
            pt.y=Seafloor.Height(pt);
            SalvagePose(motor,pt+new Vector3(0,1.46f,-1.6f),pt);
            found=(bool)Call(session,"CacheFloor",host,Vector3.zero);
        }
        Check(found,"cache placement on level sand");
        if(!found)return;
        var channel=new SalvageReceipt();
        void Use(int id,int slot,int rev)
        {
            var who=id==1?peer:visitor;
            Set(who,"NextDiveAction",0f);
            var previous=Get(session,"socket");
            try
            {
                if(id==2)Set(session,"socket",channel);
                Call(session,"UseReserve",id,who,new CoopInput{slot=slot,revision=rev});
            }
            finally{if(id==2)Set(session,"socket",previous);}
        }
        Use(1,0,b.canRevision);
        Check(b.reserve==40 && motor.GetComponent<PlayerVitals>().Oxygen==54,"host transferred exactly forty");
        if(b.reserve!=40)return;
        var tap=b.container+Vector3.up*.397f;
        var line=new Vector3(0,.67f,-.74f).normalized;
        int ticket=b.canRevision;
        SalvagePose(guest,tap+line*2.45f,tap,13);
        Use(2,1,ticket);
        Check(b.reserve==40,"guest beyond valve reach");
        SalvagePose(guest,tap+line*2.34f,tap,13);
        var wall=new GameObject("Valve bulkhead").AddComponent<BoxCollider>();
        wall.size=new Vector3(1,.9f,.09f);wall.transform.position=tap+line;
        Physics.SyncTransforms();
        Use(2,1,ticket);
        Check(b.reserve==40,"guest through bulkhead refused");
        wall.enabled=false;Destroy(wall.gameObject);
        Physics.SyncTransforms();
        Use(2,1,ticket);Use(2,1,ticket);Use(1,1,ticket);
        Check(b.reserve==20 && guest.GetComponent<PlayerVitals>().Oxygen==33 &&
            channel.sent==1,"one receipt and withdrawal per shared revision");
        SalvagePose(motor,tap+new Vector3(.81f,1.4f,-.88f),tap,11);
        Use(1,1,b.canRevision);
        Check(b.reserve==0 && motor.GetComponent<PlayerVitals>().Oxygen==31,"last twenty delivered to owner");
    }

    void CheckSalvageRetry(TideVault v,object visitor,FishingProfile other,BoatTestPlayer guest)
    {
        var map=v.survey;
        var job=Get(visitor,"Harbor");
        var players=(IDictionary)Get(session,"peers");
        var rack=other.Harbor;
        rack.returnComputer=rack.coil=true;
        var inventory=other.GetComponent<PlayerInventory>();
        if(inventory.SelectedIndex>=0)inventory.ToggleSlot(inventory.SelectedIndex);
        void Aim(int i)
        {
            var spot=map.marks[i];
            SalvagePose(guest,spot+new Vector3(0,1.17f,-1.28f),spot);
        }
        void Dig(int index,int step)
        {
            Call(session,"SurveyWork",2,visitor,new CoopInput{slot=index,specimen=step,revision=map.pass});
            if(step==1)Set(job,"started",Time.time-1.65f);
        }
        Aim(0);Dig(0,1);
        Check((int)Get(job,"dig")==0,"guest begins marked recovery");
        players.Remove(2);
        try{Dig(0,2);}
        finally{players.Add(2,visitor);}
        Dig(0,2);
        Check(map.Live(0) && rack.haul.Count==0,"disconnect cancels the hold even after the seat returns");
        Dig(0,1);guest.Hooked=true;
        Call(session,"UpdateSurvey",v,true);
        guest.Hooked=false;Dig(0,2);
        Check(map.Live(0) && rack.haul.Count==0,"rescue interruption requires fresh hold");
        string ledger=JsonUtility.ToJson(rack.Service);
        int serial=rack.haulSerial,board=v.sound?.board??0,revision=v.sound?.revision??0;
        Set(other,"writingSale",true);
        try{Dig(0,1);Dig(0,2);}
        finally{Set(other,"writingSale",false);}
        Dig(0,2);
        Check(map.Live(0) && rack.haul.Count==0 && serial==rack.haulSerial && ledger==JsonUtility.ToJson(rack.Service) &&
            (v.sound?.board??0)==board && (v.sound?.revision??0)==revision,"busy profile returns part, ticket, ledger and shared board");
        int previous=book.haul.Count;
        Dig(0,1);Dig(0,2);Dig(0,2);
        Check(!map.Live(0) && rack.haul.Count==1 && rack.haulSerial==serial+1 &&
            book.haul.Count==previous,"new hold completes once on the guest rack");
        HarborLog ReadShelf(FishingProfile profile)
        {
            string key=(string)Get(profile,"saveKey");
            if(string.IsNullOrEmpty(key) || !PlayerPrefs.HasKey(key))return null;
            var data=JsonUtility.FromJson(PlayerPrefs.GetString(key),Get(profile,"data").GetType());
            return (HarborLog)Get(data,"harbor");
        }
        var guestSave=ReadShelf(other);
        var ownerSave=ReadShelf(p);
        Check(guestSave?.haul.Count==1 && guestSave.haul[0].ticket==serial+1 &&
            ownerSave?.petrel?.survey?.Live(0)==false && ownerSave.haul.Count==previous,
            "both sides of the new receipt survived a disk read");
        Aim(1);Dig(1,1);Dig(1,2);
        Check(!map.Live(1) && rack.haul.Count==2,"second recovery available for a vest");
    }

    void CheckScooter(TideVault v,object visitor,FishingProfile other,BoatTestPlayer guest)
    {
        var rack=other.Harbor;
        var job=Get(visitor,"Harbor");
        var card=(CoopSession.Berth)Get(job,"card");
        var inventory=other.GetComponent<PlayerInventory>();
        if(rack.haul.Count<2)return;
        other.UsePart(50,rack.haul[0].ticket);
        int slot=inventory.Slots.ToList().FindIndex(x=>!x.IsEmpty && x.Item.IsScooter);
        Check(slot>=0 && other.Expedition.scooter && rack.battery==90,"recovered part built a scooter");
        if(slot<0)return;
        if(slot!=1)inventory.SwapSlots(slot,1);
        inventory.ToggleSlot(1);
        var point=v.survey.marks[0]+new Vector3(0,2.75f,-1.28f);
        SalvagePose(guest,point,point+Vector3.forward);
        Set(job,"wakeAt",Time.time+100);
        void Tick()=>Call(session,"PropulsionFor",2,visitor);
        Tick();
        Check(guest.PoweredGrip && guest.AuxiliaryStroke(Vector3.forward,1,.1f).z>.2f,"crew powers the actual equipped scooter");
        Tick();
        Check(card.spinning && (float)Get(job,"chargeTime")>.09f,"crew propeller pose and debit start together");
        var wall=new GameObject("Guard crossbeam").AddComponent<BoxCollider>();
        wall.size=new Vector3(1,.45f,.1f);
        wall.transform.position=guest.View.position+new Vector3(0,-.274f,.79f);
        Physics.SyncTransforms();
        float charged=(float)Get(job,"chargeTime");
        var stroke=guest.AuxiliaryStroke(Vector3.forward,1,.1f);
        Tick();
        Check(stroke==Vector3.zero && guest.ScooterObstructed && !card.spinning &&
            (float)Get(job,"chargeTime")==charged,"blocked guard cuts thrust, wake and debit");
        wall.enabled=false;Destroy(wall.gameObject);Physics.SyncTransforms();
        guest.HasPanel=true;
        Tick();
        Check(!guest.PoweredGrip && !guest.ScooterObstructed,"carrying a panel releases the grip");
        guest.HasPanel=false;
        guest.SetNetworkState(false,true,0);
        Tick();
        Check(!guest.PoweredGrip && !card.spinning,"deck pose releases the grip");
        SalvagePose(guest,point,point+Vector3.forward);
        Tick();
        guest.PoweredStroke=0;
        var frame=new ClientAuthPlayerController.Frame{sequence=94,revision=guest.BoardingRevision,move=1.5f,
            flags=ClientAuthPlayerController.Swimming,yaw=90,point=guest.PhysicsPoint+Vector3.right*.19f};
        float Debit(Vector3 delta,Vector3 velocity=default)=>CoopSession.ThrustSeconds(frame,.1f,Vector3.forward,velocity,delta,Vector3.zero);
        Check(Mathf.Approximately(Debit(Vector3.right*.2f),.1f),"sprinting during 90 degree turn costs one frame");
        frame.yaw=0;
        Check(Debit(Vector3.back*.2f)==0 && Debit(Vector3.right*.2f)==0,"unpowered reverse and strafe");
        frame.velocity=Vector3.back*4;
        Check(Debit(Vector3.back*.16f,frame.velocity)>.09f,"thrust against backwards momentum costs charge");
        frame.velocity=Vector3.zero;
        frame.yaw=90;
        guest.Replica=true;
        try
        {
            Set(visitor,"LastMoveAt",Time.unscaledTime-.1f);
            Call(session,"AcceptOwnerPose",2,frame);
            float debit=guest.PoweredStroke;
            Call(session,"AcceptOwnerPose",2,frame);
            Check(debit>.07f && debit<.13f && guest.PoweredStroke==debit &&
                (int)Get(visitor,"Acknowledged")==94,"duplicate owner packet cannot debit twice");
            Tick();
            float metered=(float)Get(job,"chargeTime");
            Tick();
            Check(card.spinning && (float)Get(job,"chargeTime")==metered,"remote pose stays steady between frames without extra debit");
            guest.ScooterPoseUntil=Time.unscaledTime-.01f;
            Tick();
            Check(!card.spinning,"silent owner cannot leave the remote impeller running");
        }
        finally{guest.Replica=false;}
        if(v.sound is {revision:>0} sound && sound.derrick!=default)
        {
            var feet=sound.derrick+new Vector3(3.6f,-3.1f,-7.9f);
            frame.point=feet+new Vector3(0,.2f,.12f);
            frame.yaw=0;
            Check(OceanRenderer.Active.vault==v && FarSound.Climb(feet,Vector3.forward,.1f,out _) &&
                Debit(frame.point-feet)==0,"derrick ladder movement is unpowered");
        }
        guest.PoweredStroke=90;
        Tick();
        Check(rack.battery==0 && !guest.PoweredGrip && !card.spinning && (float)Get(job,"chargeTime")==0,
            "depletion restores ordinary speed with no carried debit");
        inventory.ToggleSlot(1);
    }

    void CheckVestTravel(TideVault v,object visitor,FishingProfile other,BoatTestPlayer guest)
    {
        var job=Get(visitor,"Harbor");
        var card=(CoopSession.Berth)Get(job,"card");
        var rack=other.Harbor;
        if(rack.haul.Count==0)return;
        other.UsePart(51,rack.haul[0].ticket);
        var point=v.survey.marks[0]+new Vector3(0,2.75f,-1.28f);
        SalvagePose(guest,point,point+Vector3.forward);
        void Tick()=>Call(session,"PropulsionFor",2,visitor);
        void Tab(int action)=>Call(session,"PullTab",2,visitor,new CoopInput{slot=action,revision=card.jacketRevision});
        void Fire()
        {
            Tab(1);
            if((float)Get(job,"pullingTab")>=0)Set(job,"pullingTab",Time.time-.82f);
            Tab(2);Tick();
        }
        var hull=new GameObject("Passing keel").AddComponent<BoxCollider>();
        var sea=OceanRenderer.Active;
        var ice=sea.packIce;
        try
        {
            hull.size=new Vector3(2,.17f,2);
            hull.transform.position=point+Vector3.up*.81f;
            Physics.SyncTransforms();
            Fire();
            Check(rack.cartridge && !card.lifting,"charge kept under a passing keel");
            hull.transform.position+=Vector3.right*6;Physics.SyncTransforms();
            guest.HasPanel=true;
            Fire();
            Check(rack.cartridge && !card.lifting,"cannot inflate around a panel");
            guest.HasPanel=false;
            Set(other,"writingSale",true);
            try{Fire();}
            finally{Set(other,"writingSale",false);}
            Check(rack.cartridge && !card.lifting,"failed cartridge debit does not begin lift");
            Fire();
            Check(!rack.cartridge && card.lifting && guest.LifeVest,"clear ascent consumes one cartridge");
            var cc=guest.GetComponent<CharacterController>();
            float radius=Mathf.Max(.3f,cc.radius-.015f);
            var top=guest.transform.TransformPoint(cc.center)+Vector3.up*(cc.height*.5f-radius-.025f);
            hull.size=new Vector3(.2f,.12f,1);
            hull.transform.position=top+new Vector3(radius+.26f,.64f,0);
            Physics.SyncTransforms();
            bool straight=guest.ClearAbove(1.2f);
            var rise=(Vector3)Call(guest,"DeviceStroke",Vector3.forward,0f,.1f,Vector3.right*(radius+.43f));
            Tick();
            Check(straight && rise==Vector3.zero && !card.lifting && !guest.LifeVest,
                "moving under the edge of a hull cuts lift and vents");
            hull.enabled=false;Physics.SyncTransforms();
            // Independent charge for a second, moving pack ice scenario.
            rack.cartridge=true;Fire();
            Check(card.lifting,"second ascent starts in clear water");
            sea.packIce=new Vector3(guest.View.position.x,14,guest.View.position.z-7);
            Tick();
            Check(!guest.LifeVest && !card.lifting && !rack.cartridge,"new ice overhead vents without a second debit");
        }
        finally
        {
            sea.packIce=ice;
            hull.enabled=false;
            Destroy(hull.gameObject);
        }
    }

    void CheckTwinExits(TideVault v,BoatTestPlayer guest)
    {
        var mine=v.gannet;
        var j=mine.crossing;
        var center=Vector3.up*2.32f;
        bool Navigate(BoatTestPlayer who,Vector3 target)
        {
            for(int tick=0;tick<380;tick++)
            {
                var delta=j+target-who.View.position;
                if(delta.sqrMagnitude<.35f)return true;
                float yaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                who.StepNetworkInput(Vector2.up,Mathf.Clamp(delta.y,-.35f,.35f),yaw,0,false,1f/30);
            }
            Debug.Log("Gannet blocked at "+(who.View.position-j)+" target "+target);
            return false;
        }
        Check(!GannetCut.Outside(new Vector3(-80,2,0)) && !GannetCut.Outside(new Vector3(0,5,-14)),"no remote or dry delivery");
        foreach(var start in new[]{GannetCut.Mouth,GannetCut.Out})
        {
            var end=start==GannetCut.Mouth?GannetCut.Out:GannetCut.Mouth;
            var gate=GannetCut.ExitPost(end);
            mine.stage=0;mine.revision++;
            SalvagePose(motor,j+start+Vector3.up*.5f,j+center);
            SalvagePose(guest,j+end+Vector3.up*.5f,j+center);
            Call(session,"UpdateMine",v);
            Physics.SyncTransforms();
            Check(Navigate(motor,center) && Navigate(motor,center+Vector3.right*7.4f) &&
                Navigate(guest,center) && Navigate(guest,GannetCut.ExitPost(start)),"two controllers swap entrances "+start);
            void Work(int slot)
            {
                Set(peer,"NextDiveAction",0f);
                Call(session,"WorkMine",1,peer,new CoopInput{slot=slot,revision=mine.revision});
            }
            SalvagePose(motor,j+new Vector3(.11f,1.72f,-.47f),mine.Find);
            Work(0);
            SalvagePose(motor,j+new Vector3(7.71f,1.93f,.34f),mine.Find);
            Work(1);
            int count=book.haul.Count;
            Check(b.carryingPump,"brake and pickup "+start);
            Check(Navigate(motor,center) && Navigate(motor,gate+Vector3.up*.5f),"loaded swim through lights "+end);
            Call(session,"UpdateMine",v);Call(session,"UpdateMine",v);
            Check(!b.carryingPump && mine.stage==3 && mine.deliveredLeft==(end==GannetCut.Out) &&
                book.haul.Count==count+1,"single credit at correct saddle "+end);
        }
    }
}
#endif
