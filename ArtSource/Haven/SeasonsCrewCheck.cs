#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;

public partial class HousingCheck
{
    sealed class SeasonReceipts:IDiveChannel
    {
        public bool Connected=>true;
        public bool Finished=>false;
        public string Error=>null;
        public bool Read(out string msg){msg=null;return false;}
        public void Send(string msg){}
        public void Dispose(){}
    }

    IEnumerator SeasonsStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated seasons fixture only");
        var sea=OceanRenderer.Active;
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Call(session,"ShowPlots",false);
        for(int i=0;i<6;i++)yield return null;
        Call(session,"SurveyPetrel",sea);
        Call(session,"UpdateTideVault");
        var v=book.petrel;
        Check(v?.reef?.revision>0,"survey placed a living arch");
        if(v?.reef==null)yield break;
        void Suit(FishingProfile diver)
        {
            diver.GuideRequest(FishingProfile.Lesson.Skip);
            diver.EquipSuit(diver.Catalog.suits.OrderByDescending(t=>FishingProfile.LimitFor(t)).First().id);
            diver.AtHarbor=false;
        }
        Suit(p);
        var crew=(IDictionary)Get(session,"peers");
        var cards=(IDictionary)Get(session,"berths");
        if(crew.Contains(2)||cards.Contains(2))throw new InvalidOperationException("Spare QA seat required");
        var visitor=Activator.CreateInstance(peer.GetType(),true);
        var diver=Call(session,"SpawnDiver",1,true);
        var other=(FishingProfile)Get(diver,"<Profile>k__BackingField");
        var guest=other.GetComponent<BoatTestPlayer>();
        var connection=Get(session,"socket");
        try
        {
            other.Load("seasons-qa-"+Guid.NewGuid().ToString("N"));
            Suit(other);
            Set(visitor,"Diver",diver);Set(visitor,"Seat",1);Set(visitor,"Id",2);
            var harbour=Get(visitor,"Harbor");
            Set(harbour,"arrived",true);
            var card=(CoopSession.Berth)Get(harbour,"card");
            card.id=2;card.book=other.Harbor;
            crew.Add(2,visitor);cards.Add(2,card);
            Set(session,"socket",new SeasonReceipts());
            CheckColdArch(v,guest);
            Suit(p);
            CheckVoyageWeather(sea,guest);
        }
        finally
        {
            Set(session,"socket",connection);
            cards.Remove(2);crew.Remove(2);
            guest.gameObject.SetActive(false);
            Destroy(guest.gameObject);
        }
    }

    void SeasonPose(BoatTestPlayer who,Vector3 eye,int sign=1)
    {
        var cc=who.GetComponent<CharacterController>();
        cc.enabled=false;who.transform.position+=eye-who.View.position;cc.enabled=true;
        who.SetNetworkState(true,false,0);
        who.View.LookAt(eye+Vector3.forward*sign);
        who.GetComponent<PlayerVitals>().ApplyNetworkState(94,p.SeaLevel-eye.y);
        Physics.SyncTransforms();
    }

    void CheckColdArch(TideVault v,BoatTestPlayer guest)
    {
        var r=v.reef;
        var lane=r.origin+Vector3.up*1.9f;
        var wait=lane+new Vector3(3,0,-7.3f);
        SeasonPose(motor,wait);
        SeasonPose(guest,lane-Vector3.forward*2.6f);
        for(int i=0;i<3;i++)r.Recover(i);
        for(int i=0;i<56;i++)r.Advance(1,false);
        Call(session,"UpdateReef",v);
        var view=Get(session,"reefView");
        var root=(Transform)Get(view,"root");
        var plug=(Transform)Get(view,"plug");
        Check(r.Warning && !r.fractured && plug.gameObject.activeInHierarchy,"guest in fault keeps physical plug in place");
        SeasonPose(guest,wait+Vector3.right*2);
        Call(session,"UpdateReef",v);
        Check(r.fractured && !plug.gameObject.activeSelf,"last diver leaves and the arch breaks open");
        p.SaveHarbor();
        var key=(string)Get(p,"saveKey");
        Set(session,"reefCheck",Time.time+1000);
        Call(session,"UpdateReef",new TideVault{seed=v.seed});
        Check(!root.gameObject.activeSelf && Get(session,"reefView")==null,"chart with no reef retires previous collision");
        p.Load(key.Substring(key.LastIndexOf(".profile.",StringComparison.Ordinal)+9));
        b.book=book;
        p.AtHarbor=false;
        var restored=book.petrel;
        Check(restored?.reef?.fractured==true && restored.reef.landed==7,"fracture survives profile reload");
        if(restored?.reef==null)return;
        Call(session,"UpdateReef",restored);
        var cold=Get(session,"reefView");
        Check(!((Transform)Get(cold,"plug")).gameObject.activeSelf && (float)Get(cold,"fell")<0,
            "restored arch opens without a second rockfall");
        void Cross(BoatTestPlayer who,int sign)
        {
            SeasonPose(who,lane-Vector3.forward*(sign*2.6f),sign);
            for(int i=0;i<180 && sign*(who.View.position.z-lane.z)<2.1f;i++)
                who.StepNetworkInput(Vector2.up,Mathf.Clamp(lane.y-who.View.position.y,-.35f,.35f),sign==1?0:180,0,false,1f/30);
            var delta=who.View.position-lane;
            Check(delta.z*sign>=2.1f && Mathf.Abs(delta.x)<1,"physical arch crossing "+sign+" displacement "+delta);
            SeasonPose(who,wait);
        }
        Cross(motor,1);
        Cross(guest,-1);
    }

    void CheckVoyageWeather(OceanRenderer sea,BoatTestPlayer guest)
    {
        var snapshot=new WorldState
        {
            boatRotation=Quaternion.identity,floorSeed=sea.FloorSeed,
            stormStrength=1,dive=new CoopSession.DiveState{pearls=Array.Empty<Vector3>()},
            divers=new[]{new DiverPose{id=1,health=100,oxygen=85}},
            fish=Array.Empty<FishSchool.FishPose>(),drops=Array.Empty<FishSchool.DropPose>()
        };
        void Arrive(float seconds,bool first=true,byte climate=0,Vector3 ice=default)
        {
            snapshot.time=seconds;
            snapshot.weatherStart=seconds;
            snapshot.packIce=ice;
            snapshot.climate=climate;
            var payload=SteamWorld.Pack(SteamWorld.Encode(snapshot));
            var decoded=SteamWorld.Decode(payload,payload.Length);
            CoopSession.ApplyVoyageClock(sea,decoded,decoded.time,first);
        }
        var saved=new CoopState{climate=sea.ClimateOverrides,front=sea.Front,weatherStart=sea.WeatherStart,
            solarFrozen=sea.SolarFrozen,solarOffset=sea.SolarOffset,stormStrength=sea.StormStrength,
            floorSeed=sea.FloorSeed,packIce=sea.packIce,breaches=sea.Breaches};
        float old=sea.WaveTime;
        try
        {
            var length=(float)Get(sea,"seasonLength");
            float fall=sea.ClimateAt(0).remaining,winter=fall+length,spring=winter+length;
            Arrive(fall-.5f);
            Check(sea.Climate.season==1 && sea.Climate.autumn==0,"guest sees last summer second");
            Arrive(fall+.5f);
            Check(sea.Climate.season==2 && sea.Climate.autumn<.02f,"first autumn second blends in");
            Arrive(winter+.5f);
            Check(sea.Climate.season==3 && sea.Climate.autumn>.98f && sea.RailIce==0,"winter starts with autumn water");
            float cold=winter+length*.37f;
            Arrive(cold);
            Check(sea.RailIce>.99f && sea.Climate.winter>.99f,"late join rails already frozen");
            Arrive(cold,false,1);
            Check(sea.Climate.spring==1 && sea.RailIce>.99f,"ordinary spring override keeps gradual thaw");
            Arrive(cold,true,1);
            Check(sea.RailIce==0,"new spring connection starts thawed");
            Arrive(cold);
            CheckWinterSwim(sea,guest,Arrive,cold,spring+length*.4f);
            Arrive(spring+length*.4f);
            Check(sea.Climate.spring==1 && sea.RailIce==0 && sea.packIce.y==0,"natural spring clear");
            CheckMoonWindow(sea);
        }
        finally{CoopSession.ApplyVoyageClock(sea,saved,old,true);}
    }

    void CheckWinterSwim(OceanRenderer sea,BoatTestPlayer guest,Action<float,bool,byte,Vector3> arrive,float cold,float warm)
    {
        float y=sea.Settings.waterLevel;
        SeasonPose(guest,new Vector3(31,y-4,82));
        for(int i=0;i<18 && sea.packIce.y==0;i++)
        {
            if(sea.Climate.moon>.22f)
            {
                cold+=Mathf.Max(20,sea.solarPeriod*.055f);
                arrive(cold,true,0,default);
            }
            SeasonPose(motor,new Vector3(i%2==0?54:-54,y-4,130+i*13));
            Set(session,"nextPlate",0f);
            Call(session,"SimulatePackIce");
        }
        var plate=sea.packIce;
        Check(plate.y>0,"automatic winter plate on a clear route");
        if(plate.y<=0)return;
        var center=new Vector3(plate.x,y,plate.z);
        var solid=center+Vector3.forward*7;
        var opening=WinterLead.Opening(plate,solid);
        Check(WinterLead.Overhead(solid) && !WinterLead.Overhead(opening),"guide finds an actual air hole");
        sea.packIce=default;
        arrive(cold,true,0,plate);
        Check(sea.packIce==plate && WinterLead.Overhead(solid),"late join recovers the identical plate");
        bool SwimUp(Vector3 place)
        {
            SeasonPose(guest,place-Vector3.up*2);
            Set(guest,"movementVelocity",Vector3.zero);
            for(int i=0;i<72;i++)guest.StepNetworkInput(Vector2.zero,1,0,0,false,1f/30);
            var eye=guest.View.position;
            return eye.y>WaterHeightSampler.Sample(eye).height-.15f;
        }
        Check(!SwimUp(solid),"controller cannot surface through solid blue ice");
        Call(session,"SimulatePackIce");
        Check(sea.packIce==plate,"a normal ascent leaves the sheet in place");
        Check(SwimUp(opening),"controller reaches air through the marked lead");
        SeasonPose(guest,solid+Vector3.up*.85f);
        Call(session,"SimulatePackIce");
        Check(sea.packIce.y==0 && !(bool)Call(session,"CanFreeze",sea,center,true),"surface correction clears ice without refreezing on guest");
        arrive(cold,true,0,plate);
        sea.SolarOffset=warm-cold;
        Call(session,"SimulatePackIce");
        Check(sea.packIce.y==0,"spring retires host collision");
    }

    void CheckMoonWindow(OceanRenderer sea)
    {
        var eclipse=((OceanEvents)Get(session,"tides")).Find(Passages.Eclipse);
        bool Eligible()=>(bool)Call(session,"NaturalPassage",eclipse,Get(peer,"Diver"));
        float midnight=0;
        for(int i=1;i<=3;i++)
        {
            midnight=(i-sea.solarStart/24)*sea.solarPeriod;
            if(sea.ClimateAt(midnight).Red)break;
        }
        var fish=(FishSchool)Get(session,"school");
        SeasonPose(motor,new Vector3(33,sea.Settings.waterLevel-4,149));
        sea.SolarOffset=midnight-sea.WaveTime;
        sea.SetGale(false);
        Check(OceanRenderer.BloodMoon && fish.LunarHuntFactor>1 && Eligible(),"natural moon raises pursuit and opens the crown");
        sea.WeatherStart-=sea.GaleCountdown-eclipse.duration*.78f;
        Check(!Eligible(),"no crown when a storm interrupts the passage");
        sea.SetGale(false);
        sea.SolarOffset+=sea.solarPeriod*.17f;
        Check(sea.Climate.moon>.72f && sea.MoonWatch().Contains("dawn") && !Eligible(),"fading red night cannot start a dawn-cut visit");
        sea.SolarOffset+=sea.solarPeriod*.10f;
        Check(!OceanRenderer.BloodMoon && fish.LunarHuntFactor==1 && !Eligible(),"dawn restores normal predators");
    }
}
#endif
