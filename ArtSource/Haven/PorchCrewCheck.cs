#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

public partial class HousingCheck
{
    IEnumerator PorchStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated porch fixture only");
        Move(new Vector3(3.75f,.19f,-2.98f));
        book.poolStage=book.stationStage=2;
        book.pet=1;
        book.hermit="Coral";
        var fish=new FishCatch(species[0],.61f,9){gale=true,stormTint=3,exhibitId=++book.serial};
        book.tank.Add(new Exhibit(species[0].ItemId,fish){aquarium=1,outdoors=true});
        b.tankRevision++;
        Call(session,"BuildHome",b);
        Call(session,"OpenChapter",0,0);
        Set(session,"listingGroup",6);
        Call(session,"FillLedger");
        yield return null;
        var field=(TextField)Get(session,"petName");
        Check(field?.name=="companion-name","companion name editor mounted");
        if(field?.panel!=null)
        {
            field.Focus();
            yield return null;
            field.value="MK draft";
            Check((bool)Call(session,"ProtectPetEntry",false),"typing protects the ledger from shortcuts");
            Call(session,"ProtectPetEntry",true);
            Check(field.value=="Coral" && book.hermit=="Coral" && (bool)Get(session,"ledgerOpen"),
                "escape discards the draft without leaving the ledger");
            yield return null;
            field=(TextField)Get(session,"petName");
            field.Focus();
            field.value="Mika";
            Set(m,"orderAt",0f);
            using(var evt=KeyDownEvent.GetPooled(new Event{type=EventType.KeyDown,keyCode=KeyCode.Return}))
            {
                evt.target=field;
                field.SendEvent(evt);
            }
            Check(book.hermit=="Mika","return sends the name through the normal order");
        }
        Call(session,"CloseLedger");
        var homes=(IDictionary)Get(session,"homesArt");
        Transform previous=null;
        for(int tier=1;tier<=4;tier++)
        {
            book.house=tier;
            book.Arrange();
            Call(session,"BuildHome",b);
            PorchRestoration(homes,tier);
            var home=homes[1];
            var props=(Transform)Get(home,"props");
            var basin=props.Find("Breakwater tidepool");
            var pet=(Transform)Get(Get(home,"shelter"),"pet");
            var blocks=basin.GetComponents<BoxCollider>();
            Check(((HousePlan)Get(home,"plan")).tier==tier && basin && blocks.Length==7 &&
                (!previous || !previous.gameObject.activeInHierarchy) && pet && pet.GetComponentsInChildren<Collider>().Length==0,
                "garden and nonblocking companion replaced at tier "+tier);
            previous=basin;
            var plan=book.Plan;
            bool clear=true;
            foreach(var box in blocks)
            {
                var lower=box.center-Vector3.up*box.size.y*.5f;
                var xy=basin.localPosition+Vector3.Scale(lower,basin.localScale);
                if(Mathf.Abs(xy.y-(tier==1?.108f:plan.floor))>.001f)clear=false;
                var volume=new Bounds(xy+Vector3.up*box.size.y*.5f,Vector3.Scale(box.size,basin.localScale)-Vector3.one*.01f);
                if(plan.blocks!=null)foreach(var obstacle in plan.blocks)
                    if(volume.Intersects(new Bounds(obstacle.Centre,obstacle.Size)))clear=false;
                foreach(var tank in plan.tanks)if(volume.Intersects(tank.Bounds))clear=false;
                if(new Bounds(box.center,box.size).Contains(new Vector3(1.35f,.3f,.81f)))clear=false;
            }
            var specimen=book.tank[0];
            Check(clear && specimen.outdoors && specimen.fish.gale && specimen.fish.specimenId==fish.specimenId &&
                specimen.fish.Appearance==fish.Appearance,"edge clearance and original weather history "+tier);
        }
        CheckPorchWeather();
        PorchKeeper();
    }

    void PorchRestoration(IDictionary homes,int tier)
    {
        // Begin a fresh damage scenario for this particular floor plan.
        var fish=book.tank[0];
        fish.outdoors=false;
        book.poolStage=book.stationStage=0;
        Move(new Vector3(0,book.Plan.floor,-2.9f));
        void Stage(int n)
        {
            Call(session,"BuildHome",b);
            var home=homes[1];
            var props=(Transform)Get(home,"props");
            var water=props.Find("Breakwater tidepool");
            var weather=Get(home,"weather");
            var stand=(Transform)Get(weather,"stand");
            bool Asset(Transform holder,string name)=>holder.Cast<Transform>().Any(t=>t.name.Contains(name));
            Check(book.poolStage==n && book.stationStage==n &&
                Asset(water,n==0?"TidepoolDebris":"TidepoolFrame") &&
                Asset(water,"TidepoolReeds")==(n==2) && (water.Find("Garden ripples")!=null)==(n==2) &&
                Asset(stand,"WindwatchPole")==(n!=0) && (Get(weather,"needle")!=null)==(n==2) &&
                (Get(weather,"cups")!=null)==(n==2),"both construction sites tier "+tier+" stage "+n);
        }
        Stage(0);
        for(int stage=0;stage<2;stage++)
        {
            for(int project=1;project<=2;project++)
            {
                var part=new RecoveredPart{part=1,grade=87,ticket=++book.haulSerial};
                book.haul.Insert(0,part);
                void Work(int ticket)
                {
                    Set(m,"orderAt",0f);
                    Call(session,"HarborOrder",1,peer,new CoopInput{slot=63,specimen=project,aquarium=stage,revision=ticket});
                }
                Work(part.ticket-1);
                Set(p,"writingSale",true);
                try{Work(part.ticket);}
                finally{Set(p,"writingSale",false);}
                bool safe=book.haul.Count>0 && book.haul[0]==part && (project==1?book.poolStage:book.stationStage)==stage;
                Work(part.ticket);Work(part.ticket);
                Check(safe && !book.haul.Contains(part) && (project==1?book.poolStage:book.stationStage)==stage+1,
                    "one exact material per saved stage "+tier+"/"+project+"/"+stage);
            }
            Stage(stage+1);
        }
        Set(m,"orderAt",0f);
        Call(session,"HarborOrder",1,peer,new CoopInput{slot=64,specimen=fish.fish.exhibitId,aquarium=1,
            revision=b.tankRevision,identity=fish.fish.specimenId});
        Call(session,"BuildHome",b);
    }

    void PorchKeeper()
    {
        var players=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        if(players.Contains(2) || cards.Contains(2))throw new InvalidOperationException("Expected an empty guest seat");
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        var diver=Call(session,"SpawnDiver",1,true);
        var profile=(FishingProfile)Get(diver,"<Profile>k__BackingField");
        var guest=profile.GetComponent<BoatTestPlayer>();
        var guestJob=Get(visitor,"Harbor");
        var guestCard=(CoopSession.Berth)Get(guestJob,"card");
        var connection=Get(session,"socket");
        try
        {
            profile.Load("porch-guest-"+Guid.NewGuid().ToString("N"));
            profile.AtHarbor=true;
            Set(visitor,"Id",2);Set(visitor,"Seat",1);Set(visitor,"Diver",diver);
            Set(guestJob,"arrived",true);
            guestCard.id=2;guestCard.dock=1;guestCard.book=profile.Harbor;
            players.Add(2,visitor);cards.Add(2,guestCard);
            Set(session,"socket",new PorchReceipts());
            var cc=guest.GetComponent<CharacterController>();
            cc.enabled=false;
            guest.transform.position=motor.transform.position+Vector3.right;
            cc.enabled=true;
            guest.SetNetworkState(false,true,0);
            void Request(int who,object sender,CoopInput command)
            {
                Set(Get(sender,"Harbor"),"orderAt",0f);
                Call(session,"HarborOrder",who,sender,command);
            }
            void Rejoin()
            {
                string key=(string)Get(p,"saveKey");
                p.Load(key.Substring(key.LastIndexOf(".profile.",StringComparison.Ordinal)+9));
                b.book=book;
                p.AtHarbor=true;
                Move(new Vector3(0,book.Plan.floor,-2.9f));
            }
            var left=new Exhibit(species[0].ItemId,new FishCatch(species[0],.48f,9)){aquarium=1};
            var right=new Exhibit(species[0].ItemId,new FishCatch(species[0],.52f,9)){aquarium=1};
            book.tank.Add(left);book.tank.Add(right);book.Arrange();
            book.Lab.habitat=0;
            var pair=new CoopInput{slot=30,specimen=left.fish.exhibitId,aquarium=right.fish.exhibitId,revision=book.Lab.revision};
            Request(1,peer,pair);Request(1,peer,pair);
            Check(book.Lab.Broods.Count==1,"one saved nursery pair");
            if(book.Lab.Broods.Count!=1)return;
            var bed=book.Lab.Broods[0];
            var child=bed.fry.fish.specimenId;
            bed.seconds=0;p.SaveHarbor();
            var claim=new CoopInput{slot=31,specimen=0,revision=book.Lab.revision};
            Rejoin();
            Request(2,visitor,claim);
            Request(2,peer,claim);
            players[1]=visitor;
            try{Request(1,peer,claim);}
            finally{players[1]=peer;}
            Check(book.Lab.Broods.Count==1 && book.kept.Count==0 && profile.Harbor.kept.Count==0,
                "visitor, wrong seat and expired keeper cannot take the hatch");
            Set(p,"writingSale",true);
            try{Request(1,peer,claim);}
            finally{Set(p,"writingSale",false);}
            Check(book.kept.Count==0 && book.Lab.Broods.Count==1,"busy save preserved the original hatch");
            Rejoin();
            Check(book.Lab.Broods.Count==1 && book.Lab.Broods[0].Matches(book) &&
                book.Lab.Broods[0].fry.fish.specimenId==child,"same parents and hatch restored on reconnect");
            Request(1,peer,claim);Request(1,peer,claim);
            Rejoin();Request(1,peer,claim);Request(2,visitor,claim);
            Check(book.Lab.Broods.Count==0 && book.Lab.hatched==1 && book.kept.Count==1 &&
                book.kept[0].fish.specimenId==child && profile.Harbor.kept.Count==0 &&
                book.tank.Count(x=>x.fish.parent)==2,"one persisted hatch after second reconnect and stale requests");
        }
        finally
        {
            Set(session,"socket",connection);
            players.Remove(2);cards.Remove(2);
            guest.gameObject.SetActive(false);
            Destroy(guest.gameObject);
        }
    }

    sealed class PorchReceipts:IDiveChannel
    {
        public bool Connected=>true;
        public bool Finished=>false;
        public string Error=>null;
        public bool Read(out string message){message=null;return false;}
        public void Send(string message){}
        public void Dispose(){}
    }

    void CheckPorchWeather()
    {
        var sea=OceanRenderer.Active;
        var climate=sea.ClimateOverrides;
        var offset=sea.SolarOffset;
        var frozen=sea.SolarFrozen;
        var start=sea.WeatherStart;
        var front=sea.Front;
        var ice=sea.packIce;
        try
        {
            Call(session,"ApplyWeather",14);
            int clear=sea.StationStamp;
            Call(session,"ApplyWeather",6);
            Check(sea.StationStamp!=clear && sea.Climate.mist>.99f,"fog invalidates an open station immediately");
            int fog=sea.StationStamp;
            Call(session,"ApplyWeather",11);
            Check(sea.StationStamp!=fog && sea.Climate.winter==1 && sea.NextSeason().Contains("held"),"winter override and held calendar");
            sea.FreezeSun(true);
            Call(session,"ApplyWeather",12);
            Check(sea.StationClock=="00:00 held" && sea.Climate.Red,"station time uses the overridden midnight");
            Call(session,"ApplyWeather",2);
            Check(sea.Report.title==sea.StormTitle && sea.Report.underWay && sea.Report.untilClear>0,
                "storm clock advances independently of the sun");
            int prior=sea.StationStamp;
            sea.packIce=new Vector3(4,14,2);
            Check(sea.StationStamp!=prior && sea.IceBulletin.StartsWith("Pack ice"),"new ice reported from replicated footprint");
            Call(session,"ApplyWeather",14);
            Check(sea.ClimateOverrides==0 && !sea.Report.underWay && sea.Report.title=="Calm","natural schedule resumes");
        }
        finally
        {
            sea.ClimateOverrides=climate;sea.SolarOffset=offset;sea.SolarFrozen=frozen;
            sea.WeatherStart=start;sea.Front=front;sea.packIce=ice;
        }
    }
}
#endif
