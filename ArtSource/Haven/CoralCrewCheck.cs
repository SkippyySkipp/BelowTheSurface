#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using BelowTheSurface.Inventory;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

// HousingCheck.Run -vault -coralStudy in an isolated graphics-enabled project.
public partial class HousingCheck
{
    IEnumerator CoralStudy()
    {
        if(Application.companyName!="UnchartedIsolatedQA" || DiveDisplay.SaveSlot>=-999999)
            throw new InvalidOperationException("Isolated coral study only");
        var sea=OceanRenderer.Active;
        var school=(FishSchool)Get(session,"school");
        p.GuideRequest(FishingProfile.Lesson.Skip);
        sea.SolarFrozen=true;
        sea.SetGale(false);
        FindAnyObjectByType<UnderwaterEnvironment>().SetHour(sea,11);
        Set(session,"nextTide",Time.time+600);
        Call(session,"LeavePier",Call(session,"CrewFor",0));
        Call(session,"SetSail",peer);
        Call(session,"ShowPlots",false);
        for(int i=0;i<7;i++)yield return null;
        Call(session,"SurveyPetrel",sea);
        Call(session,"UpdateTideVault");
        var v=book.petrel;
        if(v?.reef is not {revision:>0} r)throw new InvalidOperationException("Harp placement failed");
        p.EquipSuit(p.Catalog.suits.OrderByDescending(FishingProfile.LimitFor).First().id);
        var members=(IList)Get(school,"school");
        int offset=(int)Get(school,"tideOffset");
        var baseSlots=members.Cast<object>().ToArray();
        school.SetPopulation(2);
        int crewSlots=members.Count;
        Check(crewSlots>baseSlots.Length && baseSlots.SequenceEqual(members.Cast<object>().Take(baseSlots.Length)),
            "a second crew member appends slots without shifting fish IDs");
        void Look(Vector3 eye,Vector3 target)
        {
            var controller=motor.GetComponent<CharacterController>();
            controller.enabled=false;
            motor.transform.position+=eye-motor.View.position;
            controller.enabled=true;
            motor.SetNetworkState(true,false,0);
            motor.View.LookAt(target);
            motor.GetComponent<PlayerVitals>().ApplyNetworkState(31,p.SeaLevel-eye.y);
            Physics.SyncTransforms();
        }
        void Swim()
        {
            for(int i=0;i<24;i++)Call(school,"SwimTide",members[offset+i],Time.time,sea.Settings.waterLevel);
        }
        FishSchool.FishPose[] Residents()=>school.CaptureFish().Where(f=>f.index>=offset+20 && f.index<offset+24).ToArray();
        Look(r.origin+new Vector3(0,1.87f,-9.2f),r.Target(4,0));
        for(int i=0;i<9;i++)yield return null;
        Call(session,"UpdateReef",v);
        Swim();
        Check(!school.Replica && r.landed==0 && Residents().Length==0,"untouched reef has no restored population");
        Check(!r.Recover(-1) && r.Recover(0) && r.Recover(1) && !r.Advance(1,true) && r.age==0 &&
            r.Resident(0)<0 && r.Stage(2)==0,"missing flask prevents growth and phantom beds");
        Check(r.Recover(2) && !r.Recover(2) && !r.Advance(float.NaN,true) && !r.Advance(0,true) && r.age==0,
            "one delivery per piece, no invalid clock credit");
        var slow=JsonUtility.FromJson<HarpReef>(JsonUtility.ToJson(r));
        Check(r.Tend(0) && !r.Tend(0) && r.Stage(0)==2 && r.Stage(1)==1 &&
            r.SecondsToMaturity(0)==55 && r.SecondsToMaturity(1)==157,"species-specific care and recovery");
        Swim();
        Check(Residents().Length==1 && Residents()[0].index==offset+23,"pruned fan attracts the first pennant");
        for(int i=0;i<55;i++){slow.Advance(1,false);r.Advance(1,false);}
        Swim();
        Check(Residents().Length==3 && slow.Stage(0)==2 && r.Stage(0)==3 && r.Stage(1)==2,
            "fan matures early while the uncared-for flutes gain a single butterfly");
        Check(r.Tend(1) && !r.Tend(0),"care works once and stops at maturity");
        for(int i=0;i<31;i++)r.Advance(1,false);
        var reload=JsonUtility.FromJson<HarpReef>(JsonUtility.ToJson(r));
        Check(reload.age==86 && reload.tended==3 && reload.Stage(0)==3 && reload.Stage(1)==3 &&
            !reload.fractured,"four residents survive a held fault and a round trip");
        Swim();
        var group=Residents();
        Check(group.Length==4 && group.Select(x=>x.speciesNumber).Distinct().Count()==4 &&
            group.All(x=>x.speciesNumber==1+reload.Resident(offset+23-x.index)),"four native species in actual pose stream");
        bool clear=true;
        for(int i=0;i<4;i++)for(int j=0;j<180;j++)
        {
            var spot=reload.Forage(i,j*.31f);
            clear&=Mathf.Abs((spot-r.origin).x)>2 && spot.y>Seafloor.Height(spot)+.1f &&
                spot.y<sea.Settings.waterLevel-1 && OceanRenderer.Pocket(spot)==0;
        }
        Check(clear,"720 forage samples clear of the swim lane, bed and air");
        Call(session,"UpdateReef",v);
        var garden=Get(session,"reefView");
        if(garden!=null)
        {
            foreach(var bed in (Transform[])Get(garden,"beds"))bed.localScale=Vector3.one*.99f;
            VaultFrame("CoralResidents",r.Target(4,0)+new Vector3(.42f,.96f,-3.3f),r.Target(4,0)+Vector3.up*.42f,56);
        }
        int resident=offset+21;
        var fish=school.PositionAt(resident);
        Look(fish-Vector3.forward,fish);
        Check(school.FindTarget(motor.View,2.5f,.91f,p,resident)==resident &&
            school.Catch(resident,bag,null,out var specimen) && specimen.passage==0,
            "net a resident at the fan without a tide premium");
        var catalog=OceanEvents.Load();
        var d=catalog.Find(Passages.Bloom);
        var e=new OceanEvent{id=d.id,serial=15,season=2,band=0,seconds=d.duration,sites=Array.Empty<Vector3>()};
        bool Plot(Vector3 point)
        {
            e.center=point-e.Course*(d.radius*.83f);
            object[] args={e,d,sea.Settings.waterLevel};
            bool ok=(bool)Call(session,"OpenPatch",args);
            e=(OceanEvent)args[0];
            return ok;
        }
        Check(!Plot(r.origin),"no red tide on the restored arch");
        bool water=false;
        for(int k=0;k<90 && !water;k++)
        {
            var aim=v.origin+Quaternion.Euler(0,k*137.5f,0)*Vector3.forward*(60+3*k);
            aim.y=sea.Settings.waterLevel-7.9f;
            water=aim.z>30 && Plot(aim);
        }
        Check(water && sea.Settings.waterLevel-e.center.y>=3.6f,"a clear and submerged bloom patch");
        if(!water)yield break;
        var large=catalog.All.OrderByDescending(x=>x.fish).First();
        var surge=e;surge.id=large.id;surge.start=Time.time-18;surge.seconds=large.duration;
        school.SetTide(surge,large);
        Swim();
        Check(large.fish==22 && school.CaptureFish().Count(x=>x.index>=offset && x.index<offset+24)==24,
            "largest seasonal run gets all 22 swimmers and leaves two reef residents");
        school.SetTide(default,null);
        Swim();
        Check(Residents().Length==3 && Residents().All(x=>x.index!=resident),"handoff preserves a netted resident's cooldown");
        var original=Catch(1);
        original.exhibitId=72;
        int price=original.price;
        e.start=Time.time-5;
        school.SetTide(e,d);
        Swim();
        Check(!school.CaptureFish().Any(x=>x.index>=offset && x.index<offset+d.fish),"no rust swimmers during advance warning");
        e.start=Time.time-21;
        school.SetTide(e,d);
        Swim();
        var live=school.CaptureFish().Where(x=>x.index>=offset && x.index<offset+d.fish).ToArray();
        Check(live.Length==12 && live.All(x=>school.RustTarget(x.index,e,d)) && Residents().Length==3 &&
            !school.RustTarget(offset+23,e,d),"rust shoal and nearby resident slots remain distinct");
        bool moving=true;
        for(int season=0;season<4;season++)for(int n=1;n<=d.fish;n++)
        {
            var start=Passages.RustTrail(season,0,n,d.radius);
            float reach=0;
            for(int tick=1;tick<=180;tick++)
            {
                var point=Passages.RustTrail(season,tick*.12f,n,d.radius);
                moving&=point.sqrMagnitude<d.radius*d.radius;
                reach=Mathf.Max(reach,(point-start).magnitude);
            }
            moving&=reach>3;
        }
        Check(moving,"all twelve swimmers roam inside the payout boundary in four seasons");
        Check(!Passages.Stamp(ref original,e,d,Time.time,e.center,1) && original.price==price,
            "a previously exhibited specimen cannot gain the bonus");
        if(live.Length==0)yield break;
        int index=live[0].index;
        var at=school.PositionAt(index);
        Look(at-Vector3.forward*1.37f,at);
        Check(school.FindTarget(motor.View,3,.92f,p,index)==index && school.RustNearest(motor.View,e,d,out _),
            "find a real rust fish at net range");
        var kind=school.SpeciesAt(index);
        bool landed=school.Catch(index,bag,null,out var caught);
        int premium=(int)Math.Round((double)kind.Price(caught.length,caught.depth)*d.reward);
        if(caught.mutation>0)premium*=2+caught.mutation;
        Check(landed && caught.price==premium && caught.passage==2 && caught.fishingSeason==3 &&
            !school.Catch(index,bag,null,out _),"the actual net pays 40 percent once before mutations");
        school.SetTide(default,null);
        var restored=JsonUtility.FromJson<FishCatch>(JsonUtility.ToJson(caught));
        Check(landed && restored.price==premium && !Passages.Stamp(ref restored,e,d,Time.time,e.center,1) &&
            bag.Slots.Any(s=>s.Catches.Any(c=>c.specimenId==caught.specimenId && c.price==premium)),
            "the premium stays with the stored fish after the bloom");
        school.SetPopulation(1);
        Check(members.Count==crewSlots && baseSlots.SequenceEqual(members.Cast<object>().Take(baseSlots.Length)),
            "crew departure preserves all prior pose indices");
        Debug.Log("CORAL STUDY   ·   Wildlife, clearance, migration and catch receipts");
    }
}
#endif
